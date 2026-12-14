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
}
