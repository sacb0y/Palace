using System.Runtime.InteropServices.WindowsRuntime;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Input;
using Microsoft.UI.Xaml.Media;
using Microsoft.UI.Xaml.Media.Imaging;
using Palace.Helpers;
using Palace.Models;
using Windows.ApplicationModel.DataTransfer;
using Windows.UI;
using Windows.Graphics.Imaging;
using Windows.Storage.Streams;

namespace Palace.Pages;

public sealed partial class LibraryPage
{
    private BitmapImage? _assetDragGhost;
    private string? _assetDragGhostKey;
    private int _assetDragGhostEpoch;

    private void ApplyAssetDragGhost(AssetItem item, DragStartingEventArgs args, int payloadCount)
    {
        var thumbVersion = AssetDrag.ThumbVersion(item.ContentHash, item.ThumbPath);
        if (_assetDragGhost is not null
            && AssetDrag.TryGetCachedGhostKey(_assetDragGhostKey, item.Id, payloadCount, thumbVersion))
        {
            args.DragUI.SetContentFromBitmapImage(_assetDragGhost);
        }
        else
        {
            PrefetchAssetDragGhost(item);
        }
    }

    private void PrefetchAssetDragGhost(AssetItem? item)
    {
        if (item is null || item.IsFolderHeader || string.IsNullOrEmpty(item.Id))
        {
            return;
        }

        if (!item.IsSelected && ViewModel.IsSelectMode)
        {
            return;
        }

        if (!item.IsSelected)
        {
            PrefetchAssetDragGhostForItem(item, payloadCount: 1);
            return;
        }

        var ids = ViewModel.DragAssetIds(item);
        PrefetchAssetDragGhostForItem(item, Math.Max(1, ids.Count));
    }

    private void PrefetchAssetDragGhostForItem(AssetItem item, int payloadCount)
    {
        var thumbVersion = AssetDrag.ThumbVersion(item.ContentHash, item.ThumbPath);
        var key = AssetDrag.GhostCacheKey(item.Id, payloadCount, thumbVersion);
        if (_assetDragGhost is not null
            && string.Equals(_assetDragGhostKey, key, StringComparison.Ordinal))
        {
            return;
        }

        var epoch = ++_assetDragGhostEpoch;
        _ = BuildAndCacheAssetDragGhostAsync(item, payloadCount, key, epoch);
    }

    private async Task BuildAndCacheAssetDragGhostAsync(
        AssetItem item,
        int payloadCount,
        string key,
        int epoch)
    {
        var bitmap = await TryBuildAssetDragGhostAsync(item, payloadCount);
        if (bitmap is null || epoch != _assetDragGhostEpoch)
        {
            return;
        }

        _assetDragGhost = bitmap;
        _assetDragGhostKey = key;
    }

