using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Media;
using Palace.Models;

namespace Palace.Helpers;

/// <summary>x:Bind-friendly surface names (avoid enum literals in XAML helpers).</summary>
public static class GallerySurfaceBind
{
    public const string Still = nameof(GallerySurface.Still);
    public const string Video = nameof(GallerySurface.Video);
    public const string Mesh = nameof(GallerySurface.Mesh);
}

public static class BindHelpers
{
    public static Visibility BoolToVisibility(bool value) =>
        value ? Visibility.Visible : Visibility.Collapsed;

    public static Visibility InvertBoolToVisibility(bool value) =>
        value ? Visibility.Collapsed : Visibility.Visible;

    /// <summary>Viewer surface switch (Still / Video / Mesh) for ViewerSurfaceHost.</summary>
    public static Visibility SurfaceToVisibility(GallerySurface current, string want) =>
        string.Equals(current.ToString(), want, StringComparison.OrdinalIgnoreCase)
            ? Visibility.Visible
            : Visibility.Collapsed;

    /// <summary>Null-safe thumb for multi-select fan slots (avoids x:Bind NRE on null AssetItem).</summary>
    public static ImageSource? AssetThumb(AssetItem? item) => item?.ThumbImage;

    /// <summary>Broken Custom tiles dim to 55% (avoid x:Bind bool-literal helpers).</summary>
    public static double BrokenTileOpacity(bool isBroken) => isBroken ? 0.55 : 1.0;

    public static bool Not(bool value) => !value;

    public static bool IsFolderSort(FolderTreeSort current, string value) => current.ToString() == value;

    public static bool IsMosaicField(MosaicSort current, string field) =>
        MosaicSortOrder.FieldOf(current).ToString() == field;

    // WinUI XamlCompiler (WASDK WinUI 2.3.x) can throw opaque WMC9999 when x:Bind
    // passes bool literals (true/false or x:True/x:False) into a helper. Keep these
    // unary — do not add a (MosaicSort, bool) overload for RadioMenuFlyoutItem.IsChecked.
    public static bool IsMosaicDescending(MosaicSort current) =>
        MosaicSortOrder.IsDescending(current);

    public static bool IsMosaicAscending(MosaicSort current) =>
        !MosaicSortOrder.IsDescending(current);

    /// <summary>AccentButtonStyle when <paramref name="accent"/>; otherwise null (default button).</summary>
    public static Style? AccentButtonWhen(bool accent) =>
        accent
        && Application.Current?.Resources.TryGetValue("AccentButtonStyle", out var style) == true
            ? style as Style
            : null;

