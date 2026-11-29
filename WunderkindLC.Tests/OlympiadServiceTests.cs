using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Olympiad;
using WunderkindLC.Application.Services;
using WunderkindLC.Application.Services.Accounts;
using WunderkindLC.Domain;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>
/// Olimpiada — bazali qoidalar (SQLite): limit va kutish ro'yxati, QR kirish, lidga aylantirish, bot tokeni,
/// ruxsat darvozalari. LMS'dagi HTTP testlar o'rnida (LC test loyihasi Server'ga bog'lanmagan).
/// </summary>
public class OlympiadServiceTests
{
    private static readonly CancellationToken Ct = CancellationToken.None;

    private sealed class NoHttpContext : Microsoft.AspNetCore.Http.IHttpContextAccessor
    {
        public Microsoft.AspNetCore.Http.HttpContext? HttpContext { get; set; }
    }

    private static OlympiadEvent Event(TestDb db, int? capacity)
    {
        var ev = new OlympiadEvent
        {
            Code = 1, Title = "Mock", Date = AppClock.Today.AddDays(5), StartTime = new TimeOnly(10, 0),
            EndTime = new TimeOnly(12, 0), StartsAt = AppClock.Now.AddDays(5), Capacity = capacity,
            Status = OlympiadEventStatus.Published, CreatedAt = AppClock.Now, UpdatedAt = AppClock.Now,
        };
        db.Context.OlympiadEvents.Add(ev);
        db.Context.SaveChanges();
        return ev;
    }

    private static OlympiadParticipant Kid(TestDb db, string name, string phone)
    {
        var k = new OlympiadParticipant { FullName = name, Phone = phone, Grade = 5, School = "5-maktab", CreatedAt = AppClock.Now };
        db.Context.OlympiadParticipants.Add(k);
        db.Context.SaveChanges();
        return k;
    }

    private static Task<RegisterOutcome> Register(TestDb db, OlympiadEvent ev, OlympiadParticipant k) =>
        OlympiadRegistrar.RegisterAsync(db.Context, ev.Id, k.Id, 1, null, "crm", false, Ct);

    [Fact]
    public async Task Limit_tolsa_kutishga_bekor_qilinsa_navbatdagi_otadi()
    {
        using var db = TestDb.Sqlite();
        var ev = Event(db, 1);
        var a = await Register(db, ev, Kid(db, "Aliyev Ali", "+998901112233"));
        var b = await Register(db, ev, Kid(db, "Valiyev Vali", "+998901112244"));
        Assert.Equal(OlympiadRegStatus.Registered, a.Registration!.Status);
        Assert.Equal(1, a.Registration.Number);
        Assert.Equal(OlympiadRegStatus.Waitlist, b.Registration!.Status);

        var (cancelled, promoted) = await OlympiadRegistrar.CancelAsync(db.Context, a.Registration.Id, Ct);
        Assert.NotNull(cancelled);
        Assert.Equal(b.Registration.Id, Assert.Single(promoted).Id);
        using var check = db.NewContext();
        Assert.Equal(1, check.OlympiadEvents.Single().SeatsTaken);
    }

    [Fact]
    public async Task Bir_bola_ikki_marta_yozilmaydi()
    {
        using var db = TestDb.Sqlite();
        var ev = Event(db, null);
        var kid = Kid(db, "Aliyev Ali", "+998901112233");
        await Register(db, ev, kid);
        await Register(db, ev, kid);
        Assert.Equal(1, db.Context.OlympiadRegistrations.AsNoTracking().Count());
    }

    [Fact]
    public async Task Qr_bilan_kirish_bir_marta_begona_token_rad()
    {
        using var db = TestDb.Sqlite();
        var ev = Event(db, null);
        var reg = (await Register(db, ev, Kid(db, "Aliyev Ali", "+998901112233"))).Registration!;
        var audit = new AuditService(db.Context, new NoHttpContext());

        var bad = await OlympiadCheckin.ScanAsync(db.Context, audit, ev.Id, "yoq-bunday-token", "Admin", Ct);
        Assert.Null(bad.Registration);
        var first = await OlympiadCheckin.ScanAsync(db.Context, audit, ev.Id, reg.QrToken, "Admin", Ct);
        var second = await OlympiadCheckin.ScanAsync(db.Context, audit, ev.Id, reg.QrToken, "Admin", Ct);
        Assert.NotEqual(first.Outcome, second.Outcome);
        Assert.Equal(OlympiadRegStatus.Attended, db.Context.OlympiadRegistrations.AsNoTracking().Single().Status);
    }

