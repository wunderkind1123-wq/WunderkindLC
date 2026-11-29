namespace WunderkindLC.Application.Services.Messaging;

/// <summary>
/// AVTO-XABARNING HAVOLALI TUGMASI (2026-11-29): matn + manzil. Ikkalasi bo'sh — tugma yo'q. Telegram buzuq
/// manzilli tugmani qabul qilmaydi va XABARNING O'ZI ham ketmaydi, shuning uchun manzil saqlashda tekshiriladi.
/// </summary>
public static class MessageLinkButton
{
    public const int MaxText = 64;
    public const int MaxUrl = 1000;
    public const string BadUrl = "Tugma havolasi noto'g'ri — masalan: https://t.me/wunderkind";

    public static bool Has(string? text, string? url) =>
        !string.IsNullOrWhiteSpace(text) && !string.IsNullOrWhiteSpace(url);

    /// <summary>Tozalaydi va tekshiradi. Sxemasiz manzilga («t.me/kanal») https:// qo'shiladi.</summary>
    public static (string Text, string Url, string? Error) Normalize(string? text, string? url)
    {
        var t = (text ?? "").Trim();
        var u = (url ?? "").Trim();
        if (t.Length == 0 && u.Length == 0) return ("", "", null);
        if (t.Length == 0) return (t, u, "Tugma matnini yozing");
        if (u.Length == 0) return (t, u, "Tugma havolasini yozing");
        if (t.Length > MaxText) return (t, u, $"Tugma matni {MaxText} belgidan oshmasin");
        if (u.Any(char.IsWhiteSpace)) return (t, u, BadUrl);
        if (!u.Contains("://")) u = "https://" + u;
        if (u.Length > MaxUrl) return (t, u, "Tugma havolasi juda uzun");
        if (!Uri.TryCreate(u, UriKind.Absolute, out var uri)) return (t, u, BadUrl);
        var ok = uri.Scheme == "tg"
            || ((uri.Scheme == Uri.UriSchemeHttp || uri.Scheme == Uri.UriSchemeHttps)
                && uri.Host.Contains('.') && !uri.Host.StartsWith('.') && !uri.Host.EndsWith('.')
                && uri.UserInfo.Length == 0);
        return ok ? (t, u, null) : (t, u, BadUrl);
    }

    /// <summary>Faqat havolali tugmadan iborat klaviatura (navbatdan tashqari yuboriladigan xodim eslatmasi uchun).</summary>
    public static object? Keyboard(string? text, string? url) =>
        Has(text, url) ? new { inline_keyboard = new[] { new object[] { new { text, url } } } } : null;
}
