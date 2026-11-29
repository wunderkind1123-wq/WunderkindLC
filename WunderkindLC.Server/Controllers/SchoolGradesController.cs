using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Data;

namespace WunderkindLC.Server.Controllers;

public record SchoolGradeOptionDto(string Id, int Code, string Name, int Order);
public record SchoolGradeOptionInput(string? Name);

/// <summary>
/// Sinf ro'yxatiga markaz qo'shgan toifalar («Sabablar» sahifasi). 1..11 va «Maktabni bitirgan» o'zgarmas —
/// ular har yili oshadi va sinf narxiga ta'sir qiladi. O'qish: xodim va o'qituvchi (forma tanlagichlari).
/// </summary>
[ApiController]
[Authorize]
[Route("api/admin/school-grades")]
public class SchoolGradesController(AppDbContext db, AuditService audit) : ControllerBase
{
    private const string AuditEntity = "SchoolGradeOption";
    private const int MaxName = 40;

    [HttpGet]
    [Authorize(Roles = "admin,superadmin,staff,teacher")]
    public async Task<ActionResult<IEnumerable<SchoolGradeOptionDto>>> GetAll() =>
        await db.SchoolGradeOptions.AsNoTracking()
            .OrderBy(o => o.Order).ThenBy(o => o.Code)
            .Select(o => new SchoolGradeOptionDto(o.Id, o.Code, o.Name, o.Order))
            .ToListAsync();

    [HttpPost]
    [AdminPerm("settings.reasons")]
    public async Task<ActionResult<SchoolGradeOptionDto>> Create(SchoolGradeOptionInput p)
    {
        var (name, error) = await CheckAsync(p.Name, null);
        if (error is not null) return BadRequest(new { message = error });

        // Kod qayta ishlatilmasin: o'quvchi/lidda qolgan kattaroq kod ham hisobga olinadi.
        var last = new[]
        {
            await db.SchoolGradeOptions.MaxAsync(o => (int?)o.Code) ?? 0,
            await db.Students.MaxAsync(s => s.SchoolGrade) ?? 0,
            await db.Leads.IgnoreQueryFilters().MaxAsync(l => l.SchoolGrade) ?? 0,
            SchoolGrades.CustomMin - 1,
        }.Max();
        var option = new SchoolGradeOption
        {
            Code = last + 1,
            Name = name,
            Order = (await db.SchoolGradeOptions.MaxAsync(o => (int?)o.Order) ?? -1) + 1,
        };
        db.SchoolGradeOptions.Add(option);
        audit.Record(AuditEntity, option.Id, "create", $"Sinf toifasi qo'shildi: «{option.Name}»");
        await db.SaveChangesAsync();
        return new SchoolGradeOptionDto(option.Id, option.Code, option.Name, option.Order);
    }

    [HttpPut("{id}")]
    [AdminPerm("settings.reasons")]
    public async Task<IActionResult> Update(string id, SchoolGradeOptionInput p)
    {
        var option = await db.SchoolGradeOptions.FindAsync(id);
        if (option is null) return NotFound();
        var (name, error) = await CheckAsync(p.Name, id);
        if (error is not null) return BadRequest(new { message = error });
        if (option.Name != name)
        {
            audit.Record(AuditEntity, option.Id, "update", $"Sinf toifasi qayta nomlandi: «{option.Name}» → «{name}»");
            option.Name = name;
            await db.SaveChangesAsync();
        }
        return NoContent();
    }

    [HttpDelete("{id}")]
    [AdminPerm("settings.reasons")]
    public async Task<IActionResult> Delete(string id)
    {
        var option = await db.SchoolGradeOptions.FindAsync(id);
        if (option is null) return NotFound();
        var students = await db.Students.CountAsync(s => s.SchoolGrade == option.Code);
        var leads = await db.Leads.IgnoreQueryFilters().CountAsync(l => l.SchoolGrade == option.Code);
        if (students + leads > 0)
            return BadRequest(new { message = $"Bu toifa {students} ta o'quvchi va {leads} ta lidda belgilangan — avval ularni o'zgartiring" });
        db.SchoolGradeOptions.Remove(option);
        audit.Record(AuditEntity, option.Id, "delete", $"Sinf toifasi o'chirildi: «{option.Name}»");
        await db.SaveChangesAsync();
        return NoContent();
    }

    private async Task<(string Name, string? Error)> CheckAsync(string? raw, string? id)
    {
        var name = (raw ?? "").Trim();
        if (name.Length == 0) return (name, "Nomini kiriting");
        if (name.Length > MaxName) return (name, $"Nom {MaxName} belgidan oshmasin");
        var lower = name.ToLower();
        if (await db.SchoolGradeOptions.AnyAsync(o => o.Name.ToLower() == lower && o.Id != id))
            return (name, "Bunday toifa allaqachon bor");
        return (name, null);
    }
}
