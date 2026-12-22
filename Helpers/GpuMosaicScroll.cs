namespace Palace.Helpers;

/// <summary>
/// GPU mosaic vertical scroll: wheel notch step, touchpad detection, and ease-out wheel animation.
/// Off WinUI for Palace.Tests.
/// </summary>
public static class GpuMosaicScroll
{
    public const int WheelAnimationMs = 200;
    public const int WheelDeltaUnit = 120;
    public const int WheelLineHeightDip = 16;

    /// <summary>Negative <paramref name="wheelScrollLines"/> means one viewport per notch (Windows SPI).</summary>
    public const int WheelScrollLinesWhenSpiUnavailable = 3;

    public static double MouseNotchStepDip(int wheelScrollLines, double viewportHeight)
    {
        if (wheelScrollLines == 0)
        {
            return 0;
        }

        if (wheelScrollLines < 0)
        {
            return Math.Max(1, viewportHeight);
        }

        var lines = Math.Max(1, wheelScrollLines);
        return lines * WheelLineHeightDip;
    }

    public static double SmallChangeDip(int wheelScrollLines)
    {
        if (wheelScrollLines == 0)
        {
            return 0;
        }

        if (wheelScrollLines < 0)
        {
            return WheelLineHeightDip;
        }

        return Math.Max(1, wheelScrollLines) * WheelLineHeightDip;
    }

    public static bool IsTouchpadWheelDelta(int mouseWheelDelta) =>
        mouseWheelDelta != 0 && mouseWheelDelta % WheelDeltaUnit != 0;

    /// <summary>WinUI-free touchpad path: Touchpad type, or non-120 mouse deltas as fallback (never Touch).</summary>
    public static bool IsTouchpadScroll(GpuMosaicWheelDevice device, int mouseWheelDelta)
    {
        if (device == GpuMosaicWheelDevice.Touchpad)
        {
            return true;
        }

        if (device == GpuMosaicWheelDevice.Touch)
        {
            return false;
        }

        return device == GpuMosaicWheelDevice.Mouse && IsTouchpadWheelDelta(mouseWheelDelta);
    }

    public static int MouseWheelNotches(int mouseWheelDelta)
    {
        if (mouseWheelDelta == 0)
        {
            return 0;
        }

        var notches = mouseWheelDelta / WheelDeltaUnit;
        if (notches == 0)
        {
            notches = mouseWheelDelta > 0 ? 1 : -1;
        }

        return notches;
    }

    /// <summary>Sign: positive wheel delta scrolls content up (decrease vertical offset).</summary>
    public static double MouseNotchOffsetDelta(int mouseWheelDelta, int wheelScrollLines, double viewportHeight)
    {
        var notches = MouseWheelNotches(mouseWheelDelta);
        return -notches * MouseNotchStepDip(wheelScrollLines, viewportHeight);
    }

    public static double ClampOffset(double offset, double viewportHeight, double extentHeight)
    {
        if (viewportHeight <= 0 || extentHeight <= 0)
        {
            return Math.Max(0, offset);
        }

        var max = Math.Max(0, extentHeight - viewportHeight);
        return Math.Clamp(offset, 0, max);
    }

    public static double AnimatedOffset(
        double startOffset,
        double targetOffset,
        double elapsedMs,
        bool animationsEnabled)
    {
        if (!animationsEnabled || elapsedMs >= WheelAnimationMs)
        {
            return targetOffset;
        }

        if (elapsedMs <= 0)
        {
            return startOffset;
        }

        var t = GpuMosaicPlaceholder.EaseOutCubic(elapsedMs / WheelAnimationMs);
        return startOffset + (targetOffset - startOffset) * t;
    }

    public static bool IsWheelAnimationActive(double elapsedMs, bool animationsEnabled, double start, double target) =>
        animationsEnabled
        && elapsedMs < WheelAnimationMs
        && Math.Abs(target - start) > 0.01;

    public static double ScrollBarValue(double displayOffset, double minimum, double maximum) =>
        Math.Clamp(displayOffset, minimum, maximum);
}