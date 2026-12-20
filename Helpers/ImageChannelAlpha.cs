namespace Palace.Helpers;

/// <summary>
/// Header-only alpha probe for channel-viewer UI (no full decode).
/// </summary>
public static class ImageChannelAlpha
{
    public const int ProbeWindowBytes = 256 * 1024;

    public static bool ProbePath(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)
            || !CloudFile.Exists(path)
            || CloudFile.IsOnlineOnly(path))
        {
            return false;
        }

        try
        {
            using var fs = File.OpenRead(path);
            var n = (int)Math.Min(ProbeWindowBytes, fs.Length);
            if (n <= 0)
            {
                return false;
            }

            var buf = new byte[n];
            _ = fs.Read(buf, 0, n);
            return ProbeBytes(buf, PathSafe.Extension(path));
        }
        catch (IOException)
        {
            return false;
        }
        catch (UnauthorizedAccessException)
        {
            return false;
        }
    }

    public static bool ProbeBytes(ReadOnlySpan<byte> data, string? ext)
    {
        var extLower = (ext ?? "").ToLowerInvariant();
        if (extLower is ".png" || PngFile.IsPng(data))
        {
            return ProbePng(data);
        }

        if (PathSafe.GifExt.Contains(extLower))
        {
            return true;
        }

        if (PathSafe.IsTga(ext))
        {
            return TgaFile.HasAlphaBits(data);
        }

        if (extLower is ".webp")
        {
            return true;
        }

        if (PathSafe.IsExr(ext) || PathSafe.IsRadiance(ext))
        {
            return true;
        }

        return false;
    }

    private static bool ProbePng(ReadOnlySpan<byte> data)
    {
        var ihdr = PngFile.TryReadIhdr(data);
        if (ihdr is null)
        {
            return false;
        }

        var colorType = ihdr.Value.ColorType;
        if (colorType is 4 or 6)
        {
            return true;
        }

        if (colorType == 3 && PngChunkExists(data, "tRNS"))
        {
            return true;
        }

        return false;
    }

    private static bool PngChunkExists(ReadOnlySpan<byte> data, string type)
    {
        if (data.Length < 8 || !PngFile.IsPng(data))
        {
            return false;
        }

        var pos = 8;
        while (pos + 12 <= data.Length)
        {
            var len = ReadBe32(data, pos);
            if (len < 0 || pos + 12 + len > data.Length)
            {
                return false;
            }

            if (data[pos + 4] == (byte)type[0]
                && data[pos + 5] == (byte)type[1]
                && data[pos + 6] == (byte)type[2]
                && data[pos + 7] == (byte)type[3])
            {
                return true;
            }

            pos += 12 + len;
        }

        return false;
    }

    private static int ReadBe32(ReadOnlySpan<byte> data, int offset) =>
        (data[offset] << 24) | (data[offset + 1] << 16) | (data[offset + 2] << 8) | data[offset + 3];
}