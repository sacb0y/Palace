namespace Palace.Helpers;

public enum MeshBackgroundMode
{
    ThemeGradient = 0,
    NeutralGrey = 1,
    Dark = 2,
    Light = 3,
    Checker = 4,
    Hdri = 5,
    BlurredHdri = 6
}

public enum MeshShadingMode
{
    Lit = 0,
    BaseColour = 1,
    Toon = 2
}

public static class MeshBackground
{
    public static bool AvailableInPhase1(MeshBackgroundMode mode) =>
        mode is MeshBackgroundMode.ThemeGradient
            or MeshBackgroundMode.NeutralGrey
            or MeshBackgroundMode.Dark
            or MeshBackgroundMode.Light
            or MeshBackgroundMode.Checker;

    public static MeshBackgroundMode ClampPhase1(MeshBackgroundMode mode) =>
        AvailableInPhase1(mode) ? mode : MeshBackgroundMode.ThemeGradient;

    /// <summary>
    /// Theme gradient stops from the app theme, not the gallery window theme.
    /// Light: #5A6270 → #23272F. Dark: #2C3550 → #0B0E16.
    /// </summary>
    public static MeshGradient ThemeGradient(bool appThemeIsLight) =>
        appThemeIsLight
            ? new MeshGradient(0x5A, 0x62, 0x70, 0x23, 0x27, 0x2F)
            : new MeshGradient(0x2C, 0x35, 0x50, 0x0B, 0x0E, 0x16);

    public static bool GradientUsesLightStops(bool appThemeIsLight) => appThemeIsLight;
}

public readonly record struct MeshGradient(
    byte TopR,
    byte TopG,
    byte TopB,
    byte BottomR,
    byte BottomG,
    byte BottomB)
{
    public string TopHex => $"#{TopR:X2}{TopG:X2}{TopB:X2}";
    public string BottomHex => $"#{BottomR:X2}{BottomG:X2}{BottomB:X2}";
}
