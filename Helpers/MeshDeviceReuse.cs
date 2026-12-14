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
        $"{triangles} triangles · {vertices} vertices · {meshes} meshes · {dx:0.###} × {dy:0.###} × {dz:0.###} m";

    public static string Materials(int count) => count.ToString();

    public static string Textures(int count, int missing, string? missingNames)
    {
        if (missing <= 0)
        {
            return count.ToString();
        }

        var names = string.IsNullOrWhiteSpace(missingNames) ? "" : " " + missingNames;
        return $"{count} · ⚠ {missing} missing{names}";
    }

    public static string Animation(int clips) => clips > 0 ? $"{clips} clips" : "";
}

public sealed class MeshDetailsState
{
    public string Geometry { get; private set; } = "";
    public string Materials { get; private set; } = "";
    public string Textures { get; private set; } = "";
    public string Animation { get; private set; } = "";

    public void Apply(string geometry, string materials, string textures, string animation)
    {
        Geometry = geometry;
        Materials = materials;
        Textures = textures;
        Animation = animation;
    }

    public void Clear()
    {
        Geometry = "";
        Materials = "";
        Textures = "";
        Animation = "";
    }

    public bool ShowsSections(bool isModel) =>
        isModel && Geometry.Length > 0;
}

public static class MeshAttachResult
{
    public const int DeviceLost = 5;
    public const int TooLarge = 7;

    public static bool NeedsDeviceRecovery(int status) => status == DeviceLost;
}
