namespace Palace.Helpers;

/// <summary>
/// Path-keyed arm-preview thumbs. A hit is valid only while the file's
/// write time and length still match the stored stamp.
/// </summary>
public sealed class SmoothArmPreviewCache
{
    public readonly record struct Stamp(long MtimeUtcTicks, long Length);

    public sealed record Entry(
        byte[] Bgra,
        int Width,
        int Height,
        int Orientation,
        int StorageW,
        int StorageH,
        int Index,
        long MtimeUtcTicks,
        long Length);

    public readonly record struct Probe(bool Hit, int Orientation, int StorageW, int StorageH);

    private readonly Dictionary<string, Entry> _entries = new(StringComparer.OrdinalIgnoreCase);

    public int Count => _entries.Count;

    public static Stamp? ReadStamp(string path)
    {
        try
        {
            var info = new FileInfo(path);
            if (!info.Exists)
            {
                return null;
            }

            return new Stamp(info.LastWriteTimeUtc.Ticks, info.Length);
        }
        catch
        {
            return null;
        }
    }

    public static bool Matches(Entry entry, Stamp stamp) =>
        entry.MtimeUtcTicks == stamp.MtimeUtcTicks && entry.Length == stamp.Length;

    public void Store(
        string path,
        byte[] bgra,
        int width,
        int height,
        int orientation,
        int storageW,
        int storageH,
        int index,
        Stamp stamp)
    {
        _entries[path] = new Entry(
            bgra, width, height, orientation, storageW, storageH, index, stamp.MtimeUtcTicks, stamp.Length);
    }

    public bool TryGet(string path, Stamp stamp, out Entry entry)
    {
        if (!_entries.TryGetValue(path, out entry!))
        {
            return false;
        }

        if (!Matches(entry, stamp))
        {
            _entries.Remove(path);
            entry = null!;
            return false;
        }

        return true;
    }

    /// <summary>
    /// Looks up a thumb for display. A failed stamp check is a miss, and the
    /// stale orientation and storage size are not returned.
    /// </summary>
    public Probe ProbeForShow(string path, Stamp stamp)
    {
        if (!TryGet(path, stamp, out var entry))
        {
            return new Probe(false, 0, 0, 0);
        }

        return new Probe(true, entry.Orientation, entry.StorageW, entry.StorageH);
    }

    public bool Contains(string path) => _entries.ContainsKey(path);

    /// <summary>A cached preview is served only when the stamp still matches.</summary>
    public bool ShouldServe(string path, Stamp stamp) => ContainsValid(path, stamp);

    public bool TryGetStoredLength(string path, out long length)
    {
        if (_entries.TryGetValue(path, out var entry))
        {
            length = entry.Length;
            return true;
        }

        length = 0;
        return false;
    }

    public bool ContainsValid(string path, Stamp stamp) => TryGet(path, stamp, out _);

    public bool Remove(string path) => _entries.Remove(path);

    public IReadOnlyList<(string Key, int Index, int Bytes)> Snapshot() =>
        _entries.Select(pair => (pair.Key, pair.Value.Index, pair.Value.Bgra.Length)).ToList();
}