    public static Brush ChannelDropdownBackground(bool accent) =>
        accent
            ? new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, 0x4C, 0xC2, 0xFF))
            : (Application.Current?.Resources.TryGetValue("ControlFillColorDefaultBrush", out var fill) == true
                ? fill as Brush
                : null)
              ?? new SolidColorBrush(Windows.UI.Color.FromArgb(0x00, 0, 0, 0));

    public static Brush ChannelDropdownBorderBrush(bool accent) =>
        accent
            ? new SolidColorBrush(Windows.UI.Color.FromArgb(0xFF, 0x4C, 0xC2, 0xFF))
            : (Application.Current?.Resources.TryGetValue("ControlStrokeColorDefaultBrush", out var stroke) == true
                ? stroke as Brush
                : null)
              ?? new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, 0xFF, 0xFF, 0xFF));

    public static string OrDash(string? value) =>
        string.IsNullOrWhiteSpace(value) ? "—" : value;

    /// <summary>
    /// ToolTipService paints a dark empty square for "" — return null so there is no tip.
    /// Forwards to the WinUI-free helper tested in <c>Palace.Tests</c>.
    /// </summary>
    public static object? ToolTipOrNull(string? text) =>
        RecentCustomBackgrounds.ToolTipOrNull(text);

    public static Visibility StringToVisibility(string? value) =>
        string.IsNullOrWhiteSpace(value) ? Visibility.Collapsed : Visibility.Visible;

    public static Visibility CountToVisibility(int count) =>
        count > 0 ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>Accent outline thickness for selected tag-board rows (no face "On" label).</summary>
    public static Thickness SelectedBorder(bool selected) =>
        selected ? new Thickness(2) : new Thickness(0);

    /// <summary>t8-01 Library tag-row fill: soft accent when the filter is selected.</summary>
    public static Brush FilterRowBackground(bool selected)
    {
        if (selected
            && Application.Current?.Resources.TryGetValue("AccentFillColorDefaultBrush", out var accent) == true
            && accent is SolidColorBrush solid)
        {
            var c = solid.Color;
            return new SolidColorBrush(Windows.UI.Color.FromArgb(0x29, c.R, c.G, c.B));
        }

        return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    /// <summary>t8-01 check glyph visible only on a selected filter row.</summary>
    public static Visibility FilterRowCheckVisibility(bool selected) =>
        selected ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>dg-02: left accent bar when the group is selected or a valid drop target.</summary>
    public static Visibility TagGroupAccentVisibility(bool selected, bool dropValid) =>
        selected || dropValid ? Visibility.Visible : Visibility.Collapsed;

    /// <summary>
    /// dg-02/03 group row fill while dragging tags onto GROUPS.
    /// <paramref name="dropChromeRevision"/> is ignored for paint but keeps x:Bind
    /// listening so mid-drag flag flips re-evaluate the brush.
    /// </summary>
    public static Brush TagGroupDropBackground(
        bool selected,
        bool dropValid,
        bool dropRefuse,
        int dropChromeRevision = 0)
    {
        _ = dropChromeRevision;
        if (dropValid)
        {
            return FilterRowBackground(true);
        }

        if (dropRefuse)
        {
            return new SolidColorBrush(Windows.UI.Color.FromArgb(0x33, 0xFF, 0x99, 0xA4));
        }

        return FilterRowBackground(selected);
    }

    public static Brush TagGroupDropBorder(
        bool dropValid,
        bool dropRefuse,
        int dropChromeRevision = 0)
    {
        _ = dropChromeRevision;
        if (dropValid
            && Application.Current?.Resources.TryGetValue("AccentFillColorDefaultBrush", out var accent) == true
            && accent is Brush accentBrush)
        {
            return accentBrush;
        }

        if (dropRefuse)
        {
            return new SolidColorBrush(Windows.UI.Color.FromArgb(0xCC, 0xFF, 0x99, 0xA4));
        }

        return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    public static Thickness TagGroupDropThickness(
        bool dropValid,
        bool dropRefuse,
        int dropChromeRevision = 0)
    {
        _ = dropChromeRevision;
        return dropValid || dropRefuse
            ? new Thickness(1, 1, 1, 1)
            : new Thickness(0, 0, 0, 0);
    }

    /// <summary>T2 assigned-chip fill: accent when selected for Remove from all.</summary>
    public static Brush AssignedChipBackground(bool selected)
    {
        var key = selected ? "AccentFillColorDefaultBrush" : "ControlFillColorDefaultBrush";
        if (Application.Current?.Resources.TryGetValue(key, out var brush) == true
            && brush is Brush theme)
        {
            return theme;
        }

        return new SolidColorBrush(Microsoft.UI.Colors.Transparent);
    }

    /// <summary>T2 assigned-chip label: on-accent when selected.</summary>
    public static Brush AssignedChipForeground(bool selected)
    {
        var key = selected ? "TextOnAccentFillColorPrimaryBrush" : "TextFillColorPrimaryBrush";
        if (Application.Current?.Resources.TryGetValue(key, out var brush) == true
            && brush is Brush theme)
        {
            return theme;
        }

        return new SolidColorBrush(Microsoft.UI.Colors.White);
    }

    /// <summary>
    /// Next-plate margin: left-docked Details never steals the right inset.
    /// </summary>
    public static Thickness GalleryNextMargin(bool showDetails, bool bottomSheet, double panelWidth)
    {
        var like = ViewerDetailsLayout.NextMargin(showDetails, bottomSheet, panelWidth);
        return new Thickness(like.Left, like.Top, like.Right, like.Bottom);
    }

    /// <summary>
    /// Prev-plate margin: slides right of the left-docked Details card when open.
    /// </summary>
    public static Thickness GalleryPrevMargin(bool showDetails, bool bottomSheet, double panelWidth)
    {
        var like = ViewerDetailsLayout.PrevMargin(showDetails, bottomSheet, panelWidth);
        return new Thickness(like.Left, like.Top, like.Right, like.Bottom);
    }

    public static string DetailsLandmarkName(string? fileName) =>
        ViewerDetailsLayout.LandmarkName(fileName);

    public static Stretch ImageStretch(ImageScaling scaling) =>
        scaling switch
        {
            // Actual sizes the Image to pixels/raster DIPs; Uniform scales
            // the bitmap into that box. None would paint PixelWidth DIPs and
            // clip at >100% DPI.
            ImageScaling.Actual => Stretch.Uniform,
            ImageScaling.Fill => Stretch.UniformToFill,
            _ => Stretch.Uniform
        };

    /// <summary>Clamped portraits crop top-weighted; others stay centered.</summary>
    public static VerticalAlignment MosaicTileVerticalAlignment(bool isFolderHeader, double aspectRatio) =>
        GalleryMedia.UsesTopWeightedCrop(isFolderHeader, aspectRatio)
            ? VerticalAlignment.Top
            : VerticalAlignment.Center;
}
