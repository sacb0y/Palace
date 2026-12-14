using System.Runtime.InteropServices;
using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ShellPresetSwatchLifeTests
{
    [Theory]
    [InlineData(true, true)]
    [InlineData(false, false)]
    public void ShouldRebuild_OnlyWhenPageLive(bool pageLive, bool expected) =>
        Assert.Equal(expected, ShellPresetSwatchLife.ShouldRebuild(pageLive));

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void ShouldApplyImageFailed_RequiresLivePageAndCurrentSwatch(
        bool pageLive,
        bool swatchStillCurrent,
        bool expected) =>
        Assert.Equal(
            expected,
            ShellPresetSwatchLife.ShouldApplyImageFailed(pageLive, swatchStillCurrent));
}

public sealed class WinrtClosedObjectTests
{
    [Fact]
    public void Matches_ClosedWindowComException()
    {
        var ex = new COMException("The window is already closed.", WinrtClosedObject.HResult);
        Assert.True(WinrtClosedObject.Matches(ex));
        Assert.True(WinrtClosedObject.Matches(new InvalidOperationException("wrap", ex)));
    }

    [Fact]
    public void Matches_IgnoresOtherFailures()
    {
        Assert.False(WinrtClosedObject.Matches(null));
        Assert.False(WinrtClosedObject.Matches(new InvalidOperationException("other")));
        Assert.False(WinrtClosedObject.Matches(new COMException("other", unchecked((int)0x80004005))));
    }
}
