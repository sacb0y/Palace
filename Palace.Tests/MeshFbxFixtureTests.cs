using System.Diagnostics;
using Xunit;

namespace Palace.Tests;

public sealed class MeshFbxFixtureTests
{
    [Fact]
    public void Binary_cc0_character_loads_as_binary_fbx()
    {
        var facts = Probe("kenney-character-small.fbx");
        Assert.Equal("1", facts["binary"]);
        Assert.True(int.Parse(facts["meshes"]) >= 1);
        Assert.True(int.Parse(facts["verts"]) > 100);
        Assert.True(File.ReadAllText(Fixture("kenney-character-small.LICENSE.txt")).Contains("CC0", StringComparison.Ordinal));
    }

    [Fact]
    public void Z_up_centimetre_cube_converts_to_one_metre_on_y()
    {
        var facts = Probe("z-up-cm-cube.fbx");
        Assert.Equal("0", facts["binary"]);
        Assert.Equal("4", facts["up"]); // UFBX_COORDINATE_AXIS_POSITIVE_Z
        Assert.Equal(0.01, double.Parse(facts["unit_meters"]), 5);
        Assert.Equal(1.0, double.Parse(facts["height_y"]), 3);
        var bounds = facts["bounds"].Split(',');
        Assert.Equal(0.0, double.Parse(bounds[1]), 3);
    }

    [Fact]
    public void Kenney_floor_half_keeps_metre_units_and_loads()
    {
        var facts = Probe("kenney-floor-half.fbx");
        Assert.Equal("1", facts["meshes"]);
        Assert.True(int.Parse(facts["verts"]) > 0);
        Assert.True(File.ReadAllText(Fixture("kenney-floor-half.LICENSE.txt")).Contains("CC0", StringComparison.Ordinal));
    }

    private static Dictionary<string, string> Probe(string name)
    {
        var compiler = FindCompiler();
        Assert.False(string.IsNullOrEmpty(compiler), "A C compiler is required to load FBX fixtures through ufbx.");

        var dir = Path.Combine(Path.GetTempPath(), "palace-fbx-probe");
        Directory.CreateDirectory(dir);
        var exe = Path.Combine(dir, OperatingSystem.IsWindows() ? "fbx_probe.exe" : "fbx_probe");
        var root = RepoRoot();
        var probe = Path.Combine(root, "Palace.Tests", "Fixtures", "mesh", "fbx_probe.c");
        var ufbx = Path.Combine(root, "Native", "mesh3d", "third_party", "ufbx", "ufbx.c");
        if (!File.Exists(exe) || File.GetLastWriteTimeUtc(exe) < File.GetLastWriteTimeUtc(probe))
        {
            var build = Run(compiler, $"-O0 -o \"{exe}\" \"{probe}\" \"{ufbx}\" -lm");
            Assert.True(build.ExitCode == 0, build.StdErr + build.StdOut);
        }

        var run = Run(exe, $"\"{Fixture(name)}\"");
        Assert.True(run.ExitCode == 0, run.StdErr + run.StdOut);
        var map = new Dictionary<string, string>(StringComparer.Ordinal);
        foreach (var line in run.StdOut.Split('\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            var eq = line.IndexOf('=');
            if (eq > 0)
            {
                map[line[..eq]] = line[(eq + 1)..];
            }
        }

        return map;
    }

    private static string Fixture(string name)
    {
        var beside = Path.Combine(AppContext.BaseDirectory, name);
        if (File.Exists(beside))
        {
            return beside;
        }

        return Path.Combine(RepoRoot(), "Palace.Tests", "Fixtures", "mesh", name);
    }

    private static string RepoRoot()
    {
        var dir = new DirectoryInfo(AppContext.BaseDirectory);
        while (dir is not null)
        {
            if (File.Exists(Path.Combine(dir.FullName, "Palace.Tests", "Palace.Tests.csproj")))
            {
                return dir.FullName;
            }

            dir = dir.Parent;
        }

        throw new DirectoryNotFoundException("Palace repo root not found.");
    }

    private static string? FindCompiler()
    {
        var pathVar = Environment.GetEnvironmentVariable("PATH") ?? "";
        string[] names = OperatingSystem.IsWindows()
            ? ["gcc.exe", "clang.exe", "cc.exe"]
            : ["gcc", "cc", "clang"];
        foreach (var dir in pathVar.Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries))
        {
            foreach (var name in names)
            {
                try
                {
                    var candidate = Path.Combine(dir.Trim().Trim('"'), name);
                    if (File.Exists(candidate))
                    {
                        return candidate;
                    }
                }
                catch (ArgumentException)
                {
                    // Skip PATH entries that are not valid paths.
                }
            }
        }

        if (OperatingSystem.IsWindows())
        {
            foreach (var candidate in new[]
            {
                @"C:\Program Files\Git\mingw64\bin\gcc.exe",
                @"C:\Program Files\Git\usr\bin\gcc.exe",
                @"C:\msys64\mingw64\bin\gcc.exe"
            })
            {
                if (File.Exists(candidate))
                {
                    return candidate;
                }
            }
        }

        return null;
    }

    private static (int ExitCode, string StdOut, string StdErr) Run(string file, string args)
    {
        var psi = new ProcessStartInfo(file, args)
        {
            RedirectStandardOutput = true,
            RedirectStandardError = true,
            UseShellExecute = false
        };
        using var proc = Process.Start(psi) ?? throw new InvalidOperationException(file);
        var stdout = proc.StandardOutput.ReadToEnd();
        var stderr = proc.StandardError.ReadToEnd();
        proc.WaitForExit(60000);
        return (proc.ExitCode, stdout, stderr);
    }
}
