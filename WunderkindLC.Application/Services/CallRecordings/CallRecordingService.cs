using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services.CallRecordings;

/// <summary>
/// «Qo'ng'iroq yozuvlari» — lidni topish, vaqtinchalik fayl va Telegram kanalga saqlash.
/// Qoidalar: .claude/rules/call-recordings.md.
/// </summary>
public static class CallRecordingService
{
    /// <summary>Audio Telegram'ga ketguncha turadigan papka (konteynerda <c>/app/recordings</c> volume'i ichida).</summary>
    public static string TempDir =>
        Environment.GetEnvironmentVariable("CALLREC_TEMP_DIR") is { Length: > 0 } d
            ? d
            : Path.Combine(Directory.GetCurrentDirectory(), "recordings", "callrec");

    /// <summary>
    /// Lid tarixiga qo'ng'iroq qatori + (izoh bo'lsa) ALOHIDA «note» — izoh lidning UMUMIY izohlari qatorida turadi
    /// (egasining talabi, 2026-12-10). SaveChanges qilmaydi.
    /// </summary>
    public static void AddLeadEvents(IAppDbContext db, CallRecording r, string actor, string? suffix = null)
    {
        var text = $"📞 {CallRecordingRules.DirectionLabels.GetValueOrDefault(r.Direction, r.Direction)} qo'ng'iroq";
        if (r.Direction != "missed") text += " · " + CallRecordingRules.Duration(r.DurationSec);
        if (r.Result is not null && CallRecordingRules.ResultLabels.TryGetValue(r.Result, out var lbl)) text += " · " + lbl;
        if (suffix is not null) text += " " + suffix;
        var at = r.StartedAt.ToString("yyyy-MM-ddTHH:mm:ss");
        db.LeadEvents.Add(new LeadEvent
        {
            LeadId = r.LeadId!, Type = "call", Text = text, ActorName = actor, ActorUserId = r.OperatorUserId, CreatedAt = at,
        });
        AddNoteEvent(db, r, actor);
    }

    /// <summary>Qo'ng'iroq izohi — lidning umumiy izohi (<c>note</c>). Lid yo'q yoki izoh bo'sh bo'lsa — hech narsa.</summary>
    public static void AddNoteEvent(IAppDbContext db, CallRecording r, string actor)
    {
        if (r.LeadId is null || string.IsNullOrWhiteSpace(r.Note)) return;
        db.LeadEvents.Add(new LeadEvent
        {
            LeadId = r.LeadId, Type = "note", Text = r.Note.Trim(), ActorName = actor, ActorUserId = r.OperatorUserId,
            CreatedAt = AppClock.Iso(),
        });
    }

    /// <summary>Tinglash nusxalari (1 kunlik).</summary>
    public static string CacheDir => Path.Combine(TempDir, "cache");

    public static string? CachePath(string? fileName) =>
        TempPath(fileName) is null ? null : Path.Combine(CacheDir, fileName!);

    /// <summary>Siqilgan audioni 1 kunlik tinglash nusxasi sifatida yozadi (yozuvni SaveChanges qilmaydi).</summary>
    public static async Task WriteCacheAsync(CallRecording r, byte[] ogg, CancellationToken ct)
    {
        Directory.CreateDirectory(CacheDir);
        var name = r.Id + ".ogg";
        await File.WriteAllBytesAsync(Path.Combine(CacheDir, name), ogg, ct);
        r.CachedFile = name;
        r.CachedAt = AppClock.Now;
    }

    /// <summary>1 kundan eski tinglash nusxalarini o'chiradi.</summary>
    public static async Task<int> PruneCacheAsync(IAppDbContext db, CancellationToken ct)
    {
        var cutoff = AppClock.Now - CallRecordingRules.CacheLifetime;
        var old = await db.CallRecordings.Where(r => r.CachedFile != null && r.CachedAt < cutoff).Take(200).ToListAsync(ct);
        foreach (var r in old)
        {
            TryDelete(CachePath(r.CachedFile));
            r.CachedFile = null;
            r.CachedAt = null;
        }
        if (old.Count > 0) await db.SaveChangesAsync(ct);
        return old.Count;
    }

