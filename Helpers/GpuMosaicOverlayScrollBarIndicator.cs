namespace Palace.Helpers;

/// <summary>
/// Idle hide timing for a standalone overlay <see cref="Microsoft.UI.Xaml.Controls.Primitives.ScrollBar"/>.
/// WinUI drives the same <c>IndicatorMode</c> (<c>MouseIndicator</c> ↔ <c>None</c>) transitions on
/// scrollbars inside <c>ScrollView</c> / legacy <c>ScrollViewer</c>; a sibling bar needs the same driver.
/// </summary>
public static class GpuMosaicOverlayScrollBarIndicator
{
    /// <summary>Mouse overlay indicator hide delay after last scroll (matches ItemsView ScrollView host).</summary>
    public const int MouseHideDelayMs = 900;

    /// <summary>
    /// Right-edge strip where pointer activity reveals the overlay bar while <c>IndicatorMode</c> is
    /// <c>None</c> (scrollbar chrome is not hit-testable until revealed).
    /// </summary>
    public static bool IsPointerInOverlayScrollRail(double localXDip, double panelWidthDip)
    {
        var rail = MosaicLayoutWidth.ViewportGutterDip;
        if (!double.IsFinite(panelWidthDip) || panelWidthDip < rail + 1)
        {
            return false;
        }

        return localXDip >= panelWidthDip - rail;
    }
}