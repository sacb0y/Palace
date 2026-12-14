using System.Runtime.InteropServices;
using System.Text;

namespace Palace.Helpers;

/// <summary>P/Invoke for <c>palace_mesh3d.dll</c>. Missing DLL leaves the mesh placeholder.</summary>
public static class MeshPresenterNative
{
    public const string Lib = "palace_mesh3d";

    public static bool IsAvailable
    {
        get
        {
            try
            {
                _ = Version();
                return true;
            }
            catch (DllNotFoundException)
            {
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
            catch (BadImageFormatException)
            {
                return false;
            }
        }
    }

    public static string Version()
    {
        var p = pm3_version();
        return p == IntPtr.Zero ? "" : Marshal.PtrToStringAnsi(p) ?? "";
    }

    public static nint Create() => pm3_create(0);

    public static void Destroy(nint host)
    {
        if (host != 0)
        {
            pm3_destroy(host);
        }
    }

    public static int CreateSwapchain(nint host, uint width, uint height, out nint swapChain) =>
        pm3_create_composition_swapchain(host, width, height, out swapChain);

    public static int Resize(nint host, uint width, uint height) =>
        pm3_resize(host, width, height);

    public static int LoadFbx(nint host, string path) =>
        pm3_load_fbx(host, path);

    public static int SetCamera(nint host, float[] viewProj, float eyeX, float eyeY, float eyeZ)
    {
        var cam = new CameraNative
        {
            ViewProj = new float[16],
            EyeX = eyeX,
            EyeY = eyeY,
            EyeZ = eyeZ
        };
        Array.Copy(viewProj, cam.ViewProj, 16);
        return pm3_set_camera(host, ref cam);
    }

    public static int SetView(nint host, int shading, bool wireframe, int background, bool lightTheme) =>
        pm3_set_view(host, shading, wireframe ? 1 : 0, background, lightTheme ? 1 : 0);

    public static int Render(nint host) => pm3_render(host);

    public static string LastError(nint host)
    {
        var buf = new byte[512];
        _ = pm3_last_error(host, buf, buf.Length);
        var n = Array.IndexOf(buf, (byte)0);
        if (n < 0)
        {
            n = buf.Length;
        }

        return Encoding.UTF8.GetString(buf, 0, n);
    }

    public static bool TryBounds(nint host, out float[] min, out float[] max)
    {
        min = new float[3];
        max = new float[3];
        return pm3_bounds(host, min, max) == 0;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct CameraNative
    {
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 16)]
        public float[] ViewProj;
        public float EyeX;
        public float EyeY;
        public float EyeZ;
        public float Pad;
    }

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern IntPtr pm3_version();

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern nint pm3_create(int backend);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void pm3_destroy(nint host);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_create_composition_swapchain(nint host, uint width, uint height, out nint swapChain);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_resize(nint host, uint width, uint height);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl, CharSet = CharSet.Ansi)]
    private static extern int pm3_load_fbx(nint host, [MarshalAs(UnmanagedType.LPUTF8Str)] string path);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_set_camera(nint host, ref CameraNative camera);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_set_view(nint host, int shading, int wireframe, int background, int lightTheme);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_render(nint host);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_last_error(nint host, byte[] buffer, int bufferBytes);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_bounds(nint host, float[] minXyz, float[] maxXyz);
}