    /// <summary>Fayl nomi xavfsiz (faqat biz yaratgan GUID nomi) — tashqi qiymatdan yo'l yasalmaydi.</summary>
    public static string? TempPath(string? fileName)
    {
        if (string.IsNullOrWhiteSpace(fileName)) return null;
        if (fileName.Any(c => !(char.IsLetterOrDigit(c) || c is '.' or '-' or '_'))) return null;
        return Path.Combine(TempDir, fileName);
    }

    /// <summary>
    /// Raqam bo'yicha lid: avval lidning O'Z raqami (ochiq, keyin o'quvchiga aylangan), keyin ota/ona raqami.
    /// Shaxsiy lidlar ham topiladi (<c>IgnoreQueryFilters</c>, <c>LeadIntake.FindByPhoneAsync</c> dagi sabab).
    /// </summary>
    public static async Task<Lead?> MatchLeadAsync(IAppDbContext db, string? rawPhone, CancellationToken ct = default)
    {
        var key = PhoneUtil.Key(rawPhone);
        if (key.Length < 7) return null;

        var own = await db.Leads.IgnoreQueryFilters()
            .Where(l => l.PhoneKey == key)
            .OrderBy(l => l.ConvertedStudentId != null)   // ochiq lid birinchi
            .ThenByDescending(l => l.CreatedAt)
            .FirstOrDefaultAsync(ct);
        if (own is not null) return own;

        // Ota/ona raqamlarida kalit ustuni yo'q — formatlash belgilarini SQL'da olib tashlab solishtiramiz.
        return await db.Leads.IgnoreQueryFilters()
            .Where(l => (l.FatherPhone != "" && l.FatherPhone.Replace("-", "").Replace(" ", "").Replace("(", "").Replace(")", "").EndsWith(key))
                     || (l.MotherPhone != "" && l.MotherPhone.Replace("-", "").Replace(" ", "").Replace("(", "").Replace(")", "").EndsWith(key)))
            .OrderBy(l => l.ConvertedStudentId != null)
            .ThenByDescending(l => l.CreatedAt)
            .FirstOrDefaultAsync(ct);
    }

