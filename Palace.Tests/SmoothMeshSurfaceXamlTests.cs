using Xunit;

namespace Palace.Tests;

/// <summary>
/// Mesh touch never reaches PointerMoved if the shared still swapchain
/// panel keeps Translate/Scale manipulation, or if capture is taken on
/// the UserControl while handlers live on GrdMeshRoot.
/// </summary>
public sealed class SmoothMeshSurfaceXamlTests
{
    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null && !File.Exists(Path.Combine(dir.FullName, "Palace.csproj")))
        {
            dir = dir.Parent;
        }

        return dir?.FullName ?? throw new DirectoryNotFoundException("Palace.csproj not found above the test output");
    }

    [Fact]
    public void Mesh_surface_disables_host_manipulation_and_captures_on_the_root_grid()
    {
        var cs = File.ReadAllText(Path.Combine(RepoRoot(), "Controls", "SmoothMeshSurface.xaml.cs"));
        Assert.Contains("HostSmooth.ManipulationMode = ManipulationModes.None", cs, StringComparison.Ordinal);
        Assert.Contains("HostSmooth.Panel.ManipulationMode = ManipulationModes.None", cs, StringComparison.Ordinal);
        Assert.Contains("GrdMeshRoot.CapturePointer(e.Pointer)", cs, StringComparison.Ordinal);
        Assert.Contains("GrdMeshRoot.ReleasePointerCapture(e.Pointer)", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("\n        CapturePointer(e.Pointer);", cs, StringComparison.Ordinal);
        Assert.DoesNotContain("\n        ReleasePointerCapture(e.Pointer);", cs, StringComparison.Ordinal);
    }

    [Fact]
    public void Still_swapchain_host_keeps_translate_scale_manipulation()
    {
        var xaml = File.ReadAllText(Path.Combine(RepoRoot(), "Controls", "SmoothSwapChainHost.xaml"));
        Assert.Contains("ManipulationMode=\"TranslateX,TranslateY,Scale\"", xaml, StringComparison.Ordinal);
    }
}
