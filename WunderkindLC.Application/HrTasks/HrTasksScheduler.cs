using WunderkindLC.Application.Services;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.HrTasks;

// ===========================================================================
//  HR scheduler — ONE BackgroundService, a tick every 5 minutes (old
//  application/tasks.py `hr_scheduler_tick`). No fixed cron times: each tick
//  compares the LOCAL time with hr_settings, so a time changed in the panel
//  applies without a restart. Daily jobs claim (job_name, run_date) in
//  hr_job_runs first — a restart, a second instance or a late tick never runs
//  a job twice; a job missed while the server was down runs late the same day.
//
//  Each job runs in its OWN DI scope (own DbContext): a failed job cannot
//  poison the next one's change tracker, and its hr_job_runs row is marked
//  failed from a clean context.
// ===========================================================================

public sealed class HrTasksScheduler(IServiceScopeFactory scopes, ILogger<HrTasksScheduler> logger) : BackgroundService
{
    public static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(5);
    /// <summary>Let start-up (migrations, seeding) finish before the first tick.</summary>
    public static readonly TimeSpan FirstTickDelay = TimeSpan.FromSeconds(30);
    /// <summary>LC: kunduzgi ro'yxat sozlangan vaqtdan shuncha kechikkandan keyin o'sha kuni YUBORILMAYDI.</summary>
    public static readonly TimeSpan AfternoonLateWindow = TimeSpan.FromHours(3);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(FirstTickDelay, stoppingToken); }
        catch (OperationCanceledException) { return; }

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await SyncPeopleAsync(stoppingToken);
                await TickAsync(DateTimeOffset.UtcNow, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex)
            {
                // a failed tick never kills the service — the next one retries
                logger.LogError(ex, "HR rejalashtiruvchi: tick bajarilmadi");
            }
            try { await Task.Delay(TickInterval, stoppingToken); }
            catch (OperationCanceledException) { break; }
        }
    }

    /// <summary>One tick at <paramref name="now"/>. Returns what ran (job → count); tests call it directly.</summary>
    public async Task<Dictionary<string, int>> TickAsync(DateTimeOffset now, CancellationToken ct = default)
    {
        now = now.ToUniversalTime();
        HrSettings settings;
        using (var scope = scopes.CreateScope())
            settings = await Service(scope).GetOrCreateSettingsAsync(ct);
        var tz = settings.Zone;
        var local = HrValues.Local(now, tz);
        var today = DateOnly.FromDateTime(local);
        var at = TimeOnly.FromDateTime(local);
        var result = new Dictionary<string, int>();

        if (at >= settings.GenerationTime
            && await GuardedAsync(HrJobs.Generate, today, now, async s => (await s.GenerateAsync(today, null, now, ct)).Created, ct) is { } generated)
            result["generated"] = generated;

        if (settings.MorningListEnabled && at >= settings.MorningTime
            && await GuardedAsync(HrJobs.Morning, today, now, s => s.SendMorningListsAsync(today, now, ct), ct) is { } morning)
            result["morning_sent"] = morning;

        // LC: kunduzgi «hali bajarilmagan» ro'yxat (§11) — kuniga bir marta (hr_job_runs). Server o'chib qolgan bo'lsa
        // ko'pi bilan AfternoonLateWindow kechikib ketadi: kechqurun/tunda «hali bajarilmagan» xabari ma'nosiz.
        if (settings.AfternoonListEnabled && at >= settings.AfternoonTime && at - settings.AfternoonTime <= AfternoonLateWindow
            && await GuardedAsync(HrJobs.Afternoon, today, now, s => s.SendAfternoonListsAsync(today, now, ct), ct) is { } afternoon)
            result["afternoon_sent"] = afternoon;

        // LC (2026-11-30): USTOZLAR ro'yxatlari — o'z kaliti va vaqti (Sozlamalar → Avtoxabarlar → Ustozlar).
        Dictionary<string, TeacherMessageSettings.Value> tmsg;
        using (var scope = scopes.CreateScope())
            tmsg = await TeacherMessageSettings.LoadAsync(scope.ServiceProvider.GetRequiredService<Abstractions.IAppDbContext>(), ct);
        var tMorning = tmsg[TeacherMessageCatalog.TasksMorning];
        if (tMorning.Enabled && TeacherTime(tMorning) is { } tm && at >= tm
            && await GuardedAsync(HrJobs.MorningTeachers, today, now, s => s.SendTeacherMorningListsAsync(today, now, ct), ct) is { } tMorningSent)
            result["morning_teachers_sent"] = tMorningSent;
        var tAfternoon = tmsg[TeacherMessageCatalog.TasksAfternoon];
        if (tAfternoon.Enabled && TeacherTime(tAfternoon) is { } ta && at >= ta && at - ta <= AfternoonLateWindow
            && await GuardedAsync(HrJobs.AfternoonTeachers, today, now, s => s.SendTeacherAfternoonListsAsync(today, now, ct), ct) is { } tAfternoonSent)
            result["afternoon_teachers_sent"] = tAfternoonSent;

        if (at >= settings.DigestTime && settings.DigestWeekdays.Contains((short)HrRecurrenceRules.IsoWeekday(today))
            && await GuardedAsync(HrJobs.Digest, today, now, s => s.SendDigestAsync(today, now, ct), ct) is { } digest)
            result["digest_sent"] = digest;

        if (at >= settings.CloseOverdueTime
            && await GuardedAsync(HrJobs.CloseOverdue, today, now, s => s.CloseOverdueAsync(now, ct), ct) is { } closed)
            result["closed"] = closed;

        // Eslatmalar har siklda chaqiriladi: xodim/ustoz kalitlarini servis O'ZI tekshiradi (2026-11-30).
        {
            try
            {
                using var scope = scopes.CreateScope();
                result["reminders"] = await Service(scope).SendRemindersAsync(now, ct);
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "HR: eslatmalar yuborilmadi");
            }
            // LC: «muddat keldi» xabari (§10) — oldindan eslatmalardan ALOHIDA, biri yiqilsa ikkinchisi ishlayveradi.
            try
            {
                using var scope = scopes.CreateScope();
                if (await Service(scope).SendDueNowAsync(now, ct) is var due and > 0) result["due_now"] = due;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                logger.LogError(ex, "HR: «muddat keldi» xabarlari yuborilmadi");
            }
        }

        // LC: sinov darsi topshiriqlari — har siklda (idempotent: unikal kalit + avtomatik yopish), `hr-tasks.md` §8.
        try
        {
            using var scope = scopes.CreateScope();
            if (await Service(scope).RunTrialTasksAsync(now, ct) is var trials and > 0) result["trial_tasks"] = trials;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "HR: sinov darsi topshiriqlari yaratilmadi");
        }

        // LC: «Service» kunlik topshirig'i — har siklda (idempotent: unikal xodim + kun, avtomatik yopish), §14.
        try
        {
            using var scope = scopes.CreateScope();
            if (await Service(scope).RunServiceTasksAsync(now, ct) is var service and > 0) result["service_tasks"] = service;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "HR: «Service» topshirig'i yaratilmadi");
        }

        if (at >= settings.CloseOverdueTime
            && await GuardedAsync(HrJobs.CleanDrafts, today, now, s => s.CleanDraftsAsync(now, ct), ct) is { } cleaned)
            result["drafts_cleaned"] = cleaned;

        if (result.Count > 0) logger.LogInformation("HR tick {Day}: {@Result}", today, result);
        return result;
    }

    /// <summary>
    /// New teachers/staff become HR employees (<see cref="HrTasksService.SyncLmsPeopleAsync"/>).
    /// Not a Telegram job — runs whatever the message switches say. Kept OUT of
    /// <see cref="TickAsync"/> on purpose: tests drive ticks against a shared database and must
    /// not turn every test user into an HR employee.
    /// </summary>
    private async Task SyncPeopleAsync(CancellationToken ct)
    {
        try
        {
            using var scope = scopes.CreateScope();
            var sync = await Service(scope).SyncLmsPeopleAsync(ct);
            if (sync.Added + sync.Updated > 0)
                logger.LogInformation("HR: xodimlar — {Added} ta qo'shildi, {Updated} ta yangilandi", sync.Added, sync.Updated);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "HR: xodimlar ro'yxatga qo'shilmadi");
        }
    }

    private static TimeOnly? TeacherTime(TeacherMessageSettings.Value v) =>
        v.Times.Count > 0 && TimeOnly.TryParseExact(v.Times[0], "HH:mm", out var t) ? t : null;

    private static HrTasksService Service(IServiceScope scope) => scope.ServiceProvider.GetRequiredService<HrTasksService>();

    /// <summary>Claim → work → mark ok/failed, each step in its own scope. null = not run (already done today or failed).</summary>
    private async Task<int?> GuardedAsync(
        string job, DateOnly day, DateTimeOffset now, Func<HrTasksService, Task<int>> work, CancellationToken ct)
    {
        string? runId;
        using (var scope = scopes.CreateScope())
            runId = await Service(scope).ClaimJobAsync(job, day, now, ct);
        if (runId is null) return null;

        try
        {
            int count;
            using (var scope = scopes.CreateScope())
                count = await work(Service(scope));
            using (var scope = scopes.CreateScope())
                await Service(scope).FinishJobAsync(runId, true, new { count }, DateTimeOffset.UtcNow, ct);
            return count;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            logger.LogError(ex, "HR ishi bajarilmadi: {Job} {Day}", job, day);
            try
            {
                using var scope = scopes.CreateScope();
                var error = $"{ex.GetType().Name}: {ex.Message}";
                await Service(scope).FinishJobAsync(runId, false, new { error = error.Length > 500 ? error[..500] : error },
                    DateTimeOffset.UtcNow, ct);
            }
            catch (Exception inner) { logger.LogError(inner, "HR: ish holati yozilmadi {Job}", job); }
            return null;
        }
    }
}