    /// <summary>
    /// Navbatdagi yozuvlarni Telegram kanalga yuboradi (fon xizmati har daqiqada chaqiradi).
    /// Muvaffaqiyatli bo'lsa serverdagi fayl O'CHIRILADI. Kanal sozlanmagan bo'lsa — hech narsa qilmaydi (fayllar kutadi).
    /// </summary>
    public static async Task<int> StorePendingAsync(
        IAppDbContext db, TelegramService telegram, ILogger logger, string? crmBaseUrl, CancellationToken ct)
    {
        var channel = await db.CenterMeta.AsNoTracking().Select(m => m.CallRecChannelId).FirstOrDefaultAsync(ct);
        if (!CallRecordingRules.IsValidChannelId(channel) || !telegram.CallRecConfigured) return 0;
        var chatId = long.Parse(channel!);

        var batch = await db.CallRecordings
            .Where(r => r.AudioState == CallRecordingRules.StatePending && r.Attempts < CallRecordingRules.MaxAttempts)
            .OrderBy(r => r.CreatedAt)
            .Take(10)
            .ToListAsync(ct);
        var done = 0;
        foreach (var r in batch)
        {
            ct.ThrowIfCancellationRequested();
            r.Attempts++;
            try
            {
                var src = TempPath(r.TempFile);
                if (src is null || !File.Exists(src))
                {
                    r.AudioState = CallRecordingRules.StateFailed;
                    r.LastError = "Serverdagi vaqtinchalik fayl topilmadi";
                    await db.SaveChangesAsync(ct);
                    continue;
                }

                var ogg = await CompressAsync(src, ct);
                var leadName = r.LeadId is null ? null : await db.Leads.IgnoreQueryFilters().AsNoTracking()
                    .Where(l => l.Id == r.LeadId).Select(l => l.FullName).FirstOrDefaultAsync(ct);
                var url = r.LeadId is null || string.IsNullOrWhiteSpace(crmBaseUrl)
                    ? null : $"{crmBaseUrl!.TrimEnd('/')}/admin/leads/{r.LeadId}";
                var caption = CallRecordingRules.Caption(r, leadName, url);

                var sent = await telegram.SendCallRecordingAsync(chatId, ogg, $"call-{r.StartedAt:yyyyMMdd-HHmmss}.ogg",
                    caption, r.DurationSec, ct);
                if (sent.Error is not null)
                {
                    r.LastError = sent.Error;
                    if (r.Attempts >= CallRecordingRules.MaxAttempts) r.AudioState = CallRecordingRules.StateFailed;
                    await db.SaveChangesAsync(ct);
                    continue;
                }

                r.TelegramChatId = channel;
                r.TelegramMessageId = sent.MessageId;
                r.TelegramFileId = sent.FileId;
                r.StoredBytes = ogg.LongLength;
                r.StoredAt = AppClock.Now;
                r.AudioState = CallRecordingRules.StateStored;
                r.LastError = null;
                r.TempFile = null;
                // Siqilgan nusxa 1 kun serverda qoladi — shu kuni ▶ darhol o'ynaydi (Telegram'ga bormaydi).
                try { await WriteCacheAsync(r, ogg, ct); }
                catch (Exception ex) { logger.LogWarning(ex, "Tinglash nusxasini yozib bo'lmadi: {Id}", r.Id); }
                await db.SaveChangesAsync(ct);
                TryDelete(src);
                done++;
            }
            catch (OperationCanceledException) { throw; }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Qo'ng'iroq yozuvini Telegram'ga saqlab bo'lmadi: {Id}", r.Id);
                r.LastError = ex.Message.Length > 480 ? ex.Message[..480] : ex.Message;
                if (r.Attempts >= CallRecordingRules.MaxAttempts) r.AudioState = CallRecordingRules.StateFailed;
                await db.SaveChangesAsync(ct);
            }
        }
        return done;
    }

    /// <summary>OGG/Opus'ga siqadi; 20 MB dan oshsa pastroq bitreyt bilan qayta urinadi.</summary>
    public static async Task<byte[]> CompressAsync(string src, CancellationToken ct)
    {
        foreach (var kbps in new[] { 24, 12 })
        {
            var outPath = Path.Combine(TempDir, Guid.NewGuid().ToString("N") + ".ogg");
            try
            {
                await RunFfmpegAsync(CallRecordingRules.FfmpegArgs(src, outPath, kbps), ct);
                var bytes = await File.ReadAllBytesAsync(outPath, ct);
                if (bytes.LongLength <= CallRecordingRules.MaxStoredBytes) return bytes;
            }
            finally { TryDelete(outPath); }
        }
        throw new InvalidOperationException("Yozuv juda uzun — siqilgan holda ham 20 MB dan katta");
    }

    private static async Task RunFfmpegAsync(string args, CancellationToken ct)
    {
        using var p = Process.Start(new ProcessStartInfo("ffmpeg", args)
        {
            RedirectStandardError = true,
            RedirectStandardOutput = true,
            UseShellExecute = false,
        }) ?? throw new InvalidOperationException("ffmpeg ishga tushmadi");
        var errTask = p.StandardError.ReadToEndAsync(ct);
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(ct);
        timeout.CancelAfter(TimeSpan.FromMinutes(5));
        try { await p.WaitForExitAsync(timeout.Token); }
        catch (OperationCanceledException)
        {
            try { p.Kill(true); } catch { /* allaqachon tugagan */ }
            throw new InvalidOperationException("ffmpeg 5 daqiqada tugamadi");
        }
        if (p.ExitCode != 0)
        {
            var err = (await errTask).Trim();
            throw new InvalidOperationException("ffmpeg xatosi: " + (err.Length > 300 ? err[..300] : err));
        }
    }

    public static void TryDelete(string? path)
    {
        try { if (path is not null && File.Exists(path)) File.Delete(path); }
        catch { /* keyingi urinishda yoki tozalashda */ }
    }
}
