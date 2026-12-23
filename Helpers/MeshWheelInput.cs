namespace Palace.Helpers;

/// <summary>
/// Classify pointer wheel deltas as precision touchpad scroll vs physical mouse wheel.
/// </summary>
public static class MeshWheelInput
{
    public static bool IsCtrlPinch(int delta, bool controlDown) => controlDown;

    /// <param name="pointerIsTouchPad">From PointerDeviceType.TouchPad when available.</param>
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

        if (hasHorizontalComponent)
        {
            return true;
        }

        if (delta != 0 && delta % 120 == 0)
        {
            return false;
        }

        if (delta != 0 && Math.Abs(delta) < 120)
        {
            return true;
        }

        return false;
    }

    public static float WheelNotches(int delta) => delta / 120f;
}