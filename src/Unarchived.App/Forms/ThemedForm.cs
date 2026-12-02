using Unarchived.App.Theming;

namespace Unarchived.App.Forms;

/// <summary>Base for every window: app font, DPI and UI scaling, and the current light/dark palette.</summary>
public class ThemedForm : Form
{
    private bool _uiScaleApplied;

    public ThemedForm()
    {
        Font = Fonts.Body;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    /// <summary>
    /// Scales everything built so far by the UI scale (Settings → Appearance). Runs once; windows
    /// that add content later (like the main window's pages) call it before adding that content.
    /// </summary>
    protected void ApplyUiScale()
    {
        if (_uiScaleApplied)
            return;
        _uiScaleApplied = true;
        UiScale.Apply(this);
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeManager.Apply(this);
    }

    protected override void OnLoad(EventArgs e)
    {
        ApplyUiScale();
        KeepOnScreen();
        ThemeManager.Apply(this);
        base.OnLoad(e);
    }

    /// <summary>A large UI scale can make a window bigger than the screen; shrink it to fit.</summary>
    private void KeepOnScreen()
    {
        Rectangle area = Screen.FromControl(this).WorkingArea;
        if (Width > area.Width || Height > area.Height)
        {
            Size = new Size(Math.Min(Width, area.Width), Math.Min(Height, area.Height));
            if (StartPosition is FormStartPosition.CenterScreen or FormStartPosition.CenterParent)
                Location = new Point(area.X + (area.Width - Width) / 2, area.Y + (area.Height - Height) / 2);
        }
    }
}
