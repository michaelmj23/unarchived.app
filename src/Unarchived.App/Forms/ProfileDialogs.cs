using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Rules;
using Unarchived.Core.Security;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// Edit profile: photo (choose and crop, or remove), name and specialties. The photo saves as soon
/// as it is cropped; name and specialties save on Save, each with its own error line.
/// </summary>
public sealed class EditProfileDialog : DialogForm
{
    private readonly GalleryService _service;
    private readonly TextBox _name = CreateTextBox(Limits.ProfileNameMax);
    private readonly TextBox _specialties = CreateTextBox(200);
    private readonly Label _nameError;
    private readonly Label _specialtiesError;
    private readonly AvatarCircle _avatar = new() { Size = new Size(96, 96), Margin = new Padding(0, 0, 18, 0) };
    private readonly PillButton _removePhoto = new() { Text = "Remove photo", Style = PillStyle.Secondary, Margin = new Padding(0, 8, 0, 0) };

    public EditProfileDialog(GalleryService service)
        : base("Edit profile")
    {
        _service = service;
        AddHeading("Edit profile");

        // Photo: choose and crop (moved here from the Profile page).
        var changePhoto = new PillButton { Text = "Change photo...", Style = PillStyle.Primary, Margin = Padding.Empty };
        changePhoto.FitToText(150);
        changePhoto.Click += (_, _) => ChangePhoto();
        _removePhoto.FitToText(150);
        _removePhoto.Click += (_, _) => RemovePhoto();
        var photoButtons = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 14, 0, 0) };
        photoButtons.Controls.AddRange([changePhoto, _removePhoto]);
        var photoRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 12) };
        photoRow.Controls.AddRange([_avatar, photoButtons]);
        AddRow(photoRow);
        ShowAvatar();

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

    private void ShowAvatar()
    {
        var profile = _service.Gallery.Profile;
        _avatar.SetAvatar(profile.IsSaved ? profile.Initials : (profile.Name.Length > 0 ? profile.Name[..1].ToUpperInvariant() : "?"), profile.AvatarPath);
        _removePhoto.Visible = profile.AvatarPath is not null;
    }

    /// <summary>Pick a JPG or PNG, crop it in a circle, and use just that part.</summary>
    private void ChangePhoto()
    {
        string? path = PhotoFlows.PickPhotos(this, multiple: false, "Choose a profile photo").FirstOrDefault();
        if (path is null)
            return;
        if (!PhotoRules.IsSupportedImage(path))
        {
            MessageDialog.Show(this, RuleMessages.UnsupportedImage);
            return;
        }

        Image? photo = ImageCache.Get(path, ImageCache.Display);
        if (photo is null)
        {
            MessageDialog.Show(this, $"'{PhotoRules.GetFileName(path)}' isn't a readable photo.");
            return;
        }

        using var crop = new CropDialog(photo);
        if (crop.ShowDialog(this) != DialogResult.OK)
            return;

        string? old = _service.Gallery.Profile.AvatarPath;
        if (UiErrors.Run(this, () => _service.SetAvatarCropped(path, crop.CropRegion), "Changing the profile photo"))
        {
            ImageCache.Forget(old);
            ImageCache.Forget(path);
            ShowAvatar();
        }
    }

    private void RemovePhoto()
    {
        if (UiErrors.Run(this, _service.ClearAvatar, "Removing the profile photo"))
            ShowAvatar();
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
