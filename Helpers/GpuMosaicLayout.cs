namespace Palace.Helpers;

/// <summary>
/// GPU mosaic packing: same justified rows as ItemsView (<see cref="MosaicRows"/>),
/// 8 DIP gaps, 4 DIP corners, 34 DIP headers. Off WinUI for Palace.Tests.
/// </summary>
public static class GpuMosaicLayout
{
    public const double ItemSpacing = 8;
    public const double CornerRadiusDip = 4;
    public const double HeaderHeight = 34;
    public const double SelectionOutlineDip = 2;
    public const double SelectionInnerDip = 1;
    public const double ViewportGutterDip = MosaicLayoutWidth.ViewportGutterDip;

    public static double PackWidth(double columnWidth) =>
        MosaicLayoutWidth.ApplyViewportGutter(columnWidth);

    public static IReadOnlyList<MosaicSlot> Layout(
        IReadOnlyList<MosaicSpec> items,
        double columnWidth,
        double rowHeight) =>
        MosaicRows.Layout(
            items,
            PackWidth(columnWidth),
            rowHeight,
            ItemSpacing,
            HeaderHeight);

    public static double ExtentHeight(IReadOnlyList<MosaicSlot> slots) =>
        MosaicRows.ExtentHeight(slots, ItemSpacing);

    public static IReadOnlyList<int> VisibleIndices(
        IReadOnlyList<MosaicSlot> slots,
        double scrollY,
        double viewportHeight)
    {
        var top = scrollY;
        var bottom = scrollY + Math.Max(0, viewportHeight);
        var visible = new List<int>();
        for (var i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot.Y + slot.Height < top || slot.Y > bottom)
            {
                continue;
            }

            visible.Add(i);
        }

        return visible;
    }

    public static int HitTest(IReadOnlyList<MosaicSlot> slots, double x, double y)
    {
        for (var i = slots.Count - 1; i >= 0; i--)
        {
            var slot = slots[i];
            if (x >= slot.X && x < slot.X + slot.Width && y >= slot.Y && y < slot.Y + slot.Height)
            {
                return i;
            }
        }

        return -1;
    }

    /// <summary>Snap a DIP stroke to whole physical pixels (minimum 1 px).</summary>
    public static int SnapStrokePx(double dip, double scale)
    {
        var px = dip * (scale > 0 ? scale : 1);
        return Math.Max(1, (int)Math.Round(px, MidpointRounding.AwayFromZero));
    }

    public static int SurfacePixels(double dip, double scale) =>
        Math.Max(1, (int)Math.Round(Math.Max(1, dip) * (scale > 0 ? scale : 1), MidpointRounding.AwayFromZero));

    /// <summary>UniformToFill source UV (0–1) for a destination tile.</summary>
    public static void UniformToFillUv(
        double srcW,
        double srcH,
        double dstW,
        double dstH,
        out float u0,
        out float v0,
        out float u1,
        out float v1)
    {
        u0 = 0;
        v0 = 0;
        u1 = 1;
        v1 = 1;
        if (srcW <= 0 || srcH <= 0 || dstW <= 0 || dstH <= 0)
        {
            return;
        }

        var srcAspect = srcW / srcH;
        var dstAspect = dstW / dstH;
        if (srcAspect > dstAspect)
        {
            var visible = dstAspect / srcAspect;
            var inset = (1 - visible) * 0.5;
            u0 = (float)inset;
            u1 = (float)(1 - inset);
        }
        else if (srcAspect < dstAspect)
        {
            var visible = srcAspect / dstAspect;
            var inset = (1 - visible) * 0.5;
            v0 = (float)inset;
            v1 = (float)(1 - inset);
        }
    }
}
