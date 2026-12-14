namespace Palace.Helpers;

/// <summary>
/// Which neighbour thumbs to decode before the next page, and which cached
/// thumbs to drop. Direction neighbours come first, then the other side.
/// </summary>
public static class SmoothArmPreviewPrefetch
{
    public const int Radius = 3;
    public const int MaxCount = 16;
    public const int MaxBytes = 32 * 1024 * 1024;

    public static IReadOnlyList<int> Indices(int current, int count, int direction, int radius = Radius)
    {
        var result = new List<int>();
        if (count <= 0 || current < 0 || current >= count || radius <= 0)
        {
            return result;
        }

        var dir = direction < 0 ? -1 : 1;
        for (var d = 1; d <= radius; d++)
        {
            var ahead = current + (dir * d);
            if (ahead >= 0 && ahead < count)
            {
                result.Add(ahead);
            }
        }

        for (var d = 1; d <= radius; d++)
        {
            var behind = current - (dir * d);
            if (behind >= 0 && behind < count)
            {
                result.Add(behind);
            }
        }

        return result;
    }

    public static bool OutsideWindow(int index, int current, int radius = Radius) =>
        Math.Abs(index - current) > radius;

    /// <summary>
    /// Keys to drop: first anything outside the current window, then the
    /// farthest entries until count and bytes are within the bound.
    /// </summary>
    public static IReadOnlyList<string> Evict(
        IReadOnlyList<(string Key, int Index, int Bytes)> entries,
        int current,
        int maxCount = MaxCount,
        int maxBytes = MaxBytes,
        int radius = Radius)
    {
        var drop = new List<string>();
        var keep = new List<(string Key, int Index, int Bytes)>();
        foreach (var entry in entries)
        {
            if (OutsideWindow(entry.Index, current, radius))
            {
                drop.Add(entry.Key);
            }
            else
            {
                keep.Add(entry);
            }
        }

        keep.Sort((a, b) => Math.Abs(b.Index - current).CompareTo(Math.Abs(a.Index - current)));
        var bytes = 0;
        foreach (var entry in keep)
        {
            bytes += Math.Max(0, entry.Bytes);
        }

        var remaining = keep.Count;
        var i = 0;
        while (i < keep.Count && (remaining > maxCount || bytes > maxBytes))
        {
            drop.Add(keep[i].Key);
            bytes -= Math.Max(0, keep[i].Bytes);
            remaining--;
            i++;
        }

        return drop;
    }
}
