using Microsoft.AspNetCore.Mvc;
using WunderkindLC.Application.Services.Stars;
using WunderkindLC.Domain;

namespace WunderkindLC.Server.Controllers;

/// <summary>Kabinet «Yulduzlar» (`.claude/rules/stars.md` §6): o'quvchi — o'zi; ota-ona — o'z farzandi
/// (<c>TargetAsync</c>); admin — <c>?studentId=</c>. Faqat «Yulduzlar» yoqilgan guruhlar; begona o'quvchilar faqat
/// ism, o'rin, ball bilan (id YO'Q).</summary>
public partial class StudentPortalController
{
    [HttpGet("stars")]
    public async Task<ActionResult<StudentStarsDto>> Stars([FromQuery] string? studentId, [FromQuery] string? period)
    {
        if (User.IsInRole("admin") && string.IsNullOrWhiteSpace(studentId)) return NeedStudentId();
        var s = await TargetAsync(studentId);
        if (s is null) return NotFound();
        if (period is not null && StarsService.ResolvePeriod(period, AppClock.Today) is null)
            return BadRequest(new { message = "Davr noto'g'ri" });
        return await StarsService.StudentAsync(db, s.Id, period, AppClock.Today);
    }
}
