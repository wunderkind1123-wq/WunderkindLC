using System.Text.Json;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services.Stars;

/// <summary>Ball miqdorlari (har biri BUTUN son — number-inputs.md).</summary>
public sealed record StarPoints(
    int Present, int Punctual, int HomeworkDone, int HomeworkPartial, int ParticipationMax, int TestMax);

/// <summary>Zinapoya mukofoti: guruhdagi UMUMIY ball <see cref="Pts"/> ga yetganda.</summary>
public sealed record StarReward(int Pts, string Name);

/// <summary>Guruhning to'liq «Yulduzlar» sozlamasi.</summary>
public sealed record StarConfig(StarPoints Points, IReadOnlyList<StarReward> Rewards, IReadOnlyList<string> Prizes);

/// <summary>Bitta (o'quvchi, guruh) uchun davrdagi XOM sanoqlar — ball shulardan sozlama bo'yicha hisoblanadi.</summary>
public sealed record StarInput(
    int OnTime, int Late, int Held, int HomeworkDone, int HomeworkPartial,
    IReadOnlyDictionary<int, int> ParticipationCells, double TestFraction, int TestCount)
{
    public static readonly StarInput Empty = new(0, 0, 0, 0, 0, new Dictionary<int, int>(), 0, 0);
    public int Attended => OnTime + Late;
}

/// <summary>Ball tarkibi (har biri 1 kasr bilan).</summary>
public sealed record StarBreakdown(
    double Attendance, double Punctual, double Homework, double Participation, double Test)
{
    public double Total => Math.Round(Attendance + Punctual + Homework + Participation + Test, 1);
}

/// <summary>
/// «YULDUZLAR» QOIDALARI — sof funksiyalar (<c>StarsRulesTests</c>). `.claude/rules/stars.md` §1.
/// <code>
/// kelgan (kech ham)        × Present
/// o'z vaqtida (kech emas)  × Punctual
/// uy vazifasi ✓ × HomeworkDone,  ½ × HomeworkPartial,  ✗/belgilanmagan — 0
/// faollik                  = Σ min(yulduz, ParticipationMax)   (har yulduz = 1 ball)
/// test                     = Σ (natija % ÷ 100) × TestMax      (har test alohida)
/// </code>
/// Davomat — yagona ta'rif (<c>MembershipAttendance</c>): kech = kelgan; davomati olinmagan dars sanalmaydi.
/// </summary>
public static class StarsRules
{
    public const int MaxPointValue = 50;
    public const int MaxTestPoints = 200;
    public const int MaxParticipation = 5;
    public const int MaxRewards = 10;
    public const int MaxRewardPts = 100_000;
    public const int MaxNameLength = 100;
    public const int MaxPrizeLength = 150;

    public static readonly StarPoints DefaultPoints = new(2, 1, 3, 1, 3, 20);

    public static readonly IReadOnlyList<StarReward> DefaultRewards =
    [
        new(30, "Stiker"),
        new(60, "Uy vazifasidan 1 marta ozod"),
        new(100, "Sertifikat"),
    ];

    public static readonly IReadOnlyList<string> DefaultPrizes =
    [
        "1-o'rin: kitob sovg'asi",
        "2-o'rin: daftar va ruchka",
        "3-o'rin: maqtov yorlig'i",
    ];

    public static StarConfig Defaults => new(DefaultPoints, DefaultRewards, DefaultPrizes);

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    /// <summary>Bazadagi qator → sozlama (qator yo'q yoki JSON buzuq — standart).</summary>
    public static StarConfig FromRow(GroupStarSettings? row)
    {
        if (row is null) return Defaults;
        var pts = new StarPoints(row.PresentPts, row.PunctualPts, row.HomeworkDonePts, row.HomeworkPartialPts,
            Math.Clamp(row.ParticipationMax, 1, MaxParticipation), row.TestMaxPts);
        List<StarReward>? rewards = null;
        List<string>? prizes = null;
        try { rewards = JsonSerializer.Deserialize<List<StarReward>>(row.RewardsJson, Json); } catch (JsonException) { }
        try { prizes = JsonSerializer.Deserialize<List<string>>(row.PrizesJson, Json); } catch (JsonException) { }
        return new StarConfig(pts, SortRewards(rewards ?? []), prizes ?? []);
    }

    /// <summary>Sozlamani qatorga yozadi (tekshiruvdan KEYIN).</summary>
    public static void Apply(GroupStarSettings row, StarConfig c)
    {
        row.PresentPts = c.Points.Present;
        row.PunctualPts = c.Points.Punctual;
        row.HomeworkDonePts = c.Points.HomeworkDone;
        row.HomeworkPartialPts = c.Points.HomeworkPartial;
        row.ParticipationMax = c.Points.ParticipationMax;
        row.TestMaxPts = c.Points.TestMax;
        row.RewardsJson = JsonSerializer.Serialize(SortRewards(c.Rewards), Json);
        row.PrizesJson = JsonSerializer.Serialize(c.Prizes, Json);
    }

    public static List<StarReward> SortRewards(IEnumerable<StarReward> rewards) =>
        rewards.OrderBy(r => r.Pts).ThenBy(r => r.Name, StringComparer.Ordinal).ToList();

