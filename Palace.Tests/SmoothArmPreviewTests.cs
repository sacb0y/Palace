using Palace.Helpers;
using Palace.Models;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothArmPreviewTests
{
    [Fact]
    public void PreviewTransform_MapsFullResZoomIntoPreviewTexels()
    {
        // 3072×2048 full-res, 384×256 preview → 8× texel cover. zoom 2.4 (240%).
        var (sx, sy, tx, ty) = SmoothArmPreview.PreviewTransform(
            zoom: 2.4f,
            tx: 120f,
            ty: 40f,
            dpiScaleX: 1f,
            dpiScaleY: 1f,
            fullResWidth: 3072,
            fullResHeight: 2048,
            previewWidth: 384,
            previewHeight: 256);

        Assert.Equal(2.4f * 8f, sx, 3);
        Assert.Equal(2.4f * 8f, sy, 3);
        Assert.Equal(120f, tx, 3);
        Assert.Equal(40f, ty, 3);
    }

    [Fact]
    public void PreviewTransform_DpiDividesDevicePanIntoDips()
    {
        var (_, _, tx, ty) = SmoothArmPreview.PreviewTransform(
            zoom: 1f,
            tx: 150f,
            ty: 75f,
            dpiScaleX: 1.5f,
            dpiScaleY: 1.5f,
            fullResWidth: 1000,
            fullResHeight: 800,
            previewWidth: 250,
            previewHeight: 200);

        Assert.Equal(100f, tx, 3);
        Assert.Equal(50f, ty, 3);
    }

    [Fact]
    public void Indicator_WaitsShowDelay_AndHonorsMinVisible()
    {
        Assert.False(SmoothArmPreview.ShouldRevealIndicator(399, smoothReady: false, failed: false));
        Assert.True(SmoothArmPreview.ShouldRevealIndicator(400, smoothReady: false, failed: false));
        Assert.False(SmoothArmPreview.ShouldRevealIndicator(800, smoothReady: true, failed: false));
        Assert.False(SmoothArmPreview.ShouldRevealIndicator(800, smoothReady: false, failed: true));

        Assert.False(SmoothArmPreview.MayStartCrossfade(indicatorShown: true, indicatorShownForMs: 50, smoothReady: true));
        Assert.True(SmoothArmPreview.MayStartCrossfade(indicatorShown: true, indicatorShownForMs: 400, smoothReady: true));
        Assert.True(SmoothArmPreview.MayStartCrossfade(indicatorShown: false, indicatorShownForMs: 0, smoothReady: true));
        Assert.False(SmoothArmPreview.MayStartCrossfade(indicatorShown: false, indicatorShownForMs: 0, smoothReady: false));
    }

    [Fact]
    public void Crossfade_IsInstantCutBudgetWhenAnimationsOff()
    {
        Assert.Equal(220, SmoothArmPreview.CrossfadeDurationMs(animationsEnabled: true));
        Assert.Equal(80, SmoothArmPreview.CrossfadeDurationMs(animationsEnabled: false));
    }

    [Fact]
    public void ToolbarPercent_OnlyWhilePreviewAndNotFit()
    {
        Assert.False(SmoothArmPreview.ShowToolbarZoomPercent(previewInteractive: true, zoom: 0.14f, fitZoom: 0.14f));
        Assert.True(SmoothArmPreview.ShowToolbarZoomPercent(previewInteractive: true, zoom: 2.4f, fitZoom: 0.14f));
        Assert.False(SmoothArmPreview.ShowToolbarZoomPercent(previewInteractive: false, zoom: 2.4f, fitZoom: 0.14f));
        Assert.Equal("240%", SmoothArmPreview.ToolbarZoomPercent(2.4f));
    }

    [Fact]
    public void Swap_KeepsPreviewViewWhenEstablished()
    {
        Assert.False(SmoothArmPreview.ShouldReapplyOpeningScale(previewViewEstablished: true));
        Assert.True(SmoothArmPreview.ShouldReapplyOpeningScale(previewViewEstablished: false));
        Assert.Equal(ImageScaling.Fill, SmoothArmPreview.OpeningScaling(ImageScaling.Fill));
    }
}
