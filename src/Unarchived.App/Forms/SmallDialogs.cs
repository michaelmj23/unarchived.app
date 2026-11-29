using Unarchived.App.Controls;
using Unarchived.App.Theming;
using Unarchived.Core.Rules;

namespace Unarchived.App.Forms;

/// <summary>
/// Asks for one line of text and applies it right away. <paramref name="apply"/> calls the service;
/// a broken rule is shown under the box and the dialog stays open.
/// </summary>
public sealed class TextPromptDialog : DialogForm
{
    private readonly TextBox _box;
    private readonly Label _error;
    private readonly Action<string> _apply;

    public TextPromptDialog(string title, string label, string initial, int maxLength, Action<string> apply, string okText = "Save")
        : base(title)
    {
        _apply = apply;
        AddHeading(title);
        _box = CreateTextBox(maxLength);
        _box.Text = initial;
        _error = AddField(label, _box);

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var ok = CreateButton(okText, PillStyle.Primary);
        ok.Click += (_, _) => Submit();
        AddButtons(cancel, ok);
        AcceptButton = ok;
        CancelButton = cancel;
        Shown += (_, _) =>
        {
            _box.Focus();
            _box.SelectAll();
        };
    }

    private void Submit()
    {
        try
        {
            _apply(_box.Text);
            DialogResult = DialogResult.OK;
        }
        catch (RuleViolationException ex)
        {
            ShowError(_error, ex.Message);
            _box.Focus();
        }
    }
}

/// <summary>"+ New theme": a name and one of six accent colors. Saves immediately.</summary>
public sealed class NewThemeDialog : DialogForm
{
    private static readonly (string Name, string Hex)[] Swatches =
        [("Blue", "#2F80D9"), ("Red", "#E04848"), ("Amber", "#E8A33D"), ("Green", "#5FA86A"), ("Purple", "#7A5CC4"), ("Charcoal", "#333333")];

    private readonly TextBox _name = CreateTextBox(Limits.ThemeNameMax);
    private readonly Label _nameError;
    private readonly Label _colorError;
    private readonly List<ChipButton> _swatches = [];
    private readonly Action<string, string> _apply;
    private string _color = Swatches[0].Hex;

    public NewThemeDialog(Action<string, string> apply)
        : base("New theme")
    {
        _apply = apply;
        AddHeading("New theme");
        _name.PlaceholderText = "e.g. Monochrome";
        _nameError = AddField("Name", _name);

        AddRow(new Label { Text = "Accent color", Font = Fonts.Label, AutoSize = true, Margin = new Padding(0, 4, 0, 6) });
        var row = new FlowLayoutPanel { AutoSize = true, MaximumSize = new Size(380, 0), WrapContents = true, Margin = Padding.Empty };
        foreach (var (name, hex) in Swatches)
        {
            var chip = new ChipButton(name) { Dot = Palette.Hex(hex), AccessibleName = $"Accent {name}", Tag = hex };
            chip.FitToText();
            chip.Selected = hex == _color;
            chip.Click += (_, _) => Select(hex);
            _swatches.Add(chip);
            row.Controls.Add(chip);
        }
        AddRow(row);
        _colorError = AddRow(new Label { AutoSize = true, Visible = false }.WithRole(ThemeRole.Error));
        AddText("Saved themes are kept for all exhibits.", muted: true, bottom: 0);

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var save = CreateButton("Save theme", PillStyle.Primary);
        save.Click += (_, _) => Submit();
        AddButtons(cancel, save);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Select(string hex)
    {
        _color = hex;
        foreach (ChipButton chip in _swatches)
            chip.Selected = (string?)chip.Tag == hex;
    }

    private void Submit()
    {
        ShowError(_nameError, null);
        ShowError(_colorError, null);
        try
        {
            _apply(_name.Text, _color);
            DialogResult = DialogResult.OK;
        }
        catch (RuleViolationException ex)
        {
            ShowError(ex.Field == Fields.AccentColor ? _colorError : _nameError, ex.Message);
            _name.Focus();
        }
    }
}