    /// <summary>Kiruvchi sozlamani tozalaydi (bo'sh joylar, bo'sh qatorlar) va tekshiradi. Xato — o'zbekcha matn.</summary>
    public static (StarConfig? Config, string? Error) Normalize(StarConfig input)
    {
        var p = input.Points;
        int[] vals = [p.Present, p.Punctual, p.HomeworkDone, p.HomeworkPartial];
        if (vals.Any(v => v < 0 || v > MaxPointValue))
            return (null, $"Ball miqdori 0 dan {MaxPointValue} gacha bo'lishi kerak");
        if (p.ParticipationMax < 1 || p.ParticipationMax > MaxParticipation)
            return (null, $"Faollik yulduzlari 1 dan {MaxParticipation} gacha bo'lishi kerak");
        if (p.TestMax < 0 || p.TestMax > MaxTestPoints)
            return (null, $"Test bali 0 dan {MaxTestPoints} gacha bo'lishi kerak");

        var rewards = new List<StarReward>();
        foreach (var r in input.Rewards ?? [])
        {
            var name = (r.Name ?? "").Trim();
            if (name.Length == 0 && r.Pts == 0) continue; // bo'sh qator — tashlab yuboriladi
            if (name.Length == 0) return (null, "Mukofot nomini yozing");
            if (name.Length > MaxNameLength) return (null, $"Mukofot nomi {MaxNameLength} belgidan oshmasin");
            if (r.Pts < 1 || r.Pts > MaxRewardPts) return (null, $"«{name}»: ball 1 dan {MaxRewardPts} gacha bo'lsin");
            rewards.Add(new StarReward(r.Pts, name));
        }
        if (rewards.Count > MaxRewards) return (null, $"Ko'pi bilan {MaxRewards} ta mukofot");
        if (rewards.GroupBy(r => r.Pts).Any(g => g.Count() > 1))
            return (null, "Ikki mukofotga bir xil ball qo'yilgan — har pog'ona har xil bo'lsin");

        var prizes = (input.Prizes ?? []).Take(3).Select(x => (x ?? "").Trim()).ToList();
        if (prizes.Any(x => x.Length > MaxPrizeLength)) return (null, $"Sovg'a matni {MaxPrizeLength} belgidan oshmasin");
        while (prizes.Count > 0 && prizes[^1].Length == 0) prizes.RemoveAt(prizes.Count - 1);

        return (new StarConfig(p, SortRewards(rewards), prizes), null);
    }

    /// <summary>Ball tarkibi.</summary>
    public static StarBreakdown Score(StarInput i, StarPoints p)
    {
        var part = i.ParticipationCells.Sum(kv => Math.Min(kv.Key, p.ParticipationMax) * kv.Value);
        return new StarBreakdown(
            Attendance: i.Attended * p.Present,
            Punctual: i.OnTime * p.Punctual,
            Homework: i.HomeworkDone * p.HomeworkDone + i.HomeworkPartial * p.HomeworkPartial,
            Participation: part,
            Test: Math.Round(i.TestFraction * p.TestMax, 1));
    }

    /// <summary>Musobaqa usulida o'rin ("1, 2, 2, 4"); teng — ism bo'yicha tartib. Qaytadi: (id → o'rin).</summary>
    public static List<(T Item, int Rank)> Rank<T>(IEnumerable<T> items, Func<T, double> total, Func<T, string> name)
    {
        var sorted = items.OrderByDescending(total).ThenBy(name, StringComparer.CurrentCulture).ToList();
        var result = new List<(T, int)>(sorted.Count);
        double? prev = null;
        var rank = 0;
        for (var i = 0; i < sorted.Count; i++)
        {
            var t = total(sorted[i]);
            if (prev is null || Math.Abs(t - prev.Value) > 1e-9) rank = i + 1;
            prev = t;
            result.Add((sorted[i], rank));
        }
        return result;
    }

    /// <summary>Erishilgan eng yuqori mukofot (yo'q — null).</summary>
    public static StarReward? Reached(double total, IReadOnlyList<StarReward> rewards) =>
        rewards.Where(r => total + 1e-9 >= r.Pts).OrderBy(r => r.Pts).LastOrDefault();

    /// <summary>Keyingi (hali erishilmagan) mukofot.</summary>
    public static StarReward? Next(double total, IReadOnlyList<StarReward> rewards) =>
        rewards.Where(r => total + 1e-9 < r.Pts).OrderBy(r => r.Pts).FirstOrDefault();

    // ---------- Kimga yoqilgan ----------

    public const string ModeOff = "off";
    public const string ModePilot = "pilot";
    public const string ModeAll = "all";

    public static bool IsValidMode(string? m) => m is ModeOff or ModePilot or ModeAll;

    public static HashSet<string> ParseIds(string? csv) =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .ToHashSet(StringComparer.Ordinal);

    /// <summary>Shu ustozning guruhlarida «Yulduzlar» ishlaydimi.</summary>
    public static bool EnabledFor(string mode, string pilotCsv, string? teacherId) => mode switch
    {
        ModeAll => true,
        ModePilot => !string.IsNullOrEmpty(teacherId) && ParseIds(pilotCsv).Contains(teacherId),
        _ => false,
    };
}
