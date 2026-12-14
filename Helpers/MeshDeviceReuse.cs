namespace Palace.Helpers;

/// <summary>
/// A live mesh device stays up when the next gallery item is also an FBX.
/// Any other next item releases the device, the slot token, and the pipelines.
/// </summary>
public static class MeshDeviceReuse
{
    public static bool KeepsLiveDevice(bool deviceLive, string? nextPath, bool dllAvailable)
    {
        if (!deviceLive || !dllAvailable || string.IsNullOrWhiteSpace(nextPath))
        {
            return false;
        }

        return string.Equals(Path.GetExtension(nextPath), ".fbx", StringComparison.OrdinalIgnoreCase);
    }
}

/// <summary>
/// Device lifetime for one mesh surface. Opening another FBX keeps the same
/// generation. Opening a non-FBX item, or a failed load, releases it.
/// </summary>
public sealed class MeshDeviceLifetime
{
    public bool Live { get; private set; }

    public int Generation { get; private set; }

    public void Open(string path, bool dllAvailable = true)
    {
        if (MeshDeviceReuse.KeepsLiveDevice(Live, path, dllAvailable))
        {
            return;
        }

        Live = false;
        if (dllAvailable
            && !string.IsNullOrWhiteSpace(path)
            && string.Equals(Path.GetExtension(path), ".fbx", StringComparison.OrdinalIgnoreCase))
        {
            Live = true;
            Generation++;
        }
    }

    public void Fail() => Live = false;
}
