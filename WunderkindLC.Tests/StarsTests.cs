using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services.Stars;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Data;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>«Yulduzlar» (`.claude/rules/stars.md`): sof qoidalar va SQLite'dagi hisob/yozish.</summary>
public class StarsRulesTests
{
    private static readonly StarPoints P = StarsRules.DefaultPoints; // 2,1,3,1,3,20

    [Fact]
    public void Ball_formulasi_HTML_dagi_kabi()
    {
        // 4 dars: 3 vaqtida + 1 kech; vazifa 2 ✓ + 1 ½; faollik 3★ (chegara 3) va 5★ (→ 3); test 80% + 50%.
        var i = new StarInput(OnTime: 3, Late: 1, Held: 5, HomeworkDone: 2, HomeworkPartial: 1,
            ParticipationCells: new Dictionary<int, int> { [3] = 1, [5] = 1 }, TestFraction: 1.3, TestCount: 2);
        var b = StarsRules.Score(i, P);
        Assert.Equal(8, b.Attendance);     // 4 kelgan × 2
        Assert.Equal(3, b.Punctual);       // 3 vaqtida × 1
        Assert.Equal(7, b.Homework);       // 2×3 + 1×1
        Assert.Equal(6, b.Participation);  // 3 + min(5,3)
        Assert.Equal(26, b.Test);          // 1.3 × 20
        Assert.Equal(50, b.Total);
    }

    [Fact]
    public void Orin_musobaqa_usulida_teng_ball_bir_xil_orin()
    {
        var r = StarsRules.Rank(new[] { ("B", 10.0), ("A", 10.0), ("C", 5.0), ("D", 12.0) }, x => x.Item2, x => x.Item1);
        Assert.Equal(new[] { ("D", 1), ("A", 2), ("B", 2), ("C", 4) }, r.Select(x => (x.Item.Item1, x.Rank)));
    }

    [Fact]
    public void Mukofot_erishilgan_va_keyingisi()
    {
        var rw = StarsRules.DefaultRewards;
        Assert.Null(StarsRules.Reached(29.9, rw));
        Assert.Equal("Stiker", StarsRules.Reached(30, rw)!.Name);
        Assert.Equal(60, StarsRules.Next(30, rw)!.Pts);
        Assert.Null(StarsRules.Next(100, rw));
    }

    [Fact]
    public void Sozlama_tekshiruvi()
    {
        var ok = new StarConfig(P, [new(60, " Ozod "), new(30, "Stiker"), new(0, "  ")], ["a", "", ""]);
        var (c, e) = StarsRules.Normalize(ok);
        Assert.Null(e);
        Assert.Equal(new[] { 30, 60 }, c!.Rewards.Select(r => r.Pts));
        Assert.Equal("Ozod", c.Rewards[1].Name);
        Assert.Equal(["a"], c.Prizes);

        Assert.NotNull(StarsRules.Normalize(ok with { Points = P with { Present = 51 } }).Error);
        Assert.NotNull(StarsRules.Normalize(ok with { Points = P with { ParticipationMax = 0 } }).Error);
        Assert.NotNull(StarsRules.Normalize(ok with { Rewards = [new(30, "A"), new(30, "B")] }).Error);
        Assert.NotNull(StarsRules.Normalize(ok with { Rewards = [new(30, "")] }).Error);
    }

    [Fact]
    public void Kimga_yoqilgan()
    {
        Assert.False(StarsRules.EnabledFor("off", "t1", "t1"));
        Assert.True(StarsRules.EnabledFor("pilot", "t2, t1", "t1"));
        Assert.False(StarsRules.EnabledFor("pilot", "t2", "t1"));
        Assert.False(StarsRules.EnabledFor("pilot", "", ""));
        Assert.True(StarsRules.EnabledFor("all", "", "t9"));
    }

