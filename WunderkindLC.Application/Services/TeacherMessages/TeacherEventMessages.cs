using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services;

/// <summary>
/// Hodisaga javoban ustozga ketadigan xabarlar (2026-11-30, Avtoxabarlar → Ustozlar): guruhga yangi o'quvchi,
/// support broni / bekor qilinishi. Sozlama o'chiq bo'lsa — hech narsa. Xato YUTILADI (asosiy amal saqlangan).
/// </summary>
public static class TeacherEventMessages
{
    /// <summary>O'quvchi guruhga qo'shildi → guruh ustoziga (kabinet + Telegram).</summary>
    public static async Task StudentAddedAsync(IAppDbContext db, TelegramService? telegram, Student s, Group group,
        CancellationToken ct = default)
    {
        try
        {
            if (s.IsArchived || string.IsNullOrEmpty(group.TeacherId)) return;
            var v = await TeacherMessageSettings.GetAsync(db, TeacherMessageCatalog.StudentAdded, ct);
            if (!v.Enabled) return;
            var fish = await db.Teachers.AsNoTracking().Where(t => t.Id == group.TeacherId).Select(t => t.FullName).FirstOrDefaultAsync(ct) ?? "";
            var body = v.Render(new Dictionary<string, string>
            {
                ["{fish}"] = fish, ["{oquvchi}"] = s.FullName, ["{guruh}"] = group.Name,
            });
            await TeacherNotify.SendAsync(db, telegram, group.TeacherId, "Guruhga yangi o'quvchi", body, ct: ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { /* ikkilamchi xabar */ }
    }

    /// <summary>Support darsi bron qilindi / bekor qilindi → slot ustoziga (faqat kabinet, avvalgidek).</summary>
    public static async Task SupportAsync(IAppDbContext db, string? teacherId, bool booked, string studentName, string when,
        CancellationToken ct = default)
    {
        try
        {
            if (string.IsNullOrEmpty(teacherId)) return;
            var v = await TeacherMessageSettings.GetAsync(db,
                booked ? TeacherMessageCatalog.SupportBooked : TeacherMessageCatalog.SupportCancelled, ct);
            if (!v.Enabled) return;
            var body = v.Render(new Dictionary<string, string> { ["{oquvchi}"] = studentName, ["{vaqt}"] = when });
            await TeacherNotify.SendAsync(db, null, teacherId,
                booked ? "Yangi support bron" : "Support bron bekor qilindi", body, telegramToo: false, type: "support", ct: ct);
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception) { /* ikkilamchi xabar */ }
    }
}
