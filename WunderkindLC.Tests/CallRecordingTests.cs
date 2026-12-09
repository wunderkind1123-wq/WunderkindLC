using System.Security.Claims;
using WunderkindLC.Application.Services.CallRecordings;
using WunderkindLC.Domain;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>«Qo'ng'iroq yozuvlari» (.claude/rules/call-recordings.md): sof qoidalar va raqam bo'yicha lid topish.</summary>
public class CallRecordingTests
{
    private static ClaimsPrincipal Principal(string role, params string[] perms)
    {
        var claims = new List<Claim> { new(ClaimTypes.NameIdentifier, "u1"), new(ClaimTypes.Role, role) };
        claims.AddRange(perms.Select(p => new Claim("perm", p)));
        return new ClaimsPrincipal(new ClaimsIdentity(claims, "test"));
    }

    [Fact]
    public void SeesAll_only_admin_superadmin_or_explicit_key()
    {
        Assert.True(CallRecordingRules.SeesAll(Principal(Roles.Admin)));
        Assert.True(CallRecordingRules.SeesAll(Principal(Roles.SuperAdmin)));
        Assert.True(CallRecordingRules.SeesAll(Principal(Roles.Staff, "callRecordingsAll")));
        // Yalang `leads` yoki Call Center sahifasi — faqat o'ziniki.
        Assert.False(CallRecordingRules.SeesAll(Principal(Roles.Staff, "leads", "leads.callcenter")));
    }

    [Fact]
    public void Operator_listens_only_own()
    {
        var r = new CallRecording { OperatorUserId = "op1" };
        Assert.True(CallRecordingRules.CanListen(r, "op1", seesAll: false));
        Assert.False(CallRecordingRules.CanListen(r, "op2", seesAll: false));
        Assert.False(CallRecordingRules.CanListen(r, null, seesAll: false));
        Assert.True(CallRecordingRules.CanListen(r, "op2", seesAll: true));
    }

    [Theory]
    [InlineData("-1001234567890", 42, "https://t.me/c/1234567890/42")]
    [InlineData("-1001234567890", null, null)]
    [InlineData("12345", 5, null)]
    [InlineData(null, 5, null)]
    public void Telegram_link(string? chat, int? msg, string? expected) =>
        Assert.Equal(expected, CallRecordingRules.TelegramLink(chat, msg));

    [Theory]
    [InlineData("-1001234567890", true)]
    [InlineData("-100abc", false)]
    [InlineData("@kanal", false)]
    [InlineData("", false)]
    public void Channel_id_validation(string id, bool ok) => Assert.Equal(ok, CallRecordingRules.IsValidChannelId(id));

    [Theory]
    [InlineData("incoming", "in")]
    [InlineData("OUT", "out")]
    [InlineData("missed", "missed")]
    [InlineData("x", null)]
    public void Direction_normalized(string d, string? expected) => Assert.Equal(expected, CallRecordingRules.NormalizeDirection(d));

    [Fact]
    public void Result_validation()
    {
        Assert.True(CallRecordingRules.TryNormalizeResult("Talked", out var r1)); Assert.Equal("talked", r1);
        Assert.True(CallRecordingRules.TryNormalizeResult("", out var r2)); Assert.Null(r2);
        Assert.False(CallRecordingRules.TryNormalizeResult("hello", out _));
    }

    [Fact]
    public void Token_hash_is_stable_and_not_the_token()
    {
        var t = CallRecordingRules.NewToken();
        Assert.True(t.Length >= 40);
        Assert.Equal(CallRecordingRules.HashToken(t), CallRecordingRules.HashToken(t));
        Assert.NotEqual(t, CallRecordingRules.HashToken(t));
    }

    [Fact]
    public void Caption_contains_key_facts_and_fits_telegram()
    {
        var r = new CallRecording
        {
            Phone = "+998901234567", Direction = "out", DurationSec = 192, OperatorName = "Dilnoza",
            StartedAt = new DateTime(2026, 12, 9, 14, 5, 0), Result = "trial", Note = new string('a', 2000),
        };
        var c = CallRecordingRules.Caption(r, "Ali Valiyev", "https://crm/admin/leads/1");
        Assert.Contains("Ali Valiyev", c);
        Assert.Contains("Chiquvchi · 3:12", c);
        Assert.Contains("Sinovga yozildi", c);
        Assert.True(c.Length <= 1024);
    }

    [Fact]
    public async Task Match_lead_by_own_then_parent_phone()
    {
        using var t = TestDb.Sqlite();
        var db = t.Context;
        db.Leads.Add(new Lead { Id = "L1", FullName = "Ota orqali", Phone = "", FatherPhone = "+998 (91) 111-22-33", CreatedAt = "2026-01-01" });
        db.Leads.Add(new Lead { Id = "L2", FullName = "O'zi", Phone = "+998 90 123 45 67", CreatedAt = "2026-01-02" });
        await db.SaveChangesAsync();

        Assert.Equal("L2", (await CallRecordingService.MatchLeadAsync(db, "901234567"))?.Id);
        Assert.Equal("L1", (await CallRecordingService.MatchLeadAsync(db, "+998911112233"))?.Id);
        Assert.Null(await CallRecordingService.MatchLeadAsync(db, "+998935555555"));
        Assert.Null(await CallRecordingService.MatchLeadAsync(db, "123"));
    }

    [Theory]
    [InlineData("abc.m4a", true)]
    [InlineData("../etc/passwd", false)]
    [InlineData("a/b.m4a", false)]
    [InlineData(null, false)]
    public void Temp_path_rejects_traversal(string? name, bool ok) =>
        Assert.Equal(ok, CallRecordingService.TempPath(name) is not null);

    [Fact]
    public async Task Listening_copy_is_removed_after_one_day()
    {
        var dir = Path.Combine(Path.GetTempPath(), "callrec-test-" + Guid.NewGuid().ToString("N"));
        Environment.SetEnvironmentVariable("CALLREC_TEMP_DIR", dir);
        try
        {
            using var t = TestDb.Sqlite();
            var db = t.Context;
            var fresh = new CallRecording { ClientId = "c-fresh-0001", AudioState = "stored" };
            var old = new CallRecording { ClientId = "c-old-00001", AudioState = "stored" };
            await CallRecordingService.WriteCacheAsync(fresh, new byte[] { 1, 2, 3 }, default);
            await CallRecordingService.WriteCacheAsync(old, new byte[] { 4, 5 }, default);
            old.CachedAt = AppClock.Now.AddHours(-25);
            db.CallRecordings.AddRange(fresh, old);
            await db.SaveChangesAsync();

            Assert.Equal(1, await CallRecordingService.PruneCacheAsync(db, default));
            Assert.True(File.Exists(CallRecordingService.CachePath(fresh.CachedFile)));
            Assert.Null(old.CachedFile);
            Assert.False(File.Exists(Path.Combine(CallRecordingService.CacheDir, old.Id + ".ogg")));
        }
        finally
        {
            Environment.SetEnvironmentVariable("CALLREC_TEMP_DIR", null);
            try { Directory.Delete(dir, true); } catch { }
        }
    }
}