    [Fact]
    public void Bazadagi_qator_va_buzuq_JSON()
    {
        Assert.Equal(StarsRules.DefaultPoints, StarsRules.FromRow(null).Points);
        var row = new GroupStarSettings();
        StarsRules.Apply(row, StarsRules.Defaults);
        Assert.Equal(StarsRules.DefaultRewards, StarsRules.FromRow(row).Rewards);
        row.RewardsJson = "{buzuq";
        Assert.Empty(StarsRules.FromRow(row).Rewards);
    }
}

public class StarsServiceTests : IDisposable
{
    private readonly SqliteConnection _conn = new("Filename=:memory:");
    private readonly AppDbContext _db;

    public StarsServiceTests()
    {
        _conn.Open();
        _db = new AppDbContext(new DbContextOptionsBuilder<AppDbContext>().UseSqlite(_conn).Options);
        _db.Database.EnsureCreated();
        Seed();
    }

    public void Dispose() { _db.Dispose(); _conn.Dispose(); }

    private static readonly DateOnly Today = new(2026, 11, 30);

    /// <summary>
    /// g1 (ustoz t1), a'zolar a, b, c (c — arxivda). Noyabr: 03 va 05 darslar davomati OLINGAN.
    ///   03: a keldi (✓ vazifa, 2★), b kech (½ vazifa), c keldi;  05: a keldi (yozuvsiz), b kelmadi (vazifa ✓ — sanalmasin).
    ///   test 10-noyabr: a 8/10, b 10/10.
    /// a = davomat 2×2 + vaqtida 2×1 + vazifa 3 + faollik 2 + test 16 = 27
    /// b = davomat 1×2 + vaqtida 0 + vazifa 1 + test 20 = 23
    /// </summary>
    private void Seed()
    {
        _db.Teachers.Add(new Teacher { Id = "t1", FullName = "Karimova Dilnoza" });
        _db.Classes.Add(new Group { Id = "g1", Name = "English A1", CourseId = "s1", TeacherId = "t1" });
        _db.Students.AddRange(
            new Student { Id = "a", FullName = "Aliyev Ali" },
            new Student { Id = "b", FullName = "Botirova Barno" },
            new Student { Id = "c", FullName = "Arxiv Odam", IsArchived = true });
        foreach (var s in new[] { "a", "b", "c" })
            _db.StudentGroups.Add(new StudentGroup
            {
                StudentId = s, GroupId = "g1", Status = "active", IsActive = true,
                JoinedAt = "2026-10-01", ActivatedAt = "2026-10-01", RecordedAt = "2026-10-01",
            });
        _db.AbsenceReasons.AddRange(
            new AbsenceReason { Id = "late", Name = "Kech keldi", IsLate = true },
            new AbsenceReason { Id = "abs", Name = "Sababsiz" });
        foreach (var d in new[] { "2026-11-03", "2026-11-05" })
            _db.LessonNotes.Add(new LessonNote
            {
                ClassId = "g1", SubjectId = "s1", Quarter = 1, Period = 1, Date = d, Conducted = true,
                AttendanceTaken = true, AttendanceTakenAt = DateTime.Parse(d),
            });
        JournalEntry E(string s, string d) => new() { ClassId = "g1", SubjectId = "s1", Quarter = 1, Period = 1, StudentId = s, Date = d };
        var a1 = E("a", "2026-11-03"); a1.Present = true; a1.Homework = 1; a1.Participation = 2;
        var b1 = E("b", "2026-11-03"); b1.ReasonId = "late"; b1.Homework = 3;
        var b2 = E("b", "2026-11-05"); b2.ReasonId = "abs"; b2.Homework = 1; b2.Participation = 3;
        _db.JournalEntries.AddRange(a1, b1, b2);
        _db.TestResults.Add(new TestResult { Id = "t", GroupId = "g1", Name = "Oylik", Date = "2026-11-10", MaxScore = 10 });
        _db.TestScores.AddRange(
            new TestScore { TestResultId = "t", StudentId = "a", Score = 8 },
            new TestScore { TestResultId = "t", StudentId = "b", Score = 10 });
        _db.SaveChanges();
    }