    private async Task<BitmapImage?> TryBuildAssetDragGhostAsync(AssetItem item, int payloadCount)
    {
        UIElement? visual = null;
        try
        {
            const double thumbW = 120;
            const double thumbH = 90;
            ImageSource? source = item.ThumbImage;
            if (source is null
                && !string.IsNullOrEmpty(item.ThumbPath)
                && File.Exists(item.ThumbPath))
            {
                var thumbBitmap = new BitmapImage { DecodePixelWidth = 120 };
                using (var fileStream = File.OpenRead(item.ThumbPath))
                {
                    await thumbBitmap.SetSourceAsync(fileStream.AsRandomAccessStream());
                }

                source = thumbBitmap;
            }

            if (source is null)
            {
                return null;
            }

            var image = new Image
            {
                Width = thumbW,
                Height = thumbH,
                Stretch = Stretch.UniformToFill,
                Source = source
            };

            var tileBorder = new Border
            {
                Width = thumbW,
                Height = thumbH,
                CornerRadius = new CornerRadius(4),
                Background = ThemeBrush("ControlFillColorDefaultBrush", Color.FromArgb(0xCC, 0x2C, 0x2C, 0x2C)),
                BorderBrush = ThemeBrush("ControlStrokeColorDefaultBrush", Color.FromArgb(0x66, 0xFF, 0xFF, 0xFF)),
                BorderThickness = new Thickness(1),
                Child = image
            };

            visual = tileBorder;
            var badgeText = AssetDrag.MultiBadge(payloadCount);
            if (!string.IsNullOrEmpty(badgeText))
            {
                var grid = new Grid();
                grid.Children.Add(tileBorder);
                grid.Children.Add(new Border
                {
                    Background = ThemeBrush("AccentFillColorDefaultBrush", Color.FromArgb(0xFF, 0xED, 0x9F, 0xBC)),
                    CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(6, 2, 6, 2),
                    HorizontalAlignment = HorizontalAlignment.Right,
                    VerticalAlignment = VerticalAlignment.Top,
                    Margin = new Thickness(0, -8, -10, 0),
                    Child = new TextBlock
                    {
                        Text = badgeText,
                        FontSize = 10,
                        Foreground = ThemeBrush("TextOnAccentFillColorPrimaryBrush", Microsoft.UI.Colors.Black)
                    }
                });
                visual = grid;
            }

            CvsAssetDragGhostHost.Children.Clear();
            CvsAssetDragGhostHost.Children.Add(visual);
            visual.Measure(new Windows.Foundation.Size(double.PositiveInfinity, double.PositiveInfinity));
            var size = visual.DesiredSize;
            if (size.Width < 1 || size.Height < 1)
            {
                return null;
            }

            var pad = string.IsNullOrEmpty(badgeText) ? 0.0 : 14.0;
            var width = size.Width + pad;
            var height = size.Height + pad;
            visual.Arrange(new Windows.Foundation.Rect(pad * 0.5, pad * 0.5, size.Width, size.Height));
            CvsAssetDragGhostHost.Width = Math.Max(width, 1);
            CvsAssetDragGhostHost.Height = Math.Max(height, 1);

            var rtb = new RenderTargetBitmap();
            await rtb.RenderAsync(CvsAssetDragGhostHost);
            var pixels = await rtb.GetPixelsAsync();
            if (rtb.PixelWidth == 0 || rtb.PixelHeight == 0 || pixels.Length == 0)
            {
                return null;
            }

            var pixelBytes = new byte[pixels.Length];
            using (var reader = DataReader.FromBuffer(pixels))
            {
                reader.ReadBytes(pixelBytes);
            }

            AssetDrag.ScalePremultipliedBgraAlpha(pixelBytes, AssetDrag.DragPreviewOpacity);

            using var stream = new InMemoryRandomAccessStream();
            var encoder = await BitmapEncoder.CreateAsync(BitmapEncoder.PngEncoderId, stream);
            var dpi = (XamlRoot?.RasterizationScale ?? 1.0) * 96.0;
            encoder.SetPixelData(
                BitmapPixelFormat.Bgra8,
                BitmapAlphaMode.Premultiplied,
                (uint)rtb.PixelWidth,
                (uint)rtb.PixelHeight,
                dpi,
                dpi,
                pixelBytes);
            await encoder.FlushAsync();
            stream.Seek(0);

            var bitmap = new BitmapImage();
            await bitmap.SetSourceAsync(stream);
            return bitmap;
        }
        catch (Exception ex)
        {
            ErrorReporter.LogOnly("Asset drag ghost", ex);
            return null;
        }
        finally
        {
            CvsAssetDragGhostHost.Children.Clear();
            CvsAssetDragGhostHost.Width = 1;
            CvsAssetDragGhostHost.Height = 1;
        }
    }

    private static Brush ThemeBrush(string key, Color fallback)
    {
        if (Application.Current?.Resources.TryGetValue(key, out var value) == true
            && value is Brush brush)
        {
            return brush;
        }

        return new SolidColorBrush(fallback);
    }
}