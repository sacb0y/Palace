namespace Palace.Helpers;

/// <summary>
/// Image channel viewer state machine, labels, hotkeys, and isolation math.
/// WinUI-free for <see cref="Palace.Tests"/>.
/// </summary>
public static class ImageChannelView
{
    public const int KeyLetterC = 67;
    public const string ChannelAccentHex = "#4CC2FF";
    public const string RedDotHex = "#FF5A5A";
    public const string GreenDotHex = "#4CD964";
    public const string BlueDotHex = "#4CC2FF";

    public static bool CanShowToolbar(bool isStillImage, bool isAnimatedGif) =>
        isStillImage && !isAnimatedGif;

    public static ImageChannelMode Effective(ImageChannelMode choice, bool hasAlpha) =>
        choice == ImageChannelMode.Alpha && !hasAlpha ? ImageChannelMode.Rgb : choice;

    public static bool UsesAccent(ImageChannelMode effective) =>
        effective != ImageChannelMode.Rgb;

    public static ImageChannelMode CycleForward(ImageChannelMode current, bool hasAlpha)
    {
        var next = current switch
        {
            ImageChannelMode.Rgb => ImageChannelMode.Red,
            ImageChannelMode.Red => ImageChannelMode.Green,
            ImageChannelMode.Green => ImageChannelMode.Blue,
            ImageChannelMode.Blue => hasAlpha ? ImageChannelMode.Alpha : ImageChannelMode.Rgb,
            _ => ImageChannelMode.Rgb,
        };
        return Effective(next, hasAlpha);
    }

    public static ImageChannelMode CycleBackward(ImageChannelMode current, bool hasAlpha)
    {
        var next = current switch
        {
            ImageChannelMode.Rgb => hasAlpha ? ImageChannelMode.Alpha : ImageChannelMode.Blue,
            ImageChannelMode.Red => ImageChannelMode.Rgb,
            ImageChannelMode.Green => ImageChannelMode.Red,
            ImageChannelMode.Blue => ImageChannelMode.Green,
            _ => ImageChannelMode.Blue,
        };
        return Effective(next, hasAlpha);
    }

    public static bool IsChannelCycleKey(int virtualKey, bool controlDown, bool altDown = false) =>
        !controlDown && !altDown && virtualKey == KeyLetterC;

    public static bool ShouldHandleChannelCycle(bool isReviewMode, bool canShowToolbar) =>
        canShowToolbar && !isReviewMode;

    public static string ToolbarLabel(ImageChannelMode effective) =>
        effective switch
        {
            ImageChannelMode.Red => "R",
            ImageChannelMode.Green => "G",
            ImageChannelMode.Blue => "B",
            ImageChannelMode.Alpha => "A",
            _ => "RGB",
        };

    public static string DropdownButtonLabel(ImageChannelMode effective) =>
        effective switch
        {
            ImageChannelMode.Red => "R",
            ImageChannelMode.Green => "G",
            ImageChannelMode.Blue => "B",
            ImageChannelMode.Alpha => "A",
            _ => "RGB",
        };

    public static string StatePillText(ImageChannelMode effective) =>
        effective switch
        {
            ImageChannelMode.Red => "R channel",
            ImageChannelMode.Green => "G channel",
            ImageChannelMode.Blue => "B channel",
            ImageChannelMode.Alpha => "Alpha channel",
            _ => "",
        };

    public static string FlyoutRowText(ImageChannelMode row) =>
        row switch
        {
            ImageChannelMode.Rgb => "RGB",
            ImageChannelMode.Red => "Red",
            ImageChannelMode.Green => "Green",
            ImageChannelMode.Blue => "Blue",
            ImageChannelMode.Alpha => "Alpha",
            _ => "RGB",
        };

    /// <summary>
    /// Isolate scRGB float samples before tonemap / present. Output is fully opaque.
    /// </summary>
    public static void IsolateScrgb(ImageChannelMode mode, ref float r, ref float g, ref float b, float a)
    {
        switch (mode)
        {
            case ImageChannelMode.Red:
                g = b = r;
                break;
            case ImageChannelMode.Green:
                r = b = g;
                break;
            case ImageChannelMode.Blue:
                r = g = b;
                break;
            case ImageChannelMode.Alpha:
                r = g = b = a;
                break;
            default:
                return;
        }
    }

    /// <summary>
    /// Isolate stored 8-bit channel bytes (no sRGB decode) to grayscale BGRA.
    /// </summary>
    public static void IsolateBgra(byte[] bgra, int offset, ImageChannelMode mode)
    {
        if (mode == ImageChannelMode.Rgb)
        {
            bgra[offset + 3] = 255;
            return;
        }

        byte v = mode switch
        {
            ImageChannelMode.Red => bgra[offset + 2],
            ImageChannelMode.Green => bgra[offset + 1],
            ImageChannelMode.Blue => bgra[offset],
            ImageChannelMode.Alpha => bgra[offset + 3],
            _ => (byte)255,
        };
        bgra[offset] = bgra[offset + 1] = bgra[offset + 2] = v;
        bgra[offset + 3] = 255;
    }

    public static void IsolateBgraBuffer(byte[] bgra, ImageChannelMode mode)
    {
        if (mode == ImageChannelMode.Rgb || bgra.Length < 4)
        {
            return;
        }

        for (var i = 0; i + 3 < bgra.Length; i += 4)
        {
            IsolateBgra(bgra, i, mode);
        }
    }

    public static float ChannelShaderId(ImageChannelMode mode) =>
        mode switch
        {
            ImageChannelMode.Red => 1f,
            ImageChannelMode.Green => 2f,
            ImageChannelMode.Blue => 3f,
            ImageChannelMode.Alpha => 4f,
            _ => 0f,
        };
}