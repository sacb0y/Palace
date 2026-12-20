using System.Runtime.InteropServices;
using System.Text;

namespace Palace.Helpers;

/// <summary>P/Invoke for the 3D exports in <c>palace_gpu.dll</c>. Missing DLL leaves the mesh placeholder.</summary>
public static class MeshPresenterNative
{
    public const string Lib = "palace_gpu";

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

    public static bool IsReady(nint host) => host != 0 && pm3_is_ready(host) != 0;

    public static bool IsHealthy(nint host) => host != 0 && pm3_is_healthy(host) != 0;

    public static nint ParseFbx(string path, out MeshInfo info, out string error)
    {
        info = new MeshInfo();
        var err = new byte[256];
        var parsed = pm3_parse_fbx(path, ref info, err, err.Length);
        var n = Array.IndexOf(err, (byte)0);
        error = Encoding.UTF8.GetString(err, 0, n < 0 ? err.Length : n);
        return parsed;
    }

    public static void FreeParsed(nint parsed)
    {
        if (parsed != 0)
        {
            pm3_free_parsed(parsed);
        }
    }

    public static int AttachMesh(nint host, nint parsed) => pm3_attach_mesh(host, parsed);

    public static bool TryInfo(nint host, out MeshInfo info)
    {
        info = new MeshInfo();
        return host != 0 && pm3_mesh_info_get(host, ref info) == 0;
    }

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

    public static int SetGradient(nint host, MeshGradient gradient) =>
        pm3_set_gradient(
            host,
            gradient.TopR / 255f,
            gradient.TopG / 255f,
            gradient.TopB / 255f,
            gradient.BottomR / 255f,
            gradient.BottomG / 255f,
            gradient.BottomB / 255f);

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

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Ansi)]
    public struct MeshInfo
    {
        public int Triangles;
        public int Vertices;
        public int Meshes;
        public int MissingTextures;
        public int EmbeddedTextures;
        public float MinX, MinY, MinZ;
        public float MaxX, MaxY, MaxZ;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 64)]
        public byte[] AxisUnitsUtf8;

        public string AxisUnits
        {
            get
            {
                if (AxisUnitsUtf8 is null)
                {
                    return "";
                }

                var n = Array.IndexOf(AxisUnitsUtf8, (byte)0);
                return Encoding.UTF8.GetString(AxisUnitsUtf8, 0, n < 0 ? AxisUnitsUtf8.Length : n);
            }
        }
        public int Large;
        public int LoadStatus;
        public int Materials;
        public int Textures;
        public int Animations;
        [MarshalAs(UnmanagedType.ByValArray, SizeConst = 256)]
        public byte[] MissingNamesUtf8;

        public string MissingNames
        {
            get
            {
                if (MissingNamesUtf8 is null)
                {
                    return "";
                }

                var n = Array.IndexOf(MissingNamesUtf8, (byte)0);
                return Encoding.UTF8.GetString(MissingNamesUtf8, 0, n < 0 ? MissingNamesUtf8.Length : n);
            }
        }

        public float BaseR;
        public float BaseG;
        public float BaseB;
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
    private static extern int pm3_is_ready(nint host);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_is_healthy(nint host);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern nint pm3_parse_fbx(
        [MarshalAs(UnmanagedType.LPUTF8Str)] string path,
        ref MeshInfo info,
        byte[] error,
        int errorBytes);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern void pm3_free_parsed(nint parsed);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_attach_mesh(nint host, nint parsed);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_mesh_info_get(nint host, ref MeshInfo info);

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
    private static extern int pm3_set_gradient(nint host, float topR, float topG, float topB, float bottomR, float bottomG, float bottomB);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_render(nint host);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_last_error(nint host, byte[] buffer, int bufferBytes);

    [DllImport(Lib, CallingConvention = CallingConvention.Cdecl)]
    private static extern int pm3_bounds(nint host, float[] minXyz, float[] maxXyz);
}