    [Fact]
    public async Task Taxta_ballari_va_orinlar()
    {
        var (board, err) = await StarsService.BoardAsync(_db, "g1", "2026-11", Today);
        Assert.Null(err);
        Assert.Equal(new[] { ("a", 1, 27.0), ("b", 2, 23.0) }, board!.Rows.Select(r => (r.StudentId, r.Rank, r.Total)));
        var b = board.Rows[1];
        Assert.Equal(0, b.Participation);  // kelmagan darsdagi 3★ sanalmadi
        Assert.Equal(1, b.Homework);       // faqat kech kelgan darsdagi ½
        Assert.Equal(2, board.Lessons);
        Assert.Equal("2026-11-05", board.LastLesson);
        Assert.Equal((int?)1, board.Rows[0].PrevRank); // 03-dan keyin: a 8, b 3 — o'rinlar o'zgarmadi
        Assert.Equal((int?)2, board.Rows[1].PrevRank);
        Assert.Equal("Noyabr 2026", board.PeriodLabel);
        Assert.False(board.Enabled); // standart — pilot, ro'yxat bo'sh
    }

    [Fact]
    public async Task Dars_yulduzlari_davomat_olinmagan_darsga_yozilmaydi_kelmaganga_nol()
    {
        var ex = await Assert.ThrowsAsync<InvalidOperationException>(() => StarsService.SaveLessonAsync(_db,
            new SaveLessonStarsRequest("g1", "s1", "2026-11-04", [new("a", 1, 2)]), teacher: true));
        Assert.Contains("davomat", ex.Message);

        var res = await StarsService.SaveLessonAsync(_db, new SaveLessonStarsRequest("g1", "s1", "2026-11-05",
            [new("a", 3, 5), new("b", 1, 3), new("c", 1, 1), new("x", 1, 1)]), teacher: true);
        Assert.Equal(2, res.Saved); // a — yangi yozuv; b — kelmagan, eski 1/3 → 0/0
        var a = await _db.JournalEntries.AsNoTracking().SingleAsync(e => e.StudentId == "a" && e.Date == "2026-11-05");
        Assert.Equal((3, 3, false, (string?)null), (a.Homework, a.Participation, a.Present, a.ReasonId)); // 5 → chegara 3, davomat tegilmadi
        var b = await _db.JournalEntries.AsNoTracking().SingleAsync(e => e.StudentId == "b" && e.Date == "2026-11-05");
        Assert.Equal((0, 0, "abs"), (b.Homework, b.Participation, b.ReasonId));
        Assert.Contains("c", res.SkippedIds); // arxivdagi
        Assert.Contains("x", res.SkippedIds); // a'zo emas
    }

    [Fact]
    public async Task Mukofot_faqat_erishilganda_beriladi()
    {
        var audit = new WunderkindLC.Application.Services.AuditService(_db, new WunderkindLC.Tests.Accounts.NoHttp());
        var g = await _db.Classes.FindAsync("g1");
        var err = await StarsService.SetGivenAsync(_db, audit, g!, "b", 30, true, "Ustoz", Today);
        Assert.Contains("yetmagan", err);
        // 30 ga yetishi uchun ball sozlamasini oshiramiz (test 100% = 40).
        var cfg = StarsService.ToDto(StarsRules.Defaults, null);
        Assert.Null(await StarsService.SaveConfigAsync(_db, audit, g!, cfg with { Points = cfg.Points with { TestMax = 40 } }, "Ustoz"));
        Assert.Null(await StarsService.SetGivenAsync(_db, audit, g!, "b", 30, true, "Ustoz", Today));
        var (board, _) = await StarsService.BoardAsync(_db, "g1", "all", Today);
        var holder = board!.Ladder.Single(l => l.Pts == 30).Holders.Single(h => h.StudentId == "b");
        Assert.True(holder.Given);
        Assert.Null(await StarsService.SetGivenAsync(_db, audit, g!, "b", 30, false, "Ustoz", Today));
        Assert.Empty(_db.StarRewardsGiven);
    }
}
