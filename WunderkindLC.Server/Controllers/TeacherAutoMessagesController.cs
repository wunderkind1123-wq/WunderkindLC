using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Data;

namespace WunderkindLC.Server.Controllers;

/// <summary>
/// Sozlamalar → Avtoxabarlar → «Ustozlar» (2026-11-30, egasi): ustozlarga ketadigan HAR xabarning yoqish/o'chirish,
/// vaqt/shart va matni. Katalog — <see cref="TeacherMessageCatalog"/>, qiymatlar — <see cref="OperationalMessageSetting"/>.
/// Ruxsat — ota-ona avtoxabarlari bilan bir xil (<c>messages.broadcast</c>; yozish — tahrir amali). Har o'zgarish auditda.
/// </summary>
[ApiController]
[Authorize]
[AdminPerm("messages.broadcast")]
[Route("api/admin/auto-messages/teachers")]
public class TeacherAutoMessagesController(AppDbContext db, AuditService audit) : ControllerBase
{
    public sealed record TokenDto(string Token, string Label);
    public sealed record ItemDto(
        string Key, string Section, string Title, string Channel, string When, string Who, string Condition,
        bool Enabled, List<string> Times, int TimesMax, List<int> Minutes, int MinutesMax, string MinutesLabel,
        int MinutesMin, int MinutesMaxValue, List<int> Weekdays, bool HasWeekdays, string? TemplateLabel,
        string Template, string DefaultTemplate, List<TokenDto> Tokens, DateTime? UpdatedAt, string? UpdatedByName);
    public sealed record ContextDto(bool DisciplineEnabled, bool FineEnabled, string FineMode, string DailyDeadline, int DeadlineMinutes);
    public sealed record ListDto(List<ItemDto> Items, ContextDto Context);
    public sealed record SaveRequest(bool Enabled, List<string>? Times, List<int>? Minutes, List<int>? Weekdays, string? Template);

    [HttpGet]
    public async Task<ListDto> Get()
    {
        var values = await TeacherMessageSettings.LoadAsync(db);
        var meta = await db.CenterMeta.AsNoTracking().FirstOrDefaultAsync();
        var ctx = new ContextDto(meta?.AttendanceDisciplineEnabled ?? false, meta?.AttendanceFineEnabled ?? false,
            meta?.AttendanceFineMode ?? "lesson", meta?.AttendanceDailyDeadline ?? "19:30", meta?.AttendanceDeadlineMinutes ?? 15);
        return new ListDto(TeacherMessageCatalog.All.Select(d => ToDto(values[d.Key])).ToList(), ctx);
    }

    [HttpPut("{key}")]
    public async Task<ActionResult<ItemDto>> Save(string key, SaveRequest req)
    {
        var def = TeacherMessageCatalog.Find(key);
        if (def is null) return NotFound();
        if (def.TimesMax > 0 && (req.Times ?? []).Any(t => !string.IsNullOrWhiteSpace(t) && ScheduleRules.ParseTime(t.Trim()) is null))
            return BadRequest(new { message = "Vaqt HH:MM ko'rinishida bo'lsin (masalan 18:30)" });
        var times = def.TimesMax > 0 ? TeacherMessageCatalog.ParseTimes(string.Join(",", req.Times ?? [])) : [];
        var minutes = def.MinutesMax > 0 ? (req.Minutes ?? []).Distinct().Order().ToList() : [];
        var weekdays = def.HasWeekdays ? (req.Weekdays ?? []).Distinct().Order().ToList() : [];
        var template = def.TemplateLabel is null ? "" : (req.Template ?? "").Trim();
        // Standart matn bilan bir xil — bo'sh saqlanadi (standart keyin yangilansa ham ergashadi).
        if (template == def.DefaultTemplate) template = "";
        if (TeacherMessageCatalog.Validate(def, times, minutes, weekdays, template, req.Enabled) is { } error)
            return BadRequest(new { message = error });

        var before = (await TeacherMessageSettings.LoadAsync(db))[key];
        var row = await db.OperationalMessageSettings
            .FirstOrDefaultAsync(r => r.Audience == TeacherMessageCatalog.Audience && r.Key == key);
        if (row is null)
        {
            row = new OperationalMessageSetting { Audience = TeacherMessageCatalog.Audience, Key = key };
            db.OperationalMessageSettings.Add(row);
        }
        row.Enabled = req.Enabled;
        row.Times = string.Join(",", times);
        row.Minutes = string.Join(",", minutes);
        row.Weekdays = string.Join(",", weekdays);
        row.Template = template;
        row.UpdatedAt = AppClock.Now;
        row.UpdatedByName = User.FindFirst(ClaimTypes.Name)?.Value;

        var changes = Changes(def, before, req.Enabled, times, minutes, weekdays, template);
        audit.Record("OperationalMessageSetting", $"teachers:{key}", "update",
            $"Ustozlarga avtoxabar «{def.Title}»: " + (changes.Count == 0 ? "o'zgarishsiz saqlandi" : string.Join("; ", changes)));
        await db.SaveChangesAsync();
        return ToDto((await TeacherMessageSettings.LoadAsync(db))[key]);
    }

    private static List<string> Changes(TeacherMessageCatalog.Def d, TeacherMessageSettings.Value b, bool enabled,
        List<string> times, List<int> minutes, List<int> weekdays, string template)
    {
        var list = new List<string>();
        if (b.Enabled != enabled) list.Add(enabled ? "yoqildi" : "o'chirildi");
        if (d.TimesMax > 0 && string.Join(",", b.Times) != string.Join(",", times))
            list.Add($"vaqt: {Show(b.Times)} → {Show(times)}");
        if (d.MinutesMax > 0 && string.Join(",", b.Minutes) != string.Join(",", minutes))
            list.Add($"daqiqalar: {Show(b.Minutes)} → {Show(minutes)}");
        if (d.HasWeekdays && string.Join(",", b.Weekdays) != string.Join(",", weekdays))
            list.Add($"hafta kunlari: {Show(b.Weekdays.Select(DayName))} → {Show(weekdays.Select(DayName))}");
        if (d.TemplateLabel is not null && (b.Template ?? "") != template)
            list.Add(template.Length == 0 ? "matn standartga qaytarildi" : "matn o'zgartirildi");
        return list;
    }

    private static string Show<T>(IEnumerable<T> v) => v.Any() ? string.Join(", ", v) : "—";
    private static string DayName(int d) => d switch { 1 => "Du", 2 => "Se", 3 => "Ch", 4 => "Pa", 5 => "Ju", 6 => "Sh", 7 => "Ya", _ => d.ToString() };

    private static ItemDto ToDto(TeacherMessageSettings.Value v)
    {
        var d = v.Def;
        return new ItemDto(d.Key, d.Section, d.Title, d.Channel, d.When, d.Who, d.Condition, v.Enabled, v.Times, d.TimesMax,
            v.Minutes, d.MinutesMax, d.MinutesLabel, d.MinutesMin, d.MinutesMaxValue, v.Weekdays, d.HasWeekdays, d.TemplateLabel,
            v.Template, d.DefaultTemplate, d.Tokens.Select(t => new TokenDto(t.Key, t.Label)).ToList(), v.UpdatedAt, v.UpdatedByName);
    }
}
