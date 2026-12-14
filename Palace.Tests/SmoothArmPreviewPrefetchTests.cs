using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothArmPreviewPrefetchTests
{
    [Fact]
    public void Indices_PreferPagingDirection_ThenTheOtherSide()
    {
        Assert.Equal(new[] { 5, 6, 7, 3, 2, 1 }, SmoothArmPreviewPrefetch.Indices(4, 10, 1));
        Assert.Equal(new[] { 3, 2, 1, 5, 6, 7 }, SmoothArmPreviewPrefetch.Indices(4, 10, -1));
        Assert.Equal(new[] { 1, 2, 3 }, SmoothArmPreviewPrefetch.Indices(0, 10, 1));
        Assert.Equal(new[] { 8, 7, 6 }, SmoothArmPreviewPrefetch.Indices(9, 10, -1));
    }

    [Fact]
    public void Indices_SkipNonNavigableItems()
    {
        // 0 header, 1 image, 2 orphan, 3 image, 4 image, 5 header, 6 image, 7 image, 8 image
        bool Navigable(int i) => i is not (0 or 2 or 5);
        Assert.Equal(
            new[] { 3, 4, 6 },
            SmoothArmPreviewPrefetch.Indices(1, 9, 1, Navigable));
        Assert.DoesNotContain(0, SmoothArmPreviewPrefetch.Indices(1, 9, 1, Navigable));
        Assert.DoesNotContain(2, SmoothArmPreviewPrefetch.Indices(1, 9, 1, Navigable));
        Assert.DoesNotContain(5, SmoothArmPreviewPrefetch.Indices(1, 9, 1, Navigable));
    }

    [Fact]
    public void Evict_ByteBound_DropsFarthestUntilUnder32Mb()
    {
        var half = (SmoothArmPreviewPrefetch.MaxBytes / 2) + 1;
        var dropped = SmoothArmPreviewPrefetch.Evict(
            new (string Key, int Index, int Bytes)[]
            {
                ("near", 4, half),
                ("mid", 5, half),
                ("far", 6, half),
            },
            current: 4);
        Assert.Contains("far", dropped);
        Assert.DoesNotContain("near", dropped);
    }

    [Fact]
    public void Evict_DropsOutsideWindow_ThenFarthestWhenOverBound()
    {
        var entries = new (string Key, int Index, int Bytes)[]
        {
            ("near", 4, 100),
            ("edge", 7, 100),
            ("far", 9, 100),
            ("alsoFar", 0, 100),
        };

        var dropped = SmoothArmPreviewPrefetch.Evict(entries, current: 4, maxCount: 16, maxBytes: 10_000);
        Assert.Contains("far", dropped);
        Assert.Contains("alsoFar", dropped);
        Assert.DoesNotContain("near", dropped);
        Assert.DoesNotContain("edge", dropped);

        var tight = SmoothArmPreviewPrefetch.Evict(
            new (string Key, int Index, int Bytes)[]
            {
                ("a", 4, 100),
                ("b", 5, 100),
                ("c", 6, 100),
            },
            current: 4,
            maxCount: 2,
            maxBytes: 10_000);
        Assert.Equal(new[] { "c" }, tight);
    }
}
