using System.Text.Json;
using WunderkindLC.Application.Services.Messaging;
using WunderkindLC.Domain;
using Xunit;

namespace WunderkindLC.Tests;

public class MessageLinkButtonTests
{
    [Theory]
    [InlineData("https://t.me/kanal", "https://t.me/kanal")]
    [InlineData("  t.me/kanal ", "https://t.me/kanal")]
    [InlineData("http://wunderkindedu.uz/a?b=1", "http://wunderkindedu.uz/a?b=1")]
    [InlineData("tg://resolve?domain=kanal", "tg://resolve?domain=kanal")]
    public void Togri_manzil_qabul_qilinadi(string input, string expected)
    {
        var r = MessageLinkButton.Normalize("Ochish", input);
        Assert.Null(r.Error);
        Assert.Equal(expected, r.Url);
    }

    [Theory]
    [InlineData("salom")]
    [InlineData("https://localhost/x")]
    [InlineData("https://a b.uz")]
    [InlineData("javascript://alert(1)")]
    [InlineData("ftp://files.uz")]
    [InlineData("https://user@evil.uz")]
    public void Buzuq_manzil_rad_etiladi(string url) =>
        Assert.NotNull(MessageLinkButton.Normalize("Ochish", url).Error);

    [Fact]
    public void Matn_va_manzil_birga_bolishi_shart()
    {
        Assert.Null(MessageLinkButton.Normalize("", " ").Error);
        Assert.Null(MessageLinkButton.Normalize(null, null).Error);
        Assert.NotNull(MessageLinkButton.Normalize("Ochish", "").Error);
        Assert.NotNull(MessageLinkButton.Normalize("", "https://t.me/k").Error);
        Assert.NotNull(MessageLinkButton.Normalize(new string('a', 65), "https://t.me/k").Error);
    }

    [Fact]
    public void Klaviatura_havola_tepada_qabul_pastda_va_bosilgach_havola_qoladi()
    {
        var d = new MessageDelivery { Id = "d1", ButtonText = "Ochish", ButtonUrl = "https://t.me/k" };

        var both = JsonSerializer.Serialize(MessageAckService.Keyboard(d, ack: true));
        Assert.True(both.IndexOf("https://t.me/k", StringComparison.Ordinal) < both.IndexOf("mack:d1", StringComparison.Ordinal));

        var afterAck = JsonSerializer.Serialize(MessageAckService.Keyboard(d, ack: false));
        Assert.Contains("https://t.me/k", afterAck);
        Assert.DoesNotContain("mack:", afterAck);

        Assert.Null(MessageAckService.Keyboard(new MessageDelivery { Id = "d2" }, ack: false));
    }
}
