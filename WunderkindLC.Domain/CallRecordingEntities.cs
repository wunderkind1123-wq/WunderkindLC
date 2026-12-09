namespace WunderkindLC.Domain;

/// <summary>
/// «Qo'ng'iroq yozuvlari» telefoni — Call Center'ning Samsung telefonidagi ilova (WunderkindLC.CallRecorder).
/// Ilova xodimning CRM login/paroli bilan BIR MARTA kiradi va shu qurilmaga alohida token oladi
/// (bazada faqat SHA-256 HASH'i). Admin «Qurilmalar»dan uzib qo'yishi mumkin (<see cref="RevokedAt"/>).
/// <para>Eski CTI (<c>CtiAgent</c>/<c>CtiCallRecord</c>, 2026-10 da olib tashlangan) bilan ALOQASI YO'Q.</para>
/// </summary>
public class CallRecorderDevice
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    /// <summary>Qaysi xodim (AppUser.Id) nomidan ishlaydi — operator.</summary>
    public string UserId { get; set; } = string.Empty;
    /// <summary>Telefon nomi (ilova yuboradi, masalan «Galaxy A35»).</summary>
    public string Name { get; set; } = string.Empty;
    /// <summary>Qurilma tokenining SHA-256 hash'i (hex). Tokenning o'zi faqat telefonda.</summary>
    public string TokenHash { get; set; } = string.Empty;
    public DateTime CreatedAt { get; set; } = AppClock.Now;
    public DateTime? LastSeenAt { get; set; }
    public DateTime? LastUploadAt { get; set; }
    /// <summary>Telefondagi ilova versiyasi (<c>X-App-Version</c> sarlavhasidan, masalan «1.1.0 (2)»).</summary>
    public string? AppVersion { get; set; }
    /// <summary>Uzib qo'yilgan vaqt — shundan keyin token rad etiladi.</summary>
    public DateTime? RevokedAt { get; set; }
}

/// <summary>
/// Bitta telefon qo'ng'irog'i (yozuvi bilan yoki yozuvsiz — masalan javobsiz qo'ng'iroq).
/// Audio serverda VAQTINCHA turadi: <see cref="CallRecordingStore"/> uni Opus'ga siqib yopiq Telegram
/// kanalga yuboradi va fayl o'chiriladi; tinglash Telegram'dan server orqali (bot tokeni brauzerga chiqmaydi).
/// </summary>
public class CallRecording
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    /// <summary>Telefon yaratgan id — qayta yuborishda dublikat bo'lmasin (unique).</summary>
    public string ClientId { get; set; } = string.Empty;
    public string DeviceId { get; set; } = string.Empty;
    /// <summary>Operator (AppUser.Id) va ismi (xodim o'chirilsa ham tarixda qolsin).</summary>
    public string OperatorUserId { get; set; } = string.Empty;
    public string OperatorName { get; set; } = string.Empty;

    /// <summary>Suhbatdosh raqami (telefondagidek) va uning kaliti (oxirgi 9 raqam, <c>PhoneUtil.Key</c>).</summary>
    public string Phone { get; set; } = string.Empty;
    public string PhoneKey { get; set; } = string.Empty;
    /// <summary>in | out | missed.</summary>
    public string Direction { get; set; } = "out";
    public DateTime StartedAt { get; set; }
    public int DurationSec { get; set; }

    /// <summary>Mos lid (raqam bo'yicha avtomatik yoki keyin qo'lda biriktirilgan). Null — «Biriktirilmagan».</summary>
    public string? LeadId { get; set; }
    /// <summary>Natija: talked | no_answer | call_back | trial (ilovadagi natija oynasi; ixtiyoriy).</summary>
    public string? Result { get; set; }
    public string? Note { get; set; }

    /// <summary>Audio holati: none (yozuv yo'q) | pending (serverda, Telegram'ga navbatda) | stored | failed.</summary>
    public string AudioState { get; set; } = "none";
    /// <summary>Serverdagi vaqtinchalik fayl (recordings papkasiga NISBIY nom). Telegram'ga ketgach bo'shatiladi.</summary>
    public string? TempFile { get; set; }
    public long OriginalBytes { get; set; }
    public long StoredBytes { get; set; }
    public int Attempts { get; set; }
    public string? LastError { get; set; }

    /// <summary>Telegram: kanal id, xabar id (havola uchun) va file_id (tinglash uchun).</summary>
    public string? TelegramChatId { get; set; }
    public int? TelegramMessageId { get; set; }
    public string? TelegramFileId { get; set; }
    public DateTime? StoredAt { get; set; }

    /// <summary>Serverdagi TINGLASH nusxasi (siqilgan .ogg, <c>callrec/cache</c> ichida). Telegram'ga saqlangach 1 kun turadi;
    /// keyin o'chadi va kerak bo'lsa «Yuklab olish» bilan Telegram'dan qayta olinadi (yana 1 kunga).</summary>
    public string? CachedFile { get; set; }
    public DateTime? CachedAt { get; set; }

    public DateTime CreatedAt { get; set; } = AppClock.Now;
}

public partial class CenterMeta
{
    /// <summary>«Qo'ng'iroq yozuvlari» saqlanadigan YOPIQ Telegram kanal id'si (masalan <c>-1001234567890</c>).
    /// Bot kanalda admin bo'lishi shart. Bo'sh — yozuvlar serverda navbatda kutadi (o'chirilmaydi).</summary>
    public string? CallRecChannelId { get; set; }
}
