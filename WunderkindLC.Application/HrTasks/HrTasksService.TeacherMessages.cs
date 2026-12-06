using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.HrTasks;

/// <summary>
/// LC (2026-11-30, egasi): USTOZLARNING topshiriq xabarlari — o'z sozlamalari bilan (Sozlamalar → Avtoxabarlar →
/// «Ustozlar», <see cref="TeacherMessageSettings"/>). «Topshiriqlar → Sozlamalar»dagi ro'yxat/eslatma kalitlari endi
/// faqat XODIMLARga (o'qituvchi bo'lmagan HR xodimlari) tegishli. Ustoz = akkaunt roli <see cref="Roles.Teacher"/>.
/// </summary>
public sealed partial class HrTasksService
{
    /// <summary>Qaysi oqim: xodimlar (eski HR sozlamalari) yoki ustozlar (ustoz xabarlari sozlamalari).</summary>
    public enum Audience { Staff, Teachers }

    private Task<Dictionary<string, TeacherMessageSettings.Value>> TeacherMessagesAsync(CancellationToken ct) =>
        TeacherMessageSettings.LoadAsync(db, ct);

    private static bool InAudience(Audience audience, string? role) =>
        audience == Audience.Teachers ? role == Roles.Teacher : role != Roles.Teacher;

    /// <summary>Ustoz o'zi yozgan sarlavha (HTML, qalin) yoki null — tizimning standart sarlavhasi.</summary>
    private static string? TeacherHeading(TeacherMessageSettings.Value v, IReadOnlyDictionary<string, string>? tokens = null) =>
        string.IsNullOrWhiteSpace(v.Template)
            ? null
            : "<b>" + HrTasksTexts.Escape(v.Render(tokens ?? new Dictionary<string, string>())) + "</b>";

    /// <summary>
    /// Bitta oluvchiga hodisa xabari (yangi/qaytarilgan topshiriq): ustoz bo'lsa — o'z kaliti o'chiq bo'lsa yuborilmaydi
    /// (<c>Allowed = false</c>), sarlavhasi — ustozniki. Xodimga — har doim, standart sarlavha.
    /// </summary>
    private async Task<(bool Allowed, string? Heading)> TeacherGateAsync(string userId, string key, CancellationToken ct)
    {
        var role = await db.Users.AsNoTracking().Where(u => u.Id == userId).Select(u => u.Role).FirstOrDefaultAsync(ct);
        if (role != Roles.Teacher) return (true, null);
        var v = (await TeacherMessagesAsync(ct))[key];
        return (v.Enabled, TeacherHeading(v));
    }
}
