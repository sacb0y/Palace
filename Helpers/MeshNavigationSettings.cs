namespace Palace.Helpers;

/// <summary>
/// Settings → Viewer → 3D viewer → Navigation. WinUI-free for Palace.Tests.
/// </summary>
public static class MeshNavigationSettings
{
    public const string StyleKey = "MeshTouchpadNavigationStyle";
    public const string DoubleTapPanKey = "MeshTwoFingerDoubleTapPan";
    public const string InvertOrbitKey = "MeshInvertTouchpadOrbit";

    public const string StyleBlenderLabel = "Blender (two-finger orbit, pinch zoom)";
    public const string StyleClassicLabel = "Classic (two-finger zoom, drag orbit)";

    public static readonly string[] StyleOptions = [StyleBlenderLabel, StyleClassicLabel];

    public const TouchpadNavigationStyle DefaultStyle = TouchpadNavigationStyle.Blender;
    public const bool DefaultDoubleTapPan = false;
    public const bool DefaultInvertOrbit = false;

    /// <summary>False until the platform exposes raw precision-touchpad contacts.</summary>
    public static bool RawTouchpadContactsAvailable { get; set; }

    public static TouchpadNavigationStyle Style { get; private set; } = DefaultStyle;

    public static bool DoubleTapPanEnabled { get; private set; } = DefaultDoubleTapPan;

    public static bool InvertOrbit { get; private set; } = DefaultInvertOrbit;

    public static event EventHandler? Changed;

    public static void Apply(TouchpadNavigationStyle style, bool doubleTapPan, bool invertOrbit)
    {
        if (!RawTouchpadContactsAvailable)
        {
            doubleTapPan = false;
        }

        if (Style == style && DoubleTapPanEnabled == doubleTapPan && InvertOrbit == invertOrbit)
        {
            return;
        }

        Style = style;
        DoubleTapPanEnabled = doubleTapPan;
        InvertOrbit = invertOrbit;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static TouchpadNavigationStyle ParseStyle(object? stored) => stored switch
    {
        TouchpadNavigationStyle s => s,
        int i when Enum.IsDefined(typeof(TouchpadNavigationStyle), i) => (TouchpadNavigationStyle)i,
        string text when text.Equals(StyleClassicLabel, StringComparison.OrdinalIgnoreCase)
            || text.Contains("Classic", StringComparison.OrdinalIgnoreCase) => TouchpadNavigationStyle.Classic,
        _ => DefaultStyle
    };

    public static string StyleLabel(TouchpadNavigationStyle style) =>
        style == TouchpadNavigationStyle.Classic ? StyleClassicLabel : StyleBlenderLabel;
}

public enum TouchpadNavigationStyle
{
    Blender = 0,
    Classic = 1
}