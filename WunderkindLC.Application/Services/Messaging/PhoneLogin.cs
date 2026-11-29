using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services.Messaging;

/// <summary>
/// PASSWORDLESS SIGN-IN BY PHONE (2026-11-29, owner). The bot accepts the user's OWN contact only; the number then
/// decides which accounts the chat may open — computed LIVE from the current data, never stored. Rules:
/// <c>.claude/rules/auth-sessions.md</c> §7. Tests: <c>PhoneLoginTests</c>.
///
/// <list type="bullet">
/// <item>student — any of the four numbers, not archived, login not blocked, a live membership that is
/// <c>active</c> or <c>trial</c> (frozen and group-less students are refused);</item>
/// <item>teacher — not archived, not blocked;</item>
/// <item>staff and admin;</item>
/// <item>⚠️ superadmin — NEVER (password only).</item>
/// </list>
/// Leads come in a later phase.
/// </summary>
public static class PhoneLogin
{
    public const string KindStudent = "student";
    public const string KindTeacher = "teacher";
    public const string KindStaff = "staff";

    /// <summary>One account the number opens. <c>UserId</c> is null when the student/teacher has no login account yet
    /// (the sign-in endpoint creates it).</summary>
    public sealed record Account(string Kind, string Id, string? UserId, string Name)
    {
        /// <summary>What the Mini App sends back when several accounts match.</summary>
        public string Key => $"{Kind}:{Id}";
    }

    /// <summary>
    /// The full Uzbek number as digits (<c>998XXXXXXXXX</c>), or "" when it is not one. ⚠️ The WHOLE number is
    /// compared: <see cref="PhoneUtil.Key"/> (last 9 digits) would let a foreign number with the same tail sign in.
    /// </summary>
    public static string Full(string? phone)
    {
        var d = PhoneUtil.DigitsOnly(phone);
        if (d.Length == 9) d = "998" + d;
        return d.Length == 12 && d.StartsWith("998", StringComparison.Ordinal) ? d : "";
    }

    /// <summary>The number of a contact Telegram delivered. Telegram always sends the country code, so a short
    /// number is NOT completed with 998 here.</summary>
    public static string FromContact(string? phone)
    {
        var d = PhoneUtil.DigitsOnly(phone);
        return d.Length == 12 ? Full(d) : "";
    }

    public static async Task<List<Account>> FindAsync(IAppDbContext db, string phone, CancellationToken ct = default)
    {
        var full = Full(phone);
        var result = new List<Account>();
        if (full.Length == 0) return result;

        // Numbers are compared in memory: legacy rows are not all stored in one format.
        var students = (await db.Students.AsNoTracking().Where(s => !s.IsArchived && !s.LoginBlocked).ToListAsync(ct))
            .Where(s => new[] { s.Phone, s.ParentPhone, s.FatherPhone, s.MotherPhone }.Any(p => Full(p) == full))
            .ToList();
        if (students.Count > 0)
        {
            var ids = students.Select(s => s.Id).ToList();
            var live = (await db.StudentGroups.AsNoTracking()
                    .Where(sg => ids.Contains(sg.StudentId) && sg.IsActive && (sg.Status == "active" || sg.Status == "trial"))
                    .Join(db.Classes.Where(g => !g.IsArchived), sg => sg.GroupId, g => g.Id, (sg, _) => sg.StudentId)
                    .ToListAsync(ct))
                .ToHashSet();
            result.AddRange(students.Where(s => live.Contains(s.Id)).OrderBy(s => s.FullName)
                .Select(s => new Account(KindStudent, s.Id, s.UserId, s.FullName)));
        }

        var teachers = (await db.Teachers.AsNoTracking().Where(t => !t.IsArchived && !t.IsBlocked).ToListAsync(ct))
            .Where(t => Full(t.Phone) == full);
        result.AddRange(teachers.Select(t => new Account(KindTeacher, t.Id, t.UserId, t.FullName)));

        var staff = (await db.Users.AsNoTracking()
                .Where(u => u.Role == Roles.Staff || u.Role == Roles.Admin).ToListAsync(ct))
            .Where(u => Full(u.Phone) == full);
        result.AddRange(staff.Select(u => new Account(KindStaff, u.Id, u.Id, u.FullName)));
        return result;
    }

