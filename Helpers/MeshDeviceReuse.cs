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

/// <summary>Maps a native attach result to the surface action.</summary>
public static class MeshAttachResult
{
    public const int DeviceLost = 5;
    public const int TooLarge = 7;

    public static bool NeedsDeviceRecovery(int status) => status == DeviceLost;
}
