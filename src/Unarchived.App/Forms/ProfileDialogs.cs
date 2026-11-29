using Unarchived.App.Controls;
using Unarchived.Core.Rules;
using Unarchived.Core.Security;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>Edit profile: name and specialties. Each saves through the service with its own error line.</summary>
public sealed class EditProfileDialog : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _name = CreateTextBox(Limits.ProfileNameMax);
    private readonly TextBox _specialties = CreateTextBox(200);
    private readonly Label _nameError;
    private readonly Label _specialtiesError;

    public EditProfileDialog(GalleryService service)
        : base("Edit profile")
    {
        _service = service;
        AddHeading("Edit profile");
        _name.Text = service.Gallery.Profile.Name;
        _specialties.Text = string.Join(", ", service.Gallery.Profile.Specialties);
        _nameError = AddField("Name", _name);
        _specialtiesError = AddField("Specialties", _specialties, hint: $"Up to {Limits.SpecialtiesMax}, separated by commas. For example: Street, Portrait, Night");

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var save = CreateButton("Save", PillStyle.Primary);
        save.Click += (_, _) => Submit();
        AddButtons(cancel, save);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Submit()
    {
        ShowError(_nameError, null);
        ShowError(_specialtiesError, null);
        bool ok = Try(_nameError, () => _service.SetProfileName(_name.Text));
        ok &= Try(_specialtiesError, () => _service.SetProfileSpecialties(_specialties.Text.Split(',')));
        if (ok)
            DialogResult = DialogResult.OK;
    }

    private bool Try(Label error, Action save)
    {
        try
        {
            save();
            return true;
        }
        catch (RuleViolationException ex)
        {
            ShowError(error, ex.Message);
            return false;
        }
    }
}

/// <summary>Security → Change PIN. The current PIN is checked first.</summary>
public sealed class ChangePinDialog : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _current = CreatePinBox();
    private readonly TextBox _new = CreatePinBox();
    private readonly TextBox _confirm = CreatePinBox();
    private readonly Label _currentError;
    private readonly Label _newError;
    private readonly Label _confirmError;

    public ChangePinDialog(GalleryService service)
        : base("Change PIN")
    {
        _service = service;
        AddHeading("Change PIN");
        _currentError = AddField("Current PIN", _current);
        _newError = AddField("New PIN (4 digits)", _new);
        _confirmError = AddField("Confirm new PIN", _confirm);

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var save = CreateButton("Change PIN", PillStyle.Primary);
        save.Click += (_, _) => Submit();
        AddButtons(cancel, save);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Submit()
    {
        ShowError(_currentError, null);
        ShowError(_newError, null);
        ShowError(_confirmError, null);
        if (!PinRules.IsValidPin(_new.Text))
        {
            ShowError(_newError, PinRules.PinInvalid);
            return;
        }
        if (_new.Text != _confirm.Text)
        {
            ShowError(_confirmError, "The two PINs don't match.");
            return;
        }

        PinCheckResult result = _service.ChangePin(_current.Text, _new.Text);
        if (!result.Succeeded)
        {
            ShowError(_currentError, result.Message);
            _current.Clear();
            _current.Focus();
            return;
        }
        MessageDialog.Show(this, "Your PIN was changed. Use the new PIN the next time you switch to Owner mode.");
        DialogResult = DialogResult.OK;
    }
}

/// <summary>Security → Change security question. The current PIN is checked first.</summary>
public sealed class ChangeQuestionDialog : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _current = CreatePinBox();
    private readonly TextBox _question = CreateTextBox(PinRules.QuestionMax);
    private readonly TextBox _answer = CreateTextBox(PinRules.AnswerMax);
    private readonly Label _currentError;
    private readonly Label _questionError;
    private readonly Label _answerError;

    public ChangeQuestionDialog(GalleryService service)
        : base("Change security question")
    {
        _service = service;
        AddHeading("Change security question");
        _currentError = AddField("Current PIN", _current);
        _questionError = AddField("New security question", _question);
        _answerError = AddField("Answer", _answer, hint: PinRules.RecoveryNote);

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var save = CreateButton("Save", PillStyle.Primary);
        save.Click += (_, _) => Submit();
        AddButtons(cancel, save);
        AcceptButton = save;
        CancelButton = cancel;
    }

    private void Submit()
    {
        ShowError(_currentError, null);
        ShowError(_questionError, null);
        ShowError(_answerError, null);
        try
        {
            PinCheckResult result = _service.ChangeSecurityQuestion(_current.Text, _question.Text, _answer.Text);
            if (!result.Succeeded)
            {
                ShowError(_currentError, result.Message);
                _current.Clear();
                _current.Focus();
                return;
            }
            DialogResult = DialogResult.OK;
        }
        catch (RuleViolationException ex)
        {
            ShowError(ex.Field == "SecurityAnswer" ? _answerError : _questionError, ex.Message);
        }
    }
}
