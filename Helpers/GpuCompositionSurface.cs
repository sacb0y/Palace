using System.Runtime.InteropServices;
using System.Diagnostics;
using Microsoft.UI.Composition;
using WinRT;
using WinRT.Interop;
using Microsoft.Graphics.DirectX;

namespace Palace.Helpers;

/// <summary>
/// CompositionGraphicsDevice and premultiplied CompositionDrawingSurface on the
/// shared palace_gpu D3D device. GPU init failure returns false and leaves the
/// caller on its existing non-GPU path.
/// </summary>
public sealed class GpuCompositionSurface : IDisposable
{
    private readonly GpuCompositionHold _hold = new();
    private CompositionGraphicsDevice? _graphics;
    private nint _d3d11;
    private float _pixelWidth = 1;
    private float _pixelHeight = 1;

    public CompositionDrawingSurface? Surface { get; private set; }

    public bool IsReady => Surface is not null && _graphics is not null;

    public float PixelWidth => _pixelWidth;

    public float PixelHeight => _pixelHeight;

    public bool TryCreate(Compositor compositor, float width, float height)
    {
        DisposeSurface();
        try
        {
            if (!_hold.TryHold(GpuNative.Ensure, GpuNative.DeviceLost, GpuNative.Release))
            {
                return false;
            }

            if (GpuNative.D3D11Device(out _d3d11) != GpuNative.Ok
                || !GpuCompositionPolicy.CanCreateSurface(true, GpuNative.DeviceLost(), _d3d11))
            {
                DisposeSurface();
                return false;
            }

            _graphics = CreateGraphicsDevice(compositor, _d3d11);
            if (_graphics is null)
            {
                DisposeSurface();
                return false;
            }

            _pixelWidth = Math.Max(1, width);
            _pixelHeight = Math.Max(1, height);
            Surface = _graphics.CreateDrawingSurface(
                new Windows.Foundation.Size(_pixelWidth, _pixelHeight),
                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                DirectXAlphaMode.Premultiplied);
            if (Surface is null)
            {
                GpuCompositionDiag.LogFailure("CreateDrawingSurface");
                DisposeSurface();
                return false;
            }

            return true;
        }
        catch (Exception ex)
        {
            Trace.WriteLine($"Palace.GpuComposition TryCreate exception: {ex.Message}");
            ErrorReporter.LogOnly("GpuComposition.TryCreate", ex);
            DisposeSurface();
            return false;
        }
    }

    public bool TryRecover(Compositor compositor, float width, float height)
    {
        if (!GpuCompositionPolicy.ShouldRecreate(IsReady || _hold.Held, GpuNative.DeviceLost()))
        {
            return IsReady;
        }

        return TryCreate(compositor, width, height);
    }

    public bool TryResize(float width, float height)
    {
        if (Surface is null)
        {
            return false;
        }

        var w = Math.Max(1, width);
        var h = Math.Max(1, height);
        if (Math.Abs(_pixelWidth - w) < 0.5f && Math.Abs(_pixelHeight - h) < 0.5f)
        {
            return true;
        }

        try
        {
            if (!TryResizeSurface(Surface, w, h))
            {
                return false;
            }

            _pixelWidth = w;
            _pixelHeight = h;
            return true;
        }
        catch
        {
            return false;
        }
    }

    public bool TryBeginDraw(out nint texture, out int offsetX, out int offsetY)
    {
        texture = 0;
        offsetX = 0;
        offsetY = 0;
        if (Surface is null)
        {
            return false;
        }

        try
        {
            return TryBeginDrawSurface(Surface, out texture, out offsetX, out offsetY);
        }
        catch
        {
            return false;
        }
    }

    public void EndDraw()
    {
        if (Surface is null)
        {
            return;
        }

        try
        {
            TryEndDrawSurface(Surface);
        }
        catch
        {
        }
    }

    public void Dispose() => DisposeSurface();

    private void DisposeSurface()
    {
        Surface?.Dispose();
        Surface = null;
        _graphics?.Dispose();
        _graphics = null;
        if (_d3d11 != 0)
        {
            Marshal.Release(_d3d11);
            _d3d11 = 0;
        }

        _hold.Release(GpuNative.Release);
        _pixelWidth = 1;
        _pixelHeight = 1;
    }

