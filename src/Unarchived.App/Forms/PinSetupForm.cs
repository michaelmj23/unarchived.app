using Unarchived.App.Controls;
using Unarchived.Core.Rules;
using Unarchived.Core.Security;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// First launch (or after pin.dat was lost): create the 4-digit PIN that locks Owner mode,
/// plus a security question for Forgot PIN.
/// </summary>
public sealed class PinSetupForm : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _pin = CreatePinBox();
    private readonly TextBox _confirm = CreatePinBox();
    private readonly TextBox _question = CreateTextBox(PinRules.QuestionMax);
    private readonly TextBox _answer = CreateTextBox(PinRules.AnswerMax);
    private readonly Label _pinError;
    private readonly Label _confirmError;
    private readonly Label _questionError;
    private readonly Label _answerError;

    public PinSetupForm(GalleryService service, bool firstLaunch)
        : base("Set up your PIN")
    {
        _service = service;

        AddHeading(firstLaunch ? "Welcome to Unarchived" : "Set a new PIN");
        AddText(firstLaunch
            ? "Owner mode is where you build your exhibits. Lock it with a 4-digit PIN so visitors in Exhibit mode can only look, not edit."
            : "Your PIN file is missing or couldn't be read, so you need a new PIN. Your gallery is safe and nothing was removed.");

        _pinError = AddField("PIN (4 digits)", _pin);
        _confirmError = AddField("Confirm PIN", _confirm);
        _questionError = AddField("Security question", _question);
        _answerError = AddField("Answer", _answer, hint: PinRules.RecoveryNote);
        _question.PlaceholderText = "e.g. What was your first camera?";

        var save = CreateButton("Save PIN", PillStyle.Primary);
        save.Click += (_, _) => Save();
        AddButtons(save);
        AcceptButton = save;
    }

    private void Save()
    {
        foreach (var error in new[] { _pinError, _confirmError, _questionError, _answerError })
            ShowError(error, null);

        if (!PinRules.IsValidPin(_pin.Text))
        {
            ShowError(_pinError, PinRules.PinInvalid);
            _pin.Focus();
            return;
        }
        if (_confirm.Text != _pin.Text)
        {
            ShowError(_confirmError, "The two PINs don't match.");
            _confirm.Focus();
            return;
        }

        try
        {
            _service.SetUpPin(_pin.Text, _question.Text, _answer.Text);
            DialogResult = DialogResult.OK;
        }
        catch (RuleViolationException ex)
        {
            (Label label, Control input) = ex.Field switch
            {
                "SecurityQuestion" => (_questionError, (Control)_question),
                "SecurityAnswer" => (_answerError, _answer),
                _ => (_pinError, _pin),
            };
            ShowError(label, ex.Message);
            input.Focus();
        }
    }
}
