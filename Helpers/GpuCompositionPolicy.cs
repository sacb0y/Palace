namespace Palace.Helpers;

/// <summary>
/// Policy for the shared composition surface used by a later GPU mosaic.
/// GPU init failure stays silent and leaves the surface unavailable.
/// </summary>
public static class GpuCompositionPolicy
{
    public const int AlphaModePremultiplied = 1;
    public const int PixelFormatBgra8 = 87;

    public static bool CanCreateSurface(bool deviceReady, bool deviceLost, nint d3d11Device) =>
        deviceReady && !deviceLost && d3d11Device != 0;

    public static bool ShouldRecreate(bool wasReady, bool deviceLost) =>
        wasReady && deviceLost;
}
