using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothZoomHudTests
{
    [Fact]
    public void RestOpacity_LightIsTwoPointsHigher()
    {
        Assert.Equal(0.20f, SmoothZoomHud.RestOpacity(isLightTheme: false));
        Assert.Equal(0.22f, SmoothZoomHud.RestOpacity(isLightTheme: true));
    }

    [Theory]
    [InlineData(1f, "100%")]
    [InlineData(2.4f, "240%")]
    [InlineData(32f, "3200%")]
    [InlineData(0.15f, "15%")]
    [InlineData(0.004f, "1%")] // sub-1% rounds up to glanceable 1%
    [InlineData(64f, "3200%")] // clamp at MaxZoom 32×
    public void FormatPercent_MatchesSpecReadouts(float zoom, string expected)
    {
        Assert.Equal(expected, SmoothZoomHud.FormatPercent(zoom));
    }

    [Fact]
    public void AnnounceText_SaysZoomNPercent()
    {
        Assert.Equal("Zoom 240 percent", SmoothZoomHud.AnnounceText(2.4f));
    }

    [Fact]
    public void IsAtFit_And_Actual()
    {
        Assert.True(SmoothZoomHud.IsAtFit(0.2f, fitZoom: 0.2f));
        Assert.False(SmoothZoomHud.IsAtFit(1f, fitZoom: 0.2f));
        Assert.True(SmoothZoomHud.IsAtActual(1f));
        Assert.False(SmoothZoomHud.IsAtActual(2f));
    }

    [Fact]
    public void ShouldAnnounce_OnGestureEndAndThresholdCrossings()
    {
        Assert.True(SmoothZoomHud.ShouldAnnounce(2.3f, 2.4f, gestureEnded: true));
        Assert.False(SmoothZoomHud.ShouldAnnounce(2.4f, 2.4f, gestureEnded: true));
        Assert.True(SmoothZoomHud.ShouldAnnounce(0.9f, 1.1f, gestureEnded: false)); // 100%
        Assert.True(SmoothZoomHud.ShouldAnnounce(7.5f, 8.5f, gestureEnded: false)); // 8×
        Assert.True(SmoothZoomHud.ShouldAnnounce(31f, 32f, gestureEnded: false)); // 32×
        Assert.True(SmoothZoomHud.ShouldAnnounce(0.3f, 0.1f, fitZoom: 0.2f, gestureEnded: false));
        Assert.False(SmoothZoomHud.ShouldAnnounce(2.4f, 2.4f, fitZoom: 0.2f, gestureEnded: false));
    }

    [Fact]
    public void DrawnGridOpacity_OnlyFrom8xWhenArmed()
    {
        Assert.Equal(0f, SmoothZoomHud.DrawnGridOpacity(armed: false, zoom: 32f));
        Assert.Equal(0f, SmoothZoomHud.DrawnGridOpacity(armed: true, zoom: 4f));
        // Ramp endpoints as literals (8× → 0, 10× → 1).
        Assert.Equal(0f, SmoothZoomHud.DrawnGridOpacity(armed: true, zoom: 8f), precision: 3);
        Assert.Equal(0.4f, SmoothZoomHud.DrawnGridOpacity(armed: true, zoom: 8.8f), precision: 2);
        Assert.Equal(1f, SmoothZoomHud.DrawnGridOpacity(armed: true, zoom: 10f));
        Assert.Equal(1f, SmoothZoomHud.DrawnGridOpacity(armed: true, zoom: 32f));
    }

    [Fact]
    public void PackGridOpacity_IsToggleOnly()
    {
        Assert.Equal(0f, SmoothZoomHud.PackGridOpacity(armed: false));
        Assert.Equal(1f, SmoothZoomHud.PackGridOpacity(armed: true));
    }

    [Fact]
    public void GridTooltip_Mentions8xWhenDimmed()
    {
        Assert.Contains("8×", SmoothZoomHud.GridTooltip(4f), StringComparison.Ordinal);
        Assert.Equal("Pixel grid (G)", SmoothZoomHud.GridTooltip(8f));
        Assert.True(SmoothZoomHud.IsGridIconDimmed(4f));
        Assert.False(SmoothZoomHud.IsGridIconDimmed(8f));
    }

    [Fact]
    public void Shortcuts_FitActualGridZoom()
    {
        // Digit / numpad / Oem key codes as literals (not self-referential constants).
        Assert.True(SmoothZoomHud.RequestsFit(48));   // VK_0
        Assert.True(SmoothZoomHud.RequestsFit(96));   // VK_NUMPAD0
        Assert.True(SmoothZoomHud.RequestsActual(49)); // VK_1
        Assert.True(SmoothZoomHud.RequestsActual(97)); // VK_NUMPAD1
        Assert.True(SmoothZoomHud.TogglesGrid(controlDown: false, 71)); // VK_G
        Assert.False(SmoothZoomHud.TogglesGrid(controlDown: true, 71));
        Assert.True(SmoothZoomHud.ZoomsIn(107));  // VK_ADD
        Assert.True(SmoothZoomHud.ZoomsIn(187));  // VK_OEM_PLUS
        Assert.True(SmoothZoomHud.ZoomsOut(109)); // VK_SUBTRACT
        Assert.True(SmoothZoomHud.ZoomsOut(189)); // VK_OEM_MINUS
        Assert.False(SmoothZoomHud.ZoomsIn(189));
        Assert.False(SmoothZoomHud.ZoomsOut(187));
    }

    [Fact]
    public void Fade_ActivityHoldsThenRestsNeverZero()
    {
        var fade = new SmoothZoomHudFade();
        fade.SetTheme(isLightTheme: false);
        fade.NotifyActivity();
        // Appear ~80 ms
        for (var i = 0; i < 6; i++)
        {
            fade.Tick(0.016f);
        }

        Assert.Equal(1f, fade.Opacity, precision: 2);

        // Hold 700 ms
        for (var i = 0; i < 50; i++)
        {
            fade.Tick(0.016f);
        }

        Assert.True(fade.Opacity <= 1f);
        // Finish fade 250 ms
        for (var i = 0; i < 30; i++)
        {
            fade.Tick(0.016f);
        }

        Assert.Equal(SmoothZoomHud.FadeOpacityDark, fade.Opacity, precision: 2);
        Assert.True(fade.Opacity > 0f);
    }

    [Fact]
    public void Fade_HoverRestoresFullOpacity()
    {
        var fade = new SmoothZoomHudFade();
        fade.SetTheme(isLightTheme: true);
        fade.NotifyActivity();
        for (var i = 0; i < 80; i++)
        {
            fade.Tick(0.016f);
        }

        Assert.Equal(SmoothZoomHud.FadeOpacityLight, fade.Opacity, precision: 2);
        fade.SetPointerOrFocus(true);
        Assert.Equal(1f, fade.Opacity);
        fade.SetPointerOrFocus(false);
        fade.Tick(0.016f);
        Assert.Equal(1f, fade.Opacity, precision: 2); // restart hold
    }

    [Fact]
    public void PackViewCb_WritesGridOpacityAndBands()
    {
        var dest = new float[32];
        var m = SmoothViewport.Affine2x3.FromZoomPan(1f, 0f, 0f);
        SmoothViewport.PackViewCb(dest, m, 100, 50, zoom: 8f, gridOpacity: 1f);
        Assert.Equal(1f, dest[24]);
        // Contract literals from HLSL / smooth_image_cb.h (8 → 10), not the named constants.
        Assert.Equal(8f, dest[25]);
        Assert.Equal(10f, dest[26]);
    }
}
