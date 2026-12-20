namespace Palace.Helpers;

/// <summary>
/// WinUI-free rules for GPU mosaic surface start: zero-size / no XamlRoot is
/// deferred layout, not a fatal init failure.
/// </summary>
public static class GpuMosaicEnsurePolicy
{
    public static bool IsLaidOut(bool disposed, bool hasXamlRoot, double actualWidth, double actualHeight) =>
        !disposed && hasXamlRoot && actualWidth >= 1 && actualHeight >= 1;

    /// <summary>True when TryStart should report success (GPU pending or ready).</summary>
    public static bool TryStartSucceeds(bool laidOut, bool initSucceeded) =>
        !laidOut || initSucceeded;

    /// <summary>True when host should fall back to ItemsView after TryStart.</summary>
    public static bool ShouldFallbackAfterTryStart(bool laidOut, bool initSucceeded) =>
        laidOut && !initSucceeded;

    /// <summary>True when a sized ensure should raise GpuFailed (e.g. on SizeChanged).</summary>
    public static bool ShouldRaiseGpuFailedWhenSized(bool laidOut, bool initSucceeded) =>
        laidOut && !initSucceeded;
}