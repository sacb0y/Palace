namespace Palace.Helpers;

/// <summary>
/// Library viewer card for a 3D item. The model itself opens in a gallery window.
/// </summary>
public static class LibraryMeshCard
{
    public const double CardWidthDip = 320;
    public const double NarrowBelowDip = 420;
    public const double NarrowSideInsetDip = 72;
    public const double DiscClearanceDip = 24;
    public const double DiscHitDip = 44;
    public const double DiscMarginDip = 16;
    public const double ButtonCancelDip = 10;
    public const int KeyEnter = 13;

    public const string OpenLabel = "Open in window";
    public const string SwitchLabel = "Switch to window";

    /// <summary>
    /// Bare Enter is not bound in the open Library viewer. Alt+Enter toggles Details,
    /// and Enter on the mosaic opens the viewer only while the viewer is closed.
    /// </summary>
    public const bool ViewerEnterAlreadyBound = false;

    public static bool UsesControlEnter => ViewerEnterAlreadyBound;

    public static string Label(bool windowShowsThisModel) =>
        windowShowsThisModel ? SwitchLabel : OpenLabel;

    public static string Tooltip(bool windowShowsThisModel)
    {
        var label = Label(windowShowsThisModel);
        return UsesControlEnter ? label + " (Ctrl+Enter)" : label + " (Enter)";
    }

    public static bool ShouldOpenFromKey(
        bool viewerHasFocus,
        bool textInputFocused,
        bool flyoutOpen,
        bool controlDown,
        int keyCode)
    {
        if (!viewerHasFocus || textInputFocused || flyoutOpen || keyCode != KeyEnter)
        {
            return false;
        }

        return UsesControlEnter ? controlDown : !controlDown;
    }

    public static bool CancelsButton(double deltaX, double deltaY) =>
        Math.Sqrt((deltaX * deltaX) + (deltaY * deltaY)) > ButtonCancelDip;

    public static double SideClearanceDip(double discOuterEdgeDip) =>
        Math.Max(NarrowSideInsetDip, discOuterEdgeDip + DiscClearanceDip);

    public static double WidthForViewer(double viewerWidthDip, double leftDiscOuterDip, double rightDiscOuterDip)
    {
        var left = SideClearanceDip(leftDiscOuterDip);
        var right = SideClearanceDip(rightDiscOuterDip);
        var available = Math.Max(0, viewerWidthDip - left - right);
        var preferred = viewerWidthDip < NarrowBelowDip
            ? Math.Max(0, viewerWidthDip - (NarrowSideInsetDip * 2))
            : CardWidthDip;
        return Math.Min(preferred, available);
    }

    public static string MetaLine(string? path, long? fileSize)
    {
        var ext = Path.GetExtension(path ?? "");
        var format = ext.Length > 1 ? ext[1..].ToUpperInvariant() : "";
        var size = fileSize is >= 0 ? GalleryPresent.FormatSize(fileSize) : "";
        if (format.Length == 0)
        {
            return size;
        }

        return size.Length == 0 ? format : format + " · " + size;
    }

    public static string DisplayName(string? fileName, double contentWidthDip)
    {
        var name = fileName ?? "";
        var maxChars = Math.Max(8, (int)Math.Floor(Math.Max(0, contentWidthDip) / 7.0));
        return MiddleEllipsis.Truncate(name, maxChars);
    }

    public enum ReopenAction
    {
        OpenNew,
        BringToFront,
        LoadIntoWindow
    }

    public static ReopenAction ResolveReopen(bool hasOpenWindow, bool windowShowsThisModel)
    {
        if (!hasOpenWindow)
        {
            return ReopenAction.OpenNew;
        }

        return windowShowsThisModel ? ReopenAction.BringToFront : ReopenAction.LoadIntoWindow;
    }
}
