using System.Drawing;
using System.Globalization;
using Unarchived.Core.Models;

namespace Unarchived.Core.Imaging;

/// <summary>
/// Reads camera settings (aperture, ISO, shutter speed, focal length) from a photo's EXIF data.
/// Only reads: the file is never changed. Photos without EXIF (most PNGs, edited exports) give
/// <see cref="CameraSettings.Empty"/>. Orientation is not read; sideways photos use Rotate.
/// </summary>
public static class ExifReader
{
    // EXIF tag IDs.
    private const int ExposureTimeTag = 0x829A;
    private const int FNumberTag = 0x829D;
    private const int IsoTag = 0x8827;
    private const int FocalLengthTag = 0x920A;

    // EXIF value types.
    private const short UnsignedShort = 3;
    private const short UnsignedLong = 4;
    private const short UnsignedRational = 5;
    private const short SignedRational = 10;

    /// <summary>Reads the camera settings from image file bytes, or <see cref="CameraSettings.Empty"/>.</summary>
    public static CameraSettings ReadCamera(byte[] bytes)
    {
        try
        {
            using var stream = new MemoryStream(bytes, writable: false);
            using var image = Image.FromStream(stream, useEmbeddedColorManagement: false, validateImageData: false);
            return ReadCamera(image);
        }
        catch (Exception ex) when (ex is ArgumentException or OutOfMemoryException or System.Runtime.InteropServices.ExternalException)
        {
            return CameraSettings.Empty;
        }
    }

    /// <summary>Reads the camera settings from an image that still has its EXIF data.</summary>
    public static CameraSettings ReadCamera(Image image)
    {
        double? fNumber = Rational(image, FNumberTag);
        double? exposure = Rational(image, ExposureTimeTag);
        double? focal = Rational(image, FocalLengthTag);
        long? iso = Integer(image, IsoTag);

        return CameraSettings.FromFile(
            fNumber is > 0 ? "f/" + Number(fNumber.Value, "0.#") : null,
            iso?.ToString(CultureInfo.InvariantCulture),
            exposure is > 0 ? Shutter(exposure.Value) : null,
            focal is > 0 ? Number(focal.Value, "0.#") + "mm" : null);
    }

    /// <summary>"1/60s" for fractions of a second that are 1/n, "0.3s" otherwise, "2s" for whole seconds.</summary>
    public static string Shutter(double seconds)
    {
        if (seconds >= 1)
            return Number(seconds, "0.#") + "s";
        double denominator = 1 / seconds;
        double rounded = Math.Round(denominator);
        if (Math.Abs(denominator - rounded) <= 0.05 * denominator)
            return "1/" + rounded.ToString("0", CultureInfo.InvariantCulture) + "s";
        return Number(seconds, "0.##") + "s";
    }

    private static string Number(double value, string format) => value.ToString(format, CultureInfo.InvariantCulture);

    private static double? Rational(Image image, int tag)
    {
        if (!image.PropertyIdList.Contains(tag))
            return null;
        var item = image.GetPropertyItem(tag);
        if (item?.Value is not { Length: >= 8 } v)
            return null;
        double numerator, denominator;
        if (item.Type == UnsignedRational)
        {
            numerator = BitConverter.ToUInt32(v, 0);
            denominator = BitConverter.ToUInt32(v, 4);
        }
        else if (item.Type == SignedRational)
        {
            numerator = BitConverter.ToInt32(v, 0);
            denominator = BitConverter.ToInt32(v, 4);
        }
        else
        {
            return null;
        }
        return denominator == 0 ? null : numerator / denominator;
    }

    private static long? Integer(Image image, int tag)
    {
        if (!image.PropertyIdList.Contains(tag))
            return null;
        var item = image.GetPropertyItem(tag);
        if (item?.Value is not { } v)
            return null;
        return item.Type switch
        {
            UnsignedShort when v.Length >= 2 => BitConverter.ToUInt16(v, 0),
            UnsignedLong when v.Length >= 4 => BitConverter.ToUInt32(v, 0),
            _ => null,
        };
    }
}
