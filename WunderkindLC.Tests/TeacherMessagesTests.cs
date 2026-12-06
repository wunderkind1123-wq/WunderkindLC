using WunderkindLC.Application.Services;
using WunderkindLC.Domain;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>Sozlamalar → Avtoxabarlar → «Ustozlar» (2026-11-30): katalog, tekshiruv, matn va eski sozlamalardan standart.</summary>
public class TeacherMessagesTests
{
    private static TeacherMessageCatalog.Def Def(string key) => TeacherMessageCatalog.Find(key)!;

    [Fact]
    public void Katalog_kalitlari_noyob_va_har_birida_standart_matn_bor()
    {
        var keys = TeacherMessageCatalog.All.Select(d => d.Key).ToList();
        Assert.Equal(keys.Count, keys.Distinct().Count());
        Assert.All(TeacherMessageCatalog.All.Where(d => d.TemplateLabel is not null),
            d => Assert.False(string.IsNullOrWhiteSpace(d.DefaultTemplate)));
    }

    [Fact]
    public void Standart_matndagi_tokenlar_ozi_katalogda_bor()
    {
        foreach (var d in TeacherMessageCatalog.All.Where(d => d.TemplateLabel is not null))
            Assert.Null(TeacherMessageCatalog.Validate(d, [], [], [], d.DefaultTemplate, enabled: false));
    }

    [Fact]
    public void Nomalum_token_va_chegaralar_rad_etiladi()
    {
        var d = Def(TeacherMessageCatalog.AttendanceReminder);
        Assert.Contains("{summa}", TeacherMessageCatalog.Validate(d, [], [15], [], "Salom {summa}", true));
        Assert.NotNull(TeacherMessageCatalog.Validate(d, [], [0], [], "", true));
        Assert.NotNull(TeacherMessageCatalog.Validate(d, [], [1, 2, 3, 4], [], "", true));
        Assert.NotNull(TeacherMessageCatalog.Validate(d, [], [], [], "", enabled: true));   // yoqilgan — daqiqa shart
        Assert.Null(TeacherMessageCatalog.Validate(d, [], [], [], "", enabled: false));

        var e = Def(TeacherMessageCatalog.AttendanceEvening);
        Assert.NotNull(TeacherMessageCatalog.Validate(e, ["17:00", "18:00", "19:00", "20:00"], [], [], "", true));
        var debt = Def(TeacherMessageCatalog.DebtorsList);
        Assert.NotNull(TeacherMessageCatalog.Validate(debt, ["10:00"], [], [], "", enabled: true));   // hafta kuni shart
    }

    [Fact]
    public void Matn_tokenlar_bilan_toldiriladi_kurs_bosh_bolsa_qavs_qolmaydi()
    {
        var d = Def(TeacherMessageCatalog.AttendanceReminder);
        var text = TeacherMessageCatalog.Render(d, "", new Dictionary<string, string>
        {
            ["{guruh}"] = "IELTS-1", ["{kurs}"] = "", ["{dars_vaqti}"] = "14:00",
        });
        Assert.Equal("⏰ IELTS-1 — dars 14:00 da boshlandi. Davomatni kiriting.", text);
    }

    [Fact]
    public void Vaqtlar_tozalanadi_va_tartiblanadi()
    {
        Assert.Equal(["09:05", "18:30"], TeacherMessageCatalog.ParseTimes("18:30, 9:05, xato, 18:30"));
    }

    [Fact]
    public void Qatorsiz_standart_eski_sozlamalardan_olinadi()
    {
        var meta = new CenterMeta { AttendanceDisciplineEnabled = true, AttendanceReminderMinutes = "5,10" };
        var hr = new HrSettings { MorningListEnabled = false, MorningTime = new TimeOnly(8, 0), ReminderOffsets = [60, 30] };

        var r = TeacherMessageSettings.Default(Def(TeacherMessageCatalog.AttendanceReminder), meta, hr);
        Assert.True(r.Enabled);
        Assert.Equal([5, 10], r.Minutes);

        var off = TeacherMessageSettings.Default(Def(TeacherMessageCatalog.AttendanceReminder),
            new CenterMeta { AttendanceDisciplineEnabled = false, AttendanceReminderMinutes = "5,10" }, hr);
        Assert.False(off.Enabled);

        var m = TeacherMessageSettings.Default(Def(TeacherMessageCatalog.TasksMorning), meta, hr);
        Assert.False(m.Enabled);
        Assert.Equal(["08:00"], m.Times);
        Assert.Equal([30, 60], TeacherMessageSettings.Default(Def(TeacherMessageCatalog.TasksReminder), meta, hr).Minutes);

        // Yangi xabarlar — standart O'CHIQ.
        Assert.False(TeacherMessageSettings.Default(Def(TeacherMessageCatalog.DebtorsList), meta, hr).Enabled);
        Assert.False(TeacherMessageSettings.Default(Def(TeacherMessageCatalog.StudentAdded), meta, hr).Enabled);
        // Kechki davomat eslatmasi — standart YOQIQ, 17:00 dan (egasi, 2026-12-07).
        var eve = TeacherMessageSettings.Default(Def(TeacherMessageCatalog.AttendanceEvening), meta, hr);
        Assert.True(eve.Enabled);
        Assert.Equal(["17:00", "18:30", "19:30"], eve.Times);
    }

    [Fact]
    public void Qarzdorlar_royxati_summasiz_guruh_boyicha()
    {
        var text = TeacherDebtorsService.Text("💰 Qarzdorlar:", new Dictionary<string, List<string>>
        {
            ["B guruh"] = ["Vali", "Ali"], ["A guruh"] = ["Sardor"],
        });
        Assert.Equal("💰 Qarzdorlar:\n\n• A guruh: Sardor\n• B guruh: Ali, Vali", text);
        Assert.DoesNotContain("so'm", text);
    }
}
