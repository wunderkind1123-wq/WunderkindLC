using System.Globalization;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Application.Services.Rating;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services.Stars;

/// <summary>
/// «YULDUZLAR» — hisob va yozish (`.claude/rules/stars.md`). Manba — CRM'ning O'Z ma'lumoti, hech narsa ikki marta
/// kiritilmaydi: davomat va kech (<see cref="MembershipAttendance"/>, yagona ta'rif), uy vazifasi
/// (<c>JournalEntry.Homework</c>), faollik (<c>JournalEntry.Participation</c>), testlar (<c>TestScore</c>).
/// <para>⚠️ Jurnal qator-qator YUKLANMAYDI — hammasi SQL GROUP BY (rating.md §3 qoidasi). So'rovlar soni ma'lumot
/// hajmiga bog'liq emas.</para>
/// </summary>
public static class StarsService
{
    public const string AllPeriod = "all";

    // ====================================================================================================
    //  Kimga yoqilgan
    // ====================================================================================================

    public static async Task<(string Mode, string PilotCsv)> AccessAsync(IAppDbContext db, CancellationToken ct = default)
    {
        var row = await db.CenterMeta.AsNoTracking()
            .Select(m => new { m.StarsMode, m.StarsPilotTeacherIds }).FirstOrDefaultAsync(ct);
        var mode = StarsRules.IsValidMode(row?.StarsMode) ? row!.StarsMode : StarsRules.ModePilot;
        return (mode, row?.StarsPilotTeacherIds ?? "");
    }

    /// <summary>Guruhda «Yulduzlar» ishlaydimi (guruh EGASI bo'yicha).</summary>
    public static async Task<bool> EnabledForGroupAsync(IAppDbContext db, Group g, CancellationToken ct = default)
    {
        var (mode, csv) = await AccessAsync(db, ct);
        return StarsRules.EnabledFor(mode, csv, g.TeacherId);
    }

    // ====================================================================================================
    //  Sozlama
    // ====================================================================================================

    public static async Task<(StarConfig Config, GroupStarSettings? Row)> ConfigAsync(
        IAppDbContext db, string groupId, CancellationToken ct = default)
    {
        var row = await db.GroupStarSettings.AsNoTracking().FirstOrDefaultAsync(s => s.GroupId == groupId, ct);
        return (StarsRules.FromRow(row), row);
    }

