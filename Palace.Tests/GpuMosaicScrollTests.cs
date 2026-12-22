using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GpuMosaicScrollTests
{
    [Fact]
    public void Mouse_notch_step_matches_lines_times_line_height()
    {
        Assert.Equal(48, GpuMosaicScroll.MouseNotchStepDip(wheelScrollLines: 3, viewportHeight: 600));
        Assert.Equal(16, GpuMosaicScroll.MouseNotchStepDip(wheelScrollLines: 1, viewportHeight: 600));
        Assert.Equal(400, GpuMosaicScroll.MouseNotchStepDip(wheelScrollLines: -1, viewportHeight: 400));
        Assert.Equal(0, GpuMosaicScroll.MouseNotchStepDip(wheelScrollLines: 0, viewportHeight: 600));
        Assert.Equal(0, GpuMosaicScroll.MouseNotchOffsetDelta(120, wheelScrollLines: 0, viewportHeight: 600));
        Assert.Equal(3, GpuMosaicScroll.WheelScrollLinesWhenSpiUnavailable);
    }

    [Fact]
    public void Touchpad_scroll_uses_touchpad_device_not_touch()
    {
        Assert.True(GpuMosaicScroll.IsTouchpadScroll(GpuMosaicWheelDevice.Touchpad, mouseWheelDelta: 120));
        Assert.False(GpuMosaicScroll.IsTouchpadScroll(GpuMosaicWheelDevice.Touch, mouseWheelDelta: 53));
        Assert.True(GpuMosaicScroll.IsTouchpadScroll(GpuMosaicWheelDevice.Mouse, mouseWheelDelta: 53));
        Assert.False(GpuMosaicScroll.IsTouchpadScroll(GpuMosaicWheelDevice.Mouse, mouseWheelDelta: 120));
    }

    [Fact]
    public void Touchpad_delta_detects_non_wheel_units()
    {
        Assert.False(GpuMosaicScroll.IsTouchpadWheelDelta(0));
        Assert.False(GpuMosaicScroll.IsTouchpadWheelDelta(120));
        Assert.False(GpuMosaicScroll.IsTouchpadWheelDelta(-240));
        Assert.True(GpuMosaicScroll.IsTouchpadWheelDelta(53));
        Assert.True(GpuMosaicScroll.IsTouchpadWheelDelta(-37));
    }

    [Fact]
    public void Wheel_animation_matches_ease_out_cubic_at_50_and_100_ms()
    {
        const double from = 100;
        const double to = 148;
        var span = to - from;

        var expected50 = from + span * GpuMosaicPlaceholder.EaseOutCubic(50 / (double)GpuMosaicScroll.WheelAnimationMs);
        var expected100 = from + span * GpuMosaicPlaceholder.EaseOutCubic(100 / (double)GpuMosaicScroll.WheelAnimationMs);

        Assert.Equal(expected50, GpuMosaicScroll.AnimatedOffset(from, to, elapsedMs: 50, animationsEnabled: true), 6);
        Assert.Equal(expected100, GpuMosaicScroll.AnimatedOffset(from, to, elapsedMs: 100, animationsEnabled: true), 6);
        Assert.Equal(to, GpuMosaicScroll.AnimatedOffset(from, to, elapsedMs: 199, animationsEnabled: true), 3);
        Assert.Equal(to, GpuMosaicScroll.AnimatedOffset(from, to, elapsedMs: 50, animationsEnabled: false));
    }

    [Fact]
    public void Chained_notch_target_clamps_to_extent()
    {
        var step = GpuMosaicScroll.MouseNotchOffsetDelta(120, wheelScrollLines: 3, viewportHeight: 300);
        Assert.Equal(-48, step, 3);

        var offset = GpuMosaicScroll.ClampOffset(20 + step, viewportHeight: 300, extentHeight: 500);
        Assert.Equal(0, offset);

        var max = GpuMosaicScroll.ClampOffset(900, viewportHeight: 300, extentHeight: 500);
        Assert.Equal(200, max, 3);
    }

    [Fact]
    public void Overlay_scrollbar_mouse_hide_delay_matches_items_view_host()
    {
        Assert.Equal(900, GpuMosaicOverlayScrollBarIndicator.MouseHideDelayMs);
    }

    [Fact]
    public void Overlay_scroll_rail_matches_viewport_gutter_width()
    {
        const double width = 800;
        const double rail = MosaicLayoutWidth.ViewportGutterDip;
        Assert.False(GpuMosaicOverlayScrollBarIndicator.IsPointerInOverlayScrollRail(width - rail - 1, width));
        Assert.True(GpuMosaicOverlayScrollBarIndicator.IsPointerInOverlayScrollRail(width - rail, width));
        Assert.True(GpuMosaicOverlayScrollBarIndicator.IsPointerInOverlayScrollRail(width - 1, width));
    }

    [Fact]
    public void ScrGpuMosaic_starts_with_none_indicator_for_overlay_fade()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "Pages", "LibraryPage.xaml"));
        var idx = xaml.IndexOf("x:Name=\"ScrGpuMosaic\"", StringComparison.Ordinal);
        Assert.True(idx >= 0);
        var slice = xaml.AsSpan(idx, Math.Min(400, xaml.Length - idx)).ToString();
        Assert.Contains("IndicatorMode=\"None\"", slice, StringComparison.Ordinal);
    }

    [Fact]
    public void Scroll_bar_value_clamps_to_range()
    {
        Assert.Equal(5, GpuMosaicScroll.ScrollBarValue(5, minimum: 0, maximum: 200));
        Assert.Equal(200, GpuMosaicScroll.ScrollBarValue(500, minimum: 0, maximum: 200));
        Assert.Equal(0, GpuMosaicScroll.ScrollBarValue(-3, minimum: 0, maximum: 200));
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Palace.csproj")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName
            ?? throw new DirectoryNotFoundException("Palace.csproj not found above the test output");
    }
}