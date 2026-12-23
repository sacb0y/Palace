namespace Palace.Helpers;

/// <summary>
/// Classify pointer wheel deltas as precision touchpad scroll vs physical mouse wheel.
/// </summary>
/// <remarks>
/// Precision touchpads should report <c>PointerDeviceType.Touchpad</c> on wheel events.
/// When the OS reports <c>Mouse</c> instead, scroll uses the physical mouse-wheel zoom path.
/// Ctrl+wheel on a touchpad is pinch zoom (<see cref="IsCtrlPinch"/>).
/// </remarks>
public static class MeshWheelInput
{
    public static bool IsCtrlPinch(int delta, bool controlDown) => controlDown;

    /// <param name="pointerIsTouchPad"><see cref="Microsoft.UI.Input.PointerDeviceType.Touchpad"/> when the OS reports it.</param>
    /// <param name="hasHorizontalComponent">Unused; kept for call-site stability.</param>
    /// <param name="delta">Unused; kept for call-site stability.</param>
    public static bool IsTouchpadScroll(
        int delta,
        bool pointerIsTouchPad,
        bool hasHorizontalComponent,
        bool controlDown) =>
        controlDown || pointerIsTouchPad;

    public static float WheelNotches(int delta) => delta / 120f;
}