    public static StarConfigDto ToDto(StarConfig c, GroupStarSettings? row) => new(
        new StarPointsDto(c.Points.Present, c.Points.Punctual, c.Points.HomeworkDone, c.Points.HomeworkPartial,
            c.Points.ParticipationMax, c.Points.TestMax),
        c.Rewards.Select(r => new StarRewardDto(r.Pts, r.Name)).ToList(),
        c.Prizes.ToList(),
        IsDefault: row is null,
        UpdatedAt: row?.UpdatedAt.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture),
        UpdatedBy: row?.UpdatedByName);

    public static StarConfig FromDto(StarConfigDto d) => new(
        new StarPoints(d.Points.Present, d.Points.Punctual, d.Points.HomeworkDone, d.Points.HomeworkPartial,
            d.Points.ParticipationMax, d.Points.TestMax),
        (d.Rewards ?? []).Select(r => new StarReward(r.Pts, r.Name ?? "")).ToList(),
        d.Prizes ?? []);

    /// <summary>Sozlamani saqlaydi (tekshiruv bilan) va tarixga yozadi. Xato — matn.</summary>
    public static async Task<string?> SaveConfigAsync(
        IAppDbContext db, AuditService audit, Group g, StarConfigDto input, string? actorName, CancellationToken ct = default)
    {
        var (cfg, error) = StarsRules.Normalize(FromDto(input));
        if (cfg is null) return error;
        var row = await db.GroupStarSettings.FirstOrDefaultAsync(s => s.GroupId == g.Id, ct);
        var before = StarsRules.FromRow(row);
        if (row is null)
        {
            row = new GroupStarSettings { GroupId = g.Id };
            db.GroupStarSettings.Add(row);
        }
        StarsRules.Apply(row, cfg);
        row.UpdatedAt = AppClock.Now;
        row.UpdatedByName = actorName;
        audit.Record("GroupStarSettings", g.Id, "update",
            $"«{g.Name}» guruhining «Yulduzlar» sozlamasi o'zgartirildi: {Describe(cfg)}",
            before: Describe(before), after: Describe(cfg));
        await db.SaveChangesAsync(ct);
        return null;
    }

    private static string Describe(StarConfig c) =>
        $"kelgani {c.Points.Present}, vaqtida {c.Points.Punctual}, vazifa {c.Points.HomeworkDone}/{c.Points.HomeworkPartial}, " +
        $"faollik ≤{c.Points.ParticipationMax}, test {c.Points.TestMax}; mukofotlar: " +
        (c.Rewards.Count == 0 ? "yo'q" : string.Join(", ", c.Rewards.Select(r => $"{r.Pts} — {r.Name}")));

    // ====================================================================================================
    //  Hisob
    // ====================================================================================================

    /// <summary>Davr: "all" → (null, bugun); "yyyy-MM" → oy chegarasi (bugungacha qirqiladi). Kelajak — xato.</summary>
    public static (string Key, string? From, string To, string Label)? ResolvePeriod(string? period, DateOnly today)
    {
        var todayIso = today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (string.IsNullOrWhiteSpace(period)) period = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        if (period == AllPeriod) return (AllPeriod, null, todayIso, "Umumiy (butun vaqt)");
        if (!DateOnly.TryParseExact(period + "-01", "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var m))
            return null;
        if (m > today) return null;
        var end = m.AddMonths(1).AddDays(-1);
        if (end > today) end = today;
        return (period, m.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture),
            end.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), RatingPeriods.MonthLabel(m));
    }

    /// <summary>
    /// Har (o'quvchi, guruh) uchun davrdagi xom sanoqlar — 5 ta GROUP BY so'rov (guruhlar soniga bog'liq emas).
    /// <paramref name="from"/>/<paramref name="to"/> — "yyyy-MM-dd" (shu kunlar ham kiradi), null — chegarasiz.
    /// </summary>
    public static async Task<Dictionary<(string StudentId, string GroupId), StarInput>> InputsAsync(
        IAppDbContext db, IReadOnlyCollection<string> groupIds, string? from, string? to, CancellationToken ct = default)
    {
        var result = new Dictionary<(string, string), StarInput>();
        var gids = groupIds.Distinct().ToList();
        if (gids.Count == 0) return result;

        StarInput Get((string, string) k) => result.GetValueOrDefault(k, StarInput.Empty);

        // 1) Davomat — yagona ta'rif (kech = kelgan; davomati olinmagan dars sanalmaydi).
        var att = await MembershipAttendance.ComputeAsync(db, gids, fromDay: from, toDay: to, ct: ct);
        foreach (var (k, s) in att)
            result[k] = Get(k) with { OnTime = s.Present, Late = s.Late, Held = s.Held };

        // Kelmagan (kech bo'lmagan sabab) darsdagi uy vazifasi/faollik SANALMAYDI.
        var absentReasonIds = await db.AbsenceReasons.AsNoTracking().Where(r => !r.IsLate).Select(r => r.Id).ToListAsync(ct);
        var cells = db.JournalEntries.AsNoTracking()
            .Where(e => gids.Contains(e.ClassId) && (e.ReasonId == null || !absentReasonIds.Contains(e.ReasonId)));
        if (from is not null) cells = cells.Where(e => string.Compare(e.Date, from) >= 0);
        if (to is not null) cells = cells.Where(e => string.Compare(e.Date, to) <= 0);

        // 2) Uy vazifasi: 1 bajardi · 3 qisman (bitta katak — bir marta, eski dublikat qatorlar).
        var hw = await cells.Where(e => e.Homework == 1 || e.Homework == 3)
            .Select(e => new { e.StudentId, e.ClassId, e.SubjectId, e.Date, e.Period, e.Homework }).Distinct()
            .GroupBy(x => new { x.StudentId, x.ClassId, x.Homework })
            .Select(g => new { g.Key.StudentId, g.Key.ClassId, g.Key.Homework, N = g.Count() })
            .ToListAsync(ct);
        foreach (var h in hw)
        {
            var k = (h.StudentId, h.ClassId);
            var cur = Get(k);
            result[k] = h.Homework == 1 ? cur with { HomeworkDone = cur.HomeworkDone + h.N }
                : cur with { HomeworkPartial = cur.HomeworkPartial + h.N };
        }

        // 3) Faollik — yulduzlar soni bo'yicha (sozlamadagi chegara keyin qo'llanadi).
        var part = await cells.Where(e => e.Participation > 0)
            .Select(e => new { e.StudentId, e.ClassId, e.SubjectId, e.Date, e.Period, e.Participation }).Distinct()
            .GroupBy(x => new { x.StudentId, x.ClassId, x.Participation })
            .Select(g => new { g.Key.StudentId, g.Key.ClassId, g.Key.Participation, N = g.Count() })
            .ToListAsync(ct);
        foreach (var grp in part.GroupBy(p => (p.StudentId, p.ClassId)))
            result[grp.Key] = Get(grp.Key) with
            {
                ParticipationCells = grp.ToDictionary(x => x.Participation, x => x.N),
            };

        // 4) Testlar — har test alohida, natija foizi bo'yicha (MaxScore ≤ 0 — e'tiborsiz, rating bilan bir xil).
        var tq = from s in db.TestScores.AsNoTracking()
                 join t in db.TestResults.AsNoTracking() on s.TestResultId equals t.Id
                 where gids.Contains(t.GroupId)
                 select new { s.StudentId, t.GroupId, t.Date, s.Score, t.MaxScore };
        if (from is not null) tq = tq.Where(x => string.Compare(x.Date, from) >= 0);
        if (to is not null) tq = tq.Where(x => string.Compare(x.Date, to) <= 0);
        foreach (var s in await tq.ToListAsync(ct))
        {
            if (RatingFormula.Percent(s.Score, s.MaxScore) is not { } pct) continue;
            var k = (s.StudentId, s.GroupId);
            var cur = Get(k);
            result[k] = cur with { TestFraction = cur.TestFraction + pct / 100.0, TestCount = cur.TestCount + 1 };
        }
        return result;
    }

    private sealed record Member(string StudentId, string FullName, string Status);

    /// <summary>Guruh ro'yxati: tirik a'zolar (faol/sinov) + davrda bali bor boshqalar; arxivdagi o'quvchi YO'Q.</summary>
    private static async Task<List<Member>> RosterAsync(
        IAppDbContext db, string groupId, IEnumerable<string> withPoints, CancellationToken ct)
    {
        var live = await db.StudentGroups.AsNoTracking()
            .Where(sg => sg.GroupId == groupId && sg.IsActive && (sg.Status == "active" || sg.Status == "trial"))
            .Select(sg => new { sg.StudentId, sg.Status }).ToListAsync(ct);
        var statusOf = live.GroupBy(x => x.StudentId)
            .ToDictionary(g => g.Key, g => g.Any(x => x.Status == "active") ? "active" : "trial", StringComparer.Ordinal);
        var ids = statusOf.Keys.Concat(withPoints).Distinct().ToList();
        var names = await db.Students.AsNoTracking().Where(s => ids.Contains(s.Id) && !s.IsArchived)
            .Select(s => new { s.Id, s.FullName }).ToListAsync(ct);
        return names.Select(n => new Member(n.Id, n.FullName, statusOf.GetValueOrDefault(n.Id, "left"))).ToList();
    }

    /// <summary>Guruhning dars kunlari bor oylari (davomat olingan) + testli oylar + joriy oy — yangisi birinchi.</summary>
    private static async Task<List<string>> MonthsAsync(IAppDbContext db, string groupId, DateOnly today, CancellationToken ct)
    {
        var lessonDates = await db.LessonNotes.AsNoTracking()
            .Where(n => n.ClassId == groupId && n.AttendanceTaken).Select(n => n.Date).Distinct().ToListAsync(ct);
        var testDates = await db.TestResults.AsNoTracking()
            .Where(t => t.GroupId == groupId).Select(t => t.Date).Distinct().ToListAsync(ct);
        var cur = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        return lessonDates.Concat(testDates).Where(d => d.Length >= 7).Select(d => d[..7])
            .Append(cur).Where(m => string.CompareOrdinal(m, cur) <= 0)
            .Distinct().OrderByDescending(m => m, StringComparer.Ordinal).ToList();
    }

    /// <summary>Bitta guruh taxtasi. null — guruh yo'q yoki davr noto'g'ri (<paramref name="error"/>).</summary>
    public static async Task<(StarsBoardDto? Board, string? Error)> BoardAsync(
        IAppDbContext db, string groupId, string? period, DateOnly today, CancellationToken ct = default)
    {
        var g = await db.Classes.AsNoTracking().FirstOrDefaultAsync(x => x.Id == groupId, ct);
        if (g is null) return (null, "Guruh topilmadi");
        if (ResolvePeriod(period, today) is not { } p) return (null, "Davr noto'g'ri");

        var teacherName = string.IsNullOrEmpty(g.TeacherId) ? ""
            : await db.Teachers.AsNoTracking().Where(t => t.Id == g.TeacherId).Select(t => t.FullName).FirstOrDefaultAsync(ct) ?? "";
        var enabled = await EnabledForGroupAsync(db, g, ct);
        var (cfg, row) = await ConfigAsync(db, groupId, ct);
        string[] gids = [groupId];

        var inputs = await InputsAsync(db, gids, p.From, p.To, ct);
        var allTimeInputs = p.Key == AllPeriod ? inputs : await InputsAsync(db, gids, null, p.To, ct);

        // Davrdagi davomati olingan dars kunlari — oxirgisi ▲▼ uchun.
        var lq = db.LessonNotes.AsNoTracking().Where(n => n.ClassId == groupId && n.AttendanceTaken && string.Compare(n.Date, p.To) <= 0);
        if (p.From is not null) lq = lq.Where(n => string.Compare(n.Date, p.From) >= 0);
        var lessonDays = await lq.Select(n => n.Date).Distinct().OrderBy(d => d).ToListAsync(ct);
        var last = lessonDays.Count > 0 ? lessonDays[^1] : null;

        Dictionary<(string, string), StarInput>? prevInputs = null;
        if (lessonDays.Count > 1)
        {
            var before = DateOnly.ParseExact(last!, "yyyy-MM-dd", CultureInfo.InvariantCulture).AddDays(-1)
                .ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
            prevInputs = await InputsAsync(db, gids, p.From, before, ct);
        }

        double Total(StarInput i) => StarsRules.Score(i, cfg.Points).Total;
        var withPoints = inputs.Where(kv => Total(kv.Value) > 0).Select(kv => kv.Key.StudentId)
            .Concat(allTimeInputs.Where(kv => Total(kv.Value) > 0).Select(kv => kv.Key.StudentId));
        var roster = await RosterAsync(db, groupId, withPoints, ct);
        // Chiqib ketgan o'quvchi faqat O'SHA davrda bali bo'lsa ko'rinadi (umumiy bal tufayli joriy oyda emas).
        roster = roster.Where(m => m.Status != "left"
            || Total(inputs.GetValueOrDefault((m.StudentId, groupId), StarInput.Empty)) > 0).ToList();

        StarInput In(Dictionary<(string, string), StarInput> d, string sid) => d.GetValueOrDefault((sid, groupId), StarInput.Empty);

        Dictionary<string, int>? prevRank = null;
        HashSet<string>? prevKnown = null;
        if (prevInputs is not null)
        {
            prevKnown = roster.Where(m => In(prevInputs, m.StudentId).Held > 0 || Total(In(prevInputs, m.StudentId)) > 0)
                .Select(m => m.StudentId).ToHashSet(StringComparer.Ordinal);
            prevRank = StarsRules.Rank(roster.Where(m => prevKnown.Contains(m.StudentId)),
                    m => Total(In(prevInputs, m.StudentId)), m => m.FullName)
                .ToDictionary(x => x.Item.StudentId, x => x.Rank, StringComparer.Ordinal);
        }

        var given = await db.StarRewardsGiven.AsNoTracking().Where(x => x.GroupId == groupId).ToListAsync(ct);
        var givenBy = given.ToDictionary(x => (x.StudentId, x.Threshold));

        var ranked = StarsRules.Rank(roster, m => Total(In(inputs, m.StudentId)), m => m.FullName);
        var rows = ranked.Select(x =>
        {
            var i = In(inputs, x.Item.StudentId);
            var b = StarsRules.Score(i, cfg.Points);
            var all = Total(In(allTimeInputs, x.Item.StudentId));
            var next = StarsRules.Next(all, cfg.Rewards);
            int? prev = prevRank?.GetValueOrDefault(x.Item.StudentId);
            if (prev == 0) prev = null;
            return new StarRowDto(x.Rank, x.Item.StudentId, x.Item.FullName, x.Item.Status, b.Total,
                b.Attendance, b.Punctual, b.Homework, b.Participation, b.Test, i.Attended, i.Held,
                prev, prevKnown is not null && !prevKnown.Contains(x.Item.StudentId), all,
                StarsRules.Reached(all, cfg.Rewards)?.Name,
                next is null ? null : new StarRewardDto(next.Pts, next.Name));
        }).ToList();

        var ladder = cfg.Rewards.Select(r => new StarRewardLadderDto(r.Pts, r.Name,
            rows.Where(x => x.AllTimeTotal + 1e-9 >= r.Pts && x.Status != "left")
                .OrderByDescending(x => x.AllTimeTotal).ThenBy(x => x.FullName, StringComparer.CurrentCulture)
                .Select(x =>
                {
                    var gv = givenBy.GetValueOrDefault((x.StudentId, r.Pts));
                    return new StarRewardHolderDto(x.StudentId, x.FullName, x.AllTimeTotal, gv is not null,
                        gv?.GivenAt.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), gv?.GivenByName);
                }).ToList())).ToList();

        var winners = p.Key == AllPeriod ? new List<StarWinnerDto>()
            : rows.Where(x => x.Total > 0 && x.Rank <= 3).Take(3)
                .Select(x => new StarWinnerDto(x.Rank, x.StudentId, x.FullName, x.Total,
                    x.Rank - 1 < cfg.Prizes.Count ? cfg.Prizes[x.Rank - 1] : "")).ToList();

        return (new StarsBoardDto(g.Id, g.Name, teacherName, enabled, p.Key, p.Label,
            await MonthsAsync(db, groupId, today, ct), lessonDays.Count, last,
            ToDto(cfg, row), rows, ladder, winners), null);
    }

    /// <summary>Admin jadvali: barcha FAOL guruhlar (arxivlanmagan) bo'yicha bir oy.</summary>
    public static async Task<StarsOverviewDto?> OverviewAsync(IAppDbContext db, string? month, DateOnly today, CancellationToken ct = default)
    {
        if (string.IsNullOrWhiteSpace(month) || month == AllPeriod) month = today.ToString("yyyy-MM", CultureInfo.InvariantCulture);
        if (ResolvePeriod(month, today) is not { } p) return null;
        var (mode, csv) = await AccessAsync(db, ct);

        var groups = await db.Classes.AsNoTracking().Where(g => !g.IsArchived)
            .Select(g => new { g.Id, g.Name, g.TeacherId }).ToListAsync(ct);
        var teachers = await db.Teachers.AsNoTracking().Select(t => new { t.Id, t.FullName })
            .ToDictionaryAsync(t => t.Id, t => t.FullName, StringComparer.Ordinal, ct);
        var gids = groups.Select(g => g.Id).ToList();

        var configs = (await db.GroupStarSettings.AsNoTracking().Where(s => gids.Contains(s.GroupId)).ToListAsync(ct))
            .ToDictionary(s => s.GroupId, StarsRules.FromRow, StringComparer.Ordinal);
        var inputs = await InputsAsync(db, gids, p.From, p.To, ct);
        var allTime = await InputsAsync(db, gids, null, p.To, ct);
        var given = (await db.StarRewardsGiven.AsNoTracking().Where(x => gids.Contains(x.GroupId))
                .Select(x => new { x.GroupId, x.StudentId, x.Threshold }).ToListAsync(ct))
            .Select(x => (x.GroupId, x.StudentId, x.Threshold)).ToHashSet();
        var members = (await db.StudentGroups.AsNoTracking()
                .Where(sg => gids.Contains(sg.GroupId) && sg.IsActive && (sg.Status == "active" || sg.Status == "trial")
                             && db.Students.Any(s => s.Id == sg.StudentId && !s.IsArchived))
                .Select(sg => new { sg.GroupId, sg.StudentId }).Distinct().ToListAsync(ct))
            .ToLookup(x => x.GroupId, x => x.StudentId, StringComparer.Ordinal);
        var sids = members.SelectMany(x => x).Distinct().ToList();
        var names = await db.Students.AsNoTracking().Where(s => sids.Contains(s.Id))
            .Select(s => new { s.Id, s.FullName }).ToDictionaryAsync(s => s.Id, s => s.FullName, StringComparer.Ordinal, ct);
        var lessons = (await db.LessonNotes.AsNoTracking()
                .Where(n => gids.Contains(n.ClassId) && n.AttendanceTaken
                            && string.Compare(n.Date, p.From) >= 0 && string.Compare(n.Date, p.To) <= 0)
                .Select(n => new { n.ClassId, n.Date }).Distinct().ToListAsync(ct))
            .GroupBy(x => x.ClassId).ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal);

        var rows = new List<StarsOverviewRowDto>();
        foreach (var g in groups)
        {
            var cfg = configs.GetValueOrDefault(g.Id) ?? StarsRules.Defaults;
            var ids = members[g.Id].ToList();
            var totals = ids.Select(id => (Id: id,
                    Total: StarsRules.Score(inputs.GetValueOrDefault((id, g.Id), StarInput.Empty), cfg.Points).Total,
                    All: StarsRules.Score(allTime.GetValueOrDefault((id, g.Id), StarInput.Empty), cfg.Points).Total))
                .ToList();
            var leader = totals.Where(t => t.Total > 0).OrderByDescending(t => t.Total)
                .ThenBy(t => names.GetValueOrDefault(t.Id, ""), StringComparer.CurrentCulture).FirstOrDefault();
            var pending = totals.Sum(t => cfg.Rewards.Count(r => t.All + 1e-9 >= r.Pts && !given.Contains((g.Id, t.Id, r.Pts))));
            rows.Add(new StarsOverviewRowDto(g.Id, g.Name, g.TeacherId, teachers.GetValueOrDefault(g.TeacherId ?? "", ""),
                StarsRules.EnabledFor(mode, csv, g.TeacherId), ids.Count, lessons.GetValueOrDefault(g.Id),
                leader.Id is null ? null : names.GetValueOrDefault(leader.Id), leader.Id is null ? 0 : leader.Total,
                totals.Count == 0 ? 0 : Math.Round(totals.Average(t => t.Total), 1), pending));
        }

        var pilot = StarsRules.ParseIds(csv);
        var teacherGroups = groups.Where(g => !string.IsNullOrEmpty(g.TeacherId)).GroupBy(g => g.TeacherId)
            .ToDictionary(x => x.Key, x => x.Count(), StringComparer.Ordinal);
        var pilotTeachers = pilot.Where(teachers.ContainsKey)
            .Select(id => new StarsTeacherDto(id, teachers[id], teacherGroups.GetValueOrDefault(id)))
            .OrderBy(t => t.FullName, StringComparer.CurrentCulture).ToList();

        return new StarsOverviewDto(p.Key, p.Label, mode, pilotTeachers,
            rows.OrderByDescending(r => r.Enabled).ThenBy(r => r.TeacherName, StringComparer.CurrentCulture)
                .ThenBy(r => r.GroupName, StringComparer.CurrentCulture).ToList());
    }

    /// <summary>Kabinet: o'quvchining «Yulduzlar» yoqilgan har tirik guruhi — joriy oy, TOP 10 (+ o'z qatori).</summary>
    public static async Task<StudentStarsDto> StudentAsync(
        IAppDbContext db, string studentId, string? period, DateOnly today, CancellationToken ct = default)
    {
        var groupIds = await db.StudentGroups.AsNoTracking()
            .Where(sg => sg.StudentId == studentId && sg.IsActive && (sg.Status == "active" || sg.Status == "trial"))
            .Select(sg => sg.GroupId).Distinct().ToListAsync(ct);
        var groups = await db.Classes.AsNoTracking().Where(g => groupIds.Contains(g.Id) && !g.IsArchived).ToListAsync(ct);
        var (mode, csv) = await AccessAsync(db, ct);
        var result = new List<StudentStarsGroupDto>();
        foreach (var g in groups.Where(g => StarsRules.EnabledFor(mode, csv, g.TeacherId)).OrderBy(g => g.Name))
        {
            var (board, _) = await BoardAsync(db, g.Id, period, today, ct);
            if (board is null) continue;
            var me = board.Rows.FirstOrDefault(r => r.StudentId == studentId);
            var ranked = board.Rows.Count(r => r.Total > 0);
            var top = board.Rows.Where(r => r.Total > 0).Take(10).ToList();
            if (me is not null && me.Total > 0 && !top.Contains(me)) top.Add(me);
            var c = board.Config;
            result.Add(new StudentStarsGroupDto(g.Id, g.Name, board.Period, board.PeriodLabel,
                me is { Total: > 0 } ? me.Rank : null, ranked, me?.Total ?? 0, me?.Attendance ?? 0, me?.Punctual ?? 0,
                me?.Homework ?? 0, me?.Participation ?? 0, me?.Test ?? 0, me?.AllTimeTotal ?? 0, me?.Reward, me?.NextReward,
                board.Ladder.Select(l => new StarLadderStepDto(l.Pts, l.Name,
                    me is not null && me.AllTimeTotal + 1e-9 >= l.Pts,
                    l.Holders.Any(h => h.StudentId == studentId && h.Given))).ToList(),
                c.Prizes, c.Points,
                top.Select(r => new StarTopRowDto(r.Rank, r.FullName, r.Total, r.StudentId == studentId)).ToList()));
        }
        return new StudentStarsDto(result);
    }

    // ====================================================================================================
    //  Yozish
    // ====================================================================================================

    /// <summary>
    /// Mukofot «berildi» belgisi. Faqat erishilgan (umumiy bali yetgan) mukofotga qo'yiladi. Xato — matn.
    /// </summary>
    public static async Task<string?> SetGivenAsync(
        IAppDbContext db, AuditService audit, Group g, string studentId, int threshold, bool given,
        string? actorName, DateOnly today, CancellationToken ct = default)
    {
        var (cfg, _) = await ConfigAsync(db, g.Id, ct);
        var reward = cfg.Rewards.FirstOrDefault(r => r.Pts == threshold);
        var row = await db.StarRewardsGiven.FirstOrDefaultAsync(
            x => x.GroupId == g.Id && x.StudentId == studentId && x.Threshold == threshold, ct);
        var name = await db.Students.AsNoTracking().Where(s => s.Id == studentId).Select(s => s.FullName).FirstOrDefaultAsync(ct);
        if (name is null) return "O'quvchi topilmadi";

        if (!given)
        {
            if (row is null) return null;
            db.StarRewardsGiven.Remove(row);
            audit.Record("StarReward", g.Id + ":" + studentId, "delete",
                $"«{row.RewardName}» mukofoti «berildi» belgisi olib tashlandi: {name}, «{g.Name}»", studentId: studentId);
            await db.SaveChangesAsync(ct);
            return null;
        }
        if (row is not null) return null;
        if (reward is null) return "Bunday mukofot sozlamada yo'q";
        var all = StarsRules.Score(
            (await InputsAsync(db, [g.Id], null, today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture), ct))
                .GetValueOrDefault((studentId, g.Id), StarInput.Empty), cfg.Points).Total;
        if (all + 1e-9 < reward.Pts) return $"O'quvchi hali {reward.Pts} ballga yetmagan ({all:0.#} ball)";

        db.StarRewardsGiven.Add(new StarRewardGiven
        {
            GroupId = g.Id, StudentId = studentId, Threshold = threshold, RewardName = reward.Name,
            GivenAt = AppClock.Now, GivenByName = actorName,
        });
        audit.Record("StarReward", g.Id + ":" + studentId, "create",
            $"«{reward.Name}» mukofoti berildi ({reward.Pts} ball): {name}, «{g.Name}»", studentId: studentId);
        await db.SaveChangesAsync(ct);
        return null;
    }

    /// <summary>
    /// DARS YULDUZLARI — uy vazifasi va faollikni yozadi. Davomat, baho, sabab TEGILMAYDI.
    /// <list type="bullet">
    /// <item>Dars davomati OLINGAN bo'lishi shart (aks holda xato: «Avval davomatni saqlang») — shunda yozuv darsni
    ///   "o'tildi" qilmaydi va davomat qoidasi o'zgarmaydi;</item>
    /// <item>a'zolik darvozasi (<see cref="JournalService.MemberWriteError"/>, o'qituvchida — faqat faol a'zo): o'tmaydigan
    ///   id JIMGINA chetlab o'tiladi (<c>SkippedIds</c>);</item>
    /// <item>KELMAGAN (kech bo'lmagan sabab) o'quvchining vazifa/faolligi 0 ga tushiriladi;</item>
    /// <item>faollik sozlamadagi chegaraga qirqiladi; uy vazifasi kodlari 0/1/2/3.</item>
    /// </list>
    /// Chaqiruvchi (controller) jurnal siyosati, to'lov darvozasi va o'rinbosar sanasini O'ZI tekshiradi.
    /// </summary>
    public static async Task<SaveLessonStarsResult> SaveLessonAsync(
        IAppDbContext db, SaveLessonStarsRequest req, bool teacher, CancellationToken ct = default)
    {
        const int quarter = 1, period = 1;
        var items = (req.Items ?? []).GroupBy(i => i.StudentId).Select(g => g.Last()).ToList();
        if (items.Count == 0) return new SaveLessonStarsResult(0, []);
        if (items.Count > 200) throw new InvalidOperationException("Bir so'rovda ko'pi bilan 200 ta o'quvchi");
        if (items.Any(i => i.Homework is < 0 or > 3))
            throw new InvalidOperationException("Uy vazifasi belgisi noto'g'ri");
        if (items.Any(i => i.Participation is < 0 or > StarsRules.MaxParticipation))
            throw new InvalidOperationException("Faollik 0 dan 5 gacha bo'lishi kerak");
        var today = AppClock.Today.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture);
        if (string.CompareOrdinal(req.Date, today) > 0)
            throw new InvalidOperationException("Kelasi kunlarga o'quvchi ma'lumoti kirita olmassin");

        var note = await db.LessonNotes.AsNoTracking().FirstOrDefaultAsync(n =>
            n.ClassId == req.ClassId && n.SubjectId == req.SubjectId && n.Quarter == quarter
            && n.Date == req.Date && n.Period == period, ct);
        if (note is null || (!note.AttendanceTaken && note.AttendanceTakenAt is null))
            throw new InvalidOperationException("Avval davomatni saqlang — yulduzlar faqat davomati olingan darsga qo'yiladi");

        var (cfg, _) = await ConfigAsync(db, req.ClassId, ct);
        var ids = items.Select(i => i.StudentId).ToList();
        var memberships = (await db.StudentGroups.AsNoTracking()
                .Where(sg => sg.GroupId == req.ClassId && ids.Contains(sg.StudentId)).ToListAsync(ct))
            .GroupBy(sg => sg.StudentId).ToDictionary(g => g.Key, g => JournalService.PickMembership(g));
        var archived = (await db.Students.AsNoTracking().Where(s => ids.Contains(s.Id) && s.IsArchived)
            .Select(s => s.Id).ToListAsync(ct)).ToHashSet();
        var lateIds = (await db.AbsenceReasons.AsNoTracking().Where(r => r.IsLate).Select(r => r.Id).ToListAsync(ct)).ToHashSet();
        var entries = (await db.JournalEntries
                .Where(e => e.ClassId == req.ClassId && e.SubjectId == req.SubjectId && e.Quarter == quarter
                            && e.Date == req.Date && e.Period == period && ids.Contains(e.StudentId))
                .ToListAsync(ct))
            .GroupBy(e => e.StudentId).ToDictionary(g => g.Key, g => g.ToList());

        var saved = 0;
        var skipped = new List<string>();
        foreach (var it in items)
        {
            if (JournalService.MemberWriteError(memberships.GetValueOrDefault(it.StudentId), archived.Contains(it.StudentId),
                    req.Date, teacher) is not null)
            {
                skipped.Add(it.StudentId);
                continue;
            }
            var rows = entries.GetValueOrDefault(it.StudentId) ?? [];
            var absent = rows.Any(e => e.ReasonId is not null && !lateIds.Contains(e.ReasonId));
            var hw = absent ? 0 : it.Homework;
            var part = absent ? 0 : Math.Min(it.Participation, cfg.Points.ParticipationMax);
            if (rows.Count == 0)
            {
                if (hw == 0 && part == 0) continue;
                db.JournalEntries.Add(new JournalEntry
                {
                    ClassId = req.ClassId, SubjectId = req.SubjectId, Quarter = quarter, StudentId = it.StudentId,
                    Date = req.Date, Period = period, Homework = hw, Participation = part,
                });
                saved++;
                continue;
            }
            // Eski dublikat qatorlar bo'lsa — hammasiga bir xil (hisob bitta katakni bir marta sanaydi).
            var changed = false;
            foreach (var e in rows)
            {
                if (e.Homework == hw && e.Participation == part) continue;
                e.Homework = hw;
                e.Participation = part;
                changed = true;
            }
            if (changed) saved++;
        }
        await db.SaveChangesAsync(ct);
        return new SaveLessonStarsResult(saved, skipped);
    }
}
