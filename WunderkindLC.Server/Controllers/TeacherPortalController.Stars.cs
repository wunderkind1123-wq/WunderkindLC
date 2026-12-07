using System.Security.Claims;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Application.Services.Stars;
using WunderkindLC.Domain;

namespace WunderkindLC.Server.Controllers;

/// <summary>
/// «YULDUZLAR» — o'qituvchi tomoni (`.claude/rules/stars.md` §4). Hammasi <c>journal</c> ruxsati bilan va faqat
/// «Yulduzlar» yoqilgan guruhda (admin: «off / pilot / all»). Taxta va sozlama — guruh EGASI; o'rinbosar faqat
/// o'zi o'tgan darsga yulduz qo'yadi (bulk-attendance darvozasi bilan bir xil).
/// </summary>
public partial class TeacherPortalController
{
    public sealed record TeacherStarsGroupDto(string Id, string Name);
    public sealed record TeacherStarsHomeDto(List<TeacherStarsGroupDto> Groups);
    public sealed record SetStarRewardRequest(string StudentId, int Threshold, bool Given);

    private string? ActorName() => User.FindFirst(ClaimTypes.Name)?.Value;

    /// <summary>«Yulduzlar» yoqilgan O'Z guruhlari (ro'yxat bo'sh — bo'lim menyuda ko'rinmaydi).</summary>
    [HttpGet("stars")]
    public async Task<ActionResult<TeacherStarsHomeDto>> StarsHome()
    {
        var t = await Me();
        if (t is null) return NotFound();
        if (!t.Permissions.Contains(TeacherPermissions.Journal)) return new TeacherStarsHomeDto([]);
        var (mode, csv) = await StarsService.AccessAsync(db);
        if (!StarsRules.EnabledFor(mode, csv, t.Id)) return new TeacherStarsHomeDto([]);
        var groups = (await db.Classes.AsNoTracking().Where(g => g.TeacherId == t.Id).ToListAsync())
            .Where(g => TeacherGroupAccess.Visible(g) && !string.IsNullOrEmpty(g.CourseId)) // portal bilan bir xil: kursi yo'q guruh yo'q
            .OrderBy(g => g.Name, StringComparer.CurrentCulture)
            .Select(g => new TeacherStarsGroupDto(g.Id, g.Name)).ToList();
        return new TeacherStarsHomeDto(groups);
    }

    /// <summary>Guruh egasi + yoqilgan guruh darvozasi. Xato bo'lsa — tayyor javob.</summary>
    private async Task<(Teacher? Me, Group? Group, ActionResult? Fail)> StarsOwnedGroupAsync(string classId)
    {
        var (t, g, owns, _) = await ResolveOwnedGroup(classId);
        if (t is null) return (null, null, NotFound());
        if (!t.Permissions.Contains(TeacherPermissions.Journal)) return (t, g, Forbid());
        if (g is null || !owns) return (t, g, NotFound(new { message = "Guruh topilmadi" }));
        if (!await StarsService.EnabledForGroupAsync(db, g))
            return (t, g, BadRequest(new { message = "Bu guruhda «Yulduzlar» hali yoqilmagan" }));
        return (t, g, null);
    }

    [HttpGet("groups/{classId}/stars")]
    public async Task<ActionResult<StarsBoardDto>> StarsBoard(string classId, [FromQuery] string? period)
    {
        var (_, _, fail) = await StarsOwnedGroupAsync(classId);
        if (fail is not null) return fail;
        var (board, error) = await StarsService.BoardAsync(db, classId, period, AppClock.Today);
        return board is null ? BadRequest(new { message = error }) : board;
    }

    [HttpPut("groups/{classId}/stars/settings")]
    public async Task<IActionResult> StarsSaveSettings(string classId, StarConfigDto req)
    {
        var (_, g, fail) = await StarsOwnedGroupAsync(classId);
        if (fail is not null) return fail;
        var error = await StarsService.SaveConfigAsync(db, audit, g!, req, ActorName());
        return error is null ? NoContent() : BadRequest(new { message = error });
    }

