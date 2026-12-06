using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Application.Services.Messaging;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services;

/// <summary>
/// USTOZGA QARZDOR O'QUVCHILAR RO'YXATI (2026-11-30, egasi; Avtoxabarlar → Ustozlar → «Qarzdor o'quvchilar ro'yxati»).
/// <list type="bullet">
///   <item>Tanlangan hafta kunlarida, belgilangan soatdan keyin — kuniga BIR marta (<see cref="JobRunMarker"/>).</item>
///   <item>Har ustozga — o'z guruhlaridagi qarzdorlar (guruh bo'yicha), SUMMASIZ (egasi: «o'qituvchiga summa ko'rinmasin»).</item>
///   <item>Qarzdor = o'tgan oylar qarzi HAR DOIM; joriy oy qarzi faqat oyning <see cref="CurrentMonthGraceDay"/>-sanasidan
///     KEYIN (egasi). Qarz fan bo'yicha (<see cref="DebtMessages"/> — avtomatik eslatma bilan bir xil hisob).</item>
///   <item>Qarzdori yo'q ustozga xabar yo'q. Guruhi yopilgan o'quvchilar kirmaydi.</item>
/// </list>
/// </summary>
public sealed class TeacherDebtorsService(IServiceProvider services, TelegramService telegram, ILogger<TeacherDebtorsService> logger)
    : BackgroundService
{
    public const string JobKey = "teacher_debtors";
    public const int CurrentMonthGraceDay = 10;
    public static readonly TimeSpan TickInterval = TimeSpan.FromMinutes(5);

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        try { await Task.Delay(TimeSpan.FromSeconds(45), stoppingToken); }
        catch (TaskCanceledException) { return; }
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = services.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<IAppDbContext>();
                var sent = await RunIfDueAsync(db, telegram, AppClock.Now, stoppingToken);
                if (sent > 0) logger.LogInformation("Ustozlarga qarzdorlar ro'yxati: {Count} ta ustoz", sent);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested) { break; }
            catch (Exception ex) { logger.LogError(ex, "Ustozlarga qarzdorlar ro'yxati yuborilmadi"); }
            try { await Task.Delay(TickInterval, stoppingToken); }
            catch (TaskCanceledException) { break; }
        }
    }

    /// <summary>Vaqti kelgan bo'lsa (kun + soat) va bugun bajarilmagan bo'lsa — yuboradi. Qaytaradi: nechta ustozga.</summary>
    public static async Task<int> RunIfDueAsync(IAppDbContext db, TelegramService? telegram, DateTime now, CancellationToken ct = default)
    {
        if (ImportMode.Enabled) return 0;
        var v = await TeacherMessageSettings.GetAsync(db, TeacherMessageCatalog.DebtorsList, ct);
        if (!v.Enabled || v.Times.Count == 0) return 0;
        var today = DateOnly.FromDateTime(now);
        var isoDay = today.DayOfWeek == DayOfWeek.Sunday ? 7 : (int)today.DayOfWeek;
        if (!v.Weekdays.Contains(isoDay)) return 0;
        if (AttendanceDiscipline.StartOf(today.ToString("yyyy-MM-dd"), v.Times[0]) is not { } at || now < at) return 0;
        if (await JobRunMarker.IsDoneAsync(db, JobKey, today, ct)) return 0;

        var lists = await BuildAsync(db, today, ct);
        var sent = 0;
        foreach (var (teacherId, groups) in lists)
        {
            if (!await JobRunMarker.TryClaimAsync(db, JobRunMarker.For(JobKey, teacherId), today, ct)) continue;
            var fish = await db.Teachers.AsNoTracking().Where(t => t.Id == teacherId).Select(t => t.FullName).FirstOrDefaultAsync(ct) ?? "";
            var body = Text(v.Render(new Dictionary<string, string> { ["{fish}"] = fish }), groups);
            await TeacherNotify.SendAsync(db, telegram, teacherId, "Qarzdor o'quvchilar", body, ct: ct);
            sent++;
        }
        await JobRunMarker.TryClaimAsync(db, JobKey, today, ct);
        await JobRunMarker.PruneAsync(db, JobKey + ":", today.AddDays(-2), ct);
        return sent;
    }

    /// <summary>Sarlavha + guruhlar bo'yicha ro'yxat (oddiy matn, 4000 belgida qirqiladi).</summary>
    public static string Text(string heading, IReadOnlyDictionary<string, List<string>> groups)
    {
        var lines = new List<string> { heading, "" };
        foreach (var (group, names) in groups.OrderBy(g => g.Key, StringComparer.CurrentCulture))
            lines.Add($"• {group}: {string.Join(", ", names.Order(StringComparer.CurrentCulture))}");
        var text = string.Join("\n", lines);
        return text.Length <= 4000 ? text : text[..3990] + "…";
    }

    /// <summary>ustozId → (guruh nomi → qarzdor o'quvchilar ismlari).</summary>
    public static async Task<Dictionary<string, Dictionary<string, List<string>>>> BuildAsync(
        IAppDbContext db, DateOnly today, CancellationToken ct = default)
    {
        var result = new Dictionary<string, Dictionary<string, List<string>>>(StringComparer.Ordinal);
        var debtors = await db.Students.Where(s => !s.IsArchived && s.Balance < 0).ToListAsync(ct);
        if (debtors.Count == 0) return result;
        var closed = await MessagingAudience.ClosedGroupStudentIdsAsync(db, ct);
        debtors = debtors.Where(s => !closed.Contains(s.Id)).ToList();
        var groupByName = (await db.Classes.ToListAsync(ct)).GroupBy(c => c.Name).ToDictionary(g => g.Key, g => g.First());

        // Joriy oy hisobi (fan bo'yicha) — 10-sanagacha joriy oy qarzi «muddati o'tmagan».
        var month = today.ToString("yyyy-MM");
        var beforeGrace = today.Day <= CurrentMonthGraceDay;
        var currentCharges = beforeGrace
            ? (await db.MonthlyCharges.AsNoTracking().Where(c => c.Month == month)
                    .Select(c => new { c.StudentId, c.GroupId, c.Amount, c.Discount }).ToListAsync(ct))
                .GroupBy(c => (c.StudentId, c.GroupId ?? ""))
                .ToDictionary(g => g.Key, g => g.Sum(c => Math.Max(0m, c.Amount - c.Discount)))
            : [];

        foreach (var s in debtors)
        {
            var items = await DebtMessages.BuildForStudentAsync(db, s, groupByName, ct);
            foreach (var item in items)
            {
                if (item.Group is not { } g || string.IsNullOrEmpty(g.TeacherId)) continue;
                var overdue = item.Amount - (beforeGrace ? currentCharges.GetValueOrDefault((s.Id, g.Id)) : 0m);
                if (overdue <= 0) continue;
                if (!result.TryGetValue(g.TeacherId, out var groups)) result[g.TeacherId] = groups = [];
                if (!groups.TryGetValue(g.Name, out var names)) groups[g.Name] = names = [];
                if (!names.Contains(s.FullName)) names.Add(s.FullName);
            }
        }
        return result;
    }
}
