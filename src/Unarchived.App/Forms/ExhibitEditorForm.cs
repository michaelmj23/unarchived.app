using Unarchived.App.Controls;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// Edit exhibit (Owner mode): rename with the pencil, pick or create a theme, add, reorder and
/// remove photos, relink missing ones, and set the three toggles. Every change saves immediately;
/// Done just closes.
/// </summary>
public sealed class ExhibitEditorForm : ThemedForm
{
    private readonly GalleryService _service;
    private readonly Exhibit _exhibit;
    private readonly Label _name;
    private readonly FlowLayoutPanel _themes;
    private readonly Label _themeNote;
    private readonly PhotoGrid _grid;
    private readonly Label _photosLabel;
    private readonly FlowLayoutPanel _normalButtons;
    private readonly FlowLayoutPanel _selectButtons;
    private readonly PillButton _select;
    private readonly PillButton _selectAll;
    private readonly PillButton _removeChecked;
    private readonly PillButton _cancelSelect;
    private readonly ToggleSwitch _ambient;
    private readonly ToggleSwitch _favorites;
    private readonly ToggleSwitch _captions;
    private readonly Label _status;
    private readonly System.Windows.Forms.Timer _savedTimer = new() { Interval = 900 };

    public ExhibitEditorForm(GalleryService service, Exhibit exhibit)
    {
        _service = service;
        _exhibit = exhibit;
        Text = "Edit exhibit";
        Size = new Size(1180, 800);
        MinimumSize = new Size(900, 620);
        StartPosition = FormStartPosition.CenterParent;
        ShowInTaskbar = false;
        MinimizeBox = false;
        Padding = new Padding(36, 28, 36, 24);
        KeyPreview = true;

        // ---- Left column ----
        _name = new Label { AutoSize = true, Font = Fonts.Display, Margin = new Padding(0, 0, 8, 0) }.WithRole(ThemeRole.Heading);
        var pencil = new ChipButton("") { AccessibleName = "Rename exhibit", Margin = new Padding(4, 12, 0, 0), Font = new Font("Segoe MDL2 Assets", 10f) };
        pencil.FitToText();
        pencil.Click += (_, _) => Rename();
        var nameRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 14) };
        nameRow.Controls.AddRange([_name, pencil]);

        var themeLabel = new Label { Text = "Theme", AutoSize = true, Margin = new Padding(0, 0, 0, 6) }.WithRole(ThemeRole.Muted);
        _themes = new FlowLayoutPanel { AutoSize = true, Dock = DockStyle.Top, Margin = new Padding(0, 0, 0, 0) };
        _themeNote = new Label { AutoSize = true, Visible = false, Margin = new Padding(0, 0, 0, 8) }.WithRole(ThemeRole.Muted);

        _photosLabel = new Label { Text = PhotosHint, AutoSize = true, Anchor = AnchorStyles.Left, Margin = new Padding(0, 10, 0, 0) }
            .WithRole(ThemeRole.Muted);
        PillButton Button(string text, string name, EventHandler click)
        {
            var b = new PillButton { Text = text, Name = name, Style = PillStyle.Secondary, Height = 34, Margin = new Padding(8, 0, 0, 8) };
            b.FitToText(96);
            b.Click += click;
            return b;
        }
        var add = Button("+ Add photos", "add", (_, _) => AddPhotos(PhotoFlows.PickPhotos(this, multiple: true)));
        add.FitToText(120);
        _select = Button("Select", "select", (_, _) => _grid!.SelectMode = true);
        _select.AccessibleDescription = "Pick several photos to remove them together. Ctrl+click and Ctrl+A also work.";
        _selectAll = Button("Select all", "selectAll", (_, _) => _grid!.CheckAll());
        _removeChecked = Button("Remove", "removeChecked", (_, _) => RemoveChecked());
        _cancelSelect = Button("Cancel", "cancelSelect", (_, _) => _grid!.SelectMode = false);
        _normalButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 10, 0), Anchor = AnchorStyles.Right };
        _normalButtons.Controls.AddRange([_select, add]);
        _selectButtons = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 10, 0), Anchor = AnchorStyles.Right, Visible = false };
        _selectButtons.Controls.AddRange([_selectAll, _cancelSelect, _removeChecked]);
        var photosRow = new TableLayoutPanel { ColumnCount = 3, Dock = DockStyle.Top, AutoSize = true, Margin = new Padding(0, 8, 0, 6) };
        photosRow.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        photosRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        photosRow.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        photosRow.Controls.Add(_photosLabel, 0, 0);
        photosRow.Controls.Add(_normalButtons, 1, 0);
        photosRow.Controls.Add(_selectButtons, 2, 0);

        _grid = new PhotoGrid { Dock = DockStyle.Top };
        _grid.PhotoOpened += (_, photo) => OpenDetails(photo);
        _grid.RemoveRequested += (_, photo) => PhotoFlows.RemovePhotos(this, _service, _exhibit, [photo]);
        _grid.RelinkRequested += (_, photo) => PhotoFlows.ReplacePhoto(this, _service, photo, relink: true);
        _grid.MoveRequested += (_, move) => UiErrors.Run(this, () => _service.MovePhoto(_exhibit, move.From, move.To), "Reordering photos");
        _grid.AddRequested += (_, _) => AddPhotos(PhotoFlows.PickPhotos(this, multiple: true));
        _grid.FilesDropped += (_, files) => AddPhotos(files);
        _grid.SelectionChanged += (_, _) => UpdateSelectionBar();
        _grid.RemoveCheckedRequested += (_, _) => RemoveChecked();
        var gridScroll = new Panel { Dock = DockStyle.Fill, AutoScroll = true, Margin = Padding.Empty, Padding = new Padding(2, 2, 0, 2) };
        gridScroll.Controls.Add(_grid);
        gridScroll.Resize += (_, _) => _grid.Width = gridScroll.ClientSize.Width - 4;

        var left = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 1, Margin = Padding.Empty };
        left.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        foreach (Control c in new Control[] { nameRow, themeLabel, _themes, _themeNote, photosRow })
        {
            left.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            left.Controls.Add(c);
        }
        left.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        left.Controls.Add(gridScroll);

        // ---- Right column ----
        _ambient = new ToggleSwitch { Text = "Ambient backdrop", Checked = exhibit.AmbientBackdrop };
        _favorites = new ToggleSwitch { Text = "Visitor favorites", Checked = exhibit.VisitorFavorites };
        _captions = new ToggleSwitch { Text = "Show captions", Checked = exhibit.ShowCaptions };
        _ambient.CheckedChanged += (_, _) => Toggle(_ambient, v => _service.SetAmbientBackdrop(_exhibit, v), () => _exhibit.AmbientBackdrop);
        _favorites.CheckedChanged += (_, _) => Toggle(_favorites, v => _service.SetVisitorFavorites(_exhibit, v), () => _exhibit.VisitorFavorites);
        _captions.CheckedChanged += (_, _) => Toggle(_captions, v => _service.SetShowCaptions(_exhibit, v), () => _exhibit.ShowCaptions);

        var toggles = new TableLayoutPanel { ColumnCount = 2, Dock = DockStyle.Top, AutoSize = true, Margin = Padding.Empty };
        toggles.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        toggles.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        AddToggle(toggles, _ambient, "Ambient backdrop", "The Showcase background follows each photo's main color.");
        AddToggle(toggles, _favorites, "Visitor favorites", "Visitors can heart photos in Exhibit mode.");
        AddToggle(toggles, _captions, "Show captions", "Title and camera settings appear in the Showcase.");

        _status = new Label { AutoSize = true, Margin = new Padding(0, 4, 0, 0) }.WithRole(ThemeRole.Muted);
        var statusTitle = new Label { Text = "Status", AutoSize = true, Margin = new Padding(0, 18, 0, 2), Font = Fonts.Small }.WithRole(ThemeRole.Muted);

        var panel = new RoundedPanel { Dock = DockStyle.Top, Height = 300, Padding = new Padding(20, 18, 20, 18) };
        var panelStack = new FlowLayoutPanel { Dock = DockStyle.Fill, FlowDirection = FlowDirection.TopDown, WrapContents = false };
        panelStack.Controls.AddRange([toggles, statusTitle, _status]);
        panelStack.Resize += (_, _) => toggles.Width = panelStack.ClientSize.Width;
        panel.Controls.Add(panelStack);

        var done = new PillButton { Text = "Done", Style = PillStyle.Primary, Anchor = AnchorStyles.Right | AnchorStyles.Bottom, Height = 40 };
        done.FitToText(130);
        done.Click += (_, _) => Close();
        CancelButton = done;

        // ---- Root ----
        var root = new TableLayoutPanel { Dock = DockStyle.Fill, ColumnCount = 2, RowCount = 2 };
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        root.ColumnStyles.Add(new ColumnStyle(SizeType.Absolute, 330));
        root.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        root.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        root.Controls.Add(left, 0, 0);
        var rightWrap = new Panel { Dock = DockStyle.Fill, Padding = new Padding(24, 0, 0, 0) };
        rightWrap.Controls.Add(panel);
        root.Controls.Add(rightWrap, 1, 0);
        root.Controls.Add(done, 1, 1);
        Controls.Add(root);

        _savedTimer.Tick += (_, _) =>
        {
            _savedTimer.Stop();
            UpdateStatus(saving: false);
        };
        _service.Changed += OnChanged;
        FormClosed += (_, _) =>
        {
            _service.Changed -= OnChanged;
            _savedTimer.Dispose();
        };

        RefreshAll();
    }

    private const string PhotosHint = "Photos in this exhibit  |  drag to reorder";

    /// <summary>Esc leaves select mode first; only then does it close the editor.</summary>
    protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
    {
        if (keyData == Keys.Escape && _grid.SelectMode)
        {
            _grid.SelectMode = false;
            return true;
        }
        return base.ProcessCmdKey(ref msg, keyData);
    }

    /// <summary>Shows "3 selected" and Select all / Cancel / Remove while selecting, or the normal buttons.</summary>
    private void UpdateSelectionBar()
    {
        bool selecting = _grid.SelectMode;
        int count = _grid.CheckedPhotos.Count;
        _photosLabel.Text = !selecting ? PhotosHint
            : count == 0 ? "Click photos to select them  |  Shift+click for a range"
            : count == 1 ? "1 photo selected" : $"{count} photos selected";
        _removeChecked.Text = count > 1 ? $"Remove {count}" : "Remove";
        _removeChecked.Style = count > 0 ? PillStyle.Primary : PillStyle.Secondary;
        _removeChecked.Enabled = count > 0;
        _removeChecked.FitToText(96);
        _selectAll.Enabled = count < _exhibit.Photos.Count;
        _normalButtons.Visible = !selecting;
        _selectButtons.Visible = selecting;
        _select.Enabled = _exhibit.Photos.Count > 0;
    }

    /// <summary>Removes the checked photos in one step (asking first), then leaves select mode.</summary>
    private void RemoveChecked()
    {
        IReadOnlyList<Photo> photos = _grid.CheckedPhotos;
        if (photos.Count == 0)
            return;
        if (PhotoFlows.RemoveSelectedPhotos(this, _service, _exhibit, photos))
            _grid.SelectMode = false;
    }

    private static void AddToggle(TableLayoutPanel table, ToggleSwitch toggle, string label, string hint)
    {
        var text = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 14) };
        text.Controls.Add(new Label { Text = label, AutoSize = true, Margin = Padding.Empty });
        text.Controls.Add(new Label { Text = hint, AutoSize = true, MaximumSize = new Size(200, 0), Font = Fonts.Small, Margin = new Padding(0, 2, 0, 0) }
            .WithRole(ThemeRole.Muted));
        toggle.Margin = new Padding(8, 0, 0, 0);
        toggle.Anchor = AnchorStyles.Top | AnchorStyles.Right;
        table.RowCount++;
        table.RowStyles.Add(new RowStyle(SizeType.AutoSize));
        table.Controls.Add(text, 0, table.RowCount - 1);
        table.Controls.Add(toggle, 1, table.RowCount - 1);
    }

    private void OnChanged(object? sender, EventArgs e) => UiThread.Post(this, () =>
    {
        // The exhibit may have been deleted elsewhere; nothing else can delete it while this is open.
        if (!_service.Gallery.Exhibits.Contains(_exhibit))
        {
            Close();
            return;
        }
        RefreshAll();
        UpdateStatus(saving: true);
        _savedTimer.Stop();
        _savedTimer.Start();
    });

    private void RefreshAll()
    {
        _name.Text = _exhibit.Name;
        Text = $"Edit exhibit - {_exhibit.Name}";
        RefreshThemes();
        _grid.SetPhotos(_exhibit.Photos.ToList(), _service.IsMissing);
        UpdateSelectionBar();
        UpdateStatus(saving: false);
        ThemeManager.Apply(this);
    }

    private void UpdateStatus(bool saving)
    {
        int count = _exhibit.Photos.Count;
        int missing = _exhibit.Photos.Count(_service.IsMissing);
        string photos = count == 1 ? "1 photo" : $"{count} photos";
        string missingText = missing > 0 ? $" | {missing} not found" : "";
        _status.Text = $"{photos}{missingText} | {(saving ? "Saving..." : "saved")}";
    }

    private void RefreshThemes()
    {
        foreach (Control c in _themes.Controls.Cast<Control>().ToList())
            c.Dispose();
        _themes.Controls.Clear();

        ExhibitTheme current = _service.ResolveTheme(_exhibit);
        foreach (ExhibitTheme theme in _service.Gallery.AllThemes)
        {
            var chip = new ChipButton(theme.Name) { Dot = Palette.Hex(theme.AccentColor), AccentOverride = Palette.Hex(theme.AccentColor) };
            chip.FitToText();
            chip.Selected = !current.IsFallback && ReferenceEquals(theme, current);
            string name = theme.Name;
            chip.Click += (_, _) => UiErrors.Run(this, () => _service.SetExhibitTheme(_exhibit, name), "Changing the theme");
            if (!theme.IsBuiltIn)
                chip.ContextMenuStrip = ThemedMenu.Create(("Delete theme", () => DeleteTheme(name)));
            _themes.Controls.Add(chip);
        }

        var add = new ChipButton("+ New theme") { Dashed = true };
        add.FitToText();
        add.Click += (_, _) => NewTheme();
        _themes.Controls.Add(add);

        _themeNote.Visible = current.IsFallback;
        _themeNote.Text = _exhibit.ThemeName is null
            ? "No theme: this exhibit shows in black. Pick a theme above."
            : $"The theme “{_exhibit.ThemeName}” no longer exists, so this exhibit shows in black.";
    }

    private void Rename()
    {
        using var dialog = new TextPromptDialog("Rename exhibit", "Exhibit name", _exhibit.Name,
            Core.Rules.Limits.ExhibitNameMax, name => _service.RenameExhibit(_exhibit, name));
        dialog.ShowDialog(this);
    }

    private void NewTheme()
    {
        using var dialog = new NewThemeDialog((name, color) =>
        {
            ExhibitTheme theme = _service.AddTheme(name, color);
            _service.SetExhibitTheme(_exhibit, theme.Name);
        });
        dialog.ShowDialog(this);
    }

    private void DeleteTheme(string name)
    {
        if (!MessageDialog.Confirm(this,
                $"Delete the theme “{name}”? Exhibits that use it will have no theme and show in black.",
                "Delete theme", yesText: "Delete", noText: "Cancel"))
        {
            return;
        }
        UiErrors.Run(this, () => _service.DeleteTheme(name), "Deleting a theme");
    }

    private void Toggle(ToggleSwitch toggle, Action<bool> apply, Func<bool> current)
    {
        if (toggle.Checked == current())
            return;
        if (!UiErrors.Run(this, () => apply(toggle.Checked), "Changing an exhibit setting"))
            toggle.Checked = current();
    }

    private void AddPhotos(IReadOnlyList<string> paths) => PhotoFlows.ImportPhotos(this, _service, _exhibit, paths);

    private void OpenDetails(Photo photo)
    {
        using var details = new PhotoDetailsForm(_service, _exhibit, photo);
        details.ShowDialog(this);
    }
}
