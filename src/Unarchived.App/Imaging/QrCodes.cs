using QRCoder;

namespace Unarchived.App.Imaging;

/// <summary>QR codes for the Profile page and the Showcase contact card (QRCoder package).</summary>
public static class QrCodes
{
    /// <summary>A black-on-white QR code for <paramref name="url"/>. The caller owns the bitmap.</summary>
    public static Bitmap Create(string url, int pixelsPerModule = 10)
    {
        using var generator = new QRCodeGenerator();
        using QRCodeData data = generator.CreateQrCode(url, QRCodeGenerator.ECCLevel.Q);
        byte[] png = new PngByteQRCode(data).GetGraphic(pixelsPerModule);
        using var stream = new MemoryStream(png);
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }
}
