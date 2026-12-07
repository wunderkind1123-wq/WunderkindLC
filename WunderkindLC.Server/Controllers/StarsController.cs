using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Application.Services.Stars;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Data;

namespace WunderkindLC.Server.Controllers;

/// <summary>
/// «YULDUZLAR» — admin tomoni (`.claude/rules/stars.md` §5): Hisobotlar → «Yulduzlar». Ruxsat — reyting bilan bir
/// xil <c>classes.rating</c>, O'QISH ham (javobda o'quvchilar va ballari). Admin guruh sozlamasini ham, «berildi»
/// belgisini ham o'zgartira oladi; «Kimlar uchun yoqilgan» (off / pilot / all) — faqat shu yerda.
/// </summary>
[ApiController]
[Authorize]
[AdminPerm("classes.rating", ReadRequiresPerm = true)]
[Route("api/admin/stars")]
public class StarsController(AppDbContext db, AuditService audit) : ControllerBase
{
    public sealed record SetStarRewardRequest(string StudentId, int Threshold, bool Given);

    private string? ActorName() => User.FindFirst(ClaimTypes.Name)?.Value;

    [HttpGet("overview")]
    public async Task<ActionResult<StarsOverviewDto>> Overview([FromQuery] string? month)
    {
        var r = await StarsService.OverviewAsync(db, month, AppClock.Today);
        return r is null ? BadRequest(new { message = "Oy noto'g'ri" }) : r;
    }

    [HttpGet("groups/{groupId}")]
    public async Task<ActionResult<StarsBoardDto>> Board(string groupId, [FromQuery] string? period)
    {
        var (board, error) = await StarsService.BoardAsync(db, groupId, period, AppClock.Today);
        if (board is null) return error == "Guruh topilmadi" ? NotFound(new { message = error }) : BadRequest(new { message = error });
        return board;
    }

    [HttpPut("groups/{groupId}/settings")]
    public async Task<IActionResult> SaveSettings(string groupId, StarConfigDto req)
    {
        var g = await db.Classes.FindAsync(groupId);
        if (g is null) return NotFound(new { message = "Guruh topilmadi" });
        var error = await StarsService.SaveConfigAsync(db, audit, g, req, ActorName());
        return error is null ? NoContent() : BadRequest(new { message = error });
    }

    [HttpPut("groups/{groupId}/rewards")]
    public async Task<IActionResult> SetReward(string groupId, SetStarRewardRequest req)
    {
        var g = await db.Classes.FindAsync(groupId);
        if (g is null) return NotFound(new { message = "Guruh topilmadi" });
        var error = await StarsService.SetGivenAsync(db, audit, g, req.StudentId, req.Threshold, req.Given,
            ActorName(), AppClock.Today);
        return error is null ? NoContent() : BadRequest(new { message = error });
    }

    [HttpGet("access")]
    public async Task<ActionResult<StarsAccessDto>> GetAccess()
    {
        var (mode, csv) = await StarsService.AccessAsync(db);
        return new StarsAccessDto(mode, StarsRules.ParseIds(csv).ToList());
    }

    /// <summary>«Kimlar uchun yoqilgan». Sinov rejimida ro'yxatdagi id'lar haqiqiy (arxivlanmagan) ustoz bo'lishi shart.</summary>
    [HttpPut("access")]
    public async Task<IActionResult> SetAccess(StarsAccessDto req)
    {
        if (!StarsRules.IsValidMode(req.Mode)) return BadRequest(new { message = "Rejim noto'g'ri" });
        var ids = (req.PilotTeacherIds ?? []).Where(x => !string.IsNullOrWhiteSpace(x)).Distinct().ToList();
        if (ids.Count > 100) return BadRequest(new { message = "Sinovda ko'pi bilan 100 ta ustoz" });
        var teachers = await db.Teachers.AsNoTracking().Where(t => ids.Contains(t.Id))
            .Select(t => new { t.Id, t.FullName }).ToListAsync();
        if (teachers.Count != ids.Count) return BadRequest(new { message = "Ustoz topilmadi" });

        var meta = await db.CenterMeta.FirstOrDefaultAsync();
        if (meta is null) return BadRequest(new { message = "Markaz sozlamasi topilmadi" });
        var beforeMode = meta.StarsMode;
        var beforeIds = StarsRules.ParseIds(meta.StarsPilotTeacherIds);
        meta.StarsMode = req.Mode;
        meta.StarsPilotTeacherIds = string.Join(",", ids);
        string Label(string m) => m switch { StarsRules.ModeAll => "hamma ustozlar", StarsRules.ModePilot => "sinov", _ => "o'chiq" };
        var added = teachers.Where(t => !beforeIds.Contains(t.Id)).Select(t => t.FullName).ToList();
        var removedIds = beforeIds.Where(id => !ids.Contains(id)).ToList();
        var removed = await db.Teachers.AsNoTracking().Where(t => removedIds.Contains(t.Id)).Select(t => t.FullName).ToListAsync();
        var parts = new List<string>();
        if (beforeMode != req.Mode) parts.Add($"rejim: {Label(beforeMode)} → {Label(req.Mode)}");
        if (added.Count > 0) parts.Add("sinovga qo'shildi: " + string.Join(", ", added));
        if (removed.Count > 0) parts.Add("sinovdan olindi: " + string.Join(", ", removed));
        if (parts.Count > 0)
            audit.Record("CenterMeta", "stars", "update", "«Yulduzlar» kimlar uchun yoqilgani o'zgardi — " + string.Join("; ", parts) + ".");
        await db.SaveChangesAsync();
        return NoContent();
    }
}
