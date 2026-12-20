using Xunit;

namespace Palace.Tests;

/// <summary>Source-level Library asset drag ghost contracts (no WinUI).</summary>
public sealed class LibraryPageAssetDragGhostTests
{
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

    private static string AssetDragCs() =>
        File.ReadAllText(Path.Combine(RepoRoot(), "Pages", "LibraryPage.AssetDrag.cs"));

    [Fact]
    public void Drag_ghost_applies_uniform_opacity_on_premultiplied_pixels_not_element()
    {
        var cs = AssetDragCs();
        Assert.Contains("AssetDrag.ScalePremultipliedBgraAlpha(pixelBytes, AssetDrag.DragPreviewOpacity)", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("Opacity = AssetDrag.DragPreviewOpacity", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void Drag_ghost_loads_thumb_from_disk_when_ThumbImage_missing()
    {
        var cs = AssetDragCs();
        Assert.Contains("DecodePixelWidth = 120", cs, StringComparison.Ordinal);
        Assert.Contains("File.OpenRead(item.ThumbPath)", cs, StringComparison.Ordinal);
        Assert.Contains("if (source is null)", cs, StringComparison.Ordinal);
        Assert.Contains("return null;", cs, StringComparison.Ordinal);
    }
}