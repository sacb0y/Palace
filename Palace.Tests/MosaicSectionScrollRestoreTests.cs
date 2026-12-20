using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class MosaicSectionScrollRestoreTests
{
    [Fact]
    public void ClampVerticalOffset_uses_extent_minus_viewport()
    {
        Assert.Equal(0, MosaicSectionScrollRestore.ClampVerticalOffset(-5, 300, 1200));
        Assert.Equal(700, MosaicSectionScrollRestore.ClampVerticalOffset(900, 300, 1000));
        Assert.Equal(42, MosaicSectionScrollRestore.ClampVerticalOffset(42, 0, 0));
    }

    [Fact]
    public void Gpu_restore_scroll_matches_anchor_after_section_toggle_layout()
    {
        var full = BuildAssets(20);
        var collapsed = full.Take(12).ToArray();
        const double viewport = 320;
        var fullScroll = 540.0;
        var anchor = GpuMosaicScrollAnchor.Capture(full, fullScroll);

        var restored = MosaicSectionScrollRestore.RestoreFromAnchor(collapsed, anchor, viewport);
        var clamped = MosaicSectionScrollRestore.ClampAfterExtentChange(fullScroll, collapsed, viewport);
        Assert.Equal(clamped, restored, 2);
        Assert.True(restored <= MosaicSectionScrollRestore.ClampVerticalOffset(
            double.MaxValue,
            viewport,
            GpuMosaicLayout.ExtentHeight(collapsed)));
    }

    [Fact]
    public void Collapse_shrinks_extent_and_clamps_stored_offset()
    {
        var before = BuildAssets(30);
        var after = before.Take(10).ToArray();
        const double viewport = 280;
        var stored = GpuMosaicLayout.ExtentHeight(before) - 40;
        var clamped = MosaicSectionScrollRestore.ClampAfterExtentChange(stored, after, viewport);
        var max = MosaicSectionScrollRestore.ClampVerticalOffset(double.MaxValue, viewport, GpuMosaicLayout.ExtentHeight(after));
        Assert.True(clamped <= max + 0.01);
        Assert.True(clamped < stored);
    }

    [Fact]
    public void ItemsView_path_unchanged_when_viewport_and_extent_match_scroll_viewer()
    {
        const double offset = 180;
        const double viewport = 400;
        const double extent = 900;
        var clamped = MosaicSectionScrollRestore.ClampVerticalOffset(offset, viewport, extent);
        var max = Math.Max(0, extent - viewport);
        Assert.Equal(Math.Clamp(offset, 0, max), clamped);
    }

    private static IReadOnlyList<MosaicSlot> BuildAssets(int count)
    {
        var specs = Enumerable.Range(0, count)
            .Select(i => new MosaicSpec(MosaicSlotKind.Asset, 0.9 + (i % 4) * 0.1))
            .ToArray();
        return GpuMosaicLayout.Layout(specs, 800, 140);
    }
}