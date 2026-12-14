using Xunit;

namespace Palace.Tests;

public sealed class AssetsPackagingTests
{
    [Fact]
    public void Csproj_CopiesAssetsToOutputDirectory()
    {
        var root = FindRepoRoot();
        var csproj = File.ReadAllText(Path.Combine(root, "Palace.csproj"));
        Assert.Contains(
            @"<Content Include=""Assets\**\*.*"" CopyToOutputDirectory=""PreserveNewest"" />",
            csproj,
            StringComparison.Ordinal);
        Assert.Contains("palace_exr.dll", csproj, StringComparison.Ordinal);
        Assert.Contains("palace_smooth.dll", csproj, StringComparison.Ordinal);
        Assert.True(File.Exists(Path.Combine(root, "Assets", "Backgrounds", "ribbons-dark-thumb.jpg")));
        Assert.True(File.Exists(Path.Combine(root, "Assets", "StoreLogo.png")));
        Assert.True(File.Exists(Path.Combine(root, "Assets", "Square150x150Logo.png")));
        Assert.True(File.Exists(Path.Combine(root, "Assets", "Square44x44Logo.png")));
        Assert.True(File.Exists(Path.Combine(root, "Assets", "Wide310x150Logo.png")));
        Assert.True(File.Exists(Path.Combine(root, "Assets", "SplashScreen.png")));
        Assert.Equal(80, Directory.GetFiles(Path.Combine(root, "Assets", "Backgrounds")).Length);
    }

    [Fact]
    public void BuiltWinX64Output_ContainsBackgroundThumbsAndManifestLogos()
    {
        var root = FindRepoRoot();
        var bin = Path.Combine(root, "bin");
        if (!Directory.Exists(bin))
        {
            return;
        }

        var exe = Directory.EnumerateFiles(bin, "Palace.exe", SearchOption.AllDirectories)
            .FirstOrDefault(path => path.Contains("win-x64", StringComparison.OrdinalIgnoreCase));
        if (exe is null)
        {
            return;
        }

        var dir = Path.GetDirectoryName(exe)!;
        Assert.True(
            File.Exists(Path.Combine(dir, "Assets", "Backgrounds", "ribbons-dark-thumb.jpg")),
            $"ribbons-dark-thumb.jpg missing beside {exe}");
        foreach (var logo in new[]
                 {
                     "StoreLogo.png",
                     "Square150x150Logo.png",
                     "Square44x44Logo.png",
                     "Wide310x150Logo.png",
                     "SplashScreen.png",
                 })
        {
            Assert.True(File.Exists(Path.Combine(dir, "Assets", logo)), $"{logo} missing beside {exe}");
        }

        var backgrounds = Path.Combine(dir, "Assets", "Backgrounds");
        Assert.Equal(80, Directory.GetFiles(backgrounds).Length);
        Assert.True(File.Exists(Path.Combine(dir, "palace_exr.dll")), $"palace_exr.dll missing beside {exe}");
    }

    private static string FindRepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Palace.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        var cwd = new DirectoryInfo(Directory.GetCurrentDirectory());
        while (cwd is not null)
        {
            if (File.Exists(Path.Combine(cwd.FullName, "Palace.csproj")))
            {
                return cwd.FullName;
            }

            cwd = cwd.Parent;
        }

        throw new InvalidOperationException("Palace.csproj not found from test base directory");
    }
}
