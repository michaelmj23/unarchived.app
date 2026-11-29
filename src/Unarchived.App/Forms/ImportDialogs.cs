using System.Globalization;
using Unarchived.App.Controls;
using Unarchived.App.Theming;
using Unarchived.Core.Models;
using Unarchived.Core.Rules;
using Unarchived.Core.Services;

namespace Unarchived.App.Forms;

/// <summary>Before import completes, the owner picks Landscape, Portrait or Street for each photo.</summary>
public sealed class ImportTypeDialog : DialogForm
{
    private static readonly string[] TypeNames = Enum.GetNames<PhotoType>();
    private readonly List<(string Path, ComboBox Type)> _rows = [];

    public ImportTypeDialog(IReadOnlyList<string> paths)
        : base("Add photos")
    {
        AddHeading(paths.Count == 1 ? "Add 1 photo" : $"Add {paths.Count} photos");
        AddText("Choose a type for each photo. The type can't be changed later.", muted: true);

        var setAll = CreateCombo();
        setAll.SelectedIndex = -1;
        var setAllRow = new FlowLayoutPanel { AutoSize = true, WrapContents = false, Margin = new Padding(0, 0, 0, 10) };
        setAllRow.Controls.Add(new Label { Text = "Set all to", AutoSize = true, Margin = new Padding(0, 6, 8, 0) });
        setAllRow.Controls.Add(setAll);
        AddRow(setAllRow);

        var list = new TableLayoutPanel
        {
            ColumnCount = 2,
            AutoSize = paths.Count <= 8,
            AutoScroll = paths.Count > 8,
            Size = new Size(380, paths.Count > 8 ? 300 : 0),
            Margin = Padding.Empty,
        };
        list.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        list.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        foreach (string path in paths)
        {
            var name = new Label
            {
                Text = PhotoRules.GetFileName(path),
                AutoSize = false,
                AutoEllipsis = true,
                Dock = DockStyle.Fill,
                TextAlign = ContentAlignment.MiddleLeft,
            };
            var combo = CreateCombo();
            list.RowCount++;
            list.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            list.Controls.Add(name, 0, list.RowCount - 1);
            list.Controls.Add(combo, 1, list.RowCount - 1);
            _rows.Add((path, combo));
        }
        AddRow(list);

        setAll.SelectedIndexChanged += (_, _) =>
        {
            if (setAll.SelectedIndex >= 0)
                _rows.ForEach(r => r.Type.SelectedIndex = setAll.SelectedIndex);
        };

        var cancel = CreateButton("Cancel", PillStyle.Secondary, DialogResult.Cancel);
        var import = CreateButton("Add photos", PillStyle.Primary, DialogResult.OK);
        AddButtons(cancel, import);
        AcceptButton = import;
        CancelButton = cancel;
    }

    public IReadOnlyList<PhotoImport> Imports =>
        _rows.Select(r => new PhotoImport(r.Path, Enum.Parse<PhotoType>((string)r.Type.SelectedItem!))).ToList();

    private static ComboBox CreateCombo()
    {
        var combo = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 130, FlatStyle = FlatStyle.Flat, Margin = new Padding(8, 2, 0, 2) };
        combo.Items.AddRange(TypeNames);
        combo.SelectedIndex = 0;
        combo.BackColor = ThemeManager.Current.Input;
        combo.ForeColor = ThemeManager.Current.Text;
        return combo;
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
