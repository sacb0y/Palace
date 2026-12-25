namespace Palace.Helpers;

/// <summary>
/// Lighting, background, and shading for the current process.
/// These choices last for the session and are not written to settings.
/// </summary>
public static class MeshViewerSession
{
    public static MeshShadingMode Shading { get; set; } = MeshShadingMode.Lit;
    public static bool Wireframe { get; set; }
    public static MeshBackgroundMode Background { get; set; } = MeshBackgroundMode.ThemeGradient;
    public static MeshTurntable Turntable { get; } = new();
    public static bool MaterialsOpen { get; set; }

    public static bool LastInputWasTouch { get; set; }
}
