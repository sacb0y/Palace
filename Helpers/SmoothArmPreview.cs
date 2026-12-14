using Palace.Models;

namespace Palace.Helpers;

/// <summary>
/// Loading-indicator timings, preview placement in full-res Smooth space,
/// and swap/crossfade decisions. WinUI-free for Palace.Tests.
/// </summary>
public static class SmoothArmPreview
{
    public const int ShowDelayMs = 400;
    public const int MinVisibleMs = 400;
    public const int FadeInMs = 80;
    public const int FadeOutMs = 200;
    public const int CrossfadeMs = 220;
    public const int ReducedCrossfadeMs = 80;
    public const int HudAppearMs = 80;

    /// <summary>
    /// Preview bitmap is drawn at native pixels, then scaled so one preview
    /// texel covers the same full-res destination as Smooth will present.
    /// zoom is device pixels per full-res pixel; result is XAML DIPs.
    /// </summary>
    public static (float ScaleX, float ScaleY, float TranslateXDip, float TranslateYDip) PreviewTransform(
        float zoom,
        float tx,
        float ty,
        float dpiScaleX,
        float dpiScaleY,
        int fullResWidth,
        int fullResHeight,
        int previewWidth,
        int previewHeight)
    {
        var sx = dpiScaleX > 0.01f ? dpiScaleX : 1f;
        var sy = dpiScaleY > 0.01f ? dpiScaleY : 1f;
        var scaleX = previewWidth > 0
            ? zoom * (fullResWidth / (float)previewWidth) / sx
            : 1f;
        var scaleY = previewHeight > 0
            ? zoom * (fullResHeight / (float)previewHeight) / sy
            : 1f;
        return (scaleX, scaleY, tx / sx, ty / sy);
    }

    public static bool ShouldRevealIndicator(
        double previewAgeMs,
        bool smoothReady,
        bool failed) =>
        !smoothReady && !failed && previewAgeMs >= ShowDelayMs;

    public static bool MayStartCrossfade(
        bool indicatorShown,
        double indicatorShownForMs,
        bool smoothReady) =>
        smoothReady && (!indicatorShown || indicatorShownForMs >= MinVisibleMs);

    public static bool MayFinishIndicatorHide(
        bool indicatorShown,
        double indicatorShownForMs,
        bool smoothReady,
        bool fadingOut) =>
        fadingOut || (indicatorShown && smoothReady && indicatorShownForMs >= MinVisibleMs);

    public static int CrossfadeDurationMs(bool animationsEnabled) =>
        animationsEnabled ? CrossfadeMs : ReducedCrossfadeMs;

    public static bool ShowToolbarZoomPercent(bool previewInteractive, float zoom, float fitZoom) =>
        previewInteractive && !SmoothZoomHud.IsAtFit(zoom, fitZoom);

    public static string ToolbarZoomPercent(float zoom) => SmoothZoomHud.FormatPercent(zoom);

    /// <summary>
    /// Swap keeps the live preview transform. Re-apply opening Fit / Fill / 1:1
    /// only when the preview never established a view for this still.
    /// </summary>
    public static bool ShouldReapplyOpeningScale(bool previewViewEstablished) =>
        !previewViewEstablished;

    public static ImageScaling OpeningScaling(ImageScaling displayScaling) => displayScaling;
}
