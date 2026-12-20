namespace Palace.Helpers;

/// <summary>
/// WinUI 3 composition interop GUIDs and vtable slots. UWP values differ — pinned by
/// <c>GpuCompositionInteropTests</c> so we do not regress to the old ABI.
/// </summary>
public static class GpuCompositionInterop
{
    public static readonly Guid CompositorInteropIid = new("FAB19398-6D19-4D8A-B752-8F096C396069");

    /// <summary><c>ICompositorInterop::CreateGraphicsDevice</c> on WinUI 3 (slot 3, not UWP 5).</summary>
    public const int CompositorCreateGraphicsDeviceSlot = 3;

    public static readonly Guid DrawingSurfaceInteropIid = new("2D6355C2-AD57-4EAE-92E4-4C3EFF65D578");

    public const int SurfaceBeginDrawSlot = 3;
    public const int SurfaceEndDrawSlot = 4;
    public const int SurfaceResizeSlot = 5;

    /// <summary>Legacy UWP <c>ICompositorInterop</c> — must not be queried on WinUI 3.</summary>
    public static readonly Guid UwpCompositorInteropIid = new("25297D5C-3AD4-4C9C-B5CF-E36A38512330");

    public const int UwpCompositorCreateGraphicsDeviceSlot = 5;

    /// <summary>Legacy UWP <c>ICompositionDrawingSurfaceInterop</c>.</summary>
    public static readonly Guid UwpDrawingSurfaceInteropIid = new("FD04E6E3-FE0C-4C3C-AB19-A07601A576EE");
}