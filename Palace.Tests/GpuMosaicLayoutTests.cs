using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuMosaicLayoutTests
{
    [Fact]
    public void Variable_aspects_keep_eight_dip_gaps_and_row_heights()
    {
        var items = new MosaicSpec[]
        {
            new(MosaicSlotKind.Asset, 1.0),
            new(MosaicSlotKind.Asset, 1.6),
            new(MosaicSlotKind.Asset, 0.7),
            new(MosaicSlotKind.Asset, 2.2),
            new(MosaicSlotKind.Asset, 1.1)
        };

        const double column = 816;
        const double rowHeight = 140;
        var slots = GpuMosaicLayout.Layout(items, column, rowHeight);
        var packed = GpuMosaicLayout.PackWidth(column);

        Assert.Equal(5, slots.Count);
        Assert.Equal(8, GpuMosaicLayout.ItemSpacing);
        Assert.Equal(4, GpuMosaicLayout.CornerRadiusDip);

        var rowY = slots[0].Y;
        var row = slots.Where(s => Math.Abs(s.Y - rowY) < 0.01).ToList();
        Assert.True(row.Count >= 2);
        for (var i = 1; i < row.Count; i++)
        {
            var gap = row[i].X - (row[i - 1].X + row[i - 1].Width);
            Assert.Equal(8, gap, 3);
        }

        foreach (var slot in row)
        {
            Assert.True(slot.Height >= 96);
            Assert.True(slot.X + slot.Width <= packed + 0.5);
        }

        var justified = MosaicRows.Layout(items, packed, rowHeight, 8, 34);
        Assert.Equal(justified.Count, slots.Count);
        for (var i = 0; i < slots.Count; i++)
        {
            Assert.Equal(justified[i].X, slots[i].X, 3);
            Assert.Equal(justified[i].Y, slots[i].Y, 3);
            Assert.Equal(justified[i].Width, slots[i].Width, 3);
            Assert.Equal(justified[i].Height, slots[i].Height, 3);
        }
    }

    [Fact]
    public void Headers_are_thirty_four_dip_and_resize_reflows_rows()
    {
        var items = new MosaicSpec[]
        {
            new(MosaicSlotKind.FullHeader, 0, MiniWidth: 80),
            new(MosaicSlotKind.Asset, 1.2),
            new(MosaicSlotKind.Asset, 0.8),
            new(MosaicSlotKind.Asset, 1.5)
        };

        var wide = GpuMosaicLayout.Layout(items, 900, 140);
        var narrow = GpuMosaicLayout.Layout(items, 420, 140);
        Assert.Equal(34, wide[0].Height);
        Assert.Equal(34, GpuMosaicLayout.HeaderHeight);
        Assert.True(narrow[2].Y >= wide[2].Y - 0.01 || narrow[3].Y > wide[3].Y);
        Assert.True(GpuMosaicLayout.ExtentHeight(narrow) >= GpuMosaicLayout.ExtentHeight(wide) - 0.01);
    }

    [Fact]
    public void Scroll_anchor_survives_toggle_width_and_resize()
    {
        var items = Enumerable.Range(0, 24)
            .Select(i => new MosaicSpec(MosaicSlotKind.Asset, 0.8 + (i % 5) * 0.2))
            .ToArray();
        var before = GpuMosaicLayout.Layout(items, 800, 140);
        var extent = GpuMosaicLayout.ExtentHeight(before);
        var scroll = Math.Min(420, Math.Max(0, extent - 300));
        var anchor = GpuMosaicScrollAnchor.Capture(before, scroll);
        Assert.InRange(anchor.Index, 0, before.Count - 1);

        var afterToggle = GpuMosaicLayout.Layout(items, 800, 140);
        var restored = GpuMosaicScrollAnchor.Restore(
            afterToggle,
            anchor,
            viewportHeight: 300,
            GpuMosaicLayout.ExtentHeight(afterToggle));
        var again = GpuMosaicScrollAnchor.Capture(afterToggle, restored);
        Assert.Equal(anchor.Index, again.Index);
        Assert.Equal(anchor.OffsetInItem, again.OffsetInItem, 2);

        var resized = GpuMosaicLayout.Layout(items, 560, 140);
        var resizedScroll = GpuMosaicScrollAnchor.Restore(
            resized,
            anchor,
            viewportHeight: 300,
            GpuMosaicLayout.ExtentHeight(resized));
        var resizedAnchor = GpuMosaicScrollAnchor.Capture(resized, resizedScroll);
        Assert.InRange(resizedAnchor.Index, Math.Max(0, anchor.Index - 2), Math.Min(resized.Count - 1, anchor.Index + 6));
        Assert.True(resized[anchor.Index].Y + resized[anchor.Index].Height > resizedScroll - 0.01
            || resizedAnchor.Index == anchor.Index);
        Assert.True(resizedScroll >= 0);
        Assert.True(resizedScroll <= Math.Max(0, GpuMosaicLayout.ExtentHeight(resized) - 300) + 0.01);
    }

    [Fact]
    public void Slot_uv_bounds_use_half_texel_inset_for_sub_512_uploads()
    {
        const float inv = 1f / GpuMosaicNative.SlotSize;
        GpuMosaicLayout.SlotUploadedUvBounds(400, 300, out var u0, out var v0, out var u1, out var v1);
        Assert.Equal(0.5f * inv, u0, 5);
        Assert.Equal(0.5f * inv, v0, 5);
        Assert.Equal((400 - 0.5f) * inv, u1, 5);
        Assert.Equal((300 - 0.5f) * inv, v1, 5);

        GpuMosaicLayout.SlotUploadedUvBounds(1, 1, out u0, out v0, out u1, out v1);
        Assert.Equal(0.5f * inv, u0, 5);
        Assert.Equal(0.5f * inv, v0, 5);
        Assert.Equal(0.5f * inv, u1, 5);
        Assert.Equal(0.5f * inv, v1, 5);

        GpuMosaicLayout.UniformToFillSlotUv(
            uploadedW: 200,
            uploadedH: 100,
            srcW: 200,
            srcH: 100,
            dstW: 100,
            dstH: 100,
            topWeightedPortraitCrop: false,
            out u0,
            out v0,
            out u1,
            out v1);
        var baseH = (100 - 0.5f) * inv;
        var baseHalf = 0.5f * inv;
        Assert.InRange(u0, baseHalf, (200 - 0.5f) * inv);
        Assert.InRange(u1, baseHalf, (200 - 0.5f) * inv);
        Assert.Equal(baseHalf, v0, 5);
        Assert.Equal(baseH, v1, 5);
        Assert.True(u0 < u1);
    }

    [Fact]
    public void UniformToFill_top_weighted_portrait_anchors_crop_to_top()
    {
        GpuMosaicLayout.UniformToFillUv(
            srcW: 400,
            srcH: 1000,
            dstW: 240,
            dstH: 140,
            topWeightedPortraitCrop: true,
            out _,
            out var v0,
            out _,
            out var v1);
        Assert.Equal(0f, v0);
        Assert.True(v1 > 0 && v1 < 1);
        var visible = v1;

        GpuMosaicLayout.UniformToFillUv(
            srcW: 400,
            srcH: 1000,
            dstW: 240,
            dstH: 140,
            topWeightedPortraitCrop: false,
            out _,
            out v0,
            out _,
            out v1);
        Assert.True(v0 > 0);
        Assert.True(v1 < 1);
        Assert.Equal(visible, v1 - v0, 5);
    }

    [Fact]
    public void Stroke_snaps_to_whole_physical_pixels()
    {
        Assert.Equal(2, GpuMosaicLayout.SnapStrokePx(2, 1));
        Assert.Equal(3, GpuMosaicLayout.SnapStrokePx(2, 1.5));
        Assert.Equal(2, GpuMosaicLayout.SnapStrokePx(1, 1.5));
        Assert.Equal(1200, GpuMosaicLayout.SurfacePixels(800, 1.5));
    }
}
