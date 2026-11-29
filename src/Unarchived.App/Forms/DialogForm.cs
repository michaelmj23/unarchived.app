using Unarchived.App.Controls;
using Unarchived.App.Theming;

namespace Unarchived.App.Forms;

/// <summary>
/// A small fixed dialog that sizes itself to its content. Subclasses add rows with the helpers
/// (heading, text, labelled field with its own error line, buttons).
/// </summary>
public class DialogForm : ThemedForm
{
    private const int ContentWidth = 380;

    public DialogForm(string title)
    {
        Text = title;
        FormBorderStyle = FormBorderStyle.FixedDialog;
        MaximizeBox = false;
        MinimizeBox = false;
        ShowInTaskbar = false;
        StartPosition = FormStartPosition.CenterParent;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(28, 24, 28, 20);

        Body = new TableLayoutPanel
        {
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            ColumnCount = 1,
            Location = new Point(Padding.Left, Padding.Top),
            Margin = Padding.Empty,
        };
        Body.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, ContentWidth));
        Controls.Add(Body);
    }

    protected TableLayoutPanel Body { get; }

    protected Label AddHeading(string text) =>
        AddRow(new Label { Text = text, Font = Fonts.Title, AutoSize = true, Margin = new Padding(0, 0, 0, 8) }
            .WithRole(ThemeRole.Heading));

    protected Label AddText(string text, bool muted = false, int bottom = 12)
    {
        var label = new Label
        {
            Text = text,
            AutoSize = true,
            MaximumSize = new Size(ContentWidth, 0),
            Margin = new Padding(0, 0, 0, bottom),
        };
        if (muted)
            label.WithRole(ThemeRole.Muted);
        return AddRow(label);
    }

    /// <summary>Adds a label, the input, and a hidden error line under it. Returns the error label.</summary>
    protected Label AddField(string label, Control input, string? hint = null)
    {
        AddRow(new Label { Text = label, Font = Fonts.Label, AutoSize = true, Margin = new Padding(0, 4, 0, 4) });
        input.Margin = new Padding(0, 0, 0, 2);
        if (input.Dock == DockStyle.None && input is TextBox { UseSystemPasswordChar: false })
            input.Width = ContentWidth;
        AddRow(input);
        if (hint is not null)
            AddRow(new Label { Text = hint, Font = Fonts.Small, AutoSize = true, MaximumSize = new Size(ContentWidth, 0), Margin = new Padding(0, 2, 0, 0) }
                .WithRole(ThemeRole.Muted));
        var error = new Label
        {
            AutoSize = true,
            MaximumSize = new Size(ContentWidth, 0),
            Margin = new Padding(0, 2, 0, 8),
            Visible = false,
        }.WithRole(ThemeRole.Error);
        AddRow(error);
        return error;
    }

    /// <summary>Adds buttons right-aligned, in the order given (the primary one last).</summary>
    protected FlowLayoutPanel AddButtons(params Button[] buttons)
    {
        var row = new FlowLayoutPanel
        {
            FlowDirection = FlowDirection.RightToLeft,
            AutoSize = true,
            AutoSizeMode = AutoSizeMode.GrowAndShrink,
            Dock = DockStyle.Fill,
            Margin = new Padding(0, 12, 0, 0),
            WrapContents = false,
        };
        foreach (Button b in buttons.Reverse())
        {
            if (b is PillButton pill)
                pill.FitToText(96);
            b.Margin = new Padding(8, 0, 0, 0);
            row.Controls.Add(b);
        }
        return AddRow(row);
    }

    protected T AddRow<T>(T control) where T : Control
    {
        Body.RowCount++;
        Body.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        Body.Controls.Add(control, 0, Body.RowCount - 1);
        return control;
    }

    protected static void ShowError(Label error, string? message)
    {
        error.Text = message ?? "";
        error.Visible = !string.IsNullOrEmpty(message);
    }

    /// <summary>A 4-digit PIN box: digits only, hidden characters.</summary>
    protected static TextBox CreatePinBox()
    {
        var box = new TextBox
        {
            MaxLength = 4,
            UseSystemPasswordChar = true,
            Font = Fonts.PinEntry,
            Width = 140,
            TextAlign = HorizontalAlignment.Center,
            BorderStyle = BorderStyle.FixedSingle,
        };
        box.KeyPress += (_, e) =>
        {
            if (!char.IsControl(e.KeyChar) && !(e.KeyChar is >= '0' and <= '9'))
                e.Handled = true;
        };
        return box;
    }

    protected static TextBox CreateTextBox(int maxLength) => new()
    {
        MaxLength = maxLength,
        BorderStyle = BorderStyle.FixedSingle,
    };

    protected static PillButton CreateButton(string text, PillStyle style, DialogResult result = DialogResult.None) => new()
    {
        Text = text,
        Style = style,
        DialogResult = result,
    };
}
