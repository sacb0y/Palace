using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class LibraryMeshCardTests
{
    [Fact]
    public void Label_SwitchesWhenTheOpenWindowAlreadyShowsThisModel()
    {
        Assert.Equal("Open in window", LibraryMeshCard.Label(windowShowsThisModel: false));
        Assert.Equal("Switch to window", LibraryMeshCard.Label(windowShowsThisModel: true));
        Assert.Equal("Open in window (Enter)", LibraryMeshCard.Tooltip(false));
        Assert.Equal("Switch to window (Enter)", LibraryMeshCard.Tooltip(true));
    }

    [Fact]
    public void Enter_OpensOnlyWhenTheViewerHasFocusAndNothingElseOwnsTheKey()
    {
        Assert.False(LibraryMeshCard.ViewerEnterAlreadyBound);
        Assert.True(LibraryMeshCard.ShouldOpenFromKey(
            viewerHasFocus: true,
            textInputFocused: false,
            flyoutOpen: false,
            controlDown: false,
            keyCode: LibraryMeshCard.KeyEnter));
        Assert.False(LibraryMeshCard.ShouldOpenFromKey(true, textInputFocused: true, false, false, LibraryMeshCard.KeyEnter));
        Assert.False(LibraryMeshCard.ShouldOpenFromKey(true, false, flyoutOpen: true, false, LibraryMeshCard.KeyEnter));
        Assert.False(LibraryMeshCard.ShouldOpenFromKey(viewerHasFocus: false, false, false, false, LibraryMeshCard.KeyEnter));
        Assert.False(LibraryMeshCard.ShouldOpenFromKey(true, false, false, controlDown: true, LibraryMeshCard.KeyEnter));
        Assert.False(LibraryMeshCard.ShouldOpenFromKey(true, false, false, false, keyCode: 27));
    }

    [Fact]
    public void Reopen_BringsTheSameModelForwardAndLoadsADifferentModelIntoTheOpenWindow()
    {
        Assert.Equal(LibraryMeshCard.ReopenAction.OpenNew, LibraryMeshCard.ResolveReopen(false, false));
        Assert.Equal(LibraryMeshCard.ReopenAction.BringToFront, LibraryMeshCard.ResolveReopen(true, true));
        Assert.Equal(LibraryMeshCard.ReopenAction.LoadIntoWindow, LibraryMeshCard.ResolveReopen(true, false));
    }

    [Fact]
    public void DragPastTenPixels_CancelsTheButton()
    {
        Assert.False(LibraryMeshCard.CancelsButton(6, 8));
        Assert.True(LibraryMeshCard.CancelsButton(10.1, 0));
        Assert.True(LibraryMeshCard.CancelsButton(0, -11));
    }

    [Fact]
    public void CardWidth_StaysClearOfTheDiscsAndNarrowsBelowAbout420()
    {
        var discOuter = LibraryMeshCard.DiscMarginDip + LibraryMeshCard.DiscHitDip;
        Assert.Equal(320, LibraryMeshCard.WidthForViewer(800, discOuter, discOuter));
        var narrow = LibraryMeshCard.WidthForViewer(400, discOuter, discOuter);
        var narrowClear = LibraryMeshCard.SideClearanceDip(discOuter);
        Assert.Equal(400 - (narrowClear * 2), narrow);
        Assert.True(narrow <= 400 - 144);
        var tight = LibraryMeshCard.WidthForViewer(300, discOuter, discOuter);
        var clear = LibraryMeshCard.SideClearanceDip(discOuter);
        Assert.True(tight <= 300 - (clear * 2));
        Assert.True((300 - tight) / 2 >= discOuter + LibraryMeshCard.DiscClearanceDip);
    }

    [Fact]
    public void MetaLine_UsesExtensionAndCatalogSize()
    {
        Assert.Equal("FBX · 12.4 MB", LibraryMeshCard.MetaLine(@"C:\models\hero.fbx", (long)(12.4 * 1024 * 1024)));
        Assert.Equal("FBX", LibraryMeshCard.MetaLine("hero.fbx", null));
        Assert.Equal("", LibraryMeshCard.MetaLine("", null));
    }
}
