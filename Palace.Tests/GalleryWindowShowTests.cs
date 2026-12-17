using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class GalleryWindowShowTests
{
    private static readonly GalleryWindowShow.Item ModelA = new("a", "hero.fbx");
    private static readonly GalleryWindowShow.Item ModelB = new("b", "prop.fbx");
    private static readonly GalleryWindowShow.Item Still = new("still", "photo.jpg");

    [Fact]
    public void LoadModelB_IntoAWindowShowingModelA_UpdatesTitlePositionAndCurrentItem()
    {
        var window = Showing(ModelA, ModelA, ModelB);

        var loaded = GalleryWindowShow.LoadFromLibrary(window, [ModelA, ModelB], ModelB.Id);

        Assert.Equal(GalleryWindowShow.Plan.Retarget, GalleryWindowShow.PlanLoad([ModelA, ModelB], ModelB.Id));
        Assert.Equal(ModelB.Id, loaded.CurrentId);
        Assert.Equal("prop.fbx", loaded.Title);
        Assert.Equal("2 / 2", loaded.PositionLabel);
        Assert.False(loaded.BindingsUpdated);
        Assert.False(loaded.PreviousViewModelReleased);
    }

    [Fact]
    public void LoadModelB_WhenTheWindowListDoesNotContainIt_RebuildsFromTheLibrarySnapshot()
    {
        var window = Showing(ModelA, ModelA, Still);

        var loaded = GalleryWindowShow.LoadFromLibrary(window, [ModelB, Still], ModelB.Id);

        Assert.Equal(GalleryWindowShow.Plan.Rebuild, GalleryWindowShow.PlanLoad(window.Items, ModelB.Id));
        Assert.Equal(ModelB.Id, loaded.CurrentId);
        Assert.Equal("prop.fbx", loaded.Title);
        Assert.Equal("1 / 2", loaded.PositionLabel);
        Assert.True(loaded.BindingsUpdated);
        Assert.True(loaded.PreviousViewModelReleased);
        Assert.Equal([ModelB.Id, Still.Id], loaded.Items.Select(item => item.Id));
    }

    [Fact]
    public void Reuse_TakesAMeshWindowAndLeavesAStillWindowAlone()
    {
        Assert.Equal(-1, GalleryWindowShow.IndexOfReusableMeshWindow([false]));
        Assert.Equal(-1, GalleryWindowShow.IndexOfReusableMeshWindow([]));
        Assert.Equal(1, GalleryWindowShow.IndexOfReusableMeshWindow([false, true]));
        Assert.Equal(0, GalleryWindowShow.IndexOfReusableMeshWindow([true, false]));
        Assert.False(GalleryWindowShow.CanReuseWindow(windowShowsMesh: false));
        Assert.True(GalleryWindowShow.CanReuseWindow(windowShowsMesh: true));
    }

    private static GalleryWindowShow.Chrome Showing(GalleryWindowShow.Item current, params GalleryWindowShow.Item[] items)
    {
        var chrome = new GalleryWindowShow.Chrome
        {
            Items = items,
            CurrentId = current.Id
        };
        GalleryWindowShow.Apply(chrome);
        return chrome;
    }
}
