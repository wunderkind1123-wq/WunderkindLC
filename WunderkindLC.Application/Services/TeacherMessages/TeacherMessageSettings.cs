using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Abstractions;
using WunderkindLC.Domain;

namespace WunderkindLC.Application.Services;

/// <summary>
/// Ustoz xabarlari sozlamalarini o'qish (<see cref="TeacherMessageCatalog"/> + <see cref="OperationalMessageSetting"/>).
/// <para>⚠️ Qator BO'LMASA standart ESKI sozlamalardan olinadi — ko'chirishdan oldingi xatti-harakat saqlansin:
/// davomat eslatmasi ← «Davomat intizomi» (yoqilgan + eslatma daqiqalari), topshiriq ro'yxatlari/eslatmalari ← «Topshiriqlar
/// → Sozlamalar» (o'sha paytdagi qiymat). Startupda <see cref="EnsureRowsAsync"/> yo'q qatorlarni SHU qiymatlar bilan yozib
/// qo'yadi — keyin eski joydagi o'zgarish ustozlarga ta'sir qilmaydi (sozlama endi faqat shu bo'limda).</para>
/// </summary>
public static class TeacherMessageSettings
{
    public sealed record Value(
        TeacherMessageCatalog.Def Def, bool Enabled, List<string> Times, List<int> Minutes, List<int> Weekdays,
        string Template, bool Saved, DateTime? UpdatedAt, string? UpdatedByName)
    {
        public string Render(IReadOnlyDictionary<string, string> values) => TeacherMessageCatalog.Render(Def, Template, values);
    }

    public static async Task<Dictionary<string, Value>> LoadAsync(IAppDbContext db, CancellationToken ct = default)
    {
        var rows = await db.OperationalMessageSettings.AsNoTracking()
            .Where(r => r.Audience == TeacherMessageCatalog.Audience).ToListAsync(ct);
        var byKey = rows.GroupBy(r => r.Key).ToDictionary(g => g.Key, g => g.First(), StringComparer.Ordinal);
        CenterMeta? meta = null;
        HrSettings? hr = null;
        var needLegacy = TeacherMessageCatalog.All.Any(d => !byKey.ContainsKey(d.Key));
        if (needLegacy)
        {
            meta = await db.CenterMeta.AsNoTracking().FirstOrDefaultAsync(ct);
            hr = await db.HrSettings.AsNoTracking().FirstOrDefaultAsync(ct);
        }
        var result = new Dictionary<string, Value>(StringComparer.Ordinal);
        foreach (var d in TeacherMessageCatalog.All)
            result[d.Key] = byKey.TryGetValue(d.Key, out var r) ? FromRow(d, r) : Default(d, meta, hr);
        return result;
    }

    public static async Task<Value> GetAsync(IAppDbContext db, string key, CancellationToken ct = default) =>
        (await LoadAsync(db, ct))[key];

    private static Value FromRow(TeacherMessageCatalog.Def d, OperationalMessageSetting r) => new(
        d, r.Enabled, TeacherMessageCatalog.ParseTimes(r.Times), TeacherMessageCatalog.ParseInts(r.Minutes),
        TeacherMessageCatalog.ParseInts(r.Weekdays), r.Template ?? "", true, r.UpdatedAt, r.UpdatedByName);

    /// <summary>Qatorsiz holat — eski sozlamalardan (bo'lmasa katalog standarti).</summary>
    public static Value Default(TeacherMessageCatalog.Def d, CenterMeta? meta, HrSettings? hr)
    {
        var enabled = d.DefaultEnabled;
        var times = TeacherMessageCatalog.ParseTimes(d.DefaultTimes);
        var minutes = TeacherMessageCatalog.ParseInts(d.DefaultMinutes);
        static string Hm(TimeOnly t) => t.ToString("HH:mm");
        switch (d.Key)
        {
            case TeacherMessageCatalog.AttendanceReminder when meta is not null:
                var legacy = AttendanceSettingsRules.ParseReminders(meta.AttendanceReminderMinutes);
                enabled = meta.AttendanceDisciplineEnabled && legacy.Count > 0;
                if (legacy.Count > 0) minutes = legacy.Distinct().Order().ToList();
                break;
            case TeacherMessageCatalog.TasksMorning when hr is not null:
                enabled = hr.MorningListEnabled;
                times = [Hm(hr.MorningTime)];
                break;
            case TeacherMessageCatalog.TasksAfternoon when hr is not null:
                enabled = hr.AfternoonListEnabled;
                times = [Hm(hr.AfternoonTime)];
                break;
            case TeacherMessageCatalog.TasksReminder when hr is not null:
                enabled = hr.ReminderEnabled && hr.ReminderOffsets.Length > 0;
                if (hr.ReminderOffsets.Length > 0) minutes = hr.ReminderOffsets.Select(o => (int)o).Distinct().Order().ToList();
                break;
            case TeacherMessageCatalog.TasksDue when hr is not null:
                enabled = hr.ReminderEnabled;
                break;
        }
        return new Value(d, enabled, times, minutes, TeacherMessageCatalog.ParseInts(d.DefaultWeekdays), "", false, null, null);
    }

    /// <summary>Startup: katalogdagi har xabar uchun qator (yo'q bo'lsa — eski sozlamalardan). Qaytaradi: nechta qo'shildi.</summary>
    public static async Task<int> EnsureRowsAsync(IAppDbContext db, CancellationToken ct = default)
    {
        var values = await LoadAsync(db, ct);
        var added = 0;
        foreach (var v in values.Values.Where(v => !v.Saved))
        {
            db.OperationalMessageSettings.Add(ToRow(v.Def.Key, v.Enabled, v.Times, v.Minutes, v.Weekdays, "", AppClock.Now, "Tizim"));
            added++;
        }
        if (added > 0) await db.SaveChangesAsync(ct);
        return added;
    }

    public static OperationalMessageSetting ToRow(string key, bool enabled, IEnumerable<string> times, IEnumerable<int> minutes,
        IEnumerable<int> weekdays, string template, DateTime now, string? by) => new()
    {
        Audience = TeacherMessageCatalog.Audience,
        Key = key,
        Enabled = enabled,
        Times = string.Join(",", times),
        Minutes = string.Join(",", minutes),
        Weekdays = string.Join(",", weekdays),
        Template = template,
        UpdatedAt = now,
        UpdatedByName = by,
    };
}
