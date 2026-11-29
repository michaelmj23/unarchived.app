using Unarchived.App.Theming;

namespace Unarchived.App.Controls;

/// <summary>Right-click menus colored for the current light/dark palette.</summary>
public static class ThemedMenu
{
    public static ContextMenuStrip Create(params (string Text, Action Click)[] items)
    {
        var menu = new ContextMenuStrip { Font = Fonts.Body, ShowImageMargin = false };
        foreach (var (text, click) in items)
            menu.Items.Add(text, null, (_, _) => click());
        menu.Opening += (_, _) => Style(menu);
        return menu;
    }

    private static void Style(ContextMenuStrip menu)
    {
        Palette p = ThemeManager.Current;
        menu.Renderer = new ToolStripProfessionalRenderer(new Colors(p));
        menu.BackColor = p.Surface;
        foreach (ToolStripItem item in menu.Items)
            item.ForeColor = p.Text;
    }

    private sealed class Colors(Palette p) : ProfessionalColorTable
    {
        public override Color ToolStripDropDownBackground => p.Surface;
        public override Color MenuBorder => p.Border;
        public override Color MenuItemBorder => p.Selection;
        public override Color MenuItemSelected => p.Selection;
        public override Color ImageMarginGradientBegin => p.Surface;
        public override Color ImageMarginGradientMiddle => p.Surface;
        public override Color ImageMarginGradientEnd => p.Surface;
    }
}
