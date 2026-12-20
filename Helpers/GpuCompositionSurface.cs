using System.Runtime.InteropServices;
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
    private static readonly GpuCompositionHold Hold = new();
    private CompositionGraphicsDevice? _graphics;
    private nint _d3d11;

    public CompositionDrawingSurface? Surface { get; private set; }

    public bool IsReady => Surface is not null && _graphics is not null;

    public bool TryCreate(Compositor compositor, float width, float height)
    {
        DisposeSurface();
        try
        {
            if (!Hold.TryHold(GpuNative.Ensure, GpuNative.DeviceLost, GpuNative.Release))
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

            Surface = _graphics.CreateDrawingSurface(
                new Windows.Foundation.Size(Math.Max(1, width), Math.Max(1, height)),
                DirectXPixelFormat.B8G8R8A8UIntNormalized,
                DirectXAlphaMode.Premultiplied);
            if (Surface is null)
            {
                DisposeSurface();
                return false;
            }

            return true;
        }
        catch
        {
            DisposeSurface();
            return false;
        }
    }

    public bool TryRecover(Compositor compositor, float width, float height)
    {
        if (!GpuCompositionPolicy.ShouldRecreate(IsReady || Hold.Held, GpuNative.DeviceLost()))
        {
            return IsReady;
        }

        return TryCreate(compositor, width, height);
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

        Hold.Release(GpuNative.Release);
    }

    private static CompositionGraphicsDevice? CreateGraphicsDevice(Compositor compositor, nint renderingDevice)
    {
        nint compositorPtr = compositor is IWinRTObject winrt
            ? winrt.NativeObject.ThisPtr
            : Marshal.GetIUnknownForObject(compositor);
        var iid = typeof(ICompositorInterop).GUID;
        var hr = Marshal.QueryInterface(compositorPtr, in iid, out var interopPtr);
        if (hr < 0 || interopPtr == 0)
        {
            return null;
        }

        try
        {
            var vtable = Marshal.ReadIntPtr(interopPtr);
            var create = Marshal.GetDelegateForFunctionPointer<CreateGraphicsDeviceFn>(
                Marshal.ReadIntPtr(vtable, IntPtr.Size * 5));
            hr = create(interopPtr, renderingDevice, out var graphicsAbi);
            if (hr < 0 || graphicsAbi == 0)
            {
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

    [ComImport]
    [Guid("25297D5C-3AD4-4C9C-B5CF-E36A38512330")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ICompositorInterop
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
