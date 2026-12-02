using Unarchived.App.Controls;
using Unarchived.App.Imaging;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// Photo details (Owner mode): 4:3 preview with its type, Rotate, View full screen (F), dominant
/// colors, Replace photo, and the editable fields. Each field saves when you leave it; a bad value
/// shows the rule's message next to the field and is not saved until corrected.
/// </summary>
public sealed class PhotoDetailsForm : ThemedForm
{
    private readonly GalleryService _service;
    private readonly Exhibit _exhibit;
    private readonly Photo _photo;
    private readonly PhotoFrame _preview;
    private readonly FlowLayoutPanel _swatches;
    private readonly TextBox _title = Box(Limits.TitleMax);
    private readonly TextBox _caption = Box(Limits.CaptionMax);
    private readonly TextBox _story;
    private readonly TextBox _aperture = Box(12, "f/1.8");
    private readonly TextBox _iso = Box(6, "800");
    private readonly TextBox _shutter = Box(12, "1/60s");
    private readonly TextBox _focal = Box(10, "35mm");
    private readonly FlowLayoutPanel _tags;
    private readonly TextBox _newTag = Box(Limits.TagMax + 1, "new tag");
    private readonly Dictionary<string, Label> _errors = [];
    private readonly PillButton _fillCamera = new() { Text = "Fill from photo", Style = PillStyle.Secondary, Height = 30, Anchor = AnchorStyles.Right, Margin = new Padding(0, 2, 0, 4) };
    private const string CameraHint = "Filled in from the photo when it has camera data. You can change any of them; blank means unknown.";
    private readonly Label _cameraNote = new Label { Text = CameraHint, AutoSize = true, Font = Fonts.Small, Margin = new Padding(0, 4, 0, 0) }.WithRole(ThemeRole.Muted);

