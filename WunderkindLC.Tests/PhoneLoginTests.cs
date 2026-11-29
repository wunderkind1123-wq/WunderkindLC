using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Application.Services.Messaging;
using WunderkindLC.Domain;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>Parolsiz kirish telefon orqali (2026-11-29): faqat o'z kontakti, to'liq raqam, superadmin hech qachon.</summary>
public class PhoneLoginTests
{
    private const string Phone = "998901112233";
    private const string Stored = "+998-90-111-22-33";

    private static Student Student(TestDb db, string name, string status = "active", bool groupArchived = false)
    {
        var ctx = db.Context;
        var s = new Student { FullName = name, ParentPhone = Stored, UserId = "u-" + name };
        var g = new Group { Name = "G-" + name, IsArchived = groupArchived };
        ctx.Students.Add(s);
        ctx.Classes.Add(g);
        ctx.StudentGroups.Add(new StudentGroup { StudentId = s.Id, GroupId = g.Id, Status = status, IsActive = true });
        ctx.SaveChanges();
        return s;
    }

    [Theory]
    [InlineData("active", false, true)]
    [InlineData("trial", false, true)]
    [InlineData("frozen", false, false)]
    [InlineData("active", true, false)]
    public async Task Faqat_aktiv_va_sinov_oquvchisi_kiradi(string status, bool groupArchived, bool allowed)
    {
        using var db = TestDb.Sqlite();
        Student(db, "Ali", status, groupArchived);
        Assert.Equal(allowed, (await PhoneLogin.FindAsync(db.Context, Phone)).Count == 1);
    }

    [Fact]
    public async Task Arxiv_bloklangan_va_guruhsiz_kirmaydi()
    {
        using var db = TestDb.Sqlite();
        Student(db, "Arxiv").IsArchived = true;
        Student(db, "Blok").LoginBlocked = true;
        db.Context.Students.Add(new Student { FullName = "Guruhsiz", Phone = Stored });
        db.Context.SaveChanges();
        Assert.Empty(await PhoneLogin.FindAsync(db.Context, Phone));
    }

    [Theory]
    [InlineData(Roles.Staff, true)]
    [InlineData(Roles.Admin, true)]
    [InlineData(Roles.SuperAdmin, false)]
    public async Task Xodim_va_admin_kiradi_superadmin_HECH_QACHON(string role, bool allowed)
    {
        using var db = TestDb.Sqlite();
        db.Context.Users.Add(new AppUser { FullName = "X", Email = "x", Role = role, Phone = Stored });
        db.Context.SaveChanges();
        Assert.Equal(allowed, (await PhoneLogin.FindAsync(db.Context, Phone)).Count == 1);
    }

    [Theory]
    [InlineData("79901112233")]   // chet el: oxirgi 9 raqami bir xil
    [InlineData("901112233")]     // kontaktda davlat kodi bo'lmasa qabul qilinmaydi
    [InlineData("")]
    public void Kontakt_raqami_TOLIQ_ozbek_raqami_bolsin(string raw) => Assert.Equal("", PhoneLogin.FromContact(raw));

    [Fact]
    public async Task Chet_el_raqami_oxiri_mos_kelsa_ham_ochilmaydi()
    {
        using var db = TestDb.Sqlite();
        Student(db, "Ali");
        Assert.Empty(await PhoneLogin.FindAsync(db.Context, "79901112233"));
    }

    private static string? Own(string json)
    {
        using var doc = JsonDocument.Parse(json);
        return TelegramBotService.OwnContactPhone(doc.RootElement);
    }

    [Fact]
    public void Faqat_OZ_kontakti_qabul_qilinadi()
    {
        Assert.Equal(Phone, Own($$$"""{"from":{"id":7},"contact":{"user_id":7,"phone_number":"{{{Phone}}}"}}"""));
        Assert.Null(Own($$$"""{"from":{"id":7},"contact":{"user_id":8,"phone_number":"{{{Phone}}}"}}"""));
        Assert.Null(Own($$$"""{"from":{"id":7},"contact":{"phone_number":"{{{Phone}}}"}}"""));
        Assert.Null(Own($$$"""{"from":{"id":7},"forward_origin":{},"contact":{"user_id":7,"phone_number":"{{{Phone}}}"}}"""));
        Assert.Null(Own($$$"""{"from":{"id":7},"via_bot":{},"contact":{"user_id":7,"phone_number":"{{{Phone}}}"}}"""));
    }

    [Theory]
    [InlineData("+998 90 111 22 33", true)]
    [InlineData("901112233", true)]
    [InlineData("salom 901112233", false)]
    [InlineData("12", false)]
    public void Yozilgan_raqam_taniladi_va_rad_etiladi(string text, bool phone) =>
        Assert.Equal(phone, TelegramBotService.LooksLikePhone(text));

    [Fact]
    public async Task Royxatdan_otish_ulaydi_aka_ukani_birga_va_raqam_BITTA_chatda()
    {
        using var db = TestDb.Sqlite();
        var a = Student(db, "Ali");
        Student(db, "Vali", "trial");

        var o = await PhoneLogin.RegisterAsync(db.Context, 1, Phone, "Ota");
        db.Context.SaveChanges();
        Assert.Equal(2, o!.NewStudentLinks.Count);
        Assert.Equal(2, (await PhoneLogin.ForChatAsync(db.Context, 1)).Count);

        // Raqam boshqa Telegram akkauntiga o'tdi — eski chat parolsiz kira olmaydi.
        await PhoneLogin.RegisterAsync(db.Context, 2, Phone, "Ota");
        db.Context.SaveChanges();
        Assert.Empty(await PhoneLogin.ForChatAsync(db.Context, 1));
        Assert.Equal(2, (await PhoneLogin.ForChatAsync(db.Context, 2)).Count);

        // Profildagi raqam o'zgarsa — kirish o'zi yopiladi (huquq saqlanmaydi, hisoblanadi).
        foreach (var s in db.Context.Students) s.ParentPhone = "+998-90-999-99-99";
        db.Context.SaveChanges();
        Assert.Empty(await PhoneLogin.ForChatAsync(db.Context, 2));
        Assert.NotNull(a);
    }

