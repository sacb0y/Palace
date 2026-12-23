namespace Palace.Helpers;

/// <summary>
/// Classify pointer wheel deltas as precision touchpad scroll vs physical mouse wheel.
/// </summary>
/// <remarks>
/// Prefer <c>PointerDeviceType.Touchpad</c> from wheel events on precision touchpads.
/// Some drivers still report <c>Mouse</c>; we then treat only Ctrl+wheel and exact ±120
/// multiples as mouse wheel — non-120 mouse deltas are not promoted to touchpad orbit.
/// </remarks>
public static class MeshWheelInput
{
    public static bool IsCtrlPinch(int delta, bool controlDown) => controlDown;

    /// <param name="pointerIsTouchPad"><see cref="Microsoft.UI.Input.PointerDeviceType.Touchpad"/> when the OS reports it.</param>
    public static bool IsTouchpadScroll(
        int delta,
        bool pointerIsTouchPad,
        bool hasHorizontalComponent,
        bool controlDown)
    {
        if (controlDown)
        {
            return true;
        }

        if (pointerIsTouchPad)
        {
            return true;
        }

        if (hasHorizontalComponent && pointerIsTouchPad)
        {
            return true;
        }

        if (delta != 0 && delta % 120 == 0)
        {
            return false;
        }

        return false;
    }

    public static float WheelNotches(int delta) => delta / 120f;
}