namespace Unarchived.App.Controls;

/// <summary>
/// A rounded card whose height follows its content, while its width follows the layout it sits in.
/// Put one auto-sizing control in <see cref="Content"/>.
/// </summary>
public sealed class CardPanel : RoundedPanel
{
    private readonly Control _content;

    public CardPanel(Control content, Padding padding)
    {
        _content = content;
        Padding = padding;
        _content.Dock = DockStyle.Top;
        Controls.Add(_content);
        _content.SizeChanged += (_, _) => FitHeight();
        FitHeight();
    }

    public Control Content => _content;

    private void FitHeight()
    {
        int wanted = Padding.Vertical + _content.Height;
        if (Height != wanted)
            Height = wanted;
    }
}
