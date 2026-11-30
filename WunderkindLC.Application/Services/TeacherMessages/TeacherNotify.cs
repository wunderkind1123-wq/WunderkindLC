using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services;

/// <summary>
/// Ustozga OPERATIV xabar (ota-ona xabari EMAS — outbox'siz, `messaging.md` §0.5): kabinet bildirishnomasi (akkaunti
/// bo'lsa) + ustoz kartasiga ulangan, bloklanmagan Telegram chatlari (oddiy matn). Xatoni YUTADI — asosiy amal buzilmasin.
/// </summary>
public static class TeacherNotify
{
    public const string NotificationType = "teacher_message";

    public static async Task<int> SendAsync(
        IAppDbContext db, TelegramService? telegram, string teacherId, string title, string body,
        bool cabinet = true, bool telegramToo = true, string type = NotificationType, CancellationToken ct = default)
    {
        try
        {
            var t = await db.Teachers.AsNoTracking().Where(x => x.Id == teacherId && !x.IsArchived)
                .Select(x => new { x.Id, x.UserId }).FirstOrDefaultAsync(ct);
            if (t is null) return 0;
            if (cabinet && !string.IsNullOrWhiteSpace(t.UserId))
            {
                NotificationStore.Add(db, t.UserId, title, body, type);
                await db.SaveChangesAsync(ct);
            }
            if (!telegramToo || telegram is null || !telegram.IsConfigured) return 0;
            var chats = await db.TelegramRegistrations.AsNoTracking()
                .Where(r => r.TeacherId == t.Id && r.BlockedAt == null).Select(r => r.ChatId).Distinct().ToListAsync(ct);
            var sent = 0;
            foreach (var chat in chats)
                if (await telegram.SendMessageAsync(chat, body, ct: ct)) sent++;
            return sent;
        }
        catch (OperationCanceledException) { throw; }
        catch (Exception)
        {
            return 0;   // operativ xabar — ikkilamchi (chaqiruvchi o'z amalini allaqachon saqlagan)
        }
    }
}
