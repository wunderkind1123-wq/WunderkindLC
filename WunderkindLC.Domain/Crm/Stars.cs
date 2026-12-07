namespace WunderkindLC.Domain;

// «YULDUZLAR» — o'quvchilar uchun o'yin (gamification) ballari (2026-12-07, egasi: «Sinf Reytingi» HTML'i kabi,
// lekin CRM'ning o'z davomati/uy vazifasi/testlaridan). Rasmiy «Reyting» (test + ball) TEGILMAYDI.
// Model config: WunderkindLC.Infrastructure/Data/AppDbContext.Stars.cs. Qoidalar: .claude/rules/stars.md.

/// <summary>
/// Guruhning «Yulduzlar» sozlamasi — ball miqdorlari, mukofotlar zinapoyasi va oylik sovg'alar. Egasining qarori:
/// HAR USTOZ O'Z GURUHI UCHUN belgilaydi (admin ham tahrirlay oladi). Qator bo'lmasa — standart
/// (<c>StarsRules.Defaults</c>). Bitta guruh — bitta qator (unikal <see cref="GroupId"/>).
/// </summary>
public class GroupStarSettings
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string GroupId { get; set; } = string.Empty;

    /// <summary>Darsga kelgani uchun (kech kelgan ham kelgan).</summary>
    public int PresentPts { get; set; }
    /// <summary>O'z vaqtida kelgani uchun (kech emas).</summary>
    public int PunctualPts { get; set; }
    /// <summary>Uy vazifasi to'liq bajarilgan.</summary>
    public int HomeworkDonePts { get; set; }
    /// <summary>Uy vazifasi qisman bajarilgan.</summary>
    public int HomeworkPartialPts { get; set; }
    /// <summary>Darsdagi faollik — eng ko'p yulduz (1..5); har yulduz = 1 ball.</summary>
    public int ParticipationMax { get; set; }
    /// <summary>Har test uchun 100% natijaga beriladigan ball (natija foiziga mutanosib).</summary>
    public int TestMaxPts { get; set; }

    /// <summary>Mukofotlar zinapoyasi — JSON <c>[{"pts":30,"name":"Stiker"}, …]</c> (guruhdagi UMUMIY ball bo'yicha).</summary>
    public string RewardsJson { get; set; } = "[]";
    /// <summary>Oy g'oliblari sovg'alari — JSON <c>["1-o'rin: …","2-o'rin: …","3-o'rin: …"]</c>.</summary>
    public string PrizesJson { get; set; } = "[]";

    public DateTime UpdatedAt { get; set; }
    public string? UpdatedByName { get; set; }
}

/// <summary>
/// Mukofot BERILDI belgisi — ustoz o'quvchiga zinapoyadagi mukofotni qo'lda bergach qo'yadi. Unikal
/// (GroupId, StudentId, Threshold). Belgi olib tashlansa — qator o'chiriladi (audit qoladi).
/// <see cref="RewardName"/> — berilgan paytdagi nom (keyin sozlama o'zgarsa ham tarix to'g'ri qolsin).
/// </summary>
public class StarRewardGiven
{
    public string Id { get; set; } = Guid.NewGuid().ToString();
    public string GroupId { get; set; } = string.Empty;
    public string StudentId { get; set; } = string.Empty;
    /// <summary>Zinapoya pog'onasi (ball).</summary>
    public int Threshold { get; set; }
    public string RewardName { get; set; } = string.Empty;
    public DateTime GivenAt { get; set; }
    public string? GivenByName { get; set; }
}

public partial class CenterMeta
{
    /// <summary>«Yulduzlar» kimga yoqilgan: <c>off</c> | <c>pilot</c> (faqat <see cref="StarsPilotTeacherIds"/> dagi
    /// ustozlar guruhlarida — sinov) | <c>all</c>. Standart <c>pilot</c> (ro'yxat bo'sh — hech kimda ko'rinmaydi):
    /// egasi avval bir-ikki ustozda sinab, keyin hammaga ochmoqchi (2026-12-07).</summary>
    public string StarsMode { get; set; } = "pilot";

    /// <summary>Sinovdagi ustozlar (Teacher.Id), vergul bilan.</summary>
    public string StarsPilotTeacherIds { get; set; } = string.Empty;
}

public partial class JournalEntry
{
    /// <summary>«Yulduzlar»: darsdagi FAOLLIK yulduzlari (0 = belgilanmagan, 1..5). Faqat o'yin balliga kiradi —
    /// rasmiy reyting, BALL va davomat uni O'QIMAYDI.</summary>
    public int Participation { get; set; }
}
