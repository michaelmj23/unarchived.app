using Unarchived.App.Theming;

namespace Unarchived.App.Forms;

/// <summary>Base for every window: app font, DPI scaling, and the current light/dark palette.</summary>
public class ThemedForm : Form
{
    public ThemedForm()
    {
        Font = Fonts.Body;
        AutoScaleDimensions = new SizeF(96F, 96F);
        AutoScaleMode = AutoScaleMode.Dpi;
    }

    protected override void OnHandleCreated(EventArgs e)
    {
        base.OnHandleCreated(e);
        ThemeManager.Apply(this);
    }

    protected override void OnLoad(EventArgs e)
    {
        ThemeManager.Apply(this);
        base.OnLoad(e);
    }
}
