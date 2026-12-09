using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services.CallRecordings;

/// <summary>
/// «Qo'ng'iroq yozuvlari» — sof qoidalar (testlanadi). Qoidalar matni: .claude/rules/call-recordings.md.
/// </summary>
public static class CallRecordingRules
{
    /// <summary>QATTIQ ruxsat (<c>leadContactsAll</c> naqshi): HAMMA operatorlarning yozuvlarini tinglash va
    /// «Telegram'da ochish». Direktor (admin) va superadmin ruxsatsiz ham ko'radi. Yalang <c>leads</c> YETMAYDI.</summary>
    public const string AllPermissionKey = "callRecordingsAll";

    public const string StateNone = "none", StatePending = "pending", StateStored = "stored", StateFailed = "failed";

    /// <summary>Telegram bot API faqat 20 MB gacha faylni qaytarib beradi (getFile) — siqilgan audio shundan kichik bo'lsin.</summary>
    public const long MaxStoredBytes = 19_500_000;

    /// <summary>Telefondan qabul qilinadigan asl fayl chegarasi (Samsung m4a ~0.5–1 MB/daqiqa; 2 soat ≈ 120 MB).</summary>
    public const long MaxUploadBytes = 150_000_000;

    /// <summary>Telegram'ga yuborish urinishlari chegarasi — keyin «failed» (admin qayta urinishi mumkin).</summary>
    public const int MaxAttempts = 8;

    /// <summary>Serverdagi tinglash nusxasi shuncha turadi (egasining qarori, 2026-12-09: «1 kunda o'chib ketsin»).</summary>
    public static readonly TimeSpan CacheLifetime = TimeSpan.FromDays(1);

    public static readonly IReadOnlyDictionary<string, string> ResultLabels = new Dictionary<string, string>
    {
        ["talked"] = "Gaplashdik",
        ["no_answer"] = "Javob bermadi",
        ["call_back"] = "Qayta qo'ng'iroq qilish",
        ["trial"] = "Sinovga yozildi",
    };

    public static readonly IReadOnlyDictionary<string, string> DirectionLabels = new Dictionary<string, string>
    {
        ["in"] = "Kiruvchi",
        ["out"] = "Chiquvchi",
        ["missed"] = "Javobsiz",
    };

    public static string? NormalizeDirection(string? d) => d?.Trim().ToLowerInvariant() switch
    {
        "in" or "incoming" => "in",
        "out" or "outgoing" => "out",
        "missed" => "missed",
        _ => null,
    };

    /// <summary>Bo'sh — natija tozalanadi; noma'lum qiymat — null (rad etiladi).</summary>
    public static bool TryNormalizeResult(string? r, out string? result)
    {
        result = string.IsNullOrWhiteSpace(r) ? null : r.Trim().ToLowerInvariant();
        return result is null || ResultLabels.ContainsKey(result);
    }

    public static string NewToken() =>
        Convert.ToBase64String(RandomNumberGenerator.GetBytes(32)).TrimEnd('=').Replace('+', '-').Replace('/', '_');

    public static string HashToken(string token) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(token))).ToLowerInvariant();

    /// <summary>Barcha operatorlarning yozuvlarini ko'radimi (aks holda faqat o'zinikini).</summary>
    public static bool SeesAll(ClaimsPrincipal user) =>
        user.IsInRole(Roles.SuperAdmin)
        || user.IsInRole(Roles.Admin)
        || user.Claims.Any(c => c.Type == LeadVisibility.PermClaimType
                                && (c.Value == AllPermissionKey
                                    || c.Value.StartsWith(AllPermissionKey + ":", StringComparison.Ordinal)));

    /// <summary>Shu yozuvni tinglay oladimi.</summary>
    public static bool CanListen(CallRecording r, string? userId, bool seesAll) =>
        seesAll || (!string.IsNullOrEmpty(userId) && r.OperatorUserId == userId);

    /// <summary>Yopiq kanal postiga havola: <c>-1001234567890</c> → <c>https://t.me/c/1234567890/42</c>.</summary>
    public static string? TelegramLink(string? chatId, int? messageId)
    {
        if (string.IsNullOrWhiteSpace(chatId) || messageId is null or <= 0) return null;
        var id = chatId.Trim();
        if (!id.StartsWith("-100", StringComparison.Ordinal) || id.Length <= 4) return null;
        return $"https://t.me/c/{id[4..]}/{messageId}";
    }

    /// <summary>Kanal id'si to'g'ri ko'rinishdami (<c>-100…</c>, faqat raqam).</summary>
    public static bool IsValidChannelId(string? id) =>
        !string.IsNullOrWhiteSpace(id) && id.StartsWith("-100", StringComparison.Ordinal)
        && id.Length >= 8 && id[1..].All(char.IsDigit);

    public static string Duration(int sec) =>
        sec >= 3600 ? $"{sec / 3600}:{sec % 3600 / 60:00}:{sec % 60:00}" : $"{sec / 60}:{sec % 60:00}";

    /// <summary>Kanal postining izohi — kim, kim bilan, qachon, qancha. (Telefon raqami — kanal yopiq va faqat
    /// rahbariyat uchun; lid topilmasa raqamsiz post foydasiz bo'lardi.)</summary>
    public static string Caption(CallRecording r, string? leadName, string? crmUrl)
    {
        var sb = new StringBuilder();
        var who = string.IsNullOrWhiteSpace(leadName) ? "Noma'lum raqam" : leadName.Trim();
        sb.Append("📞 ").Append(who).Append(" · ").Append(r.Phone).Append('\n');
        sb.Append(DirectionLabels.GetValueOrDefault(r.Direction, r.Direction)).Append(" · ")
          .Append(Duration(r.DurationSec)).Append(" · ").Append(r.StartedAt.ToString("dd.MM.yyyy HH:mm")).Append('\n');
        sb.Append("Operator: ").Append(r.OperatorName);
        if (r.Result is not null && ResultLabels.TryGetValue(r.Result, out var res)) sb.Append(" · ").Append(res);
        if (!string.IsNullOrWhiteSpace(r.Note)) sb.Append('\n').Append("Izoh: ").Append(r.Note.Trim());
        if (!string.IsNullOrWhiteSpace(crmUrl)) sb.Append('\n').Append(crmUrl);
        var s = sb.ToString();
        return s.Length > 1000 ? s[..1000] : s; // Telegram caption ≤ 1024
    }

    /// <summary>ffmpeg argumentlari: istalgan audio → OGG/Opus mono (Telegram «voice» sifatida o'ynaladi).</summary>
    public static string FfmpegArgs(string input, string output, int kbps) =>
        $"-hide_banner -loglevel error -y -i \"{input}\" -vn -ac 1 -ar 16000 -c:a libopus -b:a {kbps}k -application voip \"{output}\"";
}