    public PhotoDetailsForm(GalleryService service, Exhibit exhibit, Photo photo)
    {
        _service = service;
        _exhibit = exhibit;
        _photo = photo;
        Text = "Photo details";
        Size = new Size(1180, 800);
        MinimumSize = new Size(960, 680);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        KeyPreview = true;
        Padding = new Padding(36, 28, 36, 24);

        // ---- Left: preview and photo actions ----
        _preview = new PhotoFrame { Dock = DockStyle.Top, ImageSize = 1400, Cursor = Cursors.Hand, AccessibleName = "Photo preview. Click for full screen." };
        _preview.Click += (_, _) => OpenViewer();

        var fullScreen = new PillButton { Text = "View full screen", Style = PillStyle.Secondary };
        fullScreen.FitToText(150);
        fullScreen.Click += (_, _) => OpenViewer();
        var rotate = new PillButton { Text = "↻  Rotate", Style = PillStyle.Secondary };
        rotate.FitToText(110);
        rotate.Click += (_, _) => UiErrors.Run(this, () => _service.RotatePhoto(_photo), "Rotating a photo");
        var replace = new PillButton { Text = "Replace photo", Style = PillStyle.Secondary };
        replace.FitToText(140);
        replace.Click += (_, _) => PhotoFlows.ReplacePhoto(this, _service, _photo, relink: _service.IsMissing(_photo));

        var actions = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 12, 0, 4) };
        foreach (var b in new[] { fullScreen, rotate, replace })
        {
            b.Margin = new Padding(0, 0, 8, 0);
            actions.Controls.Add(b);
        }
        var hint = new Label { Text = "Click the image or press F for full screen.", AutoSize = true, Margin = new Padding(0, 4, 0, 14) }.WithRole(ThemeRole.Muted);
        var colorsLabel = new Label { Text = "Dominant colors (auto)", AutoSize = true, Margin = new Padding(0, 0, 0, 6) }.WithRole(ThemeRole.Muted);
        _swatches = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = Padding.Empty };

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = new Padding(0, 0, 32, 0) };
        foreach (Control c in new Control[] { _preview, actions, hint, colorsLabel, _swatches })
        {
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(c);
        }
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Resize += (_, _) => _preview.Height = Math.Max(120, (left.ClientSize.Width - 4) * 3 / 4);

        // ---- Right: fields ----
        _story = new TextBox
        {
            Multiline = true,
            ScrollBars = ScrollBars.Vertical,
            MaxLength = Limits.StoryMax,
            BorderStyle = BorderStyle.FixedSingle,
            Height = 140,
            Dock = DockStyle.Top,
            AcceptsReturn = true,
        };

        var right = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, AutoScroll = true, Margin = Padding.Empty };
        right.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        void Row(Control c)
        {
            right.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            right.Controls.Add(c);
        }

        Row(FieldLabel("Title"));
        Row(Stretch(_title));
        Row(ErrorLabel(Fields.Title));
        Row(FieldLabel("Caption"));
        Row(Stretch(_caption));
        Row(ErrorLabel(Fields.Caption));

        // "Camera settings" with a "Fill from photo" button for photos imported before EXIF reading.
        var cameraHeader = new TableLayoutPanel { ColumnCount = 2, AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        cameraHeader.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        cameraHeader.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        cameraHeader.Controls.Add(FieldLabel("Camera settings"), 0, 0);
        _fillCamera.FitToText(130);
        _fillCamera.Click += (_, _) => FillCameraFromPhoto();
        cameraHeader.Controls.Add(_fillCamera, 1, 0);
        Row(cameraHeader);
        var camera = new TableLayoutPanel { ColumnCount = 4, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        for (int i = 0; i < 4; i++)
            camera.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 25));
        (string Label, TextBox Box)[] cameraFields = [("Aperture", _aperture), ("ISO", _iso), ("Shutter", _shutter), ("Focal length", _focal)];
        for (int i = 0; i < 4; i++)
        {
            camera.Controls.Add(new Label { Text = cameraFields[i].Label, AutoSize = true, Margin = new Padding(0, 0, 8, 4) }.WithRole(ThemeRole.Muted), i, 0);
            cameraFields[i].Box.Dock = DockStyle.Fill;
            cameraFields[i].Box.Margin = new Padding(0, 0, i < 3 ? 10 : 0, 0);
            camera.Controls.Add(cameraFields[i].Box, i, 1);
        }
        Row(camera);
        Row(_cameraNote);
        Row(ErrorLabel("Camera"));

        Row(FieldLabel("Tags"));
        _tags = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = Padding.Empty };
        Row(_tags);
        Row(ErrorLabel(Fields.Tags));

        Row(FieldLabel("Story behind the shot"));
        Row(_story);
        Row(ErrorLabel(Fields.Story));

        var done = new PillButton { Text = "Done", Style = PillStyle.Primary, Height = 40, Anchor = AnchorStyles.Right };
        done.FitToText(130);
        done.Click += (_, _) => Close();

        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(left, 0, 0);
        root.Controls.Add(right, 1, 0);
        root.Controls.Add(done, 1, 1);
        Controls.Add(root);

        // ---- Autosave on leaving a field ----
        _title.Leave += (_, _) => { if (_title.Text.Trim() != _photo.Title) Save(Fields.Title, () => _service.SetPhotoTitle(_photo, _title.Text)); };
        _caption.Leave += (_, _) => { if (_caption.Text.Trim() != _photo.Caption) Save(Fields.Caption, () => _service.SetPhotoCaption(_photo, _caption.Text)); };
        _story.Leave += (_, _) => { if (_story.Text.Trim() != _photo.Story) Save(Fields.Story, () => _service.SetPhotoStory(_photo, _story.Text)); };
        foreach (TextBox box in new[] { _aperture, _iso, _shutter, _focal })
            box.Leave += (_, _) => SaveCamera();
        _newTag.KeyDown += (_, e) =>
        {
            if (e.KeyCode == Keys.Enter)
            {
                AddTag();
                e.SuppressKeyPress = true;
            }
        };

        _service.Changed += OnChanged;
        FormClosing += OnClosing;
        FormClosed += (_, _) => _service.Changed -= OnChanged;

        LoadFields();
        RefreshPhoto();
    }

    // ---- Building blocks ----

    private static TextBox Box(int maxLength, string? placeholder = null) => new()
    {
        MaxLength = maxLength,
        BorderStyle = BorderStyle.FixedSingle,
        PlaceholderText = placeholder ?? "",
    };

    private static Control Stretch(TextBox box)
    {
        box.Dock = DockStyle.Top;
        return box;
    }

    private static Label FieldLabel(string text) =>
        new() { Text = text, AutoSize = true, Font = Fonts.Label, Margin = new Padding(0, 6, 0, 4) };

    private Label ErrorLabel(string field)
    {
        var label = new Label { AutoSize = true, Visible = false, Margin = new Padding(0, 2, 0, 6) }.WithRole(ThemeRole.Error);
        _errors[field] = label;
        return label;
    }

    private void ShowError(string field, string? message)
    {
        Label label = _errors[field];
        label.Text = message ?? "";
        label.Visible = message is not null;
    }

    // ---- Loading ----

    private void LoadFields()
    {
        _title.Text = _photo.Title;
        _caption.Text = _photo.Caption;
        _story.Text = _photo.Story;
        _aperture.Text = _photo.Camera.Aperture;
        _iso.Text = _photo.Camera.Iso?.ToString() ?? "";
        _shutter.Text = _photo.Camera.ShutterSpeed;
        _focal.Text = _photo.Camera.FocalLength;
        RefreshTags();
    }

    private void RefreshPhoto()
    {
        _preview.SetPhoto(_photo.FilePath, _photo.Rotation);
        bool missing = _service.IsMissing(_photo);
        _fillCamera.Enabled = !missing;
        DisabledTips.Set(_fillCamera, missing ? "The photo's file is missing. Relink it first." : null);
        _preview.CornerTag = _photo.TypeLabel;
        _preview.Invalidate();
        Text = $"Photo details - {_photo.Title}";

        foreach (Control c in _swatches.Controls.Cast<Control>().ToList())
            c.Dispose();
        _swatches.Controls.Clear();
        foreach (string hex in _photo.DominantColors)
            _swatches.Controls.Add(new ColorDot(Palette.Hex(hex)) { Margin = new Padding(0, 0, 10, 0), AccessibleName = hex });
        if (_photo.DominantColors.Count == 0)
            _swatches.Controls.Add(new Label { Text = "Not available", AutoSize = true }.WithRole(ThemeRole.Muted));
    }

    private void RefreshTags()
    {
        foreach (Control c in _tags.Controls.Cast<Control>().Where(c => c != _newTag).ToList())
            c.Dispose();
        _tags.Controls.Clear();

        foreach (string tag in _photo.Tags)
        {
            var chip = new ChipButton($"#{tag}  ✕") { Selected = true, AccessibleName = $"Remove tag {tag}" };
            chip.FitToText();
            string t = tag;
            chip.Click += (_, _) => Save(Fields.Tags, () => _service.RemovePhotoTag(_photo, t));
            _tags.Controls.Add(chip);
        }

        var add = new ChipButton("+ tag") { Dashed = true };
        add.FitToText();
        add.Click += (_, _) =>
        {
            _newTag.Visible = true;
            _newTag.Focus();
        };
        _newTag.Width = 120;
        _newTag.Margin = new Padding(0, 2, 8, 8);
        _newTag.Visible = false;
        _tags.Controls.Add(add);
        _tags.Controls.Add(_newTag);
        ThemeManager.Apply(_tags);
    }

    private void OnChanged(object? sender, EventArgs e) => UiThread.Post(this, () =>
    {
        if (_service.FindExhibitOf(_photo) is null)
        {
            Close();
            return;
        }
        RefreshPhoto();
        RefreshTags();
    });

    // ---- Saving ----

    private bool Save(string field, Action save)
    {
        try
        {
            save();
            ShowError(field, null);
            return true;
        }
        catch (RuleViolationException ex)
        {
            ShowError(field, ex.Message);
            return false;
        }
        catch (Exception ex)
        {
            UiErrors.Report(this, ex, "Saving photo details");
            return false;
        }
    }

    /// <summary>Reads the photo's camera data and fills only the blank fields.</summary>
    private void FillCameraFromPhoto()
    {
        SaveCamera(); // keep anything typed first
        int filled = 0;
        if (!UiErrors.Run(this, () => filled = _service.FillCameraFromFile(_photo), "Reading camera settings"))
            return;
        _aperture.Text = _photo.Camera.Aperture;
        _iso.Text = _photo.Camera.Iso?.ToString() ?? "";
        _shutter.Text = _photo.Camera.ShutterSpeed;
        _focal.Text = _photo.Camera.FocalLength;
        _cameraNote.Text = filled switch
        {
            0 => "Nothing to add: this photo has no camera data for the blank fields.",
            1 => "Filled 1 setting from the photo.",
            _ => $"Filled {filled} settings from the photo.",
        };
    }

    private bool SaveCamera()
    {
        // Nothing changed: don't re-save (keeps the "Saving..." indicator honest).
        var c = _photo.Camera;
        if (_aperture.Text.Trim() == c.Aperture && _iso.Text.Trim() == (c.Iso?.ToString() ?? "")
            && _shutter.Text.Trim() == c.ShutterSpeed && _focal.Text.Trim() == c.FocalLength)
        {
            return true;
        }

        bool ok = Save("Camera", () => _service.SetPhotoCamera(_photo, _aperture.Text, _iso.Text, _shutter.Text, _focal.Text));
        if (ok)
        {
            // Show the tidied values ("1/60" becomes "1/60s").
            _aperture.Text = _photo.Camera.Aperture;
            _iso.Text = _photo.Camera.Iso?.ToString() ?? "";
            _shutter.Text = _photo.Camera.ShutterSpeed;
            _focal.Text = _photo.Camera.FocalLength;
        }
        return ok;
    }

    private void AddTag()
    {
        string text = _newTag.Text;
        if (string.IsNullOrWhiteSpace(text))
        {
            _newTag.Visible = false;
            return;
        }
        if (Save(Fields.Tags, () => _service.AddPhotoTag(_photo, text)))
            _newTag.Text = "";
    }

    /// <summary>Saves every field one last time; if any is still invalid, asks before closing.</summary>
    private void OnClosing(object? sender, FormClosingEventArgs e)
    {
        bool ok = true;
        if (_title.Text.Trim() != _photo.Title)
            ok &= Save(Fields.Title, () => _service.SetPhotoTitle(_photo, _title.Text));
        if (_caption.Text.Trim() != _photo.Caption)
            ok &= Save(Fields.Caption, () => _service.SetPhotoCaption(_photo, _caption.Text));
        if (_story.Text.Trim() != _photo.Story)
            ok &= Save(Fields.Story, () => _service.SetPhotoStory(_photo, _story.Text));
        ok &= SaveCamera();
        ok &= _errors.Values.All(l => !l.Visible);

        if (!ok && !MessageDialog.Confirm(this, "Some fields have errors and weren't saved. Close anyway?",
                "Photo details", yesText: "Close anyway", noText: "Keep editing"))
        {
            e.Cancel = true;
        }
    }

    // ---- Keyboard and full screen ----

    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.F && ActiveControl is not TextBox)
        {
            OpenViewer();
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    private void OpenViewer()
    {
        var photos = _service.VisiblePhotos(_exhibit);
        using var viewer = new PhotoViewerForm(_exhibit.Name, photos, Math.Max(0, photos.ToList().IndexOf(_photo)), _service.IsMissing);
        viewer.ShowDialog(this);
    }

    /// <summary>A round color swatch.</summary>
    private sealed class ColorDot : Control
    {
        private readonly Color _color;

        public ColorDot(Color color)
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true);
            _color = color;
            Size = new Size(30, 30);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            e.Graphics.Clear(Drawing.BackgroundBehind(this));
            Drawing.Smooth(e.Graphics);
            using var brush = new SolidBrush(_color);
            e.Graphics.FillEllipse(brush, 1, 1, Width - 3, Height - 3);
            using var pen = new Pen(ThemeManager.Current.Border);
            e.Graphics.DrawEllipse(pen, 1, 1, Width - 3, Height - 3);
        }
    }
}
