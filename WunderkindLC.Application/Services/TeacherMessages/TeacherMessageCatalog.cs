using System.Globalization;
using System.Text.RegularExpressions;

namespace WunderkindLC.Application.Services;

/// <summary>
/// USTOZLARGA AVTOXABARLAR KATALOGI (2026-11-30, egasi) — Sozlamalar → Avtoxabarlar → «Ustozlar». Har xabar: kaliti,
/// bo'limi, nomi, qachon/kimga/shart tavsifi, qaysi maydonlar tahrirlanadi (vaqtlar, daqiqalar, hafta kunlari, matn),
/// standartlari va matn tokenlari. Qiymatlar — <see cref="Domain.OperationalMessageSetting"/> qatorida
/// (<see cref="TeacherMessageSettings"/>). Yangi xabar qo'shsangiz — shu yerga, servisga va `settings.md` §6 ga.
/// </summary>
public static class TeacherMessageCatalog
{
    public const string Audience = "teachers";

    // ---- kalitlar ----
    public const string AttendanceReminder = "attendance_reminder";
    public const string AttendanceEvening = "attendance_evening";
    public const string AttendanceFine = "attendance_fine";
    public const string TaskNew = "task_new";
    public const string TaskReturned = "task_returned";
    public const string TasksMorning = "tasks_morning";
    public const string TasksAfternoon = "tasks_afternoon";
    public const string TasksReminder = "tasks_reminder";
    public const string TasksDue = "tasks_due";
    public const string StudentAdded = "student_added";
    public const string DebtorsList = "debtors_list";
    public const string SupportBooked = "support_booked";
    public const string SupportCancelled = "support_cancelled";

    public const int MaxTemplate = 1000;

    public sealed record Token(string Key, string Label);

    /// <param name="TimesMax">0 — vaqt maydoni yo'q.</param>
    /// <param name="MinutesMax">0 — daqiqa maydoni yo'q.</param>
    /// <param name="TemplateLabel">null — matn tahrirlanmaydi; "Sarlavha" — ro'yxat ustidagi qator (ro'yxat o'zi qo'shiladi).</param>
    public sealed record Def(
        string Key, string Section, string Title, string Channel, string When, string Who, string Condition,
        bool DefaultEnabled, int TimesMax, string DefaultTimes, int MinutesMax, string MinutesLabel, int MinutesMin,
        int MinutesMaxValue, string DefaultMinutes, bool HasWeekdays, string DefaultWeekdays,
        string? TemplateLabel, string DefaultTemplate, IReadOnlyList<Token> Tokens);

    public const string SectionAttendance = "Davomat";
    public const string SectionTasks = "Topshiriqlar";
    public const string SectionStudents = "O'quvchilar";
    public const string SectionSupport = "Support darslari";

    private const string TgCabinet = "Telegram + kabinet";
    private const string Tg = "Telegram";
    private const string Cabinet = "Kabinet (bildirishnoma)";

    private static readonly Token Fish = new("{fish}", "Ustoz F.I.Sh");
    private static readonly Token Guruh = new("{guruh}", "Guruh nomi");
    private static readonly Token Kurs = new("{kurs}", "Kurs nomi");
    private static readonly Token DarsVaqti = new("{dars_vaqti}", "Dars boshlanish vaqti");
    private static readonly Token Guruhlar = new("{guruhlar}", "Guruhlar ro'yxati");
    private static readonly Token Sana = new("{sana}", "Sana");
    private static readonly Token Muddat = new("{muddat}", "Davomat muddati (soat)");
    private static readonly Token Summa = new("{summa}", "Jarima summasi");
    private static readonly Token Soni = new("{soni}", "Topshiriqlar soni");
    private static readonly Token Qoldi = new("{qoldi}", "Qolgan vaqt (masalan «30 daqiqa»)");
    private static readonly Token Oquvchi = new("{oquvchi}", "O'quvchi F.I.Sh");
    private static readonly Token Vaqt = new("{vaqt}", "Support darsi vaqti");

