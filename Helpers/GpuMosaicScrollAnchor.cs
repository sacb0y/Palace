namespace Palace.Helpers;

/// <summary>
/// Top-visible mosaic item used to keep the same content under the viewport
/// across GPU/ItemsView swaps and live resize. Off WinUI for Palace.Tests.
/// </summary>
public readonly record struct GpuMosaicAnchor(int Index, double OffsetInItem);

public static class GpuMosaicScrollAnchor
{
    public static GpuMosaicAnchor Capture(IReadOnlyList<MosaicSlot> slots, double scrollY)
    {
        if (slots.Count == 0)
        {
            return new GpuMosaicAnchor(0, 0);
        }

        var y = Math.Max(0, scrollY);
        for (var i = 0; i < slots.Count; i++)
        {
            var slot = slots[i];
            if (slot.Y + slot.Height > y + 0.01)
            {
                return new GpuMosaicAnchor(i, y - slot.Y);
            }
        }

        var last = slots[^1];
        return new GpuMosaicAnchor(slots.Count - 1, Math.Max(0, y - last.Y));
    }

    public static double Restore(
        IReadOnlyList<MosaicSlot> slots,
        GpuMosaicAnchor anchor,
        double viewportHeight,
        double extentHeight)
    {
        if (slots.Count == 0)
        {
            return 0;
        }

        var index = Math.Clamp(anchor.Index, 0, slots.Count - 1);
        var slot = slots[index];
        var y = slot.Y + anchor.OffsetInItem;
        var max = Math.Max(0, extentHeight - Math.Max(0, viewportHeight));
        return Math.Clamp(y, 0, max);
    }
}
