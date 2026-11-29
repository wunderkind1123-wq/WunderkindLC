using QRCoder;

namespace WunderkindLC.Application.Olympiad;

/// <summary>QR rasm (PNG). M darajali xato tuzatish — bukilgan qog'ozda ham o'qiladi.</summary>
public static class OlympiadQr
{
    public static byte[] Png(string text)
    {
        using var generator = new QRCodeGenerator();
        using var data = generator.CreateQrCode(text, QRCodeGenerator.ECCLevel.M);
        return new PngByteQRCode(data).GetGraphic(10);
    }
}