    [Fact]
    public async Task Topilmagan_raqam_hech_narsa_saqlamaydi()
    {
        using var db = TestDb.Sqlite();
        Assert.Null(await PhoneLogin.RegisterAsync(db.Context, 1, Phone, "X"));
        db.Context.SaveChanges();
        Assert.Empty(db.Context.TelegramPhoneLogins.AsNoTracking());
        Assert.Empty(db.Context.TelegramRegistrations.AsNoTracking());
    }

    [Fact]
    public async Task Parol_bilan_ulangan_eski_chat_parolsiz_kira_olmaydi()
    {
        using var db = TestDb.Sqlite();
        var s = Student(db, "Ali");
        db.Context.TelegramRegistrations.Add(new TelegramRegistration { StudentId = s.Id, ChatId = 5 });
        db.Context.SaveChanges();
        Assert.Empty(await PhoneLogin.ForChatAsync(db.Context, 5));
    }

    [Fact]
    public async Task Oqituvchi_raqami_ozgarsa_eski_chat_uziladi()
    {
        using var db = TestDb.Sqlite();
        var t = new Teacher { FullName = "Ustoz", UserId = "u-t", Phone = Stored };
        db.Context.Teachers.Add(t);
        db.Context.SaveChanges();
        await PhoneLogin.RegisterAsync(db.Context, 1, Phone, "Ustoz");
        db.Context.SaveChanges();

        await PhoneLogin.DetachOldNumberAsync(db.Context, Stored, t.Id, null);
        db.Context.SaveChanges();
        Assert.Empty(db.Context.TelegramRegistrations.AsNoTracking());
    }
}

/// <summary>Raqam parol o'rnida — o'qituvchi/xodim raqamini o'zgartirish to'liq ruxsat talab qiladi.</summary>
public class PhoneEditGateTests
{
    [Theory]
    [InlineData("TeachersController.cs", "teachers.list")]
    [InlineData("StaffController.cs", "staff")]
    public void Raqamni_ozgartirish_parol_darvozasi_bilan(string file, string section)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "WunderkindLC.slnx"))) dir = dir.Parent;
        var src = File.ReadAllText(Path.Combine(dir!.FullName, "WunderkindLC.Server", "Controllers", file));
        Assert.Contains($"PhoneUtil.Key(oldPhone) != PhoneUtil.Key(", src);
        Assert.Contains($"&& !AdminPermAttribute.HasFullAccess(User, \"{section}\"))", src);
        Assert.Contains("message = PhoneForbiddenMessage", src);
    }

    /// <summary>2026-11-30: ilgari login/parol bilan ulangan chatlarda (prod'da 15 ustozning hammasi) kontakt tugmasi YO'Q edi —
    /// ular parolsiz kirishga o'ta olmasdi. Endi raqami tasdiqlanmagan ulangan chatga ham tugma; superadminga — yo'q.</summary>
    [Theory]
    [InlineData("teacher", false, true)]
    [InlineData("student", false, true)]
    [InlineData(Roles.Staff, false, true)]
    [InlineData(Roles.SuperAdmin, false, false)]
    [InlineData("teacher", true, false)]
    [InlineData("none", false, false)]
    public async Task Ulangan_chatga_raqam_tugmasi_faqat_tasdiqlanmagan_va_superadmin_emas(string who, bool verified, bool expected)
    {
        using var db = TestDb.Sqlite();
        var ctx = db.Context;
        const long chat = 777;
        if (who == "teacher") ctx.TelegramRegistrations.Add(new TelegramRegistration { ChatId = chat, TeacherId = "t1" });
        else if (who == "student") ctx.TelegramRegistrations.Add(new TelegramRegistration { ChatId = chat, StudentId = "s1" });
        else if (who != "none")
        {
            var u = new AppUser { FullName = "X", Email = "x", Role = who };
            ctx.Users.Add(u);
            ctx.TelegramRegistrations.Add(new TelegramRegistration { ChatId = chat, UserId = u.Id });
        }
        if (verified) ctx.TelegramPhoneLogins.Add(new TelegramPhoneLogin { ChatId = chat, Phone = "998901112233" });
        ctx.SaveChanges();
        Assert.Equal(expected, await TelegramBotService.NeedsPhoneButtonAsync(ctx, chat, default));
    }

    [Fact]
    public void Raqam_tugmasi_klaviaturada_ENG_TEPADA_request_contact_bilan()
    {
        using var with = JsonDocument.Parse(JsonSerializer.Serialize(
            TelegramBotService.RegisteredKeyboard(books: false, panel: true, askPhone: true)));
        var first = with.RootElement.GetProperty("keyboard")[0][0];
        Assert.Equal(TelegramBotService.ContactButtonText, first.GetProperty("text").GetString());
        Assert.True(first.GetProperty("request_contact").GetBoolean());

        var without = JsonSerializer.Serialize(TelegramBotService.RegisteredKeyboard(books: false, panel: true));
        Assert.DoesNotContain("request_contact", without);
    }
}
