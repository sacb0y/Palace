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

public static class MeshDetailsFormat
{
    public static string Geometry(int triangles, int vertices, int meshes, float dx, float dy, float dz) =>
        $"{triangles} triangles · {vertices} vertices · {meshes} meshes · {dx:0.###}\u00A0×\u00A0{dy:0.###}\u00A0×\u00A0{dz:0.###}\u00A0m";

    public static string Materials(int count) => count.ToString();

    public static string Textures(int count, int missing, string? missingNames)
    {
        if (missing <= 0)
        {
            return count.ToString();
        }

        var names = string.IsNullOrWhiteSpace(missingNames) ? "" : ": " + missingNames;
        return $"{count} · ⚠ {missing} missing{names}";
    }

    public static string Animation(int clips) => clips > 0 ? $"{clips} clips" : "";
}

public readonly record struct MeshDetailsSnapshot(
    string Geometry,
    string Materials,
    string Textures,
    string Animation)
{
    public static MeshDetailsSnapshot Empty { get; } = new("", "", "", "");
}

/// <summary>
/// Mesh details stay only for a 3D model whose details have loaded.
/// Any other item, a refused slot, or a failed load clears them.
/// </summary>
public static class MeshDetailsPolicy
{
    /// <summary>The Model section stays hidden until a loaded model has details to show.</summary>
    public static bool ShowsSection(bool meshKind, string? geometry) =>
        meshKind && !string.IsNullOrEmpty(geometry);

    public static MeshDetailsSnapshot Resolve(
        bool isModel,
        bool loaded,
        bool slotRefused,
        bool loadFailed,
        string geometry,
        string materials,
        string textures,
        string animation)
    {
        if (!isModel || !loaded || slotRefused || loadFailed || string.IsNullOrEmpty(geometry))
        {
            return MeshDetailsSnapshot.Empty;
        }

        return new MeshDetailsSnapshot(geometry, materials, textures, animation);
    }
}

public static class MeshPlaceholder
{
    public static string ForPath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return "3D preview";
        }

        var ext = Path.GetExtension(path);
        if (!ext.Equals(".fbx", StringComparison.OrdinalIgnoreCase))
        {
            return "Couldn't open this model";
        }

        try
        {
            var info = new FileInfo(path);
            if (!info.Exists || info.Length == 0)
            {
                return "Couldn't open this model";
            }
        }
        catch (IOException)
        {
            return "Couldn't open this model";
        }

        return "";
    }

    public static string ForLoadError(int loadStatus, string? error)
    {
        if (loadStatus == MeshAttachResult.TooLarge
            || (error?.Contains("too large", StringComparison.OrdinalIgnoreCase) ?? false))
        {
            return "Model too large to preview";
        }

        if (error?.Contains("no mesh", StringComparison.OrdinalIgnoreCase) == true)
        {
            return "This model has no mesh to preview";
        }

        return "Couldn't open this model";
    }
}

public static class MeshAttachResult
{
    public const int DeviceLost = 5;
    public const int TooLarge = 7;

    public static bool NeedsDeviceRecovery(int status) => status == DeviceLost;
}
