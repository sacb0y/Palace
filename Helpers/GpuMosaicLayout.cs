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
        bool topWeightedPortraitCrop,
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
            if (topWeightedPortraitCrop)
            {
                v0 = 0;
                v1 = (float)visible;
            }
            else
            {
                var inset = (1 - visible) * 0.5;
                v0 = (float)inset;
                v1 = (float)(1 - inset);
            }
        }
    }

    /// <summary>
    /// Half-texel UV bounds for pixels uploaded into a fixed <see cref="GpuMosaicNative.SlotSize"/> atlas slot.
    /// </summary>
    public static void SlotUploadedUvBounds(
        int uploadedW,
        int uploadedH,
        out float u0,
        out float v0,
        out float u1,
        out float v1)
    {
        var slot = GpuMosaicNative.SlotSize;
        var w = Math.Clamp(uploadedW, 1, slot);
        var h = Math.Clamp(uploadedH, 1, slot);
        var half = 0.5f / slot;
        u0 = half;
        v0 = half;
        u1 = Math.Max(half, (w - 0.5f) / slot);
        v1 = Math.Max(half, (h - 0.5f) / slot);
    }

    /// <summary>UniformToFill within the uploaded sub-rectangle of a mosaic atlas slot.</summary>
    public static void UniformToFillSlotUv(
        int uploadedW,
        int uploadedH,
        double srcW,
        double srcH,
        double dstW,
        double dstH,
        bool topWeightedPortraitCrop,
        out float u0,
        out float v0,
        out float u1,
        out float v1)
    {
        UniformToFillUv(
            srcW,
            srcH,
            dstW,
            dstH,
            topWeightedPortraitCrop,
            out var fu0,
            out var fv0,
            out var fu1,
            out var fv1);
        SlotUploadedUvBounds(uploadedW, uploadedH, out var bu0, out var bv0, out var bu1, out var bv1);
        u0 = bu0 + fu0 * (bu1 - bu0);
        v0 = bv0 + fv0 * (bv1 - bv0);
        u1 = bu0 + fu1 * (bu1 - bu0);
        v1 = bv0 + fv1 * (bv1 - bv0);
    }
}
