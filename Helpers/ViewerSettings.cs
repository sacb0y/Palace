namespace Palace.Helpers;

/// <summary>
/// Viewer + Input prefs (LocalSettings). Off WinUI for Palace.Tests.
/// Default zoom opens the overlay; Details / loop share <see cref="GalleryChrome"/> keys.
/// Touch-gesture gate. Review mode: swipe left = reject (_rejected), right = keep,
/// up = skip; swipe down does nothing in Review (Isiac 2026-10-21).
/// Keep-zoom (default on): Actual/Fill carries across stills; off → DefaultZoomMode each open.
/// </summary>
public static class ViewerSettings
{
    public const string DefaultZoomKey = "ViewerDefaultZoom";
    public const string TouchGesturesKey = "ViewerTouchGestures";
    public const string KeepZoomBetweenImagesKey = "ViewerKeepZoomBetweenImages";
    public const string SmoothPresenterKey = "ViewerSmoothPresenter";

    public const ImageScaling DefaultZoom = ImageScaling.Fit;
    public const bool DefaultTouchGestures = true;
    public const bool DefaultKeepZoomBetweenImages = true;
    public const bool DefaultSmoothPresenter = false;

    public static readonly string[] ZoomOptions =
    [
        GalleryScale.Label(ImageScaling.Fit),
        GalleryScale.Label(ImageScaling.Fill),
        GalleryScale.Label(ImageScaling.Actual)
    ];

    public static ImageScaling DefaultZoomMode { get; private set; } = DefaultZoom;

    public static bool TouchGesturesEnabled { get; private set; } = DefaultTouchGestures;

    public static bool KeepZoomBetweenImages { get; private set; } = DefaultKeepZoomBetweenImages;

    /// <summary>
    /// Experimental Diligent SwapChainPanel presenter (V0). Default off —
    /// current viewer unchanged when false.
    /// </summary>
    public static bool SmoothPresenterEnabled { get; private set; } = DefaultSmoothPresenter;

    public static event EventHandler? Changed;

    public static void Apply(
        ImageScaling defaultZoom,
        bool touchGestures,
        bool keepZoomBetweenImages)
        => Apply(defaultZoom, touchGestures, keepZoomBetweenImages, SmoothPresenterEnabled);

    public static void Apply(
        ImageScaling defaultZoom,
        bool touchGestures,
        bool keepZoomBetweenImages,
        bool smoothPresenter)
    {
        if (DefaultZoomMode == defaultZoom
            && TouchGesturesEnabled == touchGestures
            && KeepZoomBetweenImages == keepZoomBetweenImages
            && SmoothPresenterEnabled == smoothPresenter)
        {
            return;
        }

        DefaultZoomMode = defaultZoom;
        TouchGesturesEnabled = touchGestures;
        KeepZoomBetweenImages = keepZoomBetweenImages;
        SmoothPresenterEnabled = smoothPresenter;
        Changed?.Invoke(null, EventArgs.Empty);
    }

    public static string ZoomLabel(ImageScaling scaling) => GalleryScale.Label(scaling);

    public static ImageScaling ParseZoom(object? stored) => stored switch
    {
        ImageScaling scaling => NormalizeZoom(scaling),
        int value when Enum.IsDefined(typeof(ImageScaling), value) =>
            NormalizeZoom((ImageScaling)value),
        string text => ParseZoomLabel(text),
        _ => DefaultZoom
    };

    public static ImageScaling ParseZoomLabel(string? label)
    {
        if (string.IsNullOrWhiteSpace(label))
        {
            return DefaultZoom;
        }

        var text = label.Trim();
        if (text.Equals("1:1", StringComparison.OrdinalIgnoreCase)
            || text.Equals("Actual", StringComparison.OrdinalIgnoreCase)
            || text.Equals(nameof(ImageScaling.Actual), StringComparison.OrdinalIgnoreCase))
        {
            return ImageScaling.Actual;
        }

        if (text.Equals("Fill", StringComparison.OrdinalIgnoreCase)
            || text.Equals(nameof(ImageScaling.Fill), StringComparison.OrdinalIgnoreCase))
        {
            return ImageScaling.Fill;
        }

        if (text.Equals("Fit", StringComparison.OrdinalIgnoreCase)
            || text.Equals(nameof(ImageScaling.Fit), StringComparison.OrdinalIgnoreCase))
        {
            return ImageScaling.Fit;
        }

        return DefaultZoom;
    }

    public static ImageScaling NormalizeZoom(ImageScaling scaling) => scaling switch
    {
        ImageScaling.Actual => ImageScaling.Actual,
        ImageScaling.Fill => ImageScaling.Fill,
        _ => ImageScaling.Fit
    };

    public static string PersistZoom(ImageScaling scaling) => ZoomLabel(NormalizeZoom(scaling));

    public static bool ParseBool(object? stored, bool defaultValue) => stored switch
    {
        bool value => value,
        string text when bool.TryParse(text, out var parsed) => parsed,
        _ => defaultValue
    };

    /// <summary>
    /// Whether touch / pen / trackpad Manipulation gestures may pan and pinch.
    /// Mouse left-drag pan stays available when touch gestures are off.
    /// </summary>
    public static bool AllowsTouchGestures(bool touchGesturesEnabled) => touchGesturesEnabled;

    public static string SdrTonemapCaption { get; } =
        "On SDR displays, HDR stills tonemap to 80 nits (scRGB 1.0). Peak override clips on HDR displays only.";

    public static string SlideshowPlaceholderCaption { get; } =
        "Timed slideshow advances land in a later update.";

    public static string KeepZoomBetweenImagesCaption { get; } =
        "When on, Fit / Fill / 1:1 carries to the next image. When off, each image opens at Default zoom. HDR stills always show at Fit on screen; your kept zoom returns on the next normal image.";

    public static string SmoothPresenterCaption { get; } =
        "Experimental Diligent Smooth Viewer (tiles + GPU viewport). Default off — today's viewer is unchanged. When on, GalleryWindow stills use Smooth; GIF/video stay on the current viewer. Open the debug presenter window from this card.";
}
