using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GalleryOverlayArrowKeysTests
{
    [Theory]
    [InlineData(37, true)]
    [InlineData(39, true)]
    [InlineData(38, false)]
    public void IsHorizontalNavKey(int key, bool expected) =>
        Assert.Equal(expected, GalleryOverlayArrowKeys.IsHorizontalNavKey(key));

    [Fact]
    public void Review_mode_blocks_without_navigation()
    {
        var action = GalleryOverlayArrowKeys.ClassifyHorizontalNav(
            39,
            isReviewMode: true,
            ViewerFocusZone.Image,
            focusIsTextInput: false,
            focusIsGifSlider: false,
            volumeControlOwnsFocus: false);
        Assert.Equal(GalleryOverlayArrowKeys.HorizontalNavAction.BlockInReview, action);
    }

    [Fact]
    public void Image_zone_navigates_previous_and_next()
    {
        Assert.Equal(
            GalleryOverlayArrowKeys.HorizontalNavAction.GoPrevious,
            GalleryOverlayArrowKeys.ClassifyHorizontalNav(
                37,
                false,
                ViewerFocusZone.Image,
                false,
                false,
                false));
        Assert.Equal(
            GalleryOverlayArrowKeys.HorizontalNavAction.GoNext,
            GalleryOverlayArrowKeys.ClassifyHorizontalNav(
                39,
                false,
                ViewerFocusZone.Image,
                false,
                false,
                false));
    }

    [Fact]
    public void Details_zone_does_not_navigate()
    {
        var action = GalleryOverlayArrowKeys.ClassifyHorizontalNav(
            39,
            false,
            ViewerFocusZone.Details,
            false,
            false,
            false);
        Assert.Equal(GalleryOverlayArrowKeys.HorizontalNavAction.None, action);
    }

    [Fact]
    public void Gif_slider_and_volume_leave_arrows_for_child_controls()
    {
        Assert.Equal(
            GalleryOverlayArrowKeys.HorizontalNavAction.None,
            GalleryOverlayArrowKeys.ClassifyHorizontalNav(
                37,
                false,
                ViewerFocusZone.Image,
                false,
                focusIsGifSlider: true,
                false));
        Assert.Equal(
            GalleryOverlayArrowKeys.HorizontalNavAction.None,
            GalleryOverlayArrowKeys.ClassifyHorizontalNav(
                39,
                false,
                ViewerFocusZone.Image,
                false,
                false,
                volumeControlOwnsFocus: true));
    }

    [Fact]
    public void Library_root_routes_only_while_overlay_open() =>
        Assert.True(GalleryOverlayArrowKeys.ShouldRouteFromLibraryRoot(overlayOpen: true));
}