    private static CompositionGraphicsDevice? CreateGraphicsDevice(Compositor compositor, nint renderingDevice)
    {
        nint compositorPtr = compositor is IWinRTObject winrt
            ? winrt.NativeObject.ThisPtr
            : Marshal.GetIUnknownForObject(compositor);
        var iid = GpuCompositionInterop.CompositorInteropIid;
        var hr = Marshal.QueryInterface(compositorPtr, in iid, out var interopPtr);
        if (compositor is not IWinRTObject)
        {
            Marshal.Release(compositorPtr);
        }

        if (hr < 0 || interopPtr == 0)
        {
            GpuCompositionDiag.LogFailure("QueryInterface ICompositorInterop", hr);
            return null;
        }

        try
        {
            var vtable = Marshal.ReadIntPtr(interopPtr);
            var create = Marshal.GetDelegateForFunctionPointer<CreateGraphicsDeviceFn>(
                Marshal.ReadIntPtr(vtable, IntPtr.Size * GpuCompositionInterop.CompositorCreateGraphicsDeviceSlot));
            hr = create(interopPtr, renderingDevice, out var graphicsAbi);
            if (hr < 0 || graphicsAbi == 0)
            {
                GpuCompositionDiag.LogFailure("CreateGraphicsDevice", hr);
                return null;
            }

            try
            {
                return MarshalInterface<CompositionGraphicsDevice>.FromAbi(graphicsAbi);
            }
            finally
            {
                Marshal.Release(graphicsAbi);
            }
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int CreateGraphicsDeviceFn(nint self, nint renderingDevice, out nint graphicsDevice);

    private static bool TryResizeSurface(CompositionDrawingSurface surface, float width, float height)
    {
        if (!TryGetSurfaceInterop(surface, out var interopPtr, "QueryInterface ICompositionDrawingSurfaceInterop (Resize)"))
        {
            return false;
        }

        try
        {
            var vtable = Marshal.ReadIntPtr(interopPtr);
            var resize = Marshal.GetDelegateForFunctionPointer<ResizeFn>(
                Marshal.ReadIntPtr(vtable, IntPtr.Size * GpuCompositionInterop.SurfaceResizeSlot));
            var size = new SizeInt { cx = (int)MathF.Round(width), cy = (int)MathF.Round(height) };
            return resize(interopPtr, size) >= 0;
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    private static bool TryBeginDrawSurface(
        CompositionDrawingSurface surface,
        out nint texture,
        out int offsetX,
        out int offsetY)
    {
        texture = 0;
        offsetX = 0;
        offsetY = 0;
        if (!TryGetSurfaceInterop(surface, out var interopPtr, "QueryInterface ICompositionDrawingSurfaceInterop (BeginDraw)"))
        {
            return false;
        }

        try
        {
            var vtable = Marshal.ReadIntPtr(interopPtr);
            var begin = Marshal.GetDelegateForFunctionPointer<BeginDrawFn>(
                Marshal.ReadIntPtr(vtable, IntPtr.Size * GpuCompositionInterop.SurfaceBeginDrawSlot));
            var iid = typeof(ID3D11Texture2D).GUID;
            var hr = begin(interopPtr, nint.Zero, in iid, out texture, out var offset);
            if (hr < 0 || texture == 0)
            {
                GpuCompositionDiag.LogFailure("BeginDraw", hr);
                texture = 0;
                return false;
            }

            offsetX = offset.x;
            offsetY = offset.y;
            return true;
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    private static void TryEndDrawSurface(CompositionDrawingSurface surface)
    {
        if (!TryGetSurfaceInterop(surface, out var interopPtr, null))
        {
            return;
        }

        try
        {
            var vtable = Marshal.ReadIntPtr(interopPtr);
            var end = Marshal.GetDelegateForFunctionPointer<EndDrawFn>(
                Marshal.ReadIntPtr(vtable, IntPtr.Size * GpuCompositionInterop.SurfaceEndDrawSlot));
            end(interopPtr);
        }
        finally
        {
            Marshal.Release(interopPtr);
        }
    }

    private static bool TryGetSurfaceInterop(CompositionDrawingSurface surface, out nint interopPtr, string? queryFailureStep)
    {
        interopPtr = 0;
        nint surfacePtr = surface is IWinRTObject winrt
            ? winrt.NativeObject.ThisPtr
            : Marshal.GetIUnknownForObject(surface);
        var iid = GpuCompositionInterop.DrawingSurfaceInteropIid;
        var hr = Marshal.QueryInterface(surfacePtr, in iid, out interopPtr);
        if (surface is not IWinRTObject)
        {
            Marshal.Release(surfacePtr);
        }

        if (hr < 0 || interopPtr == 0)
        {
            if (queryFailureStep is not null)
            {
                GpuCompositionDiag.LogFailure(queryFailureStep, hr);
            }

            return false;
        }

        return true;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct PointInt
    {
        public int x;
        public int y;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct SizeInt
    {
        public int cx;
        public int cy;
    }

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int BeginDrawFn(nint self, nint updateRect, in Guid iid, out nint updateObject, out PointInt updateOffset);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int EndDrawFn(nint self);

    [UnmanagedFunctionPointer(CallingConvention.StdCall)]
    private delegate int ResizeFn(nint self, SizeInt sizePixels);

    [ComImport]
    [Guid("6f15aaf2-d208-4e89-9ab4-489535d34f9c")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ID3D11Texture2D
    {
    }
}

internal static class GpuNative
{
    public const int Ok = 0;

    public static int Ensure() => psg_ensure(0);

    public static void Release() => psg_release();

    public static bool DeviceLost() => psg_device_lost() != 0;

    public static int D3D11Device(out nint device) => psg_d3d11_device(out device);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_ensure(int backend);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern void psg_release();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_device_lost();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_d3d11_device(out nint device);
}
