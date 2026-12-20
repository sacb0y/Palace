namespace Palace.Helpers;

/// <summary>
/// Vertical scroll restore for folder-section collapse/expand (GPU and ItemsView).
/// Off WinUI for Palace.Tests.
/// </summary>
public static class MosaicSectionScrollRestore
{
    public static double ClampVerticalOffset(double offset, double viewportHeight, double extentHeight)
    {
        if (viewportHeight <= 0 || extentHeight <= 0)
        {
            return Math.Max(0, offset);
        }

        var max = Math.Max(0, extentHeight - viewportHeight);
        return Math.Clamp(offset, 0, max);
    }

    /// <summary>
    /// Clamp a stored offset after collapse shrinks mosaic extent (same rules as GPU grid).
    /// </summary>
    public static double ClampAfterExtentChange(
        double storedOffset,
        IReadOnlyList<MosaicSlot> slots,
        double viewportHeight)
    {
        var extent = GpuMosaicLayout.ExtentHeight(slots);
        return ClampVerticalOffset(storedOffset, viewportHeight, extent);
    }

    /// <summary>
    /// Restore scroll Y from a captured anchor after layout changes (toggle / resize).
    /// </summary>
    public static double RestoreFromAnchor(
        IReadOnlyList<MosaicSlot> slots,
        GpuMosaicAnchor anchor,
        double viewportHeight)
    {
        var extent = GpuMosaicLayout.ExtentHeight(slots);
        return GpuMosaicScrollAnchor.Restore(slots, anchor, viewportHeight, extent);
    }
}