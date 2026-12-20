using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class AssetDragTests
{
    [Theory]
    [InlineData(true, false, false, false, false, true)]   // mouse, browse mode
    [InlineData(false, false, false, false, false, false)] // touch: hold selects instead
    [InlineData(true, true, false, false, false, false)]   // select mode, unselected tile: range select
    [InlineData(true, true, true, false, false, true)]     // select mode, selected tile: drag selection
    [InlineData(true, false, false, true, false, false)]   // folder header
    [InlineData(true, false, false, false, true, false)]   // overlay open
    public void CanStart(bool mouse, bool selectMode, bool selected, bool header, bool overlay, bool expected) =>
        Assert.Equal(expected, AssetDrag.CanStart(mouse, selectMode, selected, header, overlay));

    [Fact]
    public void Ids_take_the_selection_only_when_the_tile_is_in_it()
    {
        Assert.Equal(["x"], AssetDrag.Ids("x", false, ["a", "b"]));
        Assert.Equal(["a", "b"], AssetDrag.Ids("a", true, ["a", "b", "b", ""]));
        Assert.Equal(["x", "a"], AssetDrag.Ids("x", true, ["a"]));
        Assert.Empty(AssetDrag.Ids("", false, []));
    }

    [Fact]
    public void Round_trips_and_ignores_junk()
    {
        Assert.Equal(["a", "b"], AssetDrag.Parse(AssetDrag.Serialize(["a", "b", "a"])));
        Assert.Empty(AssetDrag.Parse(42));
        Assert.Empty(AssetDrag.Parse(null));
        Assert.Equal("Move 3 files to Shots", AssetDrag.Caption(3, "Shots"));
        Assert.Equal("Move to Shots", AssetDrag.Caption(1, "Shots"));
    }

    [Fact]
    public void Range_select_yields_only_for_mouse_on_selected_tiles()
    {
        Assert.True(AssetDrag.YieldsRangeSelect(true, true));
        Assert.False(AssetDrag.YieldsRangeSelect(true, false));
        Assert.False(AssetDrag.YieldsRangeSelect(false, true));
    }

    [Fact]
    public void ItemContainer_CanDrag_only_arms_for_mouse_so_touch_can_scroll()
    {
        // XAML starts CanDrag=False; WinUI samples CanDrag at pointer-down, so
        // hover pre-arm (not press) is required for the first mouse folder-drag.
        Assert.False(AssetDrag.ArmsItemContainerCanDrag(
            isMouse: false, isSelectMode: false, isSelected: false, isFolderHeader: false, overlayOpen: false));
        Assert.False(AssetDrag.PreArmsCanDragOnMouseHover(
            isMouse: false, isSelectMode: false, isSelected: false, isFolderHeader: false, overlayOpen: false));
        Assert.True(AssetDrag.AllowsMosaicTouchScroll(itemContainerCanDrag: false));
        Assert.False(AssetDrag.AllowsMosaicTouchScroll(itemContainerCanDrag: true));
        Assert.True(AssetDrag.PreArmsCanDragOnMouseHover(
            isMouse: true, isSelectMode: false, isSelected: false, isFolderHeader: false, overlayOpen: false));
        Assert.True(AssetDrag.ArmsItemContainerCanDrag(
            isMouse: true, isSelectMode: false, isSelected: false, isFolderHeader: false, overlayOpen: false));
        Assert.True(AssetDrag.CanStart(
            isMouse: true, isSelectMode: false, isSelected: false, isFolderHeader: false, overlayOpen: false));
        Assert.False(AssetDrag.ArmsItemContainerCanDrag(
            isMouse: true, isSelectMode: false, isSelected: false, isFolderHeader: true, overlayOpen: false));
        // ManipulationMode=None swallows ItemsView ScrollView pan; System chains it.
        Assert.Equal("System", AssetDrag.MosaicItemManipulationMode);
        Assert.True(AssetDrag.MosaicItemAllowsParentTouchScroll("System"));
        Assert.False(AssetDrag.MosaicItemAllowsParentTouchScroll("None"));
    }

    [Fact]
    public void Drag_ghost_cache_key_includes_thumb_version()
    {
        var a = AssetDrag.GhostCacheKey("id", 3, "hash-a");
        var b = AssetDrag.GhostCacheKey("id", 3, "hash-b");
        Assert.NotEqual(a, b);
        Assert.True(AssetDrag.TryGetCachedGhostKey(a, "id", 3, "hash-a"));
        Assert.False(AssetDrag.TryGetCachedGhostKey(a, "id", 2, "hash-a"));
    }

    [Theory]
    [InlineData(1, "")]
    [InlineData(2, "2 files")]
    [InlineData(5, "5 files")]
    public void MultiBadge_single_vs_multi(int count, string expected) =>
        Assert.Equal(expected, AssetDrag.MultiBadge(count));

    [Fact]
    public void Premultiplied_alpha_scales_bgra_channels()
    {
        Assert.Equal(128, AssetDrag.PremultipliedChannel(255, 0.5));
        Span<byte> px = [100, 50, 200, 200];
        AssetDrag.ScalePremultipliedBgraAlpha(px, 0.5);
        Assert.Equal(50, px[0]);
        Assert.Equal(25, px[1]);
        Assert.Equal(100, px[2]);
        Assert.Equal(100, px[3]);
    }

    [Fact]
    public void Drag_preview_opacity_in_target_range()
    {
        Assert.InRange(AssetDrag.DragPreviewOpacity, 0.55, 0.60);
    }
}
