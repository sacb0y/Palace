namespace Palace.Helpers;

/// <summary>
/// Lighting, background, and shading for the current process.
/// The last environment key is kept so the next session can reopen it.
/// </summary>
public static class MeshViewerSession
{
    public static MeshShadingMode Shading { get; set; } = MeshShadingMode.Lit;
    public static bool Wireframe { get; set; }
    public static MeshBackgroundMode Background { get; set; } = MeshBackgroundMode.ThemeGradient;
    public static MeshTurntable Turntable { get; } = new();
    public static string LastEnvironment { get; set; } = "studio-neutral";
    public static bool ShadingChangedThisSession { get; set; }

    public static void RememberEnvironment(string key)
    {
        if (!string.IsNullOrWhiteSpace(key))
        {
            LastEnvironment = key;
        }
    }

    public static string EnvironmentForNewSession(string? persisted) =>
        string.IsNullOrWhiteSpace(persisted) ? LastEnvironment : persisted;
}
