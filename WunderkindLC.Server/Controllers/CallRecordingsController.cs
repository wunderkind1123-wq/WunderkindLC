using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Application.Services.CallRecordings;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Data;

namespace WunderkindLC.Server.Controllers;

/// <summary>
/// «Qo'ng'iroq yozuvlari» — CRM tomoni: lid kartasidagi ro'yxat, tinglash (Telegram'dan server orqali), biriktirilmagan
/// raqamlar, javobsizlar, operator hisoboti, qurilmalar va kanal sozlamasi. Qoidalar: .claude/rules/call-recordings.md.
/// <para>Tinglash: operator — faqat O'Z qo'ng'iroqlari; admin/superadmin va <c>callRecordingsAll</c> — hammasi
/// (+ «Telegram'da ochish» havolasi). Bot tokeni va Telegram fayl manzili brauzerga HECH QACHON chiqmaydi.</para>
/// </summary>
[ApiController]
[Route("api/admin/call-recordings")]
[AdminPerm("leads.list", "leads.callcenter", "leads.calls")]
public class CallRecordingsController(
    AppDbContext db, AuditService audit, TelegramService telegram, ILogger<CallRecordingsController> logger) : ControllerBase
{
    public record AttachRequest(string LeadId);
    public record ChannelRequest(string? ChannelId);

    private string? UserId() =>
        User.FindFirst(ClaimTypes.NameIdentifier)?.Value ?? User.FindFirst("sub")?.Value;

    private bool SeesAll => CallRecordingRules.SeesAll(User);

    /// <summary>Ko'rinadigan qo'ng'iroqlar: hammasi yoki faqat o'zimniki.</summary>
    private IQueryable<CallRecording> Visible()
    {
        var q = db.CallRecordings.AsNoTracking();
        if (SeesAll) return q;
        var me = UserId() ?? "-";
        return q.Where(r => r.OperatorUserId == me);
    }

    private object Dto(CallRecording r, string? leadName = null) => new
    {
        r.Id, r.Phone, r.Direction, r.StartedAt, r.DurationSec, r.LeadId, leadName,
        r.Result, r.Note, r.OperatorName, r.OperatorUserId,
        audio = r.AudioState,
        // true — serverda tayyor (darhol o'ynaydi); false — avval Telegram'dan «Yuklab olish».
        ready = r.CachedFile != null || (r.AudioState == CallRecordingRules.StatePending && r.TempFile != null),
        canListen = r.AudioState == CallRecordingRules.StateStored
                    || (r.AudioState == CallRecordingRules.StatePending && r.TempFile != null),
        telegramUrl = SeesAll ? CallRecordingRules.TelegramLink(r.TelegramChatId, r.TelegramMessageId) : null,
        error = SeesAll && r.AudioState == CallRecordingRules.StateFailed ? r.LastError : null,
    };

    // ------------------------------------------------------------------ ro'yxatlar

    /// <summary>Lid kartasi → «Qo'ng'iroqlar» tabi.</summary>
    [HttpGet("lead/{leadId}")]
    public async Task<IActionResult> ForLead(string leadId)
    {
        // Lidning o'zi shu foydalanuvchiga ko'rinadimi (shaxsiy kontakt filtri — LeadVisibility).
        if (!await db.Leads.AnyAsync(l => l.Id == leadId)) return NotFound(new { message = "Lid topilmadi" });
        var rows = await db.CallRecordings.AsNoTracking().Where(r => r.LeadId == leadId)
            .OrderByDescending(r => r.StartedAt).Take(200).ToListAsync();
        var me = UserId();
        var all = SeesAll;
        return Ok(new
        {
            seesAll = all,
            total = rows.Count,
            items = rows.Select(r =>
            {
                var own = all || r.OperatorUserId == me;
                // Boshqa operatorning qo'ng'irog'i: fakt ko'rinadi (kim, qachon), lekin audio va izoh — yo'q.
                return own ? Dto(r) : new
                {
                    r.Id, r.Phone, r.Direction, r.StartedAt, r.DurationSec, r.LeadId, leadName = (string?)null,
                    r.Result, Note = (string?)null, r.OperatorName, r.OperatorUserId,
                    audio = r.AudioState, ready = false, canListen = false, telegramUrl = (string?)null, error = (string?)null,
                };
            }),
        });
    }

    /// <summary>Umumiy ro'yxat: <c>kind</c> = all | unmatched (lidi yo'q) | missed (javobsiz).</summary>
    [HttpGet]
    public async Task<IActionResult> List([FromQuery] string? kind, [FromQuery] string? from, [FromQuery] string? to,
        [FromQuery] string? operatorId, [FromQuery] int take = 200)
    {
        var q = Visible();
        if (kind == "unmatched") q = q.Where(r => r.LeadId == null && r.Direction != "missed");
        else if (kind == "missed") q = q.Where(r => r.Direction == "missed");
        if (DateOnly.TryParse(from, out var f)) q = q.Where(r => r.StartedAt >= f.ToDateTime(TimeOnly.MinValue));
        if (DateOnly.TryParse(to, out var t)) q = q.Where(r => r.StartedAt < t.AddDays(1).ToDateTime(TimeOnly.MinValue));
        if (!string.IsNullOrWhiteSpace(operatorId) && SeesAll) q = q.Where(r => r.OperatorUserId == operatorId);
        var rows = await q.OrderByDescending(r => r.StartedAt).Take(Math.Clamp(take, 1, 500)).ToListAsync();
        var leadIds = rows.Where(r => r.LeadId != null).Select(r => r.LeadId!).Distinct().ToList();
        var names = await db.Leads.Where(l => leadIds.Contains(l.Id)).Select(l => new { l.Id, l.FullName })
            .ToDictionaryAsync(l => l.Id, l => l.FullName);
        return Ok(rows.Select(r => Dto(r, r.LeadId is null ? null : names.GetValueOrDefault(r.LeadId))));
    }

    /// <summary>Operatorlar hisoboti (davr bo'yicha): qo'ng'iroqlar soni, gaplashilgan vaqt, javobsizlar, natijalar.</summary>
    [HttpGet("report")]
    public async Task<IActionResult> Report([FromQuery] string? from, [FromQuery] string? to)
    {
        var f = DateOnly.TryParse(from, out var ff) ? ff : AppClock.Today;
        var t = DateOnly.TryParse(to, out var tt) ? tt : f;
        var start = f.ToDateTime(TimeOnly.MinValue);
        var end = t.AddDays(1).ToDateTime(TimeOnly.MinValue);
        var rows = await Visible().Where(r => r.StartedAt >= start && r.StartedAt < end)
            .Select(r => new { r.OperatorUserId, r.OperatorName, r.Direction, r.DurationSec, r.Result, r.StoredBytes, r.LeadId })
            .ToListAsync();
        var ops = rows.GroupBy(r => r.OperatorUserId).Select(g => new
        {
            operatorId = g.Key,
            operatorName = g.First().OperatorName,
            total = g.Count(),
            outgoing = g.Count(r => r.Direction == "out"),
            incoming = g.Count(r => r.Direction == "in"),
            missed = g.Count(r => r.Direction == "missed"),
            talkSec = g.Sum(r => r.DurationSec),
            unmatched = g.Count(r => r.LeadId == null && r.Direction != "missed"),
            storedBytes = g.Sum(r => r.StoredBytes),
            results = CallRecordingRules.ResultLabels.Keys.ToDictionary(k => k, k => g.Count(r => r.Result == k)),
        }).OrderByDescending(o => o.talkSec).ToList();
        return Ok(new { from = f.ToString("yyyy-MM-dd"), to = t.ToString("yyyy-MM-dd"), operators = ops });
    }

    // ------------------------------------------------------------------ tinglash

    /// <summary>
    /// Tinglash: serverdagi 1 kunlik nusxadan (yoki hali navbatdagi asl fayldan). Nusxa yo'q bo'lsa — Telegram'dan
    /// YUKLAB OLINADI, serverga yana 1 kunga saqlanadi va beriladi («Yuklab olish» tugmasi shu). Odamlar Telegram
    /// kanalga kirmaydi; bot tokeni va Telegram fayl manzili brauzerga chiqmaydi.
    /// </summary>
    [HttpGet("{id}/audio")]
    public async Task<IActionResult> Audio(string id)
    {
        var r = await db.CallRecordings.FirstOrDefaultAsync(x => x.Id == id);
        if (r is null || !CallRecordingRules.CanListen(r, UserId(), SeesAll))
            return NotFound(new { message = "Yozuv topilmadi" });
        Response.Headers.CacheControl = "private, no-store";

        var cached = CallRecordingService.CachePath(r.CachedFile);
        if (cached is not null && System.IO.File.Exists(cached))
            return PhysicalFile(cached, "audio/ogg", enableRangeProcessing: true);

        if (r.AudioState == CallRecordingRules.StateStored && !string.IsNullOrEmpty(r.TelegramFileId))
        {
            var bytes = await telegram.DownloadByFileIdAsync(r.TelegramFileId, HttpContext.RequestAborted);
            if (bytes is null)
            {
                logger.LogWarning("Qo'ng'iroq yozuvini Telegram'dan olib bo'lmadi: {Id}", r.Id);
                return BadRequest(new { message = "Yozuvni Telegram'dan olib bo'lmadi — birozdan keyin qayta urinib ko'ring" });
            }
            try
            {
                await CallRecordingService.WriteCacheAsync(r, bytes, HttpContext.RequestAborted);
                await db.SaveChangesAsync();
            }
            catch (Exception ex) { logger.LogWarning(ex, "Tinglash nusxasini saqlab bo'lmadi: {Id}", r.Id); }
            return File(bytes, "audio/ogg", enableRangeProcessing: true);
        }

        var path = CallRecordingService.TempPath(r.TempFile);
        if (path is not null && System.IO.File.Exists(path))
        {
            var mime = Path.GetExtension(path) switch
            {
                ".m4a" or ".aac" => "audio/mp4", ".mp3" => "audio/mpeg", ".ogg" or ".opus" => "audio/ogg",
                ".wav" => "audio/wav", ".amr" => "audio/amr", ".3gp" => "audio/3gpp", _ => "application/octet-stream",
            };
            return PhysicalFile(path, mime, enableRangeProcessing: true);
        }
        return BadRequest(new { message = "Bu qo'ng'iroqning yozuvi yo'q" });
    }

    // ------------------------------------------------------------------ biriktirish

    /// <summary>Biriktirilmagan qo'ng'iroqni lidga bog'lash (keyin shu raqamdan kelgan boshqa biriktirilmaganlar ham).</summary>
    [HttpPost("{id}/attach")]
    public async Task<IActionResult> Attach(string id, AttachRequest req)
    {
        var r = await db.CallRecordings.FirstOrDefaultAsync(x => x.Id == id);
        if (r is null || !CallRecordingRules.CanListen(r, UserId(), SeesAll)) return NotFound(new { message = "Qo'ng'iroq topilmadi" });
        var lead = await db.Leads.FirstOrDefaultAsync(l => l.Id == req.LeadId);
        if (lead is null) return BadRequest(new { message = "Lid topilmadi" });

        var same = await db.CallRecordings.Where(x => x.LeadId == null && x.PhoneKey == r.PhoneKey && x.PhoneKey != "").ToListAsync();
        if (!same.Contains(r)) same.Add(r);
        foreach (var x in same)
        {
            x.LeadId = lead.Id;
            CallRecordingService.AddLeadEvents(db, x, x.OperatorName, "(qo'lda biriktirildi)");
        }
        audit.Record("CallRecording", r.Id, "update",
            $"Qo'ng'iroq lidga biriktirildi: {lead.FullName} ({same.Count} ta qo'ng'iroq)");
        await db.SaveChangesAsync();
        return Ok(new { attached = same.Count });
    }

    /// <summary>Saqlanmay qolgan yozuvni qayta navbatga qo'yish (admin).</summary>
    [HttpPost("{id}/retry")]
    public async Task<IActionResult> Retry(string id)
    {
        if (!SeesAll) return StatusCode(403, new { message = "Ruxsat yo'q" });
        var r = await db.CallRecordings.FirstOrDefaultAsync(x => x.Id == id);
        if (r is null) return NotFound(new { message = "Qo'ng'iroq topilmadi" });
        if (r.AudioState != CallRecordingRules.StateFailed || r.TempFile is null)
            return BadRequest(new { message = "Qayta yuboriladigan fayl yo'q — telefon ilovasi qayta yuboradi" });
        r.AudioState = CallRecordingRules.StatePending;
        r.Attempts = 0;
        r.LastError = null;
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    // ------------------------------------------------------------------ qurilmalar

    [HttpGet("devices")]
    public async Task<IActionResult> Devices()
    {
        var me = UserId();
        var all = SeesAll;
        var rows = await db.CallRecorderDevices.AsNoTracking()
            .Where(d => all || d.UserId == me)
            .OrderBy(d => d.RevokedAt != null).ThenByDescending(d => d.LastSeenAt).ToListAsync();
        var userIds = rows.Select(d => d.UserId).Distinct().ToList();
        var names = await db.Users.Where(u => userIds.Contains(u.Id)).ToDictionaryAsync(u => u.Id, u => u.FullName);
        var pending = await db.CallRecordings.Where(r => r.AudioState == CallRecordingRules.StatePending)
            .GroupBy(r => r.DeviceId).Select(g => new { g.Key, n = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.n);
        return Ok(rows.Select(d => new
        {
            d.Id, d.Name, d.UserId, userName = names.GetValueOrDefault(d.UserId) ?? "—",
            d.CreatedAt, d.LastSeenAt, d.LastUploadAt, d.RevokedAt, d.AppVersion, pending = pending.GetValueOrDefault(d.Id),
        }));
    }

    // ------------------------------------------------------------------ ilova versiyasi (yangilanish)

    /// <summary>Serverdagi ilova (telefonlar shunga yangilanadi). Yo'q bo'lsa null.</summary>
    [HttpGet("app")]
    public IActionResult AppInfo() => Ok(CallRecorderAppRelease.Current());

    /// <summary>Yangi APK yuklash — telefonlar 6 soat ichida (yoki ilova ochilganda) o'zi tortib oladi.</summary>
    [HttpPost("app")]
    [AdminPerm("settings.channels")]
    [RequestSizeLimit(CallRecorderAppRelease.MaxApkBytes + 1_000_000)]
    [RequestFormLimits(MultipartBodyLengthLimit = CallRecorderAppRelease.MaxApkBytes + 1_000_000)]
    public async Task<IActionResult> UploadApp(IFormFile? apk, [FromForm] int? versionCode, [FromForm] string? versionName)
    {
        if (apk is null) return BadRequest(new { message = "APK faylni tanlang" });
        var parsed = CallRecorderAppRelease.ParseFileName(apk.FileName);
        var code = versionCode ?? parsed?.Code ?? 0;
        var name = string.IsNullOrWhiteSpace(versionName) ? parsed?.Name ?? "" : versionName;
        var actor = await db.Users.Where(u => u.Id == UserId()).Select(u => u.FullName).FirstOrDefaultAsync() ?? "—";
        await using var stream = apk.OpenReadStream();
        var (info, err) = await CallRecorderAppRelease.SaveAsync(stream, apk.Length, code, name, actor, HttpContext.RequestAborted);
        if (err is not null) return BadRequest(new { message = err });
        audit.Record("CallRecorderDevice", "app", "update",
            $"Qo'ng'iroq yozuvlari ilovasining yangi versiyasi yuklandi: {info!.VersionName} ({info.VersionCode})");
        await db.SaveChangesAsync();
        return Ok(info);
    }

    [HttpDelete("devices/{id}")]
    public async Task<IActionResult> RevokeDevice(string id)
    {
        var d = await db.CallRecorderDevices.FirstOrDefaultAsync(x => x.Id == id);
        if (d is null || (!SeesAll && d.UserId != UserId())) return NotFound(new { message = "Qurilma topilmadi" });
        if (d.RevokedAt is not null) return Ok(new { ok = true });
        d.RevokedAt = AppClock.Now;
        audit.Record("CallRecorderDevice", d.Id, "delete", $"Qo'ng'iroq yozuvchi telefon uzildi: {d.Name}");
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    // ------------------------------------------------------------------ sozlama (kanal)

    [HttpGet("settings")]
    [AdminPerm("settings.channels", ReadRequiresPerm = true)]
    public async Task<IActionResult> GetSettings()
    {
        var ch = await db.CenterMeta.AsNoTracking().Select(m => m.CallRecChannelId).FirstOrDefaultAsync();
        var pending = await db.CallRecordings.CountAsync(r => r.AudioState == CallRecordingRules.StatePending);
        var failed = await db.CallRecordings.CountAsync(r => r.AudioState == CallRecordingRules.StateFailed);
        return Ok(new { channelId = ch ?? "", botConfigured = telegram.CallRecConfigured, pending, failed });
    }

    [HttpPut("settings")]
    [AdminPerm("settings.channels")]
    public async Task<IActionResult> SaveSettings(ChannelRequest req)
    {
        var id = (req.ChannelId ?? "").Trim();
        if (id.Length > 0 && !CallRecordingRules.IsValidChannelId(id))
            return BadRequest(new { message = "Kanal id'si -100 bilan boshlanadigan raqam bo'lishi kerak (masalan -1001234567890)" });
        var meta = await db.CenterMeta.FirstOrDefaultAsync();
        if (meta is null) return BadRequest(new { message = "Markaz sozlamasi topilmadi" });
        meta.CallRecChannelId = id.Length == 0 ? null : id;
        SettingsAudit.Record<CenterMeta>(audit, db.ChangeTracker, "Qo'ng'iroq yozuvlari kanali", withValues: true,
            labels: new Dictionary<string, string> { ["CallRecChannelId"] = "Qo'ng'iroq yozuvlari kanali" });
        await db.SaveChangesAsync();
        return Ok(new { ok = true });
    }

    /// <summary>Bot kanalda adminmi — sozlash paytida tekshirish.</summary>
    [HttpPost("settings/check")]
    [AdminPerm("settings.channels")]
    public async Task<IActionResult> CheckChannel(ChannelRequest req)
    {
        var id = (req.ChannelId ?? "").Trim();
        if (!telegram.CallRecConfigured)
            return Ok(new { status = "no-token", message = "Baza boti tokeni sozlanmagan (.env → BACKUP_BOT_TOKEN)" });
        if (!CallRecordingRules.IsValidChannelId(id))
            return Ok(new { status = "invalid", message = "Kanal id'si -100 bilan boshlanadigan raqam bo'lishi kerak" });
        var status = await telegram.CallRecMemberStatusAsync(id, HttpContext.RequestAborted);
        return status switch
        {
            "administrator" or "creator" => Ok(new { status = "ok", message = "Baza boti kanalda admin — yozuvlar shu kanalga saqlanadi" }),
            null => Ok(new { status = "not-found", message = "Kanal topilmadi yoki bot unga qo'shilmagan" }),
            _ => Ok(new { status = "bot-not-admin", message = $"Bot kanalda admin emas (holati: {status}) — botni admin qiling" }),
        };
    }
}
