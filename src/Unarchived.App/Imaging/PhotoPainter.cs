using System.Drawing.Drawing2D;
using Unarchived.App.Controls;
using Unarchived.App.Theming;

namespace Unarchived.App.Imaging;

/// <summary>
/// Draws a photo inside a 4:3 frame: fit inside (letterbox), never cropped or stretched, with the
/// saved rotation applied. A missing file shows a grey "File not found" placeholder.
/// </summary>
public static class PhotoPainter
{
    /// <summary>The largest 4:3 rectangle centered in <paramref name="area"/>.</summary>
    public static Rectangle FourByThree(Rectangle area)
    {
        int w = area.Width;
        int h = w * 3 / 4;
        if (h > area.Height)
        {
            h = area.Height;
            w = h * 4 / 3;
        }
        return new Rectangle(area.X + (area.Width - w) / 2, area.Y + (area.Height - h) / 2, w, h);
    }

    /// <summary>
    /// Draws the frame background, then the photo fitted inside it. Returns false when the image
    /// was missing (and the placeholder was drawn).
    /// </summary>
    /// <param name="opacity">0 to 1; below 1 the whole frame is drawn see-through (for cross-fades).</param>
    public static bool Draw(Graphics g, Rectangle frame, Image? image, int rotation, Color frameColor,
        int radius = 0, string missingText = "File not found", float opacity = 1f)
    {
        int alpha = (int)Math.Round(255 * Math.Clamp(opacity, 0f, 1f));
        GraphicsState state = g.Save();
        using GraphicsPath clip = Drawing.RoundedRect(frame, radius);
        if (radius > 0)
            g.SetClip(clip);

        Palette p = ThemeManager.Current;
        if (image is null)
        {
            using var grey = new SolidBrush(Color.FromArgb(alpha, p.IsDark ? Color.FromArgb(58, 59, 64) : Color.FromArgb(214, 211, 204)));
            g.FillRectangle(grey, frame);
            Drawing.CenterText(g, missingText, Fonts.Label, p.IsDark ? Color.FromArgb(190, 190, 196) : Color.FromArgb(96, 94, 88), frame);
            g.Restore(state);
            return false;
        }

        using (var back = new SolidBrush(Color.FromArgb(alpha * frameColor.A / 255, frameColor)))
            g.FillRectangle(back, frame);

        bool sideways = rotation is 90 or 270;
        double imgW = sideways ? image.Height : image.Width;
        double imgH = sideways ? image.Width : image.Height;
        double scale = Math.Min(frame.Width / imgW, frame.Height / imgH);
        float drawW = (float)(image.Width * scale);
        float drawH = (float)(image.Height * scale);

        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.PixelOffsetMode = PixelOffsetMode.HighQuality;
        g.TranslateTransform(frame.X + frame.Width / 2f, frame.Y + frame.Height / 2f);
        g.RotateTransform(rotation);
        if (alpha >= 255)
        {
            g.DrawImage(image, -drawW / 2, -drawH / 2, drawW, drawH);
        }
        else
        {
            using var faded = Controls.Drawing.Faded(opacity);
            g.DrawImage(image, new[] { new PointF(-drawW / 2, -drawH / 2), new PointF(drawW / 2, -drawH / 2), new PointF(-drawW / 2, drawH / 2) },
                new RectangleF(0, 0, image.Width, image.Height), GraphicsUnit.Pixel, faded);
        }
        g.Restore(state);
        return true;
    }

    /// <summary>Black or near-white text, whichever reads better on <paramref name="background"/>.</summary>
    public static Color ReadableText(Color background)
    {
        double luminance = (0.299 * background.R + 0.587 * background.G + 0.114 * background.B) / 255;
        return luminance > 0.6 ? Color.FromArgb(30, 31, 34) : Color.FromArgb(240, 240, 242);
    }
}
