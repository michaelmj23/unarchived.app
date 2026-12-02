using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;

namespace Unarchived.App.Forms;

/// <summary>
/// "Scan QR": the profile's QR code full screen on white, big enough to scan from a few steps away.
/// A click anywhere or Esc closes it.
/// </summary>
public sealed class QrFullscreenForm : Form
{
    private readonly Bitmap _qr;
    private readonly string _name;
    private readonly string _link;

    public QrFullscreenForm(string url, string name, string linkText)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        _qr = QrCodes.Create(url, 16);
        _name = name;
        _link = linkText;
        Text = "Scan QR";
        FormBorderStyle = FormBorderStyle.None;
        WindowState = FormWindowState.Maximized;
        StartPosition = FormStartPosition.Manual;
        ShowInTaskbar = false;
        BackColor = Color.White;
        KeyPreview = true;
        Cursor = Cursors.Hand;
        AccessibleName = $"QR code for {linkText}. Press Escape to close.";
        FormClosed += (_, _) => _qr.Dispose();
    }

    /// <summary>Shows the QR code for the profile's social link, if there is one.</summary>
    public static void ShowFor(IWin32Window owner, Core.Models.Photographer profile)
    {
        if (profile.SocialLinkUrl is not string url)
            return;
        using var form = new QrFullscreenForm(url, profile.DisplayName, profile.SocialLink);
        form.ShowDialog(owner);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.KeyCode is Keys.Escape or Keys.Enter or Keys.Space)
            Close();
        base.OnKeyDown(e);
    }

    protected override void OnMouseClick(MouseEventArgs e)
    {
        Close();
        base.OnMouseClick(e);
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        Graphics g = e.Graphics;
        g.Clear(Color.White);
        g.InterpolationMode = System.Drawing.Drawing2D.InterpolationMode.NearestNeighbor; // keep the modules crisp
        g.PixelOffsetMode = System.Drawing.Drawing2D.PixelOffsetMode.Half;

        int u = Theming.UiScale.Px(this, 1);
        Color dark = Color.FromArgb(30, 31, 34);
        Color muted = Color.FromArgb(110, 110, 116);

        int side = (int)(Math.Min(Width, Height - 200 * u) * 0.72);
        var qr = new Rectangle((Width - side) / 2, (Height - side) / 2 - 30 * u, side, side);
        g.DrawImage(_qr, qr);

        using var title = new Font("Segoe UI Semibold", 26f);
        using var body = new Font("Segoe UI", 15f);
        TextRenderer.DrawText(g, "Scan to follow " + _name, title, new Rectangle(0, qr.Y - 70 * u, Width, 50 * u), dark,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, _link, body, new Rectangle(0, qr.Bottom + 10 * u, Width, 36 * u), dark,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        TextRenderer.DrawText(g, "Click anywhere or press Esc to close", Fonts.Body, new Rectangle(0, Height - 60 * u, Width, 30 * u), muted,
            TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
    }
}
