using Palace.Helpers;
using Xunit;

namespace Palace.Tests;

public sealed class SmoothStillSessionPolicyTests
{
    [Fact]
    public void NeedsSessionRestart_WhenGalleryBoundAndSessionDead()
    {
        Assert.True(SmoothStillSessionPolicy.NeedsSessionRestart(galleryBound: true, sessionLive: false));
        Assert.False(SmoothStillSessionPolicy.NeedsSessionRestart(galleryBound: true, sessionLive: true));
        Assert.False(SmoothStillSessionPolicy.NeedsSessionRestart(galleryBound: false, sessionLive: false));
        Assert.False(SmoothStillSessionPolicy.NeedsSessionRestart(galleryBound: false, sessionLive: true));
    }

    [Fact]
    public void SmoothStillSurface_Loaded_RestartsBoundSession()
    {
        // Source contract: Loaded must call RestartBoundSessionIfNeeded (Wimbly R5
        // persisted Smooth ON first-open / Unloaded→Loaded).
        var root = RepoRoot();
        var cs = File.ReadAllText(Path.Combine(root, "Controls", "SmoothStillSurface.xaml.cs"));
        Assert.Contains("RestartBoundSessionIfNeeded()", cs, StringComparison.Ordinal);
        Assert.Contains("SmoothStillSessionPolicy.NeedsSessionRestart", cs, StringComparison.Ordinal);
        var loaded = cs.IndexOf("private void SmoothStillSurface_Loaded", StringComparison.Ordinal);
        var unloaded = cs.IndexOf("private void SmoothStillSurface_Unloaded", StringComparison.Ordinal);
        var restartInLoaded = cs.IndexOf("RestartBoundSessionIfNeeded()", loaded, StringComparison.Ordinal);
        Assert.True(loaded >= 0 && unloaded > loaded);
        Assert.True(restartInLoaded > loaded && restartInLoaded < unloaded);
    }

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
}