    [HttpPut("groups/{classId}/stars/rewards")]
    public async Task<IActionResult> StarsSetReward(string classId, SetStarRewardRequest req)
    {
        var (_, g, fail) = await StarsOwnedGroupAsync(classId);
        if (fail is not null) return fail;
        var error = await StarsService.SetGivenAsync(db, audit, g!, req.StudentId, req.Threshold, req.Given,
            ActorName(), AppClock.Today);
        return error is null ? NoContent() : BadRequest(new { message = error });
    }

    public sealed record LessonStarsConfigDto(bool Enabled, int ParticipationMax);

    /// <summary>
    /// Tezkor davomat ekrani uchun: shu darsda ✓ va ★ ko'rsatilsinmi va faollik chegarasi. Egasi yoki shu SANAda
    /// o'rinbosar (yozish darvozasi bilan bir xil); boshqa holatda — shunchaki «o'chiq» (ekran oddiy davomat bo'ladi).
    /// </summary>
    [HttpGet("groups/{classId}/stars/lesson-config")]
    public async Task<ActionResult<LessonStarsConfigDto>> StarsLessonConfig(string classId, [FromQuery] string? date)
    {
        var off = new LessonStarsConfigDto(false, 0);
        var (t, g, owns, _) = await ResolveOwnedGroup(classId);
        if (t is null || g is null || !t.Permissions.Contains(TeacherPermissions.Journal)) return off;
        if (!owns && (string.IsNullOrEmpty(date) || !await SubstituteWrite(t.Id, classId, date))) return off;
        if (!await StarsService.EnabledForGroupAsync(db, g)) return off;
        var (cfg, _) = await StarsService.ConfigAsync(db, classId);
        return new LessonStarsConfigDto(true, cfg.Points.ParticipationMax);
    }

    /// <summary>
    /// Dars yulduzlari (uy vazifasi + faollik) — tezkor davomat ekranidan, davomat SAQLANGANDAN keyin.
    /// Darvoza `bulk-attendance` bilan AYNAN bir xil: egasi yoki shu SANAda o'rinbosar, jurnal siyosati, to'lov
    /// darvozasi (yashirilgan o'quvchi chetlab o'tiladi). Davomat/baho TEGILMAYDI.
    /// </summary>
    [HttpPost("journal/lesson-stars")]
    public async Task<ActionResult<SaveLessonStarsResult>> JournalLessonStars(SaveLessonStarsRequest req)
    {
        var (t, g, owns, _) = await ResolveOwnedGroup(req.ClassId);
        if (t is null) return NotFound();
        if (!t.Permissions.Contains(TeacherPermissions.Journal)) return Forbid();
        if (g is null) return NotFound(new { message = "Guruh topilmadi" });
        if (!owns && !await SubstituteWrite(t.Id, req.ClassId, req.Date)) return Forbid();
        if (!await StarsService.EnabledForGroupAsync(db, g))
            return BadRequest(new { message = "Bu guruhda «Yulduzlar» hali yoqilmagan" });
        var deny = await JournalPolicy.CheckAsync(db, req.ClassId, req.SubjectId, req.Date, 1,
            isAdmin: false, skipConducted: true);
        if (deny is not null) return BadRequest(new { message = deny });
        var items = req.Items ?? [];
        var hidden = await JournalPolicy.PaymentHiddenStudentsAsync(db, req.ClassId, items.Select(i => i.StudentId));
        if (hidden.Count > 0) req = req with { Items = items.Where(i => !hidden.Contains(i.StudentId)).ToList() };
        try
        {
            return await StarsService.SaveLessonAsync(db, req, teacher: true);
        }
        catch (InvalidOperationException ex)
        {
            return BadRequest(new { message = ex.Message });
        }
    }
}
