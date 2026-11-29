using Unarchived.App.Forms;
using Unarchived.Core.Rules;
using Unarchived.Core.Storage;

namespace Unarchived.App;

/// <summary>
/// One way to report errors (checklist section 6): a broken rule shows its own message; anything
/// else is written to the error log and shown as "Something went wrong. Your last change was not saved."
/// Nothing fails silently.
/// </summary>
public static class UiErrors
{
    public static ErrorLog? Log { get; set; }

    /// <summary>Runs an action and reports any error. Returns true when it succeeded.</summary>
    public static bool Run(IWin32Window? owner, Action action, string? context = null)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception ex)
        {
            Report(owner, ex, context);
            return false;
        }
    }

    public static void Report(IWin32Window? owner, Exception error, string? context = null)
    {
        if (error is RuleViolationException rule)
        {
            MessageDialog.Show(owner, rule.Message);
            return;
        }

        Log?.Write(error, context);
        MessageDialog.Show(owner, ErrorLog.UserMessage);
    }
}
