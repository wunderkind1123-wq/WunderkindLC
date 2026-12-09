using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Application.Services.CallRecordings;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Auth;
using WunderkindLC.Infrastructure.Data;

namespace WunderkindLC.Server.Controllers;

/// <summary>
/// «Qo'ng'iroq yozuvlari» telefon ilovasi API'si (WunderkindLC.CallRecorder). JWT EMAS — qurilma tokeni:
/// <c>Authorization: Device &lt;token&gt;</c> (bazada faqat hash). Qoidalar: .claude/rules/call-recordings.md.
/// <para>⚠️ <c>/api/admin</c> ostida EMAS: bu yerda <c>[AllowAnonymous]</c> + har metodda qo'lda qurilma tekshiruvi.</para>
/// </summary>
[ApiController]
[Route("api/callrec")]
[AllowAnonymous]
public class CallRecDeviceController(
    AppDbContext db, AuditService audit, TelegramService telegram, ILogger<CallRecDeviceController> logger) : ControllerBase
{
    private const int MaxFailedAttempts = 5;
    private const int LockoutMinutes = 3;

    public record DeviceLoginRequest(string Login, string Password, string? DeviceName);
    public record ResultRequest(string? Result, string? Note);
    public record StatusRequest(List<string>? ClientIds);

    // ------------------------------------------------------------------ login

    /// <summary>Xodim CRM login/paroli bilan kiradi → qurilma tokeni. Tekshiruvlar <c>AuthController.Login</c> bilan bir xil
    /// (blok, noto'g'ri urinishlar hisobi); qo'shimcha — faqat admin/superadmin yoki lid/Call Center ruxsatli xodim.</summary>
    [HttpPost("device/login")]
    [EnableRateLimiting("login")]
    public async Task<IActionResult> Login(DeviceLoginRequest req)
    {
        var login = req.Login?.Trim() ?? "";
        var user = await db.Users.FirstOrDefaultAsync(u => u.Email == login);
        if (user is not null && IsLockedOut(user, out var remaining))
            return Unauthorized(new { message = $"Akkaunt vaqtincha bloklangan. {remaining} soniyadan so'ng qayta urinib ko'ring." });

        if (user is null || !PasswordHasher.Verify(req.Password ?? "", user.PasswordHash))
        {
            if (user is not null)
            {
                user.FailedLoginCount++;
                if (user.FailedLoginCount >= MaxFailedAttempts)
                {
                    user.LockoutUntil = AppClock.Now.AddMinutes(LockoutMinutes).ToString("yyyy-MM-ddTHH:mm:ss");
                    user.FailedLoginCount = 0;
                }
                await db.SaveChangesAsync();
            }
            logger.LogWarning("Qo'ng'iroq ilovasi: muvaffaqiyatsiz login, IP={IP}", HttpContext.Connection.RemoteIpAddress);
            return Unauthorized(new { message = "Login yoki parol noto'g'ri" });
        }

        if (!CanUseRecorder(user))
            return Unauthorized(new { message = "Bu akkauntga Call Center ruxsati berilmagan" });

        user.FailedLoginCount = 0;
        user.LockoutUntil = null;
        var token = CallRecordingRules.NewToken();
        var name = (req.DeviceName ?? "").Trim();
        var device = new CallRecorderDevice
        {
            UserId = user.Id,
            Name = string.IsNullOrEmpty(name) ? "Telefon" : (name.Length > 120 ? name[..120] : name),
            TokenHash = CallRecordingRules.HashToken(token),
            LastSeenAt = AppClock.Now,
        };
        db.CallRecorderDevices.Add(device);
        await db.SaveChangesAsync();
        logger.LogInformation("Qo'ng'iroq ilovasi ulandi: user={UserId} device={DeviceId}", user.Id, device.Id);
        return Ok(new { token, operatorName = user.FullName });
    }

    private static bool CanUseRecorder(AppUser u) => u.Role switch
    {
        Roles.SuperAdmin or Roles.Admin => true,
        Roles.Staff => PermissionRules.HasSection(u.Permissions, "leads.callcenter")
                       || PermissionRules.HasSection(u.Permissions, "leads.list")
                       || PermissionRules.HasSection(u.Permissions, "leads.calls"),
        _ => false,
    };

    private static bool IsLockedOut(AppUser user, out int remainingSeconds)
    {
        remainingSeconds = 0;
        if (string.IsNullOrEmpty(user.LockoutUntil) || !DateTime.TryParse(user.LockoutUntil, out var until)) return false;
        if (AppClock.Now >= until) return false;
        remainingSeconds = (int)Math.Ceiling((until - AppClock.Now).TotalSeconds);
        return true;
    }

    // ------------------------------------------------------------------ qurilma tekshiruvi

    private async Task<(CallRecorderDevice Device, AppUser User)?> DeviceAsync()
    {
        var h = Request.Headers.Authorization.ToString();
        if (!h.StartsWith("Device ", StringComparison.OrdinalIgnoreCase)) return null;
        var token = h[7..].Trim();
        if (token.Length < 20) return null;
        var hash = CallRecordingRules.HashToken(token);
        var device = await db.CallRecorderDevices.FirstOrDefaultAsync(d => d.TokenHash == hash && d.RevokedAt == null);
        if (device is null) return null;
        var user = await db.Users.FirstOrDefaultAsync(u => u.Id == device.UserId);
        if (user is null || !CanUseRecorder(user)) return null;
        var ver = Request.Headers["X-App-Version"].ToString().Trim();
        if (ver.Length > 40) ver = ver[..40];
        var verChanged = ver.Length > 0 && ver != device.AppVersion;
        if (verChanged || device.LastSeenAt is null || (AppClock.Now - device.LastSeenAt.Value).TotalMinutes >= 5)
        {
            device.LastSeenAt = AppClock.Now;
            if (verChanged) device.AppVersion = ver;
            await db.SaveChangesAsync();
        }
        return (device, user);
    }

    private ObjectResult DeviceRejected() =>
        StatusCode(401, new { message = "Qurilma uzilgan yoki token eskirgan — ilovaga qayta kiring" });

    // ------------------------------------------------------------------ ilova yangilanishi

    /// <summary>Serverdagi eng yangi ilova versiyasi (yo'q bo'lsa <c>versionCode = 0</c>).</summary>
    [HttpGet("app/latest")]
    public async Task<IActionResult> AppLatest()
    {
        if (await DeviceAsync() is null) return DeviceRejected();
        var info = CallRecorderAppRelease.Current();
        return info is null
            ? Ok(new { versionCode = 0 })
            : Ok(new { info.VersionCode, info.VersionName, info.Size, info.Sha256 });
    }

    [HttpGet("app/apk")]
    public async Task<IActionResult> AppApk()
    {
        if (await DeviceAsync() is null) return DeviceRejected();
        if (CallRecorderAppRelease.Current() is null) return NotFound(new { message = "Serverda ilova yo'q" });
        return PhysicalFile(CallRecorderAppRelease.ApkPath, "application/vnd.android.package-archive", "wk-qongiroqlar.apk",
            enableRangeProcessing: true);
    }

    // ------------------------------------------------------------------ caller-ID

    [HttpGet("lookup")]
    public async Task<IActionResult> Lookup([FromQuery] string? phone)
    {
        if (await DeviceAsync() is null) return DeviceRejected();
        var lead = await CallRecordingService.MatchLeadAsync(db, phone, HttpContext.RequestAborted);
        if (lead is null) return Ok(new { found = false });
        var stage = await db.LeadStages.AsNoTracking().Where(s => s.Id == lead.Stage).Select(s => s.Title).FirstOrDefaultAsync();
        var lastNote = await db.LeadEvents.AsNoTracking()
            .Where(e => e.LeadId == lead.Id && e.Type == "note")
            .OrderByDescending(e => e.CreatedAt).Select(e => e.Text).FirstOrDefaultAsync();
        if (lastNote is { Length: > 160 }) lastNote = lastNote[..160] + "…";
        return Ok(new
        {
            found = true, leadId = lead.Id, name = lead.FullName,
            // Yo'qotilgan (arxiv) lid — telefon saqlashdan oldin so'raydi: arxivdan chiqarish / yangi lid / lidsiz.
            archived = LeadLoss.IsLost(lead), lostReason = lead.LostReason,
            stage = lead.ConvertedStudentId != null ? "O'quvchi" : stage,
            course = string.IsNullOrWhiteSpace(lead.InterestSubject) ? null : lead.InterestSubject,
            lastNote,
        });
    }

    // ------------------------------------------------------------------ qo'ng'iroq yuklash

    /// <summary>Qo'ng'iroq (va bo'lsa — audio). <c>clientId</c> bo'yicha takrorlanmaydi: qayta yuborishda faqat yetishmagan
    /// audio qo'shiladi. Audio vaqtincha diskka yoziladi, fon xizmati Telegram kanalga olib ketadi.</summary>
    [HttpPost("calls")]
    [RequestSizeLimit(CallRecordingRules.MaxUploadBytes + 1_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = CallRecordingRules.MaxUploadBytes + 1_000_000)]
    public async Task<IActionResult> Upload(
        [FromForm] string clientId, [FromForm] string phone, [FromForm] string direction,
        [FromForm] string startedAt, [FromForm] int durationSec,
        [FromForm] string? result, [FromForm] string? note, IFormFile? audio,
        [FromForm] string? leadAction = null, [FromForm] string? leadName = null)
    {
        var auth = await DeviceAsync();
        if (auth is null) return DeviceRejected();
        var (device, user) = auth.Value;
        var ct = HttpContext.RequestAborted;

        clientId = (clientId ?? "").Trim();
        if (clientId.Length is < 8 or > 64) return BadRequest(new { message = "clientId noto'g'ri" });
        var dir = CallRecordingRules.NormalizeDirection(direction);
        if (dir is null) return BadRequest(new { message = "Yo'nalish noto'g'ri (in/out/missed)" });
        if (!DateTimeOffset.TryParse(startedAt, out var started)) return BadRequest(new { message = "Vaqt noto'g'ri" });
        if (!CallRecordingRules.TryNormalizeResult(result, out var res)) return BadRequest(new { message = "Natija noto'g'ri" });
        phone = (phone ?? "").Trim();
        if (phone.Length is 0 or > 40) return BadRequest(new { message = "Raqam noto'g'ri" });
        if (audio is { Length: > CallRecordingRules.MaxUploadBytes })
            return BadRequest(new { message = "Audio fayl juda katta" });

        var row = await db.CallRecordings.FirstOrDefaultAsync(r => r.ClientId == clientId, ct);
        var isNew = row is null;
        if (row is null)
        {
            var lead = await CallRecordingService.MatchLeadAsync(db, phone, ct);
            // ⚠️ Arxivdagi (yo'qotilgan) lidga JIMGINA biriktirilmaydi (egasining talabi, 2026-12-10): operator tanlaydi
            // (`leadAction` shu so'rovda yoki keyin `POST calls/{clientId}/lead`); tanlamasa — «Biriktirilmagan»da qoladi.
            if (lead is not null && LeadLoss.IsLost(lead)) lead = null;
            row = new CallRecording
            {
                ClientId = clientId, DeviceId = device.Id,
                OperatorUserId = user.Id, OperatorName = user.FullName,
                Phone = phone, PhoneKey = PhoneUtil.Key(phone), Direction = dir,
                StartedAt = ToLocal(started), DurationSec = Math.Max(0, durationSec),
                LeadId = lead?.Id, Result = res, Note = Clip(note, 1000),
            };
            db.CallRecordings.Add(row);
            if (lead is not null) AddLeadEvent(row, user.FullName);
        }
        else if (row.OperatorUserId != user.Id)
        {
            return BadRequest(new { message = "Bu qo'ng'iroq boshqa operatorga tegishli" });
        }

        if (audio is { Length: > 0 } && row.AudioState is CallRecordingRules.StateNone or CallRecordingRules.StateFailed
            && row.TempFile is null)
        {
            Directory.CreateDirectory(CallRecordingService.TempDir);
            var ext = Path.GetExtension(audio.FileName ?? "").ToLowerInvariant();
            if (ext is not (".m4a" or ".amr" or ".3gp" or ".mp3" or ".aac" or ".ogg" or ".wav" or ".opus")) ext = ".bin";
            var name = Guid.NewGuid().ToString("N") + ext;
            var path = Path.Combine(CallRecordingService.TempDir, name);
            await using (var fs = System.IO.File.Create(path))
                await audio.CopyToAsync(fs, ct);
            row.TempFile = name;
            row.OriginalBytes = audio.Length;
            row.AudioState = CallRecordingRules.StatePending;
            row.Attempts = 0;
            row.LastError = null;
        }

        device.LastUploadAt = AppClock.Now;
        try { await db.SaveChangesAsync(ct); }
        catch (DbUpdateException) when (isNew)
        {
            // Bir vaqtda ikki marta yuborildi (unikal ClientId) — birinchisi saqlangan; fayl kerak emas.
            CallRecordingService.TryDelete(CallRecordingService.TempPath(row.TempFile));
            return Ok(new { id = (string?)null, leadId = (string?)null, audio = "duplicate" });
        }
        if (row.AudioState == CallRecordingRules.StatePending) CallRecordingStoreService.Wake();
        if (!string.IsNullOrWhiteSpace(leadAction) && row.LeadId is null)
        {
            var err = await ApplyLeadActionAsync(row, leadAction, leadName, user, ct);
            if (err is not null) logger.LogWarning("Qo'ng'iroq lid tanlovi bajarilmadi: {Err}", err);
        }
        var leadNameOut = row.LeadId is null ? null : await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.Id == row.LeadId).Select(l => l.FullName).FirstOrDefaultAsync(ct);
        return Ok(new { id = row.Id, leadId = row.LeadId, leadName = leadNameOut, audio = row.AudioState });
    }

    [HttpPut("calls/{clientId}/result")]
    public async Task<IActionResult> SetResult(string clientId, ResultRequest req)
    {
        var auth = await DeviceAsync();
        if (auth is null) return DeviceRejected();
        if (!CallRecordingRules.TryNormalizeResult(req.Result, out var res)) return BadRequest(new { message = "Natija noto'g'ri" });
        var row = await db.CallRecordings.FirstOrDefaultAsync(r => r.ClientId == clientId && r.OperatorUserId == auth.Value.User.Id);
        if (row is null) return NotFound(new { message = "Qo'ng'iroq topilmadi" });
        var oldNote = row.Note;
        row.Result = res;
        row.Note = Clip(req.Note, 1000);
        // Izoh keyin yozilsa/o'zgarsa — lidning umumiy izohlariga ham tushadi.
        if (row.Note is not null && row.Note != oldNote) CallRecordingService.AddNoteEvent(db, row, auth.Value.User.FullName);
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    /// <summary>
    /// Operatorning lid tanlovi (natija oynasidan, yuklashdan KEYIN kelsa): <c>restore</c> — arxivdagi lidni tiklab
    /// biriktirish; <c>new</c> — yangi lid yaratib biriktirish; <c>none</c> — lidsiz («Biriktirilmagan»da qoladi).
    /// </summary>
    [HttpPost("calls/{clientId}/lead")]
    public async Task<IActionResult> SetLead(string clientId, LeadActionRequest req)
    {
        var auth = await DeviceAsync();
        if (auth is null) return DeviceRejected();
        var row = await db.CallRecordings.FirstOrDefaultAsync(r => r.ClientId == clientId && r.OperatorUserId == auth.Value.User.Id);
        if (row is null) return NotFound(new { message = "Qo'ng'iroq topilmadi" });
        if (row.LeadId is not null) return Ok(new { leadId = row.LeadId });
        var err = await ApplyLeadActionAsync(row, req.Action, req.Name, auth.Value.User, HttpContext.RequestAborted);
        if (err is not null) return BadRequest(new { message = err });
        var name = row.LeadId is null ? null : await db.Leads.IgnoreQueryFilters().AsNoTracking()
            .Where(l => l.Id == row.LeadId).Select(l => l.FullName).FirstOrDefaultAsync();
        return Ok(new { leadId = row.LeadId, leadName = name });
    }

    /// <summary>Tanlovni bajaradi va saqlaydi. Xato bo'lsa o'zbekcha matn, aks holda null.</summary>
    private async Task<string?> ApplyLeadActionAsync(CallRecording row, string? action, string? newName, AppUser user, CancellationToken ct)
    {
        switch ((action ?? "").Trim().ToLowerInvariant())
        {
            case "none":
                return null;
            case "restore":
            {
                var lead = await CallRecordingService.MatchLeadAsync(db, row.Phone, ct);
                if (lead is null) return "Bu raqamli lid topilmadi";
                if (LeadLoss.IsLost(lead))
                {
                    var res = await LeadLoss.RestoreAsync(db, audit, lead.Id, null, new LeadLoss.Actor(user.Id, user.FullName), ct);
                    if (res.Error is not null) return res.Error;
                }
                await AttachAsync(row, lead.Id, lead.FullName, user, ct);
                return null;
            }
            case "new":
            {
                var stage = await db.LeadStages.AsNoTracking().OrderBy(s => s.Order).Select(s => s.Id).FirstOrDefaultAsync(ct);
                if (stage is null) return "Lid bosqichlari sozlanmagan";
                var name = Clip(newName, 120) ?? "Yangi lid";
                var lead = new Lead
                {
                    FullName = name, Gender = "", BirthDate = "",
                    Phone = PhoneUtil.Normalize(row.Phone), Stage = stage,
                    CreatedAt = AppClock.Iso(), AssigneeUserId = user.Id, InCallCenter = true,
                    Note = "Call Center telefonidan qo'ng'iroqdan keyin yaratildi",
                };
                await LeadIntake.MarkFormerStudentAsync(db, lead, lead.Phone);
                db.Leads.Add(lead);
                db.LeadEvents.Add(new LeadEvent
                {
                    LeadId = lead.Id, Type = "created", Text = $"Lid yaratildi ({lead.FullName}) — qo'ng'iroqdan keyin",
                    ActorName = user.FullName, ActorUserId = user.Id, CreatedAt = AppClock.Iso(), ToStage = stage,
                });
                await AttachAsync(row, lead.Id, lead.FullName, user, ct);
                try { await LeadNotifier.NotifyNewLeadAsync(db, telegram, lead, createdBy: user.FullName, ct: ct, logger: logger); }
                catch (Exception ex) { logger.LogWarning(ex, "Yangi lid xabarnomasi yuborilmadi"); }
                return null;
            }
            default:
                return "Tanlov noto'g'ri";
        }
    }

    private async Task AttachAsync(CallRecording row, string leadId, string leadName, AppUser user, CancellationToken ct)
    {
        row.LeadId = leadId;
        AddLeadEvent(row, user.FullName);
        audit.Record("CallRecording", row.Id, "update",
            $"Qo'ng'iroq lidga biriktirildi ({leadName}) — operator tanlovi, telefon");
        await db.SaveChangesAsync(ct);
    }

    public sealed record LeadActionRequest(string? Action, string? Name);

    /// <summary>Qaysilari serverga yetgan va qaysilarining audiosi Telegram'da saqlangan (telefon faqat shularni o'chiradi).</summary>
    [HttpPost("calls/status")]
    public async Task<IActionResult> Status(StatusRequest req)
    {
        var auth = await DeviceAsync();
        if (auth is null) return DeviceRejected();
        var ids = (req.ClientIds ?? new()).Where(s => !string.IsNullOrWhiteSpace(s)).Distinct().Take(500).ToList();
        var rows = await db.CallRecordings.AsNoTracking()
            .Where(r => ids.Contains(r.ClientId) && r.OperatorUserId == auth.Value.User.Id)
            .Select(r => new { r.ClientId, r.AudioState }).ToListAsync();
        return Ok(new
        {
            received = rows.Select(r => r.ClientId),
            stored = rows.Where(r => r.AudioState == CallRecordingRules.StateStored).Select(r => r.ClientId),
        });
    }

    // ------------------------------------------------------------------ yordamchilar

    private void AddLeadEvent(CallRecording r, string actor) => CallRecordingService.AddLeadEvents(db, r, actor);

    /// <summary>Telefon UTC (ISO) yuboradi → markaz vaqti (AppClock bilan bir xil zona).</summary>
    private static DateTime ToLocal(DateTimeOffset t)
    {
        var offset = TimeSpan.FromMinutes(Math.Round((AppClock.Now - DateTime.UtcNow).TotalMinutes));
        return DateTime.SpecifyKind(t.UtcDateTime + offset, DateTimeKind.Unspecified);
    }

    private static string? Clip(string? s, int max)
    {
        if (string.IsNullOrWhiteSpace(s)) return null;
        s = s.Trim();
        return s.Length > max ? s[..max] : s;
    }
}
