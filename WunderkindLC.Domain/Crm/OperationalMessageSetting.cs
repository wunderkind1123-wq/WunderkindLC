namespace WunderkindLC.Domain;

/// <summary>
/// XODIM/USTOZ OPERATIV XABARI sozlamasi (2026-11-30, egasi: «ustozlarga avtoxabarlar bo'limi — hozirgi xabarlarning
/// sozlamasi: qachon, qaysi vaqt, qaysi shart bilan, kimga»). Sozlamalar → Avtoxabarlar → «Ustozlar».
/// <para>Bitta qator = bitta xabar turi (<see cref="Key"/>) bitta auditoriya (<see cref="Audience"/>) uchun; unikal
/// (Audience, Key). Katalog (nomi, maydonlari, standartlari, tokenlari) — <c>TeacherMessageCatalog</c> (Application).
/// Ishlatilmaydigan maydon bo'sh qoladi. Qator bo'lmasa — katalog standarti (eski sozlamalardan olinadi).</para>
/// </summary>
public class OperationalMessageSetting
{
    public string Id { get; set; } = Guid.NewGuid().ToString();

    /// <summary><c>teachers</c> (keyin <c>staff</c> ham shu jadvalda bo'ladi).</summary>
    public string Audience { get; set; } = "teachers";

    /// <summary>Katalog kaliti, masalan <c>attendance_reminder</c>.</summary>
    public string Key { get; set; } = string.Empty;

    public bool Enabled { get; set; }

    /// <summary>Kun vaqtlari "HH:mm", vergul bilan ("18:30,19:30").</summary>
    public string Times { get; set; } = string.Empty;

    /// <summary>Daqiqalar, vergul bilan ("15" — dars boshlangach; "30" — muddatdan oldin).</summary>
    public string Minutes { get; set; } = string.Empty;

    /// <summary>Hafta kunlari 1 (Du) .. 7 (Ya), vergul bilan.</summary>
    public string Weekdays { get; set; } = string.Empty;

    /// <summary>Xabar matni (oddiy matn, <c>{token}</c>lar bilan); bo'sh — katalog standarti.</summary>
    public string Template { get; set; } = string.Empty;

    public DateTime UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
}
