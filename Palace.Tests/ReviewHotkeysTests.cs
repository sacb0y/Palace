using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class ReviewHotkeysTests
{
    [Fact]
    public void FromKey_Z_X_C()
    {
        Assert.Equal(TouchGestures.SwipeAction.Reject, ReviewHotkeys.FromKey(ReviewHotkeys.KeyLetterZ));
        Assert.Equal(TouchGestures.SwipeAction.Skip, ReviewHotkeys.FromKey(ReviewHotkeys.KeyLetterX));
        Assert.Equal(TouchGestures.SwipeAction.Keep, ReviewHotkeys.FromKey(ReviewHotkeys.KeyLetterC));
        Assert.Equal(TouchGestures.SwipeAction.None, ReviewHotkeys.FromKey(ReviewHotkeys.KeyLetterZ, controlDown: true));
        Assert.Equal(TouchGestures.SwipeAction.None, ReviewHotkeys.FromKey(ReviewHotkeys.KeyLetterX, controlDown: true));
        Assert.Equal(TouchGestures.SwipeAction.None, ReviewHotkeys.FromKey(ReviewHotkeys.KeyLetterC, controlDown: true));
        Assert.Equal(TouchGestures.SwipeAction.None, ReviewHotkeys.FromKey(65));
        Assert.Equal(TouchGestures.SwipeAction.None, ReviewHotkeys.FromKey(75)); // old Keep K
        Assert.Equal(TouchGestures.SwipeAction.None, ReviewHotkeys.FromKey(83)); // old Skip S
        Assert.True(ReviewHotkeys.IsDecisionKey(ReviewHotkeys.KeyLetterX));
        Assert.False(ReviewHotkeys.IsDecisionKey(ReviewHotkeys.KeyLetterX, controlDown: true));
        Assert.True(ReviewHotkeys.IsUndoChord(controlDown: true, ReviewHotkeys.KeyLetterZ));
        Assert.False(ReviewHotkeys.IsUndoChord(controlDown: false, ReviewHotkeys.KeyLetterZ));
    }

    [Fact]
    public void PlainDecisionKeys_DoNotStealViewerChords()
    {
        Assert.False(GalleryScale.TogglesImageInfo(controlDown: false, ReviewHotkeys.KeyLetterZ));
        Assert.False(GalleryScale.TogglesDetails(controlDown: false, altDown: false, ReviewHotkeys.KeyLetterX));
        Assert.False(GalleryScale.TogglesHeatmap(controlDown: false, ReviewHotkeys.KeyLetterC));
        Assert.Null(GalleryScale.FromKeyCode(ReviewHotkeys.KeyLetterZ));
        Assert.Null(GalleryScale.FromKeyCode(ReviewHotkeys.KeyLetterX));
        Assert.Null(GalleryScale.FromKeyCode(ReviewHotkeys.KeyLetterC));
    }
}
