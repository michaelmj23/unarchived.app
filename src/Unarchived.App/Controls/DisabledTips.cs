namespace Unarchived.App.Controls;

/// <summary>
/// Windows doesn't show tooltips on disabled controls. This shows a reason when the pointer is
/// over a disabled control, by watching its parent (checklist: tooltips on disabled buttons).
/// </summary>
public static class DisabledTips
{
    private static readonly ToolTip Tip = new() { InitialDelay = 300, ReshowDelay = 100, AutoPopDelay = 8000 };
    private static readonly Dictionary<Control, string> Reasons = [];
    private static readonly HashSet<Control> WatchedParents = [];
    private static Control? _showingFor;

    /// <summary>Sets (or clears, with null) the reason shown while <paramref name="control"/> is disabled.</summary>
    public static void Set(Control control, string? reason)
    {
        if (reason is null)
            Reasons.Remove(control);
        else
            Reasons[control] = reason;

        Tip.SetToolTip(control, reason); // shown when enabled controls are hovered too (harmless)
        control.ParentChanged -= OnParentChanged;
        control.ParentChanged += OnParentChanged;
        Watch(control.Parent);
        control.Disposed -= OnDisposed;
        control.Disposed += OnDisposed;
    }

    private static void OnParentChanged(object? sender, EventArgs e) => Watch((sender as Control)?.Parent);

    private static void OnDisposed(object? sender, EventArgs e)
    {
        if (sender is Control c)
            Reasons.Remove(c);
    }

    private static void Watch(Control? parent)
    {
        if (parent is null || !WatchedParents.Add(parent))
            return;
        parent.MouseMove += (_, e) => Update(parent, e.Location);
        parent.MouseLeave += (_, _) => Hide(parent);
        parent.Disposed += (_, _) => WatchedParents.Remove(parent);
    }

    private static void Update(Control parent, Point point)
    {
        Control? over = parent.Controls.Cast<Control>()
            .FirstOrDefault(c => c.Visible && !c.Enabled && c.Bounds.Contains(point) && Reasons.ContainsKey(c));
        if (over == _showingFor)
            return;
        Hide(parent);
        if (over is not null)
        {
            _showingFor = over;
            Tip.Show(Reasons[over], parent, over.Left, over.Bottom + 4, 6000);
        }
    }

    private static void Hide(Control parent)
    {
        if (_showingFor is null)
            return;
        Tip.Hide(parent);
        _showingFor = null;
    }
}
