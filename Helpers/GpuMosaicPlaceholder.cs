namespace Palace.Helpers;

/// <summary>
/// Decode placeholder: show after 150 ms; 100 ms ease-out cubic cross-fade
/// only for on-screen tiles that waited. Cached / re-scrolled tiles skip both.
/// Off WinUI for Palace.Tests.
/// </summary>
public static class GpuMosaicPlaceholder
{
    public const int WaitMs = 150;
    public const int FadeMs = 100;

    /// <summary>cubic-bezier(0.215, 0.61, 0.355, 1.0) ease-out.</summary>
    public const double BezierX1 = 0.215;
    public const double BezierY1 = 0.61;
    public const double BezierX2 = 0.355;
    public const double BezierY2 = 1.0;

    public static bool ShouldShowPlaceholder(double waitMs, bool cached, bool onScreen) =>
        onScreen && !cached && waitMs >= WaitMs;

    public static bool ShouldCrossFade(bool waitedPastThreshold, bool cached, bool onScreen) =>
        onScreen && waitedPastThreshold && !cached;

    public static double ThumbOpacity(double fadeElapsedMs, bool crossFade)
    {
        if (!crossFade)
        {
            return 1;
        }

        if (fadeElapsedMs <= 0)
        {
            return 0;
        }

        if (fadeElapsedMs >= FadeMs)
        {
            return 1;
        }

        return EaseOutCubic(fadeElapsedMs / FadeMs);
    }

    public static double PlaceholderOpacity(double fadeElapsedMs, bool showingPlaceholder, bool crossFade)
    {
        if (!showingPlaceholder)
        {
            return 0;
        }

        if (!crossFade)
        {
            return 1;
        }

        return 1 - ThumbOpacity(fadeElapsedMs, crossFade: true);
    }

    public static bool FadeActive(double fadeElapsedMs, bool crossFade) =>
        crossFade && fadeElapsedMs < FadeMs;

    public static double EaseOutCubic(double t)
    {
        t = Math.Clamp(t, 0, 1);
        return SampleBezier(t, BezierX1, BezierY1, BezierX2, BezierY2);
    }

    /// <summary>Solve cubic-bezier Y for a given X in [0,1] (CSS timing).</summary>
    public static double SampleBezier(double x, double x1, double y1, double x2, double y2)
    {
        x = Math.Clamp(x, 0, 1);
        var t = x;
        for (var i = 0; i < 8; i++)
        {
            var currentX = BezierCoord(t, x1, x2) - x;
            var dx = BezierDerivative(t, x1, x2);
            if (Math.Abs(currentX) < 1e-6 || Math.Abs(dx) < 1e-6)
            {
                break;
            }

            t = Math.Clamp(t - currentX / dx, 0, 1);
        }

        return BezierCoord(t, y1, y2);
    }

    private static double BezierCoord(double t, double a, double b)
    {
        var u = 1 - t;
        return 3 * u * u * t * a + 3 * u * t * t * b + t * t * t;
    }

    private static double BezierDerivative(double t, double a, double b)
    {
        var u = 1 - t;
        return 3 * u * u * a + 6 * u * t * (b - a) + 3 * t * t * (1 - b);
    }
}