    public static readonly IReadOnlyList<Def> All =
    [
        // ---------------- Davomat ----------------
        new(AttendanceReminder, SectionAttendance, "Davomat eslatmasi (dars boshlangach)", TgCabinet,
            "Dars boshlangandan keyin belgilangan daqiqalarda (ko'pi bilan 3 marta)",
            "Shu kuni darsni o'tadigan ustoz (o'rinbosar bo'lsa — o'rinbosar)",
            "Davomat hali kiritilmagan bo'lsa. «Davomat intizomi»da har dars uchun jarima yoqilgan bo'lsa, oxiriga «… gacha olinmasa … jarima» qatori qo'shiladi",
            false, 0, "", 3, "Dars boshlangach, daqiqa", 1, 180, "15", false, "",
            "Matn", "⏰ {guruh} ({kurs}) — dars {dars_vaqti} da boshlandi. Davomatni kiriting.",
            [Fish, Guruh, Kurs, DarsVaqti]),
        new(AttendanceEvening, SectionAttendance, "Kechki davomat eslatmasi", TgCabinet,
            "Har kuni belgilangan soatlarda (ko'pi bilan 3 ta)",
            "Bugun darsi bo'lgan ustoz",
            "Shu soatgacha boshlangan bugungi darslaridan birortasida davomat kiritilmagan bo'lsa; hammasi kiritilgan bo'lsa — xabar yo'q",
            // Standart YOQIQ, 17:00 · 18:30 · 19:30 (egasi, 2026-12-07: "17:00 dan davomat qilmadingiz degan xabar borsin").
            true, 3, "17:00,18:30,19:30", 0, "", 0, 0, "", false, "",
            "Matn", "📋 Bugungi darslaringiz davomati hali kiritilmagan: {guruhlar}. Iltimos, jurnalni to'ldiring.",
            [Fish, Guruhlar]),
        new(AttendanceFine, SectionAttendance, "Davomat jarimasi xabari", TgCabinet,
            "Jarima yozilgan zahoti",
            "Jarima yozilgan ustoz",
            "Faqat «Jurnal va davomat → Davomat intizomi»da jarima yoqilgan bo'lsa (jarima summasi va muddati o'sha yerda)",
            true, 0, "", 0, "", 0, 0, "", false, "",
            "Matn", "❗️ {sana} — davomat {muddat} gacha olinmadi: {guruhlar}. {summa} so'm jarima yozildi. E'tirozingiz bo'lsa, administratorga murojaat qiling.",
            [Fish, Sana, Muddat, Guruhlar, Summa]),

        // ---------------- Topshiriqlar ----------------
        new(TaskNew, SectionTasks, "Yangi topshiriq", Tg,
            "Ustozga topshiriq berilgan zahoti",
            "Topshiriq berilgan ustoz",
            "Topshiriqning nomi, tavsifi, muddati, kim bergani va biriktirmalari ostidan qo'shiladi",
            true, 0, "", 0, "", 0, 0, "", false, "",
            "Sarlavha", "🆕 Sizga yangi topshiriq", []),
        new(TaskReturned, SectionTasks, "Topshiriq qaytarildi", Tg,
            "Rahbar topshiriqni qayta bajarishga qaytarganda",
            "Topshiriq egasi (ustoz)",
            "Topshiriq nomi va rahbar izohi ostidan qo'shiladi",
            true, 0, "", 0, "", 0, 0, "", false, "",
            "Sarlavha", "↩️ Topshiriq qaytarildi", []),
        new(TasksMorning, SectionTasks, "Ertalabki topshiriqlar ro'yxati", Tg,
            "Har kuni belgilangan soatda",
            "Ochiq topshirig'i bor ustoz",
            "Bugungi va muddati o'tgan bajarilmagan topshiriqlar; ro'yxat bo'sh bo'lsa — xabar yo'q",
            true, 1, "07:30", 0, "", 0, 0, "", false, "",
            "Sarlavha", "🌅 Bugungi topshiriqlar", [Soni]),
        new(TasksAfternoon, SectionTasks, "Kunduzgi «hali bajarilmagan» ro'yxat", Tg,
            "Har kuni belgilangan soatda (server o'chib qolsa — ko'pi bilan 3 soat kechikib)",
            "Hali bajarilmagan topshirig'i bor ustoz",
            "Ro'yxat bo'sh bo'lsa — xabar yo'q",
            true, 1, "16:00", 0, "", 0, 0, "", false, "",
            "Sarlavha", "🕓 Hali bajarilmagan topshiriqlar — {soni} ta", [Soni]),
        new(TasksReminder, SectionTasks, "Muddat yaqinlashdi", Tg,
            "Topshiriq muddatidan belgilangan daqiqa oldin (ko'pi bilan 5 ta)",
            "Topshiriq egasi (ustoz)",
            "Topshiriq hali bajarilmagan bo'lsa",
            true, 0, "", 5, "Muddatdan oldin, daqiqa", 5, 1440, "30", false, "",
            "Sarlavha", "⏰ {qoldi}dan keyin muddati tugaydi:", [Qoldi]),
        new(TasksDue, SectionTasks, "Muddat keldi", Tg,
            "Topshiriq muddati kelganda (ko'pi bilan 30 daqiqa kechikib)",
            "Topshiriq egasi (ustoz)",
            "Topshiriq hali bajarilmagan bo'lsa",
            true, 0, "", 0, "", 0, 0, "", false, "",
            "Sarlavha", "⌛ Topshiriq muddati keldi — hali bajarilmagan:", [Soni]),

        // ---------------- O'quvchilar ----------------
        new(StudentAdded, SectionStudents, "Guruhga yangi o'quvchi qo'shildi", TgCabinet,
            "O'quvchi guruhga qo'shilgan zahoti (lid o'quvchiga aylantirilganda ham)",
            "Shu guruhning ustozi",
            "Arxivdagi o'quvchi uchun yuborilmaydi",
            false, 0, "", 0, "", 0, 0, "", false, "",
            "Matn", "👋 {guruh} guruhingizga yangi o'quvchi qo'shildi: {oquvchi}.",
            [Fish, Oquvchi, Guruh]),
        new(DebtorsList, SectionStudents, "Qarzdor o'quvchilar ro'yxati", TgCabinet,
            "Tanlangan hafta kunlarida, belgilangan soatda",
            "Guruhida qarzdor o'quvchisi bor ustoz",
            "Summalar ko'rsatilmaydi. Qarzdor = o'tgan oylar qarzi har doim, joriy oy qarzi faqat oyning 10-sanasidan keyin. Qarzdor yo'q bo'lsa — xabar yo'q",
            false, 1, "10:00", 0, "", 0, 0, "", true, "1",
            "Sarlavha", "💰 Guruhlaringizdagi qarzdor o'quvchilar:", [Fish]),

        // ---------------- Support ----------------
        new(SupportBooked, SectionSupport, "Support darsi bron qilindi", Cabinet,
            "O'quvchi support darsini bron qilgan zahoti",
            "Support slotining ustozi",
            "—",
            true, 0, "", 0, "", 0, 0, "", false, "",
            "Matn", "{oquvchi} {vaqt} ga support darsini bron qildi.", [Oquvchi, Vaqt]),
        new(SupportCancelled, SectionSupport, "Support broni bekor qilindi", Cabinet,
            "O'quvchi bronni bekor qilgan zahoti",
            "Support slotining ustozi",
            "—",
            true, 0, "", 0, "", 0, 0, "", false, "",
            "Matn", "{oquvchi} {vaqt} dagi support bronini bekor qildi.", [Oquvchi, Vaqt]),
    ];

