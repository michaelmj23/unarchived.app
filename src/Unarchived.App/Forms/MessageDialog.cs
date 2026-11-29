using Unarchived.App.Controls;

namespace Unarchived.App.Forms;

/// <summary>A themed replacement for MessageBox, so dialogs follow dark mode too.</summary>
public sealed class MessageDialog : DialogForm
{
    private MessageDialog(string title, string message, string? heading)
        : base(title)
    {
        if (heading is not null)
            AddHeading(heading);
        AddText(message, bottom: 4);
    }

    /// <summary>Shows a message with an OK button.</summary>
    public static void Show(IWin32Window? owner, string message, string title = "Unarchived", string? heading = null)
    {
        using var dialog = new MessageDialog(title, message, heading);
        var ok = CreateButton("OK", PillStyle.Primary, DialogResult.OK);
        dialog.AddButtons(ok);
        dialog.AcceptButton = ok;
        dialog.CancelButton = ok;
        ShowModal(dialog, owner);
    }

    /// <summary>
    /// Asks a yes/no question. Returns true only for Yes. <paramref name="defaultYes"/> false makes
    /// No the default (Enter and Esc both answer No).
    /// </summary>
    public static bool Confirm(IWin32Window? owner, string message, string title = "Unarchived",
        string yesText = "Yes", string noText = "No", bool defaultYes = false, string? heading = null)
    {
        using var dialog = new MessageDialog(title, message, heading);
        var yes = CreateButton(yesText, defaultYes ? PillStyle.Primary : PillStyle.Secondary, DialogResult.Yes);
        var no = CreateButton(noText, defaultYes ? PillStyle.Secondary : PillStyle.Primary, DialogResult.No);
        dialog.AddButtons(yes, no);
        dialog.AcceptButton = defaultYes ? yes : no;
        dialog.CancelButton = no;
        dialog.Shown += (_, _) => (defaultYes ? yes : no).Focus();
        return ShowModal(dialog, owner) == DialogResult.Yes;
    }

    private static DialogResult ShowModal(Form dialog, IWin32Window? owner)
    {
        if (owner is null)
        {
            // No main window yet (startup messages): give it a taskbar button so it can't get lost.
            dialog.StartPosition = FormStartPosition.CenterScreen;
            dialog.ShowInTaskbar = true;
        }
        return dialog.ShowDialog(owner);
    }
}
