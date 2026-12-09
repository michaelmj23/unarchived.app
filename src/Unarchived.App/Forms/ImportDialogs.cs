using System.Globalization;
using Unarchived.App.Controls;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>
/// Before import completes, the owner picks Landscape, Portrait or Street. With several photos a
/// toggle chooses between <b>Same type for all</b> (one dropdown, the default) and <b>Choose for
/// each</b> (a list with a small preview of each photo). Switching keeps the choices made.
/// </summary>
public sealed class ImportTypeDialog : DialogForm
{
    private const int ListMaxHeight = 360;

    private readonly IReadOnlyList<string> _paths;
    private readonly ComboBox _allType;
    private readonly SegmentedControl? _mode;
    private readonly Panel _samePanel;
    private readonly Panel? _eachPanel;
    private readonly Label? _eachHint;
    private TypeChoiceList? _list;
    private bool _listTouched;

    public ImportTypeDialog(IReadOnlyList<string> paths)
        : base("Add photos")
    {
        _paths = paths;
        AddHeading(paths.Count == 1 ? "Add 1 photo" : $"Add {paths.Count} photos");
        AddText(paths.Count == 1
            ? "Choose a type for this photo. The type can't be changed later."
            : "Choose a type. The type can't be changed later.", muted: true);

        if (paths.Count > 1)
        {
            _mode = new SegmentedControl
            {
                Items = ["Same type for all", "Choose for each"],
                Width = 380,
                Margin = new Padding(0, 0, 0, 12),
                AccessibleName = "How to choose types",
            };
            AddRow(_mode);
        }

        // ---- Same type for all ----
        _allType = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 160, FlatStyle = FlatStyle.Flat, AccessibleName = "Type" };
        _allType.Items.AddRange(Enum.GetNames<PhotoType>());
        _allType.SelectedIndex = 0;
        _allType.BackColor = ThemeManager.Current.Input;
        _allType.ForeColor = ThemeManager.Current.Text;
        var sameRow = new FlowLayoutPanel { AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink, WrapContents = false, Margin = new Padding(0, 0, 0, 4) };
        sameRow.Controls.Add(new Label
        {
            Text = paths.Count == 1 ? "Type" : $"All {paths.Count} photos are",
            AutoSize = true,
            Margin = new Padding(0, 6, 10, 0),
        });
        sameRow.Controls.Add(_allType);
        _samePanel = AddRow(sameRow);

        // ---- Choose for each (built the first time it's shown) ----
        if (_mode is not null)
        {
            _eachHint = new Label
            {
                Text = "Click a type for each photo, or use the arrow keys and L, P, S.",
                AutoSize = true,
                MaximumSize = new Size(380, 0),
                Visible = false,
                Margin = new Padding(0, 0, 0, 8),
            }.WithRole(ThemeRole.Muted);
            AddRow(_eachHint);
            _eachPanel = new Panel { Width = 380, Height = 0, AutoScroll = true, Visible = false, Margin = new Padding(0, 0, 0, 4) };
            AddRow(_eachPanel);
            _mode.SelectionChanged += (_, _) => ShowMode(_mode.SelectedIndex == 1);
        }

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var import = CreateButton("Add photos", PillStyle.Primary, DialogResult.OK);
        AddButtons(cancel, import);
        AcceptButton = import;
        CancelButton = cancel;
    }

    /// <summary>True while "Choose for each" is showing.</summary>
    public bool ChoosingEach => _mode?.SelectedIndex == 1;

    /// <summary>The type chosen in "Same type for all" (or for a single photo).</summary>
    public PhotoType SameType
    {
        get => Enum.Parse<PhotoType>((string)_allType.SelectedItem!);
        set => _allType.SelectedItem = value.ToString();
    }

    /// <summary>Switches between the two ways of choosing (what the toggle does).</summary>
    public void ChooseEach(bool each)
    {
        if (_mode is not null)
            _mode.SelectedIndex = each ? 1 : 0;
    }

    /// <summary>Sets one photo's type in "Choose for each" (what clicking its button does).</summary>
    public void SetType(int index, PhotoType type)
    {
        ChooseEach(true);
        _list?.SetType(index, type);
    }

    public IReadOnlyList<PhotoImport> Imports =>
        ChoosingEach && _list is not null
            ? _paths.Select((path, i) => new PhotoImport(path, _list.Types[i])).ToList()
            : _paths.Select(path => new PhotoImport(path, SameType)).ToList();

    private void ShowMode(bool each)
    {
        SuspendLayout();
        if (each)
        {
            if (_list is null)
            {
                _list = new TypeChoiceList { Location = Point.Empty };
                _list.SetPhotos(_paths, SameType);
                _list.TypeChanged += (_, _) => _listTouched = true;
                ThemeManager.Apply(_list);
                _eachPanel!.Controls.Add(_list);
            }
            else if (!_listTouched)
            {
                _list.SetAll(SameType); // nothing picked one by one yet: start from the "all" choice
            }
            int listHeight = _list.Count * _list.RowHeight;
            bool scrolls = listHeight > ListMaxHeight;
            _eachPanel!.Height = Math.Min(listHeight, ListMaxHeight);
            _list.Width = _eachPanel.Width - (scrolls ? SystemInformation.VerticalScrollBarWidth + 4 : 0);
        }
        _samePanel.Visible = !each;
        _eachHint!.Visible = each;
        _eachPanel!.Visible = each;
        ResumeLayout(true);
        if (each)
            _list!.Focus();
    }
}

/// <summary>Runs an import (or any long task) off the UI thread with a progress bar. Closes itself when done.</summary>
public sealed class ProgressDialog : DialogForm
{
    private readonly ProgressBar _bar;
    private readonly Label _status;
    private readonly int _total;
    private readonly Func<IProgress<int>, Task> _work;

    public ProgressDialog(string title, int total, Func<IProgress<int>, Task> work)
        : base(title)
    {
        _total = Math.Max(1, total);
        _work = work;
        ControlBox = false;
        AddHeading(title);
        _status = AddText(StatusText(0), muted: true);
        _bar = AddRow(new ProgressBar { Maximum = _total, Width = 380, Height = 10, Style = ProgressBarStyle.Continuous });
        Shown += async (_, _) => await RunAsync();
    }

    /// <summary>The error the work ended with, if any.</summary>
    public Exception? Error { get; private set; }

    private string StatusText(int done) =>
        string.Create(CultureInfo.InvariantCulture, $"Copying {Math.Min(done + 1, _total)} of {_total}...");

    private async Task RunAsync()
    {
        var progress = new Progress<int>(done =>
        {
            _bar.Value = Math.Min(done, _total);
            _status.Text = StatusText(done);
        });
        try
        {
            await _work(progress);
            DialogResult = DialogResult.OK;
        }
        catch (Exception ex)
        {
            Error = ex;
            DialogResult = DialogResult.Abort;
        }
    }
}
