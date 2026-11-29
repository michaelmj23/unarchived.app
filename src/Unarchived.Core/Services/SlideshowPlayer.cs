using Unarchived.Core.Models;

namespace Unarchived.Core.Services;

/// <summary>
/// Walks through a fixed list of items. Next and Previous wrap at both ends.
/// An empty list is safe: there is simply no current item.
/// </summary>
public sealed class SlideshowPlayer<T> where T : class, IPresentable
{
    private readonly IReadOnlyList<T> _items;

    public SlideshowPlayer(IEnumerable<T> items)
    {
        _items = (items ?? []).ToList();
        Index = _items.Count > 0 ? 0 : -1;
    }

    public IReadOnlyList<T> Items => _items;

    public int Count => _items.Count;

    public bool IsEmpty => _items.Count == 0;

    /// <summary>Zero-based position of the current item, or -1 when empty.</summary>
    public int Index { get; private set; }

    /// <summary>The current item, or null when empty.</summary>
    public T? Current => IsEmpty ? null : _items[Index];

    public bool IsAtLast => !IsEmpty && Index == _items.Count - 1;

    /// <summary>"4 / 12" (one-based), or "0 / 0" when empty.</summary>
    public string PositionText => $"{Index + 1} / {Count}";

    public T? Next()
    {
        if (!IsEmpty)
            Index = (Index + 1) % _items.Count;
        return Current;
    }

    public T? Previous()
    {
        if (!IsEmpty)
            Index = (Index - 1 + _items.Count) % _items.Count;
        return Current;
    }

    /// <summary>Jumps to a position (filmstrip click). Out-of-range positions are ignored.</summary>
    public T? GoTo(int index)
    {
        if (index >= 0 && index < _items.Count)
            Index = index;
        return Current;
    }

    /// <summary>Back to the first item (Replay).</summary>
    public T? Restart() => GoTo(0);
}
