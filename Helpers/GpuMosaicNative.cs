using System.Runtime.InteropServices;

namespace Palace.Helpers;

[StructLayout(LayoutKind.Sequential, Pack = 4)]
public struct GpuMosaicTile
{
    public float X;
    public float Y;
    public float W;
    public float H;
    public float U0;
    public float V0;
    public float U1;
    public float V1;
    public float RadiusPx;
    public float ThumbOpacity;
    public float PlaceholderOpacity;
    public int Slot;
    public int Flags;
}

/// <summary>P/Invoke for the mosaic renderer in palace_gpu.dll.</summary>
public static class GpuMosaicNative
{
    public const int Ok = 0;
    public const int AtlasSlots = 128;
    public const int SlotSize = 512;
    public const int FlagSelected = 1;
    public const int FlagHover = 2;

    public static bool IsAvailable
    {
        get
        {
            try
            {
                return Cookie() != 0 || EnsureProbe();
            }
            catch (DllNotFoundException)
            {
                return false;
            }
            catch (EntryPointNotFoundException)
            {
                return false;
            }
        }
    }

    public static int Create(out nint handle) => psg_mosaic_create(out handle);

    public static void Destroy(nint handle)
    {
        if (handle != 0)
        {
            psg_mosaic_destroy(handle);
        }
    }

    public static int Reset(nint handle) => psg_mosaic_reset(handle);

    public static int Upload(nint handle, int slot, int width, int height, byte[] bgra, int stride) =>
        psg_mosaic_upload(handle, slot, width, height, bgra, stride);

    public static int Draw(
        nint handle,
        nint texture,
        int offsetX,
        int offsetY,
        int pixelWidth,
        int pixelHeight,
        GpuMosaicTile[] tiles,
        int tileCount,
        float[] backing,
        float[] placeholder,
        float[] accent,
        float outlinePx,
        float innerPx) =>
        psg_mosaic_draw(
            handle,
            texture,
            offsetX,
            offsetY,
            pixelWidth,
            pixelHeight,
            tiles,
            tileCount,
            backing,
            placeholder,
            accent,
            outlinePx,
            innerPx);

    public static ulong DeviceCookie(nint handle) => psg_mosaic_device_cookie(handle);

    public static ulong SharedCookie() => psg_device_cookie();

    private static bool EnsureProbe()
    {
        if (psg_ensure(0) != 0)
        {
            return false;
        }

        psg_release();
        return true;
    }

    private static ulong Cookie()
    {
        try
        {
            return psg_device_cookie();
        }
        catch
        {
            return 0;
        }
    }

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_mosaic_create(out nint handle);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern void psg_mosaic_destroy(nint handle);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_mosaic_reset(nint handle);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_mosaic_upload(
        nint handle,
        int slot,
        int width,
        int height,
        byte[] bgra,
        int stride);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_mosaic_draw(
        nint handle,
        nint texture,
        int offsetX,
        int offsetY,
        int pixelWidth,
        int pixelHeight,
        GpuMosaicTile[] tiles,
        int tileCount,
        float[] backing,
        float[] placeholder,
        float[] accent,
        float outlinePx,
        float innerPx);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong psg_mosaic_device_cookie(nint handle);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern ulong psg_device_cookie();

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern int psg_ensure(int backend);

    [DllImport("palace_gpu", CallingConvention = CallingConvention.Cdecl)]
    private static extern void psg_release();
}