    /// <summary>The accounts of a chat that verified its number, or empty.</summary>
    public static async Task<List<Account>> ForChatAsync(IAppDbContext db, long chatId, CancellationToken ct = default)
    {
        var row = await db.TelegramPhoneLogins.AsNoTracking().FirstOrDefaultAsync(p => p.ChatId == chatId, ct);
        return row is null ? new List<Account>() : await FindAsync(db, row.Phone, ct);
    }

    /// <summary>
    /// Remembers the verified number of a chat and links the chat to every account it opens (bot messages and one-time
    /// codes work at once). A number belongs to ONE chat: an earlier chat with the same number loses passwordless
    /// sign-in. Null = the number opens nothing (nothing is stored). Does NOT save.
    /// </summary>
    public static async Task<TelegramMiniAppLink.Outcome?> RegisterAsync(
        IAppDbContext db, long chatId, string phone, string senderName, CancellationToken ct = default)
    {
        var full = Full(phone);
        var accounts = await FindAsync(db, full, ct);
        var rows = await db.TelegramPhoneLogins.Where(p => p.ChatId == chatId || p.Phone == full).ToListAsync(ct);
        var mine = rows.FirstOrDefault(p => p.ChatId == chatId);
        if (accounts.Count == 0)
        {
            // The chat now shows a number that opens nothing: an older verification of this chat must not survive it.
            if (mine is not null) db.TelegramPhoneLogins.Remove(mine);
            return null;
        }

        db.TelegramPhoneLogins.RemoveRange(rows.Where(p => p.ChatId != chatId));
        if (mine is null) db.TelegramPhoneLogins.Add(new TelegramPhoneLogin { ChatId = chatId, Phone = full, VerifiedAt = AppClock.Now });
        else { mine.Phone = full; mine.VerifiedAt = AppClock.Now; }

        var studentIds = accounts.Where(a => a.Kind == KindStudent).Select(a => a.Id).ToList();
        var students = await db.Students.Where(s => studentIds.Contains(s.Id)).ToListAsync(ct);
        var newLinks = students.Count == 0
            ? new List<TelegramRegistration>()
            : await TelegramRegistrar.UpsertStudentLinksAsync(db, chatId, full, senderName, students, ct);

        var teacherIds = accounts.Where(a => a.Kind == KindTeacher).Select(a => a.Id).ToList();
        var teachers = await db.Teachers.Where(t => teacherIds.Contains(t.Id)).ToListAsync(ct);
        var newTeachers = new List<Teacher>();
        foreach (var t in teachers)
            if (await TelegramMiniAppLink.AttachNonStudentAsync(db, chatId, senderName, full, t.Id, null, ct))
                newTeachers.Add(t);

        var staffId = accounts.FirstOrDefault(a => a.Kind == KindStaff)?.Id;
        var staff = staffId is null ? null : await db.Users.FirstOrDefaultAsync(u => u.Id == staffId, ct);
        var newStaff = staff is not null
            && await TelegramMiniAppLink.AttachNonStudentAsync(db, chatId, senderName, full, null, staff.Id, ct);

        return new TelegramMiniAppLink.Outcome(students, newLinks, teachers, newTeachers, staff, newStaff);
    }

    /// <summary>
    /// A teacher's or staff member's number changed: the chats that verified the OLD number stop receiving their
    /// messages and codes. (Students: <see cref="TelegramLinks.PruneStaleAsync"/>.) The caller also ends the account's
    /// sessions. Does NOT save.
    /// </summary>
    public static async Task DetachOldNumberAsync(
        IAppDbContext db, string oldPhone, string? teacherId, string? userId, CancellationToken ct = default)
    {
        var old = Full(oldPhone);
        if (old.Length == 0) return;
        var rows = await db.TelegramRegistrations
            .Where(r => r.StudentId == "" && ((teacherId != null && r.TeacherId == teacherId) || (userId != null && r.UserId == userId)))
            .ToListAsync(ct);
        foreach (var r in rows.Where(r => Full(r.Phone) == old))
        {
            if (teacherId != null && r.TeacherId == teacherId) r.TeacherId = null;
            if (userId != null && r.UserId == userId) r.UserId = null;
            if (string.IsNullOrEmpty(r.TeacherId) && string.IsNullOrEmpty(r.UserId)) db.TelegramRegistrations.Remove(r);
        }
    }
}