    private static readonly Dictionary<string, Def> ByKey = All.ToDictionary(d => d.Key, StringComparer.Ordinal);

    public static Def? Find(string key) => ByKey.GetValueOrDefault(key);

    // ---------------- qiymatlarni o'qish ----------------

    /// <summary>"18:30, 9:05" → ["09:05","18:30"] (buzuqlari tashlanadi, tartiblangan, takrorsiz).</summary>
    public static List<string> ParseTimes(string? csv) =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(t => ScheduleRules.ParseTime(t) is { } m ? $"{m / 60:00}:{m % 60:00}" : null)
            .Where(t => t is not null).Select(t => t!).Distinct().Order(StringComparer.Ordinal).ToList();

    public static List<int> ParseInts(string? csv) =>
        (csv ?? "").Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Select(x => int.TryParse(x, NumberStyles.Integer, CultureInfo.InvariantCulture, out var v) ? v : int.MinValue)
            .Where(v => v != int.MinValue).Distinct().Order().ToList();

    private static readonly Regex TokenRx = new(@"\{[a-z_]+\}", RegexOptions.Compiled);

    /// <summary>Saqlashdan oldingi tekshiruv — birinchi xato (o'zbekcha) yoki null.</summary>
    public static string? Validate(Def d, IReadOnlyList<string> times, IReadOnlyList<int> minutes, IReadOnlyList<int> weekdays,
        string template, bool enabled)
    {
        if (d.TimesMax > 0)
        {
            if (times.Count > d.TimesMax) return $"Vaqtlar ko'pi bilan {d.TimesMax} ta bo'lishi mumkin";
            if (enabled && times.Count == 0) return "Kamida bitta vaqt kiriting (masalan 18:30)";
        }
        if (d.MinutesMax > 0)
        {
            if (minutes.Count > d.MinutesMax) return $"Daqiqalar ko'pi bilan {d.MinutesMax} ta bo'lishi mumkin";
            if (minutes.Any(m => m < d.MinutesMin || m > d.MinutesMaxValue))
                return $"Daqiqa {d.MinutesMin}..{d.MinutesMaxValue} oralig'ida bo'lishi kerak";
            if (enabled && minutes.Count == 0) return "Kamida bitta daqiqa kiriting";
        }
        if (d.HasWeekdays)
        {
            if (weekdays.Any(w => w is < 1 or > 7)) return "Hafta kuni noto'g'ri";
            if (enabled && weekdays.Count == 0) return "Kamida bitta hafta kunini tanlang";
        }
        if (d.TemplateLabel is not null)
        {
            if (template.Length > MaxTemplate) return $"Matn {MaxTemplate} belgidan oshmasin";
            var known = d.Tokens.Select(t => t.Key).ToHashSet(StringComparer.Ordinal);
            foreach (Match m in TokenRx.Matches(template))
                if (!known.Contains(m.Value)) return $"Noma'lum o'zgaruvchi: {m.Value}";
        }
        return null;
    }

    /// <summary>Matnni tokenlar bilan to'ldiradi (oddiy matn). Bo'sh shablon — standart matn.</summary>
    public static string Render(Def d, string? template, IReadOnlyDictionary<string, string> values)
    {
        var text = string.IsNullOrWhiteSpace(template) ? d.DefaultTemplate : template.Trim();
        return TokenRx.Replace(text, m => values.TryGetValue(m.Value, out var v) ? v : m.Value)
            .Replace(" ()", "").Replace("()", "").Replace("  ", " ");
    }
}
