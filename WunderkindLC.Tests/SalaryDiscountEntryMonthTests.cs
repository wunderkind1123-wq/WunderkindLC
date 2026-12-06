using Microsoft.EntityFrameworkCore;
using WunderkindLC.Application.Services;
using WunderkindLC.Domain;
using WunderkindLC.Infrastructure.Data;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>
/// CHEGIRMA KIRITILGAN OYDA SANALADI (2026-12-07, egasining qarori). Holat (prod, Dildoraxon Meliqo'ziyeva): noyabr maoshi
/// 5-dekabrda berildi, o'sha kuni 14:10 da noyabr uchun 170 000 chegirma kiritildi — berilgan noyabr maoshida «qoldiq»
/// paydo bo'ldi. Endi kech kiritilgan chegirma dekabr maoshiga «o'tgan oylar chegirmasi» bo'lib qo'shiladi, noyabr o'zgarmaydi.
/// </summary>
public class SalaryDiscountEntryMonthTests
{
    private const string Oct = "2026-10";
    private const string Nov = "2026-11";
    private const string Dec = "2026-12";

    [Theory]
    [InlineData("2026-11-01", "2026-11", "2026-10", "2026-11")]   // o'z oyida
    [InlineData("2026-12-05", "2026-11", "2026-10", "2026-12")]   // KECH — kiritilgan oyga
    [InlineData("2026-10-25", "2026-11", "2026-10", "2026-11")]   // oldindan yozilgan — o'z oyida
    [InlineData("2026-11-03", "2026-09", "2026-10", null)]        // bazadan oldingi oy — kirmaydi
    [InlineData("2026-11-03", "2026-11", null, null)]             // tushgan pul bazasi yo'q
    public void DiscountCashMonthOf__qoida(string date, string forMonth, string? cashFrom, string? expected) =>
        Assert.Equal(expected, SalaryLedger.DiscountCashMonthOf(date, forMonth, cashFrom));

    private static (Teacher T, Group G, Student S) Setup(AppDbContext ctx)
    {
        ctx.CenterMeta.Add(new CenterMeta { SalaryChargedBaseFrom = "2026-09", SalaryCashBaseFrom = Oct });
        var t = new Teacher { FullName = "Foizli Ustoz", SalaryMode = "percent", SalaryPercent = 40 };
        ctx.Teachers.Add(t);
        var g = new Group
        {
            Name = "B guruh", MonthlyFee = 500_000m, TeacherId = t.Id,
            TeacherSalaryMode = "percent", TeacherSalaryPercent = 40, Days = new List<int> { 0, 2, 4 },
        };
        ctx.Classes.Add(g);
        var s = new Student { FullName = "Ali Valiyev", EnrollmentDate = "2026-01-01" };
        ctx.Students.Add(s);
        ctx.StudentGroups.Add(new StudentGroup
        {
            StudentId = s.Id, GroupId = g.Id, Status = "active", IsActive = true,
            JoinedAt = "2026-01-01", ActivatedAt = "2026-01-01", RecordedAt = "2026-01-01",
        });
        return (t, g, s);
    }

    private static async Task<Application.Dtos.MonthSalaryDto> MonthAsync(AppDbContext ctx, Teacher t, string month) =>
        (await SalaryLedger.BuildAsync(ctx, t, month, month)).Months.Single(m => m.Month == month);

    [Fact]
    public async Task Jurnal__yangi_qator_oz_sanasi_bilan__ozgarish_va_ochirish_bugungi_sana_bilan__yigindi_hozirgi_chegirma()
    {
        using var db = TestDb.Sqlite();
        var ctx = db.Context;
        var (_, g, s) = Setup(ctx);
        var row = new MonthlyCharge { StudentId = s.Id, GroupId = g.Id, Month = Nov, Amount = 500_000m, Discount = 100_000m, Date = "2026-11-01" };
        ctx.MonthlyCharges.Add(row);
        await ctx.SaveChangesAsync();

        var first = await ctx.ChargeDiscountEvents.SingleAsync();
        Assert.Equal(100_000m, first.Delta);
        Assert.Equal("2026-11-01", first.Date);

        row.Discount = 170_000m;                       // masalan kelgan darslar chegirmasi qo'shildi
        await ctx.SaveChangesAsync();
        var today = AppClock.Today.ToString("yyyy-MM-dd");
        var second = await ctx.ChargeDiscountEvents.SingleAsync(e => e.Id != first.Id);
        Assert.Equal(70_000m, second.Delta);
        Assert.Equal(today, second.Date);

        row.Discount = 900_000m;                       // to'liqdan oshgan chegirma — maoshga to'liq summagacha kiradi
        await ctx.SaveChangesAsync();
        Assert.Equal(500_000m, (await ctx.ChargeDiscountEvents.ToListAsync()).Sum(e => e.Delta));

        ctx.MonthlyCharges.Remove(row);
        await ctx.SaveChangesAsync();
        Assert.Equal(0m, (await ctx.ChargeDiscountEvents.ToListAsync()).Sum(e => e.Delta));
    }

    [Fact]
    public async Task Dildora_holati__maosh_berilgach_kiritilgan_noyabr_chegirmasi_DEKABRGA__noyabr_ozgarmaydi()
    {
        using var db = TestDb.Sqlite();
        var ctx = db.Context;
        var (t, g, s) = Setup(ctx);
        var row = new MonthlyCharge { StudentId = s.Id, GroupId = g.Id, Month = Nov, Amount = 350_000m, Discount = 0m, Date = "2026-11-01" };
        ctx.MonthlyCharges.Add(row);
        ctx.FinanceTransactions.Add(new FinanceTransaction
        {
            Date = "2026-11-10", Direction = "income", Category = "tuition", Amount = 180_000m,
            StudentId = s.Id, GroupId = g.Id, Month = Nov, Method = "cash",
        });
        await ctx.SaveChangesAsync();

        var before = await MonthAsync(ctx, t, Nov);
        Assert.Equal(180_000m, before.SalaryBase);

        // 5-dekabr: noyabr uchun 170 000 chegirma (kelgan darslar bo'yicha). Jurnal yozuvi bugungi sana oladi —
        // test real soatga bog'lanmasin, sanasi 2026-12-05 qilib qo'yiladi.
        row.Discount = 170_000m;
        await ctx.SaveChangesAsync();
        var ev = await ctx.ChargeDiscountEvents.SingleAsync();
        ev.Date = "2026-12-05";
        await ctx.SaveChangesAsync();

        var nov = await MonthAsync(ctx, t, Nov);
        Assert.Equal(before.SalaryBase, nov.SalaryBase);   // berilgan noyabr maoshi o'zgarmadi
        Assert.Equal(0m, nov.SalaryDiscount);
        Assert.Equal(before.Expected, nov.Expected);

        var dec = await MonthAsync(ctx, t, Dec);
        Assert.Equal(170_000m, dec.SalaryDiscount);
        Assert.Equal(170_000m, dec.DiscountLate);
        Assert.Equal(68_000m, dec.DiscountSalary);          // 40%
    }
}
