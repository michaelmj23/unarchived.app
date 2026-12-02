using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>A small outlined pill label, such as "View only" or a specialty chip.</summary>
public class TagLabel : Control, IThemedControl, Theming.IAutoFit
{
    public TagLabel(string text, bool filled = false)
    {
        SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer
            | ControlStyles.ResizeRedraw, true);
        Text = text;
        Filled = filled;
        Font = Fonts.Small;
        FitToText();
    }

    /// <summary>Filled chips use the selection color (like tags and specialties); outlined ones are neutral.</summary>
    public bool Filled { get; set; }

    public void Refit() => FitToText();

    public void FitToText()
    {
        Size text = TextRenderer.MeasureText(Text, Font);
        Size = new Size(text.Width + Drawing.Scale(this, 18), text.Height + Drawing.Scale(this, 8));
    }

    protected override void OnTextChanged(EventArgs e)
    {
        FitToText();
        base.OnTextChanged(e);
    }

    public void ApplyTheme(Palette palette) => Invalidate();

    protected override void OnPaint(PaintEventArgs e)
    {
        Palette p = ThemeManager.Current;
        Graphics g = e.Graphics;
        g.Clear(Drawing.BackgroundBehind(this));
        Drawing.Smooth(g);

        var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
        if (Filled)
            Drawing.FillPill(g, r, p.Selection, p.Accent);
        else
            Drawing.FillPill(g, r, Drawing.BackgroundBehind(this), p.Border);

        Drawing.CenterText(g, Text, Font, Filled ? p.SelectionText : p.MutedText, ClientRectangle);
    }
}
