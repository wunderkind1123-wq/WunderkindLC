using WunderkindLC.Application.Services;
using WunderkindLC.Domain;
using Xunit;

namespace WunderkindLC.Tests;

/// <summary>Markaz sinf toifalari va lid sinfi (2026-11-29).</summary>
public class SchoolGradeOptionsTests
{
    private static readonly DateOnly Next = new(2027, 10, 1);

    [Fact]
    public void Toifa_yildan_yilga_ozgarmaydi_va_bitirganga_aylanmaydi()
    {
        Assert.Equal(101, SchoolGrades.Current(101, 2026, Next));
        Assert.Equal(8, SchoolGrades.Current(7, 2026, Next));
        Assert.Equal(SchoolGrades.Graduated, SchoolGrades.Current(11, 2026, Next));
        Assert.Null(SchoolGrades.Current(50, 2026, Next));
    }

    [Fact]
    public void Yorliq_toifa_nomi_bilan__bitirgan_emas()
    {
        var names = new Dictionary<int, string> { [101] = "Maktabgacha" };
        Assert.Equal("Maktabgacha", SchoolGrades.Label(101, names));
        Assert.Equal("Boshqa toifa", SchoolGrades.Label(102, names));
        Assert.Equal("7-sinf", SchoolGrades.Label(7, names));
        Assert.Equal("Maktabni bitirgan", SchoolGrades.Label(SchoolGrades.Graduated));
    }

    [Fact]
    public void Faqat_mavjud_toifa_qabul_qilinadi()
    {
        var codes = new HashSet<int> { 101 };
        Assert.True(SchoolGrades.IsAllowed(101, codes));
        Assert.False(SchoolGrades.IsAllowed(102, codes));
        Assert.False(SchoolGrades.IsAllowed(101, null));
    }

    [Fact]
    public void Lid_sinfi_ixtiyoriy_va_oquvchiga_kochadi()
    {
        var empty = LeadConversion.BuildStudent(new Lead { FullName = "Ali" }, "2026-11-29", "x");
        Assert.Null(empty.SchoolGrade);
        var s = LeadConversion.BuildStudent(
            new Lead { FullName = "Ali", SchoolGrade = 7, SchoolGradeYear = 2026 }, "2026-11-29", "x");
        Assert.Equal(7, s.SchoolGrade);
        Assert.Equal(2026, s.SchoolGradeYear);
    }

    [Fact]
    public void Lid_formasi_katalogida_sinf_bor_va_standart_holatda_majburiy_EMAS()
    {
        Assert.Contains(LeadEntryRules.Standard, f => f.Key == LeadEntryRules.KeySchoolGrade && !f.Locked);
        Assert.Equal("", LeadEntryRules.ValueOf(LeadEntryRules.KeySchoolGrade, new Lead()));
        Assert.Equal("101", LeadEntryRules.ValueOf(LeadEntryRules.KeySchoolGrade, new Lead { SchoolGrade = 101 }));
    }
}
