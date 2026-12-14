namespace Palace.Helpers;

/// <summary>
/// Loading-indicator timings, preview placement in full-res Smooth space,
/// stage-chrome and failure routing. WinUI-free for Palace.Tests.
/// </summary>
public static class SmoothArmPreview
{
    public const int ShowDelayMs = 400;

    /// <summary>Long-edge cap for the cached thumb / large-preview arm decode.</summary>
    public const int ArmPreviewDecodeMaxSide = 2048;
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

    public enum LoadFailureReason
    {
        PathNull = 0,
        DecodeFatal = 1,
        DecodeNull = 2,
        Exception = 3,
        WatchdogTimeout = 4,
        PoolPrep = 5,
        GpuUnavailable = 6,
        HostStartExhausted = 7,
    }

    public enum LoadFailureRoute
    {
        Dedup = 0,
        LegacyFallback = 1,
        PreviewRetryPill = 2,
    }

    public readonly record struct StageChrome(
        float HostOpacity,
        bool ShowHud,
        bool ShowPreview);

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
    /// Full-res size for preview transform: current-load stored dims, else
    /// <c>GalleryViewModel.LayoutPixelSize</c> (native, then header, then catalog),
    /// else aspect stand-in from the preview bitmap.
    /// </summary>
    public static (int Width, int Height) ResolveFullResSize(
        int storedW,
        int storedH,
        int? layoutW,
        int? layoutH,
        int previewW,
        int previewH)
    {
        if (storedW > 1 && storedH > 1)
        {
            return (storedW, storedH);
        }

        if (layoutW is > 1 && layoutH is > 1)
        {
            return (layoutW.Value, layoutH.Value);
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
    /// When the full-res size used for the preview differs from Working, scale
    /// zoom so the on-screen width stays put.
    /// </summary>
    public static float ScaleZoomForFullSizeChange(float zoom, int oldOrientedW, int newOrientedW)
    {
        if (oldOrientedW <= 0 || newOrientedW <= 0 || oldOrientedW == newOrientedW)
        {
            return zoom;
        }

        return zoom * (oldOrientedW / (float)newOrientedW);
    }

    /// <summary>
    /// If oriented full-res axes disagree with the already-upright preview
    /// bitmap, swap so scale stays uniform (no squash).
    /// </summary>
    public static (int Width, int Height) AlignFullResToPreviewAspect(
        int fullW,
        int fullH,
        int previewW,
        int previewH)
    {
        if (fullW < 2 || fullH < 2 || previewW < 2 || previewH < 2)
        {
            return (Math.Max(1, fullW), Math.Max(1, fullH));
        }

        if (fullW == fullH || previewW == previewH)
        {
            return (fullW, fullH);
        }

        var previewWide = previewW > previewH;
        var fullWide = fullW > fullH;
        return previewWide == fullWide ? (fullW, fullH) : (fullH, fullW);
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
        bool showsArmPreview,
        bool previewReady)
    {
        if (debugMode)
        {
            return new StageChrome(1f, ShowHud: true, ShowPreview: false);
        }

        var previewVisible = hasPreviewSource && previewReady;
        var effectivelyArmed = viewportArmed && !pendingArmReveal;
        if (crossfadeActive)
        {
            return new StageChrome(1f, ShowHud: true, ShowPreview: previewVisible);
        }

        if (previewFailed)
        {
            return new StageChrome(
                0f,
                ShowHud: true,
                ShowPreview: previewVisible && showsArmPreview);
        }

        return new StageChrome(
            effectivelyArmed ? 1f : 0f,
            ShowHud: effectivelyArmed,
            ShowPreview: !effectivelyArmed && previewVisible && showsArmPreview);
    }

    public static LoadFailureReason ReasonForDecodeFailure(string decodeReason) =>
        decodeReason switch
        {
            "path_null" => LoadFailureReason.PathNull,
            "decode_fatal" => LoadFailureReason.DecodeFatal,
            "decode_null" => LoadFailureReason.DecodeNull,
            "watchdog" => LoadFailureReason.WatchdogTimeout,
            _ => LoadFailureReason.Exception,
        };

    public static string LogLabel(LoadFailureReason reason) =>
        reason switch
        {
            LoadFailureReason.PathNull => "decode:path_null",
            LoadFailureReason.DecodeFatal => "decode:decode_fatal",
            LoadFailureReason.DecodeNull => "decode:decode_null",
            LoadFailureReason.Exception => "decode:exception",
            LoadFailureReason.WatchdogTimeout => "decode:watchdog",
            LoadFailureReason.PoolPrep => "pool_prep",
            LoadFailureReason.GpuUnavailable => "gpu_unavailable",
            LoadFailureReason.HostStartExhausted => "host_start_exhausted",
            _ => throw new ArgumentOutOfRangeException(nameof(reason), reason, null),
        };

    /// <summary>
    /// WatchdogTimeout → preview Retry pill when unarmed with a live preview.
    /// Every other typed reason goes to legacy.
    /// </summary>
    public static LoadFailureRoute RouteLoadFailure(
        LoadFailureReason reason,
        bool viewportArmed,
        bool hasPreviewSource,
        bool showsArmPreview,
        bool previewReady)
    {
        if (reason == LoadFailureReason.WatchdogTimeout
            && !viewportArmed
            && hasPreviewSource
            && previewReady
            && showsArmPreview)
        {
            return LoadFailureRoute.PreviewRetryPill;
        }

        return LoadFailureRoute.LegacyFallback;
    }

    /// <summary>
    /// Same-epoch host failure after the Retry pill overrides the pill and
    /// goes to legacy. Repeat of the same route stays deduped.
    /// </summary>
    public static LoadFailureRoute ResolveEpochFailure(
        bool alreadyRaisedThisEpoch,
        bool priorWasRetryPill,
        LoadFailureRoute incoming)
    {
        if (!alreadyRaisedThisEpoch)
        {
            return incoming;
        }

        if (priorWasRetryPill && incoming == LoadFailureRoute.LegacyFallback)
        {
            return LoadFailureRoute.LegacyFallback;
        }

        return LoadFailureRoute.Dedup;
    }

    /// <summary>
    /// Resize uses the armed image size once the viewport is armed, so a small
    /// window fits the image the presenter is drawing.
    /// </summary>
    public static (int Width, int Height) OrientedSizeForResize(
        bool viewportArmed,
        int previewWidth,
        int previewHeight,
        int armedWidth,
        int armedHeight)
    {
        if (viewportArmed && armedWidth > 1 && armedHeight > 1)
        {
            return (armedWidth, armedHeight);
        }

        return (Math.Max(1, previewWidth), Math.Max(1, previewHeight));
    }

    /// <summary>
    /// Fit zoom for the armed presenter size. A still opened small must use
    /// this size, not the preview-oriented size.
    /// </summary>
    public static float ArmFitZoom(float panelW, float panelH, int orientedW, int orientedH) =>
        SmoothViewportArmPolicy.FitCentered(panelW, panelH, orientedW, orientedH).Zoom;

    /// <summary>
    /// True when the live Fit zoom or recorded panel no longer matches the
    /// presenter-oriented fit for the current panel.
    /// </summary>
    public static bool ArmFitIsStale(
        float currentZoom,
        float panelW,
        float panelH,
        float recordedPanelW,
        float recordedPanelH,
        int orientedW,
        int orientedH)
    {
        if (!SmoothPreviewView.PanelSized(panelW, panelH))
        {
            return false;
        }

        var fit = ArmFitZoom(panelW, panelH, orientedW, orientedH);
        return MathF.Abs(fit - currentZoom) > 1e-4f
            || MathF.Abs(panelW - recordedPanelW) > 1f
            || MathF.Abs(panelH - recordedPanelH) > 1f;
    }

    /// <summary>
    /// A cached arm preview may replace the thumb decode only when the stamp
    /// still matches. A present but stale entry must fall through.
    /// </summary>
    public static bool CachedPreviewBlocksThumbDecode(bool entryExists, bool stampMatches) =>
        entryExists && stampMatches;

    /// <summary>
    /// Length used to judge a fallback thumb. A recorded length wins; otherwise
    /// a length stored with the cached preview; otherwise the current length.
    /// </summary>
    public static long RecordedLengthForFreshness(
        bool hasRecorded,
        long recorded,
        long currentLength,
        long? cachedLength)
    {
        if (hasRecorded)
        {
            return recorded;
        }

        return cachedLength ?? currentLength;
    }

    /// <summary>
    /// Thumb path for the arm preview. EXIF 5–8 mosaic thumbs are unreliable,
    /// so those sources decode from the file itself, which respects orientation.
    /// </summary>
    public static string? SelectPrefetchThumbPath(
        string sourcePath,
        string? largePreviewPath,
        bool largePreviewExists,
        string? thumbPath,
        bool thumbExists,
        int orientation)
    {
        var mosaicOk = thumbExists && !SkipMosaicThumbForOrientation(orientation);
        var chosen = SelectArmPreviewThumbPath(
            largePreviewPath, largePreviewExists, thumbPath, mosaicOk);
        if (chosen is not null)
        {
            return chosen;
        }

        if (SkipMosaicThumbForOrientation(orientation) && !string.IsNullOrEmpty(sourcePath))
        {
            return sourcePath;
        }

        return null;
    }

    /// <summary>
    /// A Library fallback thumb is usable only while it is at least as new as
    /// the source and the source length still matches the length recorded for it.
    /// </summary>
    public static bool FallbackThumbIsCurrent(
        DateTime sourceMtimeUtc,
        long sourceLength,
        DateTime thumbMtimeUtc,
        long recordedSourceLength)
    {
        if (thumbMtimeUtc < sourceMtimeUtc)
        {
            return false;
        }

        return recordedSourceLength == sourceLength;
    }

    public static bool FallbackThumbIsCurrent(string sourcePath, string thumbPath, long recordedSourceLength)
    {
        try
        {
            if (!File.Exists(sourcePath) || !File.Exists(thumbPath))
            {
                return false;
            }

            var source = new FileInfo(sourcePath);
            var thumb = new FileInfo(thumbPath);
            return FallbackThumbIsCurrent(
                source.LastWriteTimeUtc,
                source.Length,
                thumb.LastWriteTimeUtc,
                recordedSourceLength);
        }
        catch
        {
            return false;
        }
    }

    /// <summary>
    /// Prefer the path-keyed large preview when that file exists; otherwise
    /// the library mosaic thumb. Missing files are skipped.
    /// </summary>
    public static string? SelectArmPreviewThumbPath(
        string? largePreviewPath,
        bool largePreviewExists,
        string? thumbPath,
        bool thumbExists)
    {
        if (largePreviewExists && !string.IsNullOrEmpty(largePreviewPath))
        {
            return largePreviewPath;
        }

        if (thumbExists && !string.IsNullOrEmpty(thumbPath))
        {
            return thumbPath;
        }

        return null;
    }

    /// <summary>
    /// Seed the opening view only when the preview has not framed this still
    /// and the user has not already zoomed or panned.
    /// </summary>
    public static bool ShouldSeedOpeningView(bool previewViewEstablished, bool userZoomedOrPanned) =>
        !previewViewEstablished && !userZoomedOrPanned;

    /// <summary>
    /// Pill reveal is timed from load start (page or open), whether or not a
    /// preview bitmap is up yet.
    /// </summary>
    public static bool ShouldRevealLoadingPill(
        double loadAgeMs,
        bool smoothReady,
        bool failed) =>
        !smoothReady && !failed && loadAgeMs >= ShowDelayMs;

    public static bool ShouldRevealIndicator(
        double previewAgeMs,
        bool smoothReady,
        bool failed) =>
        ShouldRevealLoadingPill(previewAgeMs, smoothReady, failed);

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
    /// At arm, keep the live preview transform unless the preview never framed
    /// this still, or R was stored before arm (preview stayed unrotated).
    /// </summary>
    public static bool ShouldRefitAtArm(bool previewViewEstablished, bool preArmRotated) =>
        preArmRotated || !previewViewEstablished;

    /// <summary>Mosaic thumbs for EXIF 5–8 are unreliable; do not show them full-screen.</summary>
    public static bool SkipMosaicThumbForOrientation(int orientation) =>
        orientation is >= 5 and <= 8;

    /// <summary>
    /// Oriented pixel size for an interim preview. Uses probed storage size
    /// when known; otherwise orients the layout size when it still matches storage.
    /// </summary>
    public static (int Width, int Height) OrientedPreviewSize(
        int layoutW,
        int layoutH,
        int storageW,
        int storageH,
        int orientation)
    {
        var orient = orientation is >= 1 and <= 8 ? orientation : 1;
        if (storageW > 1 && storageH > 1)
        {
            var sized = HdrPixels.OrientedSize(storageW, storageH, (uint)orient);
            return (Math.Max(1, sized.Width), Math.Max(1, sized.Height));
        }

        // Layout dims may already be oriented. Do not rotate them again.
        return (Math.Max(1, layoutW), Math.Max(1, layoutH));
    }

    /// <summary>Preview canvas draws above the swap-chain host while the preview is showing or fading.</summary>
    public static bool PreviewDrawsAboveHost(bool previewVisible, bool crossfadeActive) =>
        previewVisible || crossfadeActive;

    /// <summary>Fill and Actual can seed while the arm preview is showing, even before the presenter exists.</summary>
    public static bool CanApplyOpeningScaleWithoutPresenter(bool showsArmPreview) =>
        showsArmPreview;

    /// <summary>
    /// Skip cover zoom only when a presenter exists, is not armed, and the arm
    /// preview is not showing. A missing presenter must not be dereferenced.
    /// </summary>
    public static bool ShouldSkipCoverZoom(bool presenterExists, bool viewportArmed, bool showsArmPreview) =>
        presenterExists && !viewportArmed && !showsArmPreview;

    /// <summary>Keep a remembered zoom pending until the presenter exists.</summary>
    public static bool ShouldDeferZoomRestore(bool presenterExists) =>
        !presenterExists;

    /// <summary>Armed swap-chain stays opaque while the preview fades over it.</summary>
    public static float HostOpacityDuringPreviewFade() => 1f;

    /// <summary>Host start should seed the opening mode when the preview has not framed this still.</summary>
    public static bool ShouldReseedOpeningOnHostStart(bool previewVisible, bool previewViewEstablished) =>
        previewVisible && !previewViewEstablished;

    public readonly record struct FitRect(float Left, float Top, float Width, float Height);

    /// <summary>Centered letterboxed fit rect in the same device space as Smooth Fit.</summary>
    public static FitRect FitDestinationRect(
        float panelW,
        float panelH,
        int orientedW,
        int orientedH)
    {
        var fit = SmoothViewportArmPolicy.FitCentered(
            panelW, panelH, Math.Max(1, orientedW), Math.Max(1, orientedH));
        return new FitRect(
            fit.Tx,
            fit.Ty,
            Math.Max(1, orientedW) * fit.Zoom,
            Math.Max(1, orientedH) * fit.Zoom);
    }

    /// <summary>
    /// Place a preview bitmap inside the current view rect with uniform scale
    /// and letterboxing. Never stretches.
    /// </summary>
    public static (float ScaleX, float ScaleY, float TranslateXDip, float TranslateYDip) PreviewLetterboxTransform(
        float zoom,
        float tx,
        float ty,
        float dpiScaleX,
        float dpiScaleY,
        int orientedW,
        int orientedH,
        int previewW,
        int previewH)
    {
        var sx = dpiScaleX > 0.01f ? dpiScaleX : 1f;
        var sy = dpiScaleY > 0.01f ? dpiScaleY : 1f;
        var destW = Math.Max(1, orientedW) * zoom / sx;
        var destH = Math.Max(1, orientedH) * zoom / sy;
        var pw = Math.Max(1, previewW);
        var ph = Math.Max(1, previewH);
        var scale = MathF.Min(destW / pw, destH / ph);
        var drawW = pw * scale;
        var drawH = ph * scale;
        return (
            scale,
            scale,
            tx / sx + (destW - drawW) * 0.5f,
            ty / sy + (destH - drawH) * 0.5f);
    }
}
