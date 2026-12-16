using System;
using System.Collections.Generic;

namespace ModManager.App.Services;

/// <summary>Cuts an append-only list at a mark read earlier from its count (L8a). Bloom's attachments use it: a language
/// switch drops the old window's entries (before the mark) and a new window that failed drops its own (from the mark).
/// Pure, so the suite tests it without WinUI.</summary>
public static class MarkedList
{
    /// <summary>Remove and return the entries before <paramref name="mark"/>. A mark out of range is clamped.</summary>
    public static List<T> RemoveBefore<T>(List<T> list, int mark)
    {
        var n = Math.Clamp(mark, 0, list.Count);
        var removed = list.GetRange(0, n);
        list.RemoveRange(0, n);
        return removed;
    }

    /// <summary>Remove and return the entries at or after <paramref name="mark"/>. A mark out of range is clamped.</summary>
    public static List<T> RemoveFrom<T>(List<T> list, int mark)
    {
        var start = Math.Clamp(mark, 0, list.Count);
        var removed = list.GetRange(start, list.Count - start);
        list.RemoveRange(start, list.Count - start);
        return removed;
    }
}
