namespace Palace.Helpers;

/// <summary>
/// Gallery turntable button state. Paused uses one 60% dim, and the checked
/// look follows the live turntable state.
/// </summary>
public static class MeshTurntableChrome
{
    public static bool IsChecked(MeshTurntableState state) => state != MeshTurntableState.Off;

    public static double Opacity(MeshTurntableState state) =>
        state == MeshTurntableState.Paused ? 0.6 : 1.0;

    public static string Tooltip(MeshTurntableState state, bool motionEnabled)
    {
        if (!motionEnabled)
        {
            return "Turntable (off: animation effects are disabled in Windows)";
        }

        return state == MeshTurntableState.Paused ? "Turntable (T) · paused" : "Turntable (T)";
    }
}
