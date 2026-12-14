namespace Palace.Helpers;

/// <summary>
/// Loading-indicator timings, preview placement in full-res Smooth space,
/// stage-chrome and failure routing. WinUI-free for Palace.Tests.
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
    /// Synthetic long edge when only a preview bitmap exists — preserves aspect
    /// without treating preview texels as full-res size.
    /// </summary>
    public const int AspectStandInLongEdge = 10000;

    public enum LoadFailureRoute
    {
        Ignore = 0,
        Dedup = 1,
        LegacyFallback = 2,
        PreviewRetryPill = 3,
    }

    public readonly record struct StageChrome(
        float HostOpacity,
        bool ShowHud,
        bool ShowPreview);

    public readonly record struct OnScreenRect(
        float Left,
        float Top,
        float Width,
        float Height);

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

    /// <summary>
    /// Full-res size for preview transform: current-load stored dims, else catalog,
    /// else aspect stand-in from the preview bitmap (never preview pixel size as full-res).
    /// </summary>
    public static (int Width, int Height) ResolveFullResSize(
        int storedW,
        int storedH,
        int? catalogW,
        int? catalogH,
        int previewW,
        int previewH)
    {
        if (storedW > 1 && storedH > 1)
        {
            return (storedW, storedH);
        }

        if (catalogW is > 1 && catalogH is > 1)
        {
            return (catalogW.Value, catalogH.Value);
        }

        if (previewW > 0 && previewH > 0)
        {
            var aspect = previewW / (float)previewH;
            if (aspect >= 1f)
            {
                return (AspectStandInLongEdge, Math.Max(1, (int)MathF.Round(AspectStandInLongEdge / aspect)));
            }

            return (Math.Max(1, (int)MathF.Round(AspectStandInLongEdge * aspect)), AspectStandInLongEdge);
        }

        return (1, 1);
    }

    /// <summary>
    /// Stage chrome: <paramref name="pendingArmReveal"/> counts as not armed
    /// (hard cut / early HUD must not win over the min-visible pill window).
    /// </summary>
    public static StageChrome ResolveStageChrome(
        bool debugMode,
        bool viewportArmed,
        bool pendingArmReveal,
        bool crossfadeActive,
        bool previewFailed,
        bool hasPreviewSource,
        bool showsArmPreview)
    {
        if (debugMode)
        {
            return new StageChrome(1f, ShowHud: true, ShowPreview: false);
        }

        var effectivelyArmed = viewportArmed && !pendingArmReveal;
        if (crossfadeActive)
        {
            return new StageChrome(1f, ShowHud: true, ShowPreview: hasPreviewSource);
        }

        if (previewFailed)
        {
            return new StageChrome(
                0f,
                ShowHud: true,
                ShowPreview: hasPreviewSource && showsArmPreview);
        }

        return new StageChrome(
            effectivelyArmed ? 1f : 0f,
            ShowHud: effectivelyArmed,
            ShowPreview: !effectivelyArmed && hasPreviewSource && showsArmPreview);
    }

    /// <summary>
    /// Host failures → legacy. Transient retryables (watchdog) → preview pill only
    /// when Smooth is not armed and a live arming preview exists. Epoch dedup first.
    /// </summary>
    public static LoadFailureRoute RouteLoadFailure(
        string reason,
        bool debugMode,
        bool galleryBound,
        bool alreadyRaisedThisEpoch,
        bool viewportArmed,
        bool hasPreviewSource,
        bool showsArmPreview)
    {
        if (debugMode || !galleryBound)
        {
            return LoadFailureRoute.Ignore;
        }

        if (alreadyRaisedThisEpoch)
        {
            return LoadFailureRoute.Dedup;
        }

        if (IsTransientRetryable(reason)
            && !viewportArmed
            && hasPreviewSource
            && showsArmPreview)
        {
            return LoadFailureRoute.PreviewRetryPill;
        }

        return LoadFailureRoute.LegacyFallback;
    }

    public static bool IsTransientRetryable(string reason) =>
        reason.StartsWith("watchdog", StringComparison.OrdinalIgnoreCase)
        || reason.StartsWith("cancel", StringComparison.OrdinalIgnoreCase);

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

    /// <summary>
    /// On-screen DIP rect for the preview bitmap under <see cref="PreviewTransform"/>.
    /// </summary>
    public static OnScreenRect PreviewOnScreenRect(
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
        var t = PreviewTransform(
            zoom, tx, ty, dpiScaleX, dpiScaleY,
            fullResWidth, fullResHeight, previewWidth, previewHeight);
        return new OnScreenRect(
            t.TranslateXDip,
            t.TranslateYDip,
            previewWidth * t.ScaleX,
            previewHeight * t.ScaleY);
    }

    /// <summary>
    /// On-screen DIP rect for an armed Fit/cover transform (device pan ÷ DPI).
    /// </summary>
    public static OnScreenRect ArmedOnScreenRect(
        float zoom,
        float tx,
        float ty,
        float dpiScaleX,
        float dpiScaleY,
        int orientedWidth,
        int orientedHeight)
    {
        var sx = dpiScaleX > 0.01f ? dpiScaleX : 1f;
        var sy = dpiScaleY > 0.01f ? dpiScaleY : 1f;
        return new OnScreenRect(
            tx / sx,
            ty / sy,
            orientedWidth * zoom / sx,
            orientedHeight * zoom / sy);
    }

    public static bool OnScreenRectsEqual(OnScreenRect a, OnScreenRect b, float epsilon = 0.75f) =>
        MathF.Abs(a.Left - b.Left) <= epsilon
        && MathF.Abs(a.Top - b.Top) <= epsilon
        && MathF.Abs(a.Width - b.Width) <= epsilon
        && MathF.Abs(a.Height - b.Height) <= epsilon;
}
