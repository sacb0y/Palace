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

    public static IReadOnlyList<int> Indices(
        int current,
        int count,
        int direction,
        Func<int, bool>? navigable = null,
        int radius = Radius)
    {
        var result = new List<int>();
        if (count <= 0 || current < 0 || current >= count || radius <= 0)
        {
            return result;
        }

        var dir = direction < 0 ? -1 : 1;
        Collect(result, current, count, dir, radius, navigable);
        Collect(result, current, count, -dir, radius, navigable);
        return result;
    }

    private static void Collect(
        List<int> result,
        int current,
        int count,
        int step,
        int radius,
        Func<int, bool>? navigable)
    {
        var found = 0;
        for (var i = current + step; i >= 0 && i < count && found < radius; i += step)
        {
            if (navigable is not null && !navigable(i))
            {
                continue;
            }

            result.Add(i);
            found++;
        }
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
