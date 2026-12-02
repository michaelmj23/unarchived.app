using System.Globalization;
using Unarchived.App.Controls;
using Unarchived.App.Theming;
using Unarchived.Core.Security;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>Asks for the PIN when switching from Exhibit mode back to Owner mode.</summary>
public sealed class PinPromptForm : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _pin = CreatePinBox();
    private readonly Label _error;
    private readonly PillButton _unlock;
    private readonly System.Windows.Forms.Timer _lockTimer = new() { Interval = 500 };

    /// <param name="closingApp">True when the PIN is asked because someone is closing the app in Exhibit mode.</param>
    public PinPromptForm(GalleryService service, bool closingApp = false)
        : base(closingApp ? "Close Unarchived" : "Switch to Owner mode")
    {
        _service = service;

        AddHeading(closingApp ? "Close Unarchived" : "Switch to Owner mode");
        AddText(closingApp
            ? "Unarchived is in Exhibit mode, so visitors can't close it. Enter your PIN to close it."
            : "Enter your 4-digit PIN to edit your exhibits.", muted: true);
        _error = AddField("PIN", _pin);

        var forgot = new LinkLabel { Text = "Forgot PIN?", AutoSize = true, Margin = new Padding(0, 0, 0, 4) };
        forgot.LinkClicked += (_, _) =>
        {
            using var dialog = new ForgotPinForm(_service);
            dialog.ShowDialog(this);
            _pin.Focus();
        };
        AddRow(forgot);

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        _unlock = CreateButton(closingApp ? "Close app" : "Unlock", PillStyle.Primary);
        _unlock.Click += (_, _) => Submit();
        AddButtons(cancel, _unlock);
        AcceptButton = _unlock;
        CancelButton = cancel;

        _lockTimer.Tick += (_, _) => RefreshLock();
        Shown += (_, _) =>
        {
            RefreshLock();
            _pin.Focus();
        };
        FormClosed += (_, _) => _lockTimer.Dispose();
    }

    private void Submit()
    {
        PinCheckResult result = _service.SwitchToOwnerMode(_pin.Text);
        if (result.Succeeded)
        {
            DialogResult = DialogResult.OK;
            return;
        }

        _pin.Clear();
        ShowError(_error, result.Message);
        RefreshLock();
        _pin.Focus();
    }

    /// <summary>While locked, the box and button are disabled and the countdown is shown.</summary>
    private void RefreshLock()
    {
        TimeSpan? left = _service.PinLockRemaining;
        bool locked = left is not null;
        _pin.Enabled = !locked;
        _unlock.Enabled = !locked;

        if (locked)
        {
            int seconds = (int)Math.Ceiling(left!.Value.TotalSeconds);
            ShowError(_error, string.Create(CultureInfo.InvariantCulture,
                $"Too many wrong PINs. Try again in {seconds} second{(seconds == 1 ? "" : "s")}."));
            _lockTimer.Start();
        }
        else if (_lockTimer.Enabled)
        {
            _lockTimer.Stop();
            ShowError(_error, null);
            _pin.Focus();
        }
    }
}

/// <summary>Forgot PIN: answer the security question to see the PIN. Nothing is reset.</summary>
public sealed class ForgotPinForm : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _answer = CreateTextBox(PinRules.AnswerMax);
    private readonly Label _error;
    private readonly Label _result;
    private readonly PillButton _show;
    private readonly System.Windows.Forms.Timer _lockTimer = new() { Interval = 500 };

    public ForgotPinForm(GalleryService service)
        : base("Forgot PIN")
    {
        _service = service;

        AddHeading("Forgot PIN?");
        AddText("Answer your security question to see your PIN.", muted: true);
        AddRow(new Label
        {
            Text = service.SecurityQuestion ?? "",
            Font = Fonts.Label,
            AutoSize = true,
            MaximumSize = new Size(380, 0),
            Margin = new Padding(0, 0, 0, 4),
        });
        _error = AddField("Your answer", _answer);
        _result = AddRow(new Label { AutoSize = true, Font = Fonts.Title, Visible = false, Margin = new Padding(0, 4, 0, 4) }
            .WithRole(ThemeRole.Accent));

        var close = CreateButton("Close", PillStyle.Secondary, DialogResult.Cancel);
        _show = CreateButton("Show PIN", PillStyle.Primary);
        _show.Click += (_, _) => Submit();
        AddButtons(close, _show);
        AcceptButton = _show;
        CancelButton = close;

        _lockTimer.Tick += (_, _) => RefreshLock();
        Shown += (_, _) =>
        {
            RefreshLock();
            _answer.Focus();
        };
        FormClosed += (_, _) => _lockTimer.Dispose();
    }

    private void Submit()
    {
        PinCheckResult result = _service.AnswerSecurityQuestion(_answer.Text);
        if (result.Succeeded)
        {
            ShowError(_error, null);
            _result.Text = result.Message;
            _result.Visible = true;
            _answer.Enabled = false;
            _show.Enabled = false;
            AcceptButton = CancelButton;
            return;
        }

        ShowError(_error, result.Message);
        _answer.SelectAll();
        RefreshLock();
    }

    private void RefreshLock()
    {
        if (_result.Visible)
            return;
        TimeSpan? left = _service.ForgotPinLockRemaining;
        bool locked = left is not null;
        _answer.Enabled = !locked;
        _show.Enabled = !locked;

        if (locked)
        {
            int seconds = (int)Math.Ceiling(left!.Value.TotalSeconds);
            ShowError(_error, string.Create(CultureInfo.InvariantCulture,
                $"Too many wrong answers. Try again in {seconds} second{(seconds == 1 ? "" : "s")}."));
            _lockTimer.Start();
        }
        else if (_lockTimer.Enabled)
        {
            _lockTimer.Stop();
            ShowError(_error, null);
            _answer.Focus();
        }
    }
}