    [Fact]
    public async Task Lidga_aylantirish_sinf_bilan_callcenterga_va_raqam_takrorlanmaydi()
    {
        using var db = TestDb.Sqlite();
        var a = Kid(db, "Aliyev Ali", "+998901112233");
        var b = Kid(db, "Aliyeva Vali", "+998901112233");

        var r = await OlympiadQueries.ConvertToLeadsAsync(db.Context, [a.Id, b.Id], Ct, "Admin");

        Assert.Equal(1, r.Created);
        Assert.Equal(1, r.Linked);
        var lead = Assert.Single(db.Context.Leads.AsNoTracking().ToList());
        Assert.Equal(OlympiadLead.Source, lead.Source);
        Assert.True(lead.InCallCenter);
        Assert.Equal(5, lead.SchoolGradeNow);
        Assert.Equal("901112233", lead.PhoneKey);
        Assert.Single(db.Context.LeadSources.AsNoTracking().Where(s => s.Name == OlympiadLead.Source));
    }

    [Fact]
    public void Crm_token_envdan_ustun_bazada_ochiq_turmaydi()
    {
        using var db = TestDb.Sqlite();
        var vault = new CredentialVault(CredentialVault.GenerateKey());
        const string token = "123456789:TEST-olympiad-token-abcd";
        db.Context.StoredSecrets.Add(new StoredSecret { Key = OlympiadTelegram.SecretKey, Cipher = vault.Protect(token) });
        db.Context.SaveChanges();

        Assert.Equal((token, "crm"), OlympiadTelegram.ResolveToken(db.Context, vault));
        Assert.DoesNotContain("TEST-olympiad", System.Text.Encoding.UTF8.GetString(db.Context.StoredSecrets.AsNoTracking().Single().Cipher));
        var masked = OlympiadTelegram.Mask(token);
        Assert.DoesNotContain("TEST", masked);
        Assert.EndsWith("abcd", masked);
        // Boshqa kalit bilan ochilmaydi — .env ga qaytadi (bu yerda bo'sh).
        Assert.NotEqual("crm", OlympiadTelegram.ResolveToken(db.Context, new CredentialVault(CredentialVault.GenerateKey())).Source);
    }

    private static string Source(params string[] parts)
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "WunderkindLC.slnx"))) dir = dir.Parent;
        return File.ReadAllText(Path.Combine([dir!.FullName, .. parts]));
    }

    [Theory]
    [InlineData("OlympiadEventsController.cs")]
    [InlineData("OlympiadResultsController.cs")]
    [InlineData("OlympiadParticipantsController.cs")]
    [InlineData("OlympiadBroadcastsController.cs")]
    [InlineData("OlympiadSettingsController.cs")]
    public void Boshqaruv_oqishi_ham_toliq_kalit_bilan_darvozalangan(string file) =>
        Assert.Contains("[AdminPerm(OlympiadPerms.Manage, ReadRequiresPerm = true)]", Source("WunderkindLC.Server", "Controllers", file));

    [Fact]
    public void Faqat_kirish_kaliti_boshqa_bolimni_ochmaydi_va_skaner_imzo_bilan()
    {
        string[] onlyCheckin = [OlympiadPerms.Checkin];
        Assert.False(PermissionRules.HasSection(onlyCheckin, OlympiadPerms.Manage));
        Assert.False(PermissionRules.CanWrite(onlyCheckin, OlympiadPerms.Manage, "POST"));
        Assert.True(PermissionRules.HasSection(["marketing"], OlympiadPerms.Manage));
        Assert.Contains("[AdminPerm(OlympiadPerms.Checkin, OlympiadPerms.Manage, ReadRequiresPerm = true)]",
            Source("WunderkindLC.Server", "Controllers", "OlympiadCheckinController.cs"));
        var scanner = Source("WunderkindLC.Server", "Controllers", "OlympiadScannerController.cs");
        Assert.Contains("TelegramInitData.Validate", scanner);
        Assert.Contains("IsAdminPhone", scanner);
        Assert.Contains("User.IsInRole(Roles.SuperAdmin)",
            Source("WunderkindLC.Server", "Controllers", "OlympiadSettingsController.cs"));
    }
}
