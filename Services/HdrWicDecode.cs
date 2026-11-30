using System.Runtime.InteropServices;
using Palace.Helpers;
using Palace.Imaging;
using Windows.Graphics.Imaging;
using Windows.Storage;
using Windows.Storage.Streams;
using WinRT;

namespace Palace.Services;

internal sealed class HdrFrame
{
    public required float[] ScrgbRgba { get; init; }
    public required int Width { get; init; }
    public required int Height { get; init; }
    public required int NativeWidth { get; init; }
    public required int NativeHeight { get; init; }
    public required float MaxNits { get; init; }
    public required float AvgNits { get; init; }
    public required float MinNits { get; init; }
    public required float MaxScrgb { get; init; }

    /// <summary>Native-pixel channel of <see cref="MaxScrgb"/> ('R'/'G'/'B'), or '\0' when unknown.</summary>
    public char MaxScrgbChannel { get; init; }

    /// <summary>Present decoder label for <see cref="SdrTonemapLog"/> (libjxl / WIC / fallback).</summary>
    public string PresentDecoder { get; set; } = "unknown";

    /// <summary>Source path for <see cref="SdrTonemapLog"/> <c>file=</c> (EXR / HDR / AVIF / JXL / JXR).</summary>
    public string? SourcePath { get; set; }

    public float IntensityTarget { get; init; }

    public float IntensityScale { get; init; } = 1f;

    public JxlBufferTransfer BufferTransfer { get; init; } = JxlBufferTransfer.Unknown;

    /// <summary>
    /// P2: BT.2020 linear working frame (1.0 = 203 nits) from
    /// <see cref="ImagingStillNormalize"/>. P3 thumbs / P4 SDR full / P5 HDR
    /// present may rebuild Working lazily from <see cref="ScrgbRgba"/> when
    /// this is null or size-mismatched.
    /// </summary>
    public NormalizedFrame? Working { get; init; }

    /// <summary>Normalize options used for <see cref="Working"/> (transfer / primaries / peak).</summary>
    public NormalizeOptions? WorkingOptions { get; init; }

    /// <summary>
    /// Packed encoded / linear-source floats for Smooth DecodePath
    /// (<c>encoded + OptionsForEncoded</c> / JXR Scrgb). Null when not retained.
    /// </summary>
    public float[]? EncodedRgba { get; init; }

    public bool HasStats => MaxNits > 0;

    private float _p99MaxRgbNits = -1f;

    /// <summary>
    /// Sampled P99 max-RGB in nits for the robust SDR map peak
    /// (<see cref="GalleryPresent.SdrMapPeakNits"/>). Computed once per frame.
    /// </summary>
    public float P99MaxRgbNits
    {
        get
        {
            var v = Volatile.Read(ref _p99MaxRgbNits);
            if (v < 0)
            {
                v = GalleryPresent.P99MaxRgbNits(ScrgbRgba, Width, Height);
                Volatile.Write(ref _p99MaxRgbNits, v);
            }

            return v;
        }
    }
}

internal readonly record struct HdrStats(
    float MaxNits,
    float AvgNits,
    float MinNits,
    float MaxScrgb,
    int Width,
    int Height);

/// <summary>
/// Frame plus WIC/lib error from one <see cref="HdrWicDecode.TryLoadAsync"/>
/// call (S4). Do not read a shared static after await — return the stamp.
/// </summary>
internal readonly record struct HdrDecodeResult(HdrFrame? Frame, string? Error);

/// <summary>
/// Local HDR still → linear scRGB. HDR AVIF prefers libavif (identity
/// GBR). HDR JPEG XR runs native WIC COM float/half CopyPixels first
/// (filename / handle / memory / <c>wmp</c> CoCreate /
/// <c>DllGetClassObject</c>); packaged apps then QI the WinRT
/// <c>CreateAsync(stream)</c> decoder/frame or RAS
/// (<c>rasStream</c>/<c>rasDecoder</c>, Seek 0, chained stamps).
/// WinRT unorm clamps HDR — do not present it. Do not QI with the
/// wrong <c>ISoftwareBitmapNative</c> GUID. HEIF / other stills use
/// WIC P010/NV12/YUY2 or packed RGB-as-YUV. Never online-only.
/// </summary>
internal static class HdrWicDecode
{
    /// <summary>
    /// Mutable box in <see cref="AsyncLocal{T}"/> so async callees mutate the
    /// same stamp the caller returns (replacing the string slot does not flow
    /// back across await).
    /// </summary>
    private sealed class WicErrorBox
    {
        public string? Value;
    }

    private static readonly AsyncLocal<WicErrorBox?> WicErrorSlot = new();

    private static string? LastWicError
    {
        get => WicErrorSlot.Value?.Value;
        set
        {
            var box = WicErrorSlot.Value;
            if (box is null)
            {
                box = new WicErrorBox();
                WicErrorSlot.Value = box;
            }

            box.Value = value;
        }
    }

    private static void BeginErrorStamp() =>
        WicErrorSlot.Value = new WicErrorBox();

    private static HdrDecodeResult Done(HdrFrame? frame) =>
        new(frame, frame is null ? LastWicError : null);

    /// <param name="buildWorking">
    /// Required (N-a: no default-true overload). When false (thumbnails /
    /// histogram / Fit discard), skip <see cref="HdrFrame.Working"/>. Pass true
    /// for gallery present that may keep Working.
    /// </param>
    /// <param name="retainEncoded">
    /// When true, keep packed encoded floats on <see cref="HdrFrame.EncodedRgba"/>
    /// for Smooth DecodePath (<c>encoded + OptionsForEncoded</c>). Independent of
    /// the 16MP Working budget.
    /// </param>
    public static async Task<HdrDecodeResult> TryLoadAsync(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        CancellationToken cancellation,
        bool buildWorking,
        bool retainEncoded = false)
    {
        BeginErrorStamp();
        if (!CloudFile.Exists(path) || CloudFile.IsOnlineOnly(path))
        {
            return Done(null);
        }

        HdrFrame? Tag(HdrFrame? frame, string decoder)
        {
            if (frame is null)
            {
                return null;
            }

            frame.SourcePath ??= path;
            if (string.IsNullOrEmpty(frame.PresentDecoder)
                || frame.PresentDecoder == "unknown")
            {
                frame.PresentDecoder = decoder;
            }

            return frame;
        }

        if (IsLinearFloatStill(probe, path))
        {
            var kind = probe.Kind == HdrKind.HdrExr || PathSafe.IsExr(path) ? "exr" : "hdr";
            return Done(Tag(
                await Task.Run(
                    () => FromLinearFloatStill(
                        path, probe, viewportPixelWidth, viewportPixelHeight, scaling, buildWorking),
                    cancellation).ConfigureAwait(false),
                kind));
        }

        if (PngFile.ShouldDecodeManaged(probe))
        {
            try
            {
                var png = await Task.Run(
                    () => FromManagedPng(
                        path, probe, viewportPixelWidth, viewportPixelHeight, scaling, buildWorking,
                        cancellation, retainEncoded),
                    cancellation).ConfigureAwait(false);
                if (png is not null)
                {
                    return Done(Tag(png, "png"));
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Managed PNG inflate/unfilter failed — fall through to WIC.
            }
        }

        if (probe.Kind == HdrKind.HdrJxr)
        {
            // HRESULT on LastWicError box; returned with Done — surface logs once.
            return Done(Tag(
                await TryLoadJxrAsync(
                    path,
                    probe,
                    viewportPixelWidth,
                    viewportPixelHeight,
                    scaling,
                    wantRgba: true,
                    measure: false,
                    cancellation,
                    buildWorking).ConfigureAwait(false),
                "jxr"));
        }

        if (probe.Kind == HdrKind.HdrAvif && PathSafe.IsAvif(path))
        {
            try
            {
                var avif = await Task.Run(
                    () => HdrAvifDecode.TryLoad(
                        path,
                        probe,
                        viewportPixelWidth,
                        viewportPixelHeight,
                        scaling,
                        cancellation,
                        buildWorking),
                    cancellation).ConfigureAwait(false);
                if (avif is not null)
                {
                    return Done(Tag(avif, "avif"));
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Native libavif load/throw — fall through to WIC.
            }
        }

        if (HdrJxlPresent.ShouldPresentViaLibjxl(probe))
        {
            try
            {
                var jxl = await Task.Run(
                    () => FromJxlStill(
                        path,
                        probe,
                        viewportPixelWidth,
                        viewportPixelHeight,
                        scaling,
                        cancellation,
                        buildWorking),
                    cancellation).ConfigureAwait(false);
                if (jxl is not null)
                {
                    LastWicError = null;
                    return Done(Tag(jxl, "libjxl"));
                }

                // Do not WIC/`BitmapImage` PQ — that is an SDR preview wrongly
                // labelled "presenting scRGB". Stamp and stop.
                LastWicError ??= "jxl null";
                return Done(null);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                ErrorReporter.LogOnly("HdrWicDecode JXL present", ex);
                LastWicError = "jxl ex " + ex.GetType().Name;
                return Done(null);
            }
        }

        // .jxl without a presentable HDR probe: never claim the WIC path
        // (COMPONENTNOTFOUND is common; libjxl thumbs already covered SDR).
        if (HdrJxlPresent.SkipWicPresent(probe, path))
        {
            LastWicError ??= "jxl no wic";
            return Done(null);
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask().ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            using var stream = await file.OpenAsync(FileAccessMode.Read).AsTask().ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            var decoder = await BitmapDecoder.CreateAsync(stream).AsTask().ConfigureAwait(false);
            var nativeW = (int)decoder.OrientedPixelWidth;
            var nativeH = (int)decoder.OrientedPixelHeight;
            if (nativeW <= 0 || nativeH <= 0 || nativeW > 16384 || nativeH > 16384)
            {
                return Done(null);
            }

            var (decodeW, decodeH) = GalleryPresent.PresentDecodeSize(
                nativeW, nativeH, viewportPixelWidth, viewportPixelHeight, scaling);
            if (decodeW <= 0 || decodeH <= 0)
            {
                decodeW = nativeW;
                decodeH = nativeH;
            }

            var pixels = await TryPixelsAsync(
                decoder, decodeW, decodeH, HdrColor.NeedsYuvConvert(probe.Kind), cancellation).ConfigureAwait(false);
            if (pixels is null)
            {
                return Done(null);
            }

            cancellation.ThrowIfCancellationRequested();
            var packed = pixels.Value;
            return Done(Tag(
                await Task.Run(
                    () => ToScrgb(
                        packed.Data,
                        packed.Format,
                        decodeW,
                        decodeH,
                        nativeW,
                        nativeH,
                        probe,
                        buildWorking,
                        retainEncoded),
                    cancellation).ConfigureAwait(false),
                "wic"));
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            var leaf = Path.GetFileName(path);
            LastWicError = WicNative.WicDecoderOpen.Join(
                WicNative.WicDecoderOpen.Failed(WicNative.WicDecoderOpen.CreateAsync, ex),
                leaf);
            // COMPONENTNOTFOUND always expected. BADIMAGE only when the Store
            // codec is missing (.jxl → libjxl; .heic/.heif → probe HEIF
            // decoder). Corrupt HEIF with the codec installed still LogOnly,
            // same as JXR / AVIF / PNG.
            if (!WicNative.WicDecoderOpen.IsExpectedPresentMiss(ex.HResult, path))
            {
                ErrorReporter.LogOnly($"HdrWicDecode WIC present ({leaf})", ex);
            }

            // Caller (GalleryStillSurface) logs hdr-fail once with Done.Error.
            return Done(null);
        }
    }

    private static string ProbeBufferLabel(HdrProbe probe) =>
        probe.Kind switch
        {
            HdrKind.HdrJxl when probe.IsHlg => "hlg",
            HdrKind.HdrJxl when probe.IsPq => "pq",
            HdrKind.HdrJxr => "jxr",
            HdrKind.HdrAvif when probe.IsPq => "pq",
            HdrKind.HdrAvif => "avif",
            HdrKind.HdrExr => "exr",
            HdrKind.HdrRadiance => "hdr",
            _ when probe.IsPq => "pq",
            _ when probe.IsHlg => "hlg",
            _ => "n/a"
        };

    public static Task<HdrStats?> TryMeasureAsync(
        string path,
        HdrProbe probe,
        CancellationToken cancellation) =>
        TryMeasureAsync(path, probe, 0, 0, cancellation);

    /// <summary>
    /// CIE Y / MaxCLL from a downscaled or viewport-sized frame — never a
    /// native 16384² decode. File pixel size is still reported as native.
    /// </summary>
    public static async Task<HdrStats?> TryMeasureAsync(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        CancellationToken cancellation)
    {
        if (!CloudFile.Exists(path) || CloudFile.IsOnlineOnly(path))
        {
            return null;
        }

        if (probe.Kind == HdrKind.HdrAvif && PathSafe.IsAvif(path))
        {
            try
            {
                var avif = await Task.Run(
                    () => HdrAvifDecode.TryMeasure(
                        path, probe, viewportPixelWidth, viewportPixelHeight, cancellation),
                    cancellation).ConfigureAwait(false);
                if (avif is not null)
                {
                    return avif;
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Native libavif load/throw — fall through to WIC.
            }
        }

        if (HdrJxlPresent.ShouldPresentViaLibjxl(probe))
        {
            // Present/load already stamps native CIE Y / MaxCLL via
            // BuildPresentFrame — never a second full native float decode
            // (up to ~1 GB at PresentMaxPixels) on every open / next/prev.
            return null;
        }

        // Do not WIC-measure .jxl (no Store codec → COMPONENTNOTFOUND noise).
        if (HdrJxlPresent.SkipWicPresent(probe, path))
        {
            return null;
        }

        if (IsLinearFloatStill(probe, path))
        {
            return await Task.Run(
                () =>
                {
                    // Stats only: a tiny Fit decode keeps native stats without
                    // holding a native float frame (Radiance streams).
                    var frame = FromLinearFloatStill(
                        path, probe, 2, 2, ImageScaling.Fit, buildWorking: false);
                    return frame is null
                        ? (HdrStats?)null
                        : new HdrStats(
                            frame.MaxNits,
                            frame.AvgNits,
                            frame.MinNits,
                            frame.MaxScrgb,
                            frame.NativeWidth,
                            frame.NativeHeight);
                },
                cancellation).ConfigureAwait(false);
        }

        if (PngFile.ShouldDecodeManaged(probe))
        {
            try
            {
                var png = await Task.Run(
                    () => FromManagedPng(
                        path,
                        probe,
                        viewportPixelWidth,
                        viewportPixelHeight,
                        ImageScaling.Fit,
                        buildWorking: false,
                        cancellation),
                    cancellation).ConfigureAwait(false);
                if (png is not null)
                {
                    return new HdrStats(
                        png.MaxNits,
                        png.AvgNits,
                        png.MinNits,
                        png.MaxScrgb,
                        png.NativeWidth,
                        png.NativeHeight);
                }
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch
            {
                // Managed PNG failed — fall through to WIC.
            }
        }

        if (probe.Kind == HdrKind.HdrJxr)
        {
            var frame = await TryLoadJxrAsync(
                path,
                probe,
                viewportPixelWidth,
                viewportPixelHeight,
                ImageScaling.Fit,
                wantRgba: false,
                measure: true,
                cancellation,
                buildWorking: false).ConfigureAwait(false);
            return frame is null
                ? null
                : new HdrStats(
                    frame.MaxNits,
                    frame.AvgNits,
                    frame.MinNits,
                    frame.MaxScrgb,
                    frame.NativeWidth,
                    frame.NativeHeight);
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask().ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            using var stream = await file.OpenAsync(FileAccessMode.Read).AsTask().ConfigureAwait(false);
            cancellation.ThrowIfCancellationRequested();
            var decoder = await BitmapDecoder.CreateAsync(stream).AsTask().ConfigureAwait(false);
            var nativeW = (int)decoder.OrientedPixelWidth;
            var nativeH = (int)decoder.OrientedPixelHeight;
            if (nativeW <= 0 || nativeH <= 0 || nativeW > 16384 || nativeH > 16384)
            {
                return null;
            }

            var (decodeW, decodeH) = GalleryPresent.MeasureDecodeSize(
                nativeW, nativeH, viewportPixelWidth, viewportPixelHeight);
            if (decodeW <= 0 || decodeH <= 0)
            {
                decodeW = nativeW;
                decodeH = nativeH;
            }

            var pixels = await TryPixelsAsync(
                decoder, decodeW, decodeH, HdrColor.NeedsYuvConvert(probe.Kind), cancellation).ConfigureAwait(false);
            if (pixels is null)
            {
                return null;
            }

            cancellation.ThrowIfCancellationRequested();
            var packed = pixels.Value;
            return await Task.Run(
                () => Measure(packed.Data, packed.Format, decodeW, decodeH, nativeW, nativeH, probe, cancellation),
                cancellation).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// Packaged WinUI: <c>File</c> can be ACCESS_DENIED; <c>StorageFile</c>
    /// is the FutureAccessList broker. AVIF already reads Captures via
    /// <c>File.ReadAllBytes</c> — try that first, then the broker.
    /// </summary>
    private static async Task<byte[]?> TryReadLocalBytesAsync(
        string path,
        CancellationToken cancellation)
    {
        try
        {
            var bytes = await File.ReadAllBytesAsync(path, cancellation).ConfigureAwait(false);
            if (bytes.Length > 0)
            {
                return bytes;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            // Packaged path: File can miss the broker.
        }

        try
        {
            var file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation).ConfigureAwait(false);
            using var ras = await file.OpenReadAsync().AsTask(cancellation).ConfigureAwait(false);
            var size = ras.Size;
            if (size == 0 || size > 256L * 1024 * 1024)
            {
                return null;
            }

            var reader = new DataReader(ras.GetInputStreamAt(0));
            try
            {
                await reader.LoadAsync((uint)size).AsTask(cancellation).ConfigureAwait(false);
                var bytes = new byte[size];
                reader.ReadBytes(bytes);
                return bytes;
            }
            finally
            {
                reader.Dispose();
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return null;
        }
    }

    /// <summary>
    /// JXR: native WIC float / half / <c>1010102XR</c> first
    /// (filename / handle / memory), then <c>CLSID_WICWmpDecoder</c>
    /// via CoCreate / <c>DllGetClassObject</c> + <c>Initialize</c>
    /// (<c>wmp</c>) when the packaged factory catalog omits HD Photo.
    /// Next: <c>CreateAsync(stream)</c> and QI the WinRT decoder/frame
    /// for float CopyPixels, else <c>CreateStreamOverRandomAccessStream</c>
    /// (seek 0; stamp <c>rasStream</c> / <c>rasDecoder</c>, chained with
    /// prior QI / unorm). WinRT unorm clamps to scRGB 1.0 — do not
    /// present (<c>JxrWinrtClampsHdr</c> / <c>unorm</c>).
    /// </summary>
    private static async Task<HdrFrame?> TryLoadJxrAsync(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool wantRgba,
        bool measure,
        CancellationToken cancellation,
        bool buildWorking)
    {
        LastWicError = null;
        var bytes = await TryReadLocalBytesAsync(path, cancellation).ConfigureAwait(false);
        var native = await Task.Run(
            () => FromWicFloat(
                path,
                bytes,
                probe,
                viewportPixelWidth,
                viewportPixelHeight,
                scaling,
                wantRgba,
                measure,
                cancellation),
            cancellation).ConfigureAwait(false);
        if (native is not null)
        {
            LastWicError = null;
            return native;
        }

        var nativeError = LastWicError;
        try
        {
            var winrt = await TryLoadJxrWinrtAsync(
                path,
                probe,
                viewportPixelWidth,
                viewportPixelHeight,
                scaling,
                wantRgba,
                measure,
                cancellation,
                buildWorking).ConfigureAwait(false);
            if (winrt is not null)
            {
                LastWicError = null;
                return winrt;
            }
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LastWicError ??= WicNative.WicDecoderOpen.Failed(
                WicNative.WicDecoderOpen.CreateAsync,
                ex);
        }

        if (string.IsNullOrEmpty(LastWicError))
        {
            LastWicError = nativeError;
        }
        else if (!string.IsNullOrEmpty(nativeError))
        {
            // Keep native float-path (memory / wmp) ahead of WinRT QI/RAS.
            LastWicError = WicNative.WicDecoderOpen.Join(nativeError, LastWicError);
        }

        if (WicNative.WicDecoderOpen.IsPackagedNoFloatWall(LastWicError))
        {
            LastWicError = WicNative.WicDecoderOpen.MarkPackagedWall(LastWicError!);
        }

        return null;
    }

    private static async Task<HdrFrame?> TryLoadJxrWinrtAsync(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool wantRgba,
        bool measure,
        CancellationToken cancellation,
        bool buildWorking)
    {
        try
        {
            return await TryLoadJxrWinrtCoreAsync(
                path,
                probe,
                viewportPixelWidth,
                viewportPixelHeight,
                scaling,
                wantRgba,
                measure,
                cancellation,
                buildWorking).ConfigureAwait(false);
        }
        catch (Exception ex) when (WicNative.WicDecoderOpen.IsWrongThread(ex.HResult))
        {
            try
            {
                return await UiDispatch.RunTaskAsync(
                    () => TryLoadJxrWinrtCoreAsync(
                        path,
                        probe,
                        viewportPixelWidth,
                        viewportPixelHeight,
                        scaling,
                        wantRgba,
                        measure,
                        cancellation,
                        buildWorking)).ConfigureAwait(false);
            }
            catch (Exception retry) when (WicNative.WicDecoderOpen.IsWrongThread(retry.HResult))
            {
                LastWicError ??= WicNative.WicDecoderOpen.Failed(
                    WicNative.WicDecoderOpen.Qi,
                    retry);
                return null;
            }
        }
    }

    private static async Task<HdrFrame?> TryLoadJxrWinrtCoreAsync(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool wantRgba,
        bool measure,
        CancellationToken cancellation,
        bool buildWorking)
    {
        LastWicError = null;
        var file = await StorageFile.GetFileFromPathAsync(path).AsTask(cancellation);
        cancellation.ThrowIfCancellationRequested();
        using var stream = await file.OpenAsync(FileAccessMode.Read).AsTask(cancellation);
        cancellation.ThrowIfCancellationRequested();
        BitmapDecoder decoder;
        try
        {
            decoder = await BitmapDecoder.CreateAsync(stream).AsTask(cancellation);
        }
        catch (Exception ex) when (WicNative.WicDecoderOpen.IsWrongThread(ex.HResult))
        {
            throw;
        }
        catch (Exception ex)
        {
            LastWicError = WicNative.WicDecoderOpen.Failed(
                WicNative.WicDecoderOpen.CreateAsync,
                ex);
            return null;
        }

        BitmapFrame? bitmapFrame = null;
        try
        {
            bitmapFrame = await decoder.GetFrameAsync(0).AsTask(cancellation);
        }
        catch (Exception ex) when (WicNative.WicDecoderOpen.IsWrongThread(ex.HResult))
        {
            throw;
        }
        catch
        {
            // Frame optional; decoder QI next.
        }

        cancellation.ThrowIfCancellationRequested();
        var floatFrame = await Task.Run(
            () => WicCom.CopyFloatFromWinrt(
                decoder,
                bitmapFrame,
                stream,
                probe,
                viewportPixelWidth,
                viewportPixelHeight,
                scaling,
                wantRgba,
                measure,
                cancellation),
            cancellation).ConfigureAwait(false);
        if (floatFrame is not null)
        {
            return floatFrame;
        }

        var floatError = LastWicError;

        // Diagnostic only — unorm is never presented as HDR.
        var nativeW = (int)decoder.OrientedPixelWidth;
        var nativeH = (int)decoder.OrientedPixelHeight;
        if (nativeW > 0 && nativeH > 0 && nativeW <= 16384 && nativeH <= 16384)
        {
            var (decodeW, decodeH) = measure
                ? GalleryPresent.MeasureDecodeSize(
                    nativeW, nativeH, viewportPixelWidth, viewportPixelHeight)
                : GalleryPresent.PresentDecodeSize(
                    nativeW, nativeH, viewportPixelWidth, viewportPixelHeight, scaling);
            if (decodeW <= 0 || decodeH <= 0)
            {
                decodeW = nativeW;
                decodeH = nativeH;
            }

            var packed = await TryJxrSoftwareBitmapAsync(decoder, decodeW, decodeH, cancellation);
            if (packed is null)
            {
                packed = await TryJxrPixelDataAsync(decoder, decodeW, decodeH, cancellation);
            }

            if (packed is not null && GalleryPresent.JxrWinrtClampsHdr(packed.Value.Format))
            {
                LastWicError = !string.IsNullOrEmpty(floatError)
                    ? floatError
                    : WicNative.WicDecoderOpen.Failed(WicNative.WicDecoderOpen.UnormClamp);
                return null;
            }

            if (packed is not null)
            {
                cancellation.ThrowIfCancellationRequested();
                var copy = packed.Value;
                return await Task.Run(
                    () => FinishJxrFrame(
                        copy.Data,
                        copy.Format,
                        copy.Width,
                        copy.Height,
                        nativeW,
                        nativeH,
                        probe,
                        viewportPixelWidth,
                        viewportPixelHeight,
                        scaling,
                        wantRgba,
                        measure,
                        cancellation,
                        buildWorking),
                    cancellation);
            }
        }

        if (!string.IsNullOrEmpty(floatError))
        {
            LastWicError = floatError;
        }

        return null;
    }

    private static async Task<(byte[] Data, HdrPackedFormat Format, int Width, int Height)?> TryJxrSoftwareBitmapAsync(
        BitmapDecoder decoder,
        int decodeW,
        int decodeH,
        CancellationToken cancellation)
    {
        var transform = JxrTransform(decoder, decodeW, decodeH);
        foreach (var (format, alpha) in new[]
        {
            (BitmapPixelFormat.Rgba16, BitmapAlphaMode.Premultiplied),
            (BitmapPixelFormat.Unknown, BitmapAlphaMode.Premultiplied),
            (BitmapPixelFormat.Rgba8, BitmapAlphaMode.Premultiplied),
            (BitmapPixelFormat.Bgra8, BitmapAlphaMode.Premultiplied)
        })
        {
            cancellation.ThrowIfCancellationRequested();
            SoftwareBitmap? bitmap = null;
            try
            {
                bitmap = format == BitmapPixelFormat.Unknown
                    ? await decoder.GetSoftwareBitmapAsync().AsTask(cancellation)
                    : await decoder.GetSoftwareBitmapAsync(
                        format,
                        alpha,
                        transform,
                        ExifOrientationMode.RespectExifOrientation,
                        ColorManagementMode.DoNotColorManage).AsTask(cancellation);
            }
            catch (Exception ex) when (WicNative.WicDecoderOpen.IsWrongThread(ex.HResult))
            {
                throw;
            }
            catch (Exception ex)
            {
                LastWicError = WicNative.WicDecoderOpen.Failed(
                    WicNative.WicDecoderOpen.GetSoftwareBitmap,
                    ex);
                continue;
            }

            if (bitmap is null)
            {
                continue;
            }

            using (bitmap)
            {
                if (!TryMapSoftwareFormat(bitmap.BitmapPixelFormat, out var packed))
                {
                    LastWicError = WicNative.WicDecoderOpen.Failed(
                        WicNative.WicDecoderOpen.GetSoftwareBitmap);
                    continue;
                }

                var copied = CopySoftwareRgb(bitmap, packed);
                if (copied is not null)
                {
                    return (copied, packed, bitmap.PixelWidth, bitmap.PixelHeight);
                }
            }
        }

        return null;
    }

    private static async Task<(byte[] Data, HdrPackedFormat Format, int Width, int Height)?> TryJxrPixelDataAsync(
        BitmapDecoder decoder,
        int decodeW,
        int decodeH,
        CancellationToken cancellation)
    {
        var transform = JxrTransform(decoder, decodeW, decodeH);
        foreach (var (format, packed) in new[]
        {
            (BitmapPixelFormat.Rgba16, HdrPackedFormat.Rgba16),
            (BitmapPixelFormat.Rgba8, HdrPackedFormat.Rgba8),
            (BitmapPixelFormat.Bgra8, HdrPackedFormat.Bgra8)
        })
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var data = await decoder.GetPixelDataAsync(
                    format,
                    BitmapAlphaMode.Premultiplied,
                    transform,
                    ExifOrientationMode.RespectExifOrientation,
                    ColorManagementMode.DoNotColorManage).AsTask(cancellation);
                var bytes = data.DetachPixelData();
                if (HdrPixels.HasPackedData(bytes, packed, decodeW, decodeH))
                {
                    LastWicError = null;
                    return (bytes, packed, decodeW, decodeH);
                }
            }
            catch (Exception ex) when (WicNative.WicDecoderOpen.IsWrongThread(ex.HResult))
            {
                throw;
            }
            catch (Exception ex)
            {
                LastWicError = WicNative.WicDecoderOpen.Failed(
                    WicNative.WicDecoderOpen.GetPixelData,
                    ex);
            }
        }

        return null;
    }

    private static BitmapTransform JxrTransform(BitmapDecoder decoder, int decodeW, int decodeH)
    {
        var transform = new BitmapTransform();
        var sourceW = (int)decoder.PixelWidth;
        var sourceH = (int)decoder.PixelHeight;
        var orientedW = (int)decoder.OrientedPixelWidth;
        var orientedH = (int)decoder.OrientedPixelHeight;
        var (scaleW, scaleH) = HdrPixels.SourceScaleSize(
            sourceW, sourceH, orientedW, orientedH, decodeW, decodeH);
        if (scaleW > 0 && scaleH > 0 && (scaleW < sourceW || scaleH < sourceH))
        {
            transform.ScaledWidth = (uint)scaleW;
            transform.ScaledHeight = (uint)scaleH;
            // Fant matches thumb path — Linear aliased hist/preview on photo-like stills.
            transform.InterpolationMode = BitmapInterpolationMode.Fant;
        }

        return transform;
    }

    private static bool TryMapSoftwareFormat(BitmapPixelFormat format, out HdrPackedFormat packed)
    {
        switch (format)
        {
            case BitmapPixelFormat.Rgba16:
                packed = HdrPackedFormat.Rgba16;
                return true;
            case BitmapPixelFormat.Rgba8:
                packed = HdrPackedFormat.Rgba8;
                return true;
            case BitmapPixelFormat.Bgra8:
                packed = HdrPackedFormat.Bgra8;
                return true;
            default:
                packed = default;
                return false;
        }
    }

    private static byte[]? CopySoftwareRgb(SoftwareBitmap bitmap, HdrPackedFormat format)
    {
        try
        {
            using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
            if (buffer.GetPlaneCount() < 1)
            {
                LastWicError = WicNative.WicDecoderOpen.Failed(
                    WicNative.WicDecoderOpen.LockBuffer);
                return null;
            }

            var desc = buffer.GetPlaneDescription(0);
            using var reference = buffer.CreateReference();
            var access = reference.As<IMemoryBufferByteAccess>();
            access.GetBuffer(out var ptr, out var capacity);
            if (ptr == IntPtr.Zero || capacity == 0)
            {
                LastWicError = WicNative.WicDecoderOpen.Failed(
                    WicNative.WicDecoderOpen.LockBuffer);
                return null;
            }

            var raw = new byte[(int)capacity];
            Marshal.Copy(ptr, raw, 0, raw.Length);
            var bpp = HdrPixels.BytesPerPixel(format);
            if (bpp <= 0)
            {
                LastWicError = WicNative.WicDecoderOpen.Failed(
                    WicNative.WicDecoderOpen.LockBuffer);
                return null;
            }

            var stride = bitmap.PixelWidth * bpp;
            var dest = new byte[stride * bitmap.PixelHeight];
            for (var row = 0; row < bitmap.PixelHeight; row++)
            {
                var src = desc.StartIndex + (row * desc.Stride);
                if (src < 0 || src + stride > raw.Length)
                {
                    LastWicError = WicNative.WicDecoderOpen.Failed(
                        WicNative.WicDecoderOpen.LockBuffer);
                    return null;
                }

                System.Buffer.BlockCopy(raw, src, dest, row * stride, stride);
            }

            LastWicError = null;
            return dest;
        }
        catch (Exception ex) when (WicNative.WicDecoderOpen.IsWrongThread(ex.HResult))
        {
            throw;
        }
        catch (Exception ex)
        {
            LastWicError = WicNative.WicDecoderOpen.Failed(
                WicNative.WicDecoderOpen.LockBuffer,
                ex);
            return null;
        }
    }

    private static HdrFrame? FinishJxrFrame(
        byte[] data,
        HdrPackedFormat format,
        int width,
        int height,
        int nativeWidth,
        int nativeHeight,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool wantRgba,
        bool measure,
        CancellationToken cancellation,
        bool buildWorking)
    {
        var converted = Convert(data, format, width, height, probe, wantRgba, cancellation);
        if (converted is null)
        {
            LastWicError = "WIC convert failed";
            return null;
        }

        var rgba = converted.Value.Rgba;
        var (decodeW, decodeH) = measure
            ? GalleryPresent.MeasureDecodeSize(
                nativeWidth, nativeHeight, viewportPixelWidth, viewportPixelHeight)
            : GalleryPresent.PresentDecodeSize(
                nativeWidth, nativeHeight, viewportPixelWidth, viewportPixelHeight, scaling);
        // S2: decide scale first — don't build native Working then discard on Fit/thumb.
        var willScale = wantRgba && rgba is not null && decodeW > 0 && decodeH > 0
            && (decodeW != width || decodeH != height);
        var (working, workingOpts) = wantRgba && !measure && buildWorking && !willScale
            ? TryBuildWorking(data, format, width, height, probe, buildWorking: true)
            : (null, null);

        if (willScale)
        {
            // Float fallback when WIC did not Fant-scale (managed / rebuild paths).
            rgba = HdrPixels.FilteredScaleScrgb(rgba!, width, height, decodeW, decodeH);
            width = decodeW;
            height = decodeH;
        }

        LastWicError = null;
        return new HdrFrame
        {
            ScrgbRgba = rgba ?? [],
            Width = width,
            Height = height,
            NativeWidth = nativeWidth,
            NativeHeight = nativeHeight,
            MaxNits = converted.Value.MaxNits,
            AvgNits = converted.Value.AvgNits,
            MinNits = converted.Value.MinNits,
            MaxScrgb = converted.Value.MaxScrgb,
            MaxScrgbChannel = converted.Value.MaxScrgbChannel,
            Working = working,
            WorkingOptions = workingOpts
        };
    }

    private static HdrFrame? FromWicFloat(
        string path,
        byte[]? bytes,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool wantRgba,
        bool measure,
        CancellationToken cancellation)
    {
        LastWicError = null;
        try
        {
            cancellation.ThrowIfCancellationRequested();
            var packed = WicCom.CopyRgba(path, bytes, cancellation);
            if (packed is null)
            {
                LastWicError ??= "WIC copy failed";
                return null;
            }

            cancellation.ThrowIfCancellationRequested();
            var converted = Convert(
                packed.Value.Data,
                packed.Value.Format,
                packed.Value.Width,
                packed.Value.Height,
                probe,
                wantRgba,
                cancellation);
            if (converted is null)
            {
                LastWicError = "WIC convert failed";
                return null;
            }

            var rgba = converted.Value.Rgba;
            var width = packed.Value.Width;
            var height = packed.Value.Height;
            if (wantRgba && rgba is not null && packed.Value.Orientation is >= 2 and <= 8)
            {
                (rgba, width, height) = HdrPixels.OrientScrgbRgba(
                    rgba, packed.Value.Width, packed.Value.Height, packed.Value.Orientation);
            }
            else
            {
                (width, height) = HdrPixels.OrientedSize(
                    packed.Value.Width, packed.Value.Height, packed.Value.Orientation);
            }

            var (decodeW, decodeH) = measure
                ? GalleryPresent.MeasureDecodeSize(
                    packed.Value.NativeWidth,
                    packed.Value.NativeHeight,
                    viewportPixelWidth,
                    viewportPixelHeight)
                : GalleryPresent.PresentDecodeSize(
                    packed.Value.NativeWidth,
                    packed.Value.NativeHeight,
                    viewportPixelWidth,
                    viewportPixelHeight,
                    scaling);
            if (wantRgba && rgba is not null && decodeW > 0 && decodeH > 0
                && (decodeW != width || decodeH != height))
            {
                rgba = HdrPixels.FilteredScaleScrgb(rgba, width, height, decodeW, decodeH);
                width = decodeW;
                height = decodeH;
            }

            LastWicError = null;
            return new HdrFrame
            {
                ScrgbRgba = rgba ?? [],
                Width = width,
                Height = height,
                NativeWidth = packed.Value.NativeWidth,
                NativeHeight = packed.Value.NativeHeight,
                MaxNits = converted.Value.MaxNits,
                AvgNits = converted.Value.AvgNits,
                MinNits = converted.Value.MinNits,
                MaxScrgb = converted.Value.MaxScrgb,
                MaxScrgbChannel = converted.Value.MaxScrgbChannel
            };
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            LastWicError = "WIC throw " + ex.GetType().Name;
            return null;
        }
    }

    /// <summary>Radiance RGBE and OpenEXR: in-house decoders straight to linear scRGB.</summary>
    private static bool IsLinearFloatStill(HdrProbe probe, string path) =>
        probe.Kind is HdrKind.HdrRadiance or HdrKind.HdrExr
        || PathSafe.IsRadiance(path);

    /// <summary>
    /// HDR JPEG XL via bundled libjxl (same natives as mosaic thumbs). WIC /
    /// <c>BitmapImage</c> leave PQ as a washed SDR preview — do not fall back
    /// to those when libjxl fails. Caps at <see cref="HdrJxlPresent.PresentMaxPixels"/>.
    /// </summary>
    private static HdrFrame? FromJxlStill(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        CancellationToken cancellation,
        bool buildWorking)
    {
        cancellation.ThrowIfCancellationRequested();
        // R3: skip Working when PresentDecodeSize will box-scale — Finish used
        // to build ≤256 MB then FromJxlStill dropped it after the fact.
        var wantWorking = buildWorking;
        if (buildWorking && ImageDimensions.TryRead(path) is { } native)
        {
            wantWorking = GalleryPresent.ShouldBuildWorkingAtPresentSize(
                buildWorking,
                native.Width,
                native.Height,
                viewportPixelWidth,
                viewportPixelHeight,
                scaling);
        }

        var decoded = JxlDecode.TryDecodeFile(
            path,
            HdrJxlPresent.PresentMaxPixels,
            probe.Transfer,
            probe.CicpPrimaries,
            wantWorking,
            cancellation);
        if (decoded is null)
        {
            LastWicError = "jxl null";
            SdrTonemapLog.TryAppendViewer(path, "libjxl-fail", "n/a");
            return null;
        }

        // Log as soon as libjxl normalize finishes — Presenter SDR tonemap may
        // never run (hdr-display, present cancel, or ImgStill fallback).
        SdrTonemapLog.TryAppendViewer(
            path,
            "libjxl-decode",
            HdrJxlPresent.BufferTransferLabel(decoded.BufferTransfer),
            decoded.IntensityTarget,
            decoded.ScaleApplied);

        cancellation.ThrowIfCancellationRequested();
        var frame = HdrJxlPresent.BuildPresentFrame(
            decoded.Rgba,
            decoded.Width,
            decoded.Height,
            viewportPixelWidth,
            viewportPixelHeight,
            scaling,
            cancellation);
        if (frame is null)
        {
            LastWicError = "jxl null";
            SdrTonemapLog.TryAppendViewer(
                path,
                "libjxl-frame-fail",
                HdrJxlPresent.BufferTransferLabel(decoded.BufferTransfer),
                decoded.IntensityTarget,
                decoded.ScaleApplied);
            return null;
        }

        // Fit/Fill keep the viewport buffer only (native float dropped with
        // decoded). Actual/1:1 keeps native up to PresentMaxPixels (~1 GB).
        // B2: drop native-size Working when present was box-scaled (lazy at P3).
        var working = decoded.Working;
        var workingOpts = decoded.WorkingOptions;
        if (working is not null
            && (frame.Width != decoded.Width || frame.Height != decoded.Height))
        {
            working = null;
            workingOpts = null;
        }

        return new HdrFrame
        {
            ScrgbRgba = frame.ScrgbRgba,
            Width = frame.Width,
            Height = frame.Height,
            NativeWidth = decoded.Width,
            NativeHeight = decoded.Height,
            MaxNits = frame.MaxNits,
            AvgNits = frame.AvgNits,
            MinNits = frame.MinNits,
            MaxScrgb = frame.MaxScrgb,
            MaxScrgbChannel = frame.MaxScrgbChannel,
            PresentDecoder = "libjxl",
            SourcePath = path,
            IntensityTarget = decoded.IntensityTarget,
            IntensityScale = decoded.ScaleApplied,
            BufferTransfer = decoded.BufferTransfer,
            Working = working,
            WorkingOptions = workingOpts
        };
    }

    /// <summary>
    /// HDR PNG (cICP PQ/HLG): inflate IDAT ourselves so WinRT WIC cannot
    /// color-manage the frame to 8-bit sRGB before we apply PQ/HLG → scRGB.
    /// </summary>
    private static HdrFrame? FromManagedPng(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool buildWorking,
        CancellationToken cancellation = default,
        bool retainEncoded = false)
    {
        var encoded = PngFile.TryDecodeEncodedRgba(path, cancellation);
        if (encoded is null)
        {
            return null;
        }

        cancellation.ThrowIfCancellationRequested();

        var nativeW = encoded.Value.Width;
        var nativeH = encoded.Value.Height;
        var (decodeW, decodeH) = GalleryPresent.PresentDecodeSize(
            nativeW, nativeH, viewportPixelWidth, viewportPixelHeight, scaling);
        if (decodeW <= 0 || decodeH <= 0)
        {
            decodeW = nativeW;
            decodeH = nativeH;
        }

        // S2: skip Working when Fit/thumb will box-scale the present frame.
        var willScale = decodeW < nativeW || decodeH < nativeH;
        var frame = ToScrgb(
            encoded.Value.Data,
            encoded.Value.Format,
            nativeW,
            nativeH,
            nativeW,
            nativeH,
            probe,
            buildWorking && !willScale,
            retainEncoded);
        if (frame is null)
        {
            return null;
        }

        if (willScale)
        {
            return new HdrFrame
            {
                ScrgbRgba = HdrPixels.FilteredScaleScrgb(frame.ScrgbRgba, nativeW, nativeH, decodeW, decodeH),
                Width = decodeW,
                Height = decodeH,
                NativeWidth = nativeW,
                NativeHeight = nativeH,
                MaxNits = frame.MaxNits,
                AvgNits = frame.AvgNits,
                MinNits = frame.MinNits,
                MaxScrgb = frame.MaxScrgb,
                MaxScrgbChannel = frame.MaxScrgbChannel
            };
        }

        return frame;
    }

    /// <summary>
    /// P2: packed encoded / linear floats → <see cref="NormalizedFrame"/>.
    /// YUV / identity-GBR packed paths are skipped (legacy Convert remaps those;
    /// Working would see unmapped channels). Failures never throw.
    /// </summary>
    private static (NormalizedFrame? Working, NormalizeOptions? Options) TryBuildWorking(
        byte[] data,
        HdrPackedFormat format,
        int width,
        int height,
        HdrProbe probe,
        bool buildWorking)
    {
        var (working, opts, _) = TryUnpackNormalizeSource(
            data, format, width, height, probe, buildWorking, retainEncoded: false);
        return (working, opts);
    }

    /// <summary>
    /// Unpack packed WIC floats for Normalize. <paramref name="retainEncoded"/>
    /// keeps the source buffer even when Working is skipped (Smooth ≤64MP).
    /// </summary>
    private static (NormalizedFrame? Working, NormalizeOptions? Options, float[]? Encoded)
        TryUnpackNormalizeSource(
            byte[] data,
            HdrPackedFormat format,
            int width,
            int height,
            HdrProbe probe,
            bool buildWorking,
            bool retainEncoded)
    {
        var wantWorking = buildWorking
            && ImagingStillNormalize.FitsWorkingBudget(width, height);
        if (!wantWorking && !retainEncoded)
        {
            return (null, null, null);
        }

        try
        {
            var count = width * height;
            if (count <= 0 || !HdrPixels.HasPackedData(data, format, width, height))
            {
                return (null, null, null);
            }

            var identity = HdrColor.IsIdentityMatrix(probe.CicpMatrix);
            if (HdrPixels.IsYuv(format)
                || HdrPixels.TreatAsYuv(format, HdrColor.NeedsYuvConvert(probe.Kind), identity))
            {
                return (null, null, null);
            }

            var encoded = new float[count * 4];
            for (var i = 0; i < count; i++)
            {
                HdrPixels.Read(data, i, format, out var r, out var g, out var b, out var a);
                var o = i * 4;
                encoded[o] = r;
                encoded[o + 1] = g;
                encoded[o + 2] = b;
                encoded[o + 3] = a;
            }

            // Float/half JXR and 1010102XR are already linear scRGB.
            var linearScrgb = format is HdrPackedFormat.RgbaFloat or HdrPackedFormat.RgbFloat
                or HdrPackedFormat.RgbFloatPadded or HdrPackedFormat.RgbaHalf
                or HdrPackedFormat.RgbHalf or HdrPackedFormat.RgbHalfPadded
                or HdrPackedFormat.Rgba1010102Xr
                || probe.Transfer == HdrTransfer.Scrgb;
            var opts = linearScrgb
                ? ImagingStillNormalize.OptionsForJxr(probe.MaxCllNits)
                : ImagingStillNormalize.OptionsForEncoded(
                    probe.Transfer, probe.CicpPrimaries, probe.MaxCllNits);

            NormalizedFrame? working = null;
            if (wantWorking)
            {
                working = ImagingStillNormalize.TryRun(encoded, width, height, opts);
            }

            return (working, opts, retainEncoded || working is not null ? encoded : null);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            return (null, null, null);
        }
    }

    /// <summary>
    /// Decode at the present size (as the WIC paths do): Radiance box-filters
    /// while streaming scanlines, so huge panoramas never hold the native
    /// float frame; EXR decodes native then box-scales. Stats stay native.
    /// P2 also fills <see cref="HdrFrame.Working"/> from scene-linear floats.
    /// </summary>
    private static HdrFrame? FromLinearFloatStill(
        string path,
        HdrProbe probe,
        int viewportPixelWidth,
        int viewportPixelHeight,
        ImageScaling scaling,
        bool buildWorking)
    {
        try
        {
            RadianceFrame? frame;
            int nativeW;
            int nativeH;
            NormalizedFrame? working = null;
            NormalizeOptions? workingOpts = null;
            if (probe.Kind == HdrKind.HdrExr || PathSafe.IsExr(path))
            {
                var bytes = File.ReadAllBytes(path);
                // Scene-linear for Imaging; present still needs Rec.709 scRGB.
                var scene = ExrFile.TryDecode(bytes, convertToRec709: false);
                if (scene is null)
                {
                    return null;
                }

                nativeW = scene.Width;
                nativeH = scene.Height;
                var (dw, dh) = GalleryPresent.PresentDecodeSize(
                    nativeW, nativeH, viewportPixelWidth, viewportPixelHeight, scaling);
                // S2: decide scale first — Fit/thumb must not build then discard Working.
                var willScale = dw > 0 && dh > 0 && (dw < nativeW || dh < nativeH);

                // R4: sanitize → Working → in-place convert → stats (testable helper).
                // OptionsForExr is lazy inside Run's try/catch.
                var built = ExrPresentWorking.Run(
                    scene.Rgba,
                    scene.Width,
                    scene.Height,
                    ExrFile.TryReadChromaticities(bytes),
                    bytes,
                    buildWorking && !willScale);
                working = built.Working;
                workingOpts = built.WorkingOptions;
                frame = built.Stats;

                if (willScale)
                {
                    frame = new RadianceFrame
                    {
                        ScrgbRgba = HdrPixels.FilteredScaleScrgb(frame.ScrgbRgba, nativeW, nativeH, dw, dh),
                        Width = dw,
                        Height = dh,
                        MaxNits = frame.MaxNits,
                        AvgNits = frame.AvgNits,
                        MinNits = frame.MinNits,
                        MaxScrgb = frame.MaxScrgb,
                        MaxScrgbChannel = frame.MaxScrgbChannel
                    };
                }
            }
            else
            {
                using var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
                var size = RadianceFile.TryReadSize(stream);
                if (size is null)
                {
                    return null;
                }

                (nativeW, nativeH) = size.Value;
                var (dw, dh) = GalleryPresent.PresentDecodeSize(
                    nativeW, nativeH, viewportPixelWidth, viewportPixelHeight, scaling);
                stream.Position = 0;
                frame = RadianceFile.TryDecode(stream, dw, dh);
                // Radiance already decodes at present size — skip Working for thumbs.
                if (buildWorking && frame is not null)
                {
                    try
                    {
                        workingOpts = ImagingStillNormalize.OptionsForRadiance();
                        working = ImagingStillNormalize.TryRun(
                            frame.ScrgbRgba, frame.Width, frame.Height, workingOpts.Value);
                        if (working is null)
                        {
                            workingOpts = null;
                        }
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        working = null;
                        workingOpts = null;
                    }
                }
            }

            if (frame is null)
            {
                return null;
            }

            return new HdrFrame
            {
                ScrgbRgba = frame.ScrgbRgba,
                Width = frame.Width,
                Height = frame.Height,
                NativeWidth = nativeW,
                NativeHeight = nativeH,
                MaxNits = frame.MaxNits,
                AvgNits = frame.AvgNits,
                MinNits = frame.MinNits,
                MaxScrgb = frame.MaxScrgb,
                MaxScrgbChannel = frame.MaxScrgbChannel,
                Working = working,
                WorkingOptions = workingOpts
            };
        }
        catch
        {
            return null;
        }
    }

    private static async Task<(byte[] Data, HdrPackedFormat Format)?> TryPixelsAsync(
        BitmapDecoder decoder,
        int width,
        int height,
        bool preferYuv,
        CancellationToken cancellation)
    {
        var transform = new BitmapTransform();
        var sourceW = (int)decoder.PixelWidth;
        var sourceH = (int)decoder.PixelHeight;
        var orientedW = (int)decoder.OrientedPixelWidth;
        var orientedH = (int)decoder.OrientedPixelHeight;
        var (scaleW, scaleH) = HdrPixels.SourceScaleSize(
            sourceW, sourceH, orientedW, orientedH, width, height);
        if (scaleW > 0 && scaleH > 0 && (scaleW < sourceW || scaleH < sourceH))
        {
            transform.ScaledWidth = (uint)scaleW;
            transform.ScaledHeight = (uint)scaleH;
            // Fant for reduced Fit present / Smooth arm preview + Info hist.
            transform.InterpolationMode = BitmapInterpolationMode.Fant;
        }

        if (preferYuv)
        {
            foreach (var (wic, packed) in new[]
            {
                (BitmapPixelFormat.P010, HdrPackedFormat.P010),
                (BitmapPixelFormat.Nv12, HdrPackedFormat.Nv12),
                (BitmapPixelFormat.Yuy2, HdrPackedFormat.Yuy2)
            })
            {
                cancellation.ThrowIfCancellationRequested();
                var yuv = await TryYuvAsync(decoder, wic, packed, transform, width, height).ConfigureAwait(false);
                if (yuv is not null)
                {
                    return yuv;
                }
            }
        }

        foreach (var (wic, packed) in new[]
        {
            (BitmapPixelFormat.Rgba16, HdrPackedFormat.Rgba16),
            (BitmapPixelFormat.Rgba8, HdrPackedFormat.Rgba8),
            (BitmapPixelFormat.Bgra8, HdrPackedFormat.Bgra8)
        })
        {
            cancellation.ThrowIfCancellationRequested();
            try
            {
                var data = await decoder.GetPixelDataAsync(
                    wic,
                    BitmapAlphaMode.Premultiplied,
                    transform,
                    ExifOrientationMode.RespectExifOrientation,
                    ColorManagementMode.DoNotColorManage).AsTask().ConfigureAwait(false);
                return (data.DetachPixelData(), packed);
            }
            catch
            {
                // Try the next pixel format.
            }
        }

        return null;
    }

    private static async Task<(byte[] Data, HdrPackedFormat Format)?> TryYuvAsync(
        BitmapDecoder decoder,
        BitmapPixelFormat wic,
        HdrPackedFormat packed,
        BitmapTransform transform,
        int width,
        int height)
    {
        try
        {
            var data = await decoder.GetPixelDataAsync(
                wic,
                BitmapAlphaMode.Ignore,
                transform,
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.DoNotColorManage).AsTask().ConfigureAwait(false);
            var bytes = data.DetachPixelData();
            if (HdrPixels.HasPackedData(bytes, packed, width, height))
            {
                return (bytes, packed);
            }
        }
        catch
        {
            // SoftwareBitmap planes next.
        }

        try
        {
            using var bitmap = await decoder.GetSoftwareBitmapAsync(
                wic,
                BitmapAlphaMode.Ignore,
                transform,
                ExifOrientationMode.RespectExifOrientation,
                ColorManagementMode.DoNotColorManage).AsTask().ConfigureAwait(false);
            var tight = CopyYuvPlanes(bitmap, packed);
            if (tight is not null && HdrPixels.HasPackedData(tight, packed, width, height))
            {
                return (tight, packed);
            }
        }
        catch
        {
            // Caller tries the next YUV / RGB format.
        }

        return null;
    }

    private static byte[]? CopyYuvPlanes(SoftwareBitmap bitmap, HdrPackedFormat format)
    {
        using var buffer = bitmap.LockBuffer(BitmapBufferAccessMode.Read);
        if (buffer.GetPlaneCount() < 2)
        {
            return null;
        }

        var yDesc = buffer.GetPlaneDescription(0);
        var uvDesc = buffer.GetPlaneDescription(1);
        using var reference = buffer.CreateReference();
        var access = reference.As<IMemoryBufferByteAccess>();
        access.GetBuffer(out var ptr, out var capacity);
        if (ptr == IntPtr.Zero || capacity == 0)
        {
            return null;
        }

        var raw = new byte[(int)capacity];
        Marshal.Copy(ptr, raw, 0, raw.Length);
        var yStride = format == HdrPackedFormat.P010 ? yDesc.Width * 2 : yDesc.Width;
        var uvStride = format == HdrPackedFormat.P010 ? uvDesc.Width * 2 : uvDesc.Width;
        var yBytes = yStride * yDesc.Height;
        var uvBytes = uvStride * uvDesc.Height;
        var dest = new byte[yBytes + uvBytes];
        for (var row = 0; row < yDesc.Height; row++)
        {
            var src = yDesc.StartIndex + (row * yDesc.Stride);
            System.Buffer.BlockCopy(raw, src, dest, row * yStride, yStride);
        }

        for (var row = 0; row < uvDesc.Height; row++)
        {
            var src = uvDesc.StartIndex + (row * uvDesc.Stride);
            System.Buffer.BlockCopy(raw, src, dest, yBytes + (row * uvStride), uvStride);
        }

        return dest;
    }

    private static HdrFrame? ToScrgb(
        byte[] data,
        HdrPackedFormat format,
        int width,
        int height,
        int nativeWidth,
        int nativeHeight,
        HdrProbe probe,
        bool buildWorking,
        bool retainEncoded = false)
    {
        var (working, workingOpts, encoded) = TryUnpackNormalizeSource(
            data, format, width, height, probe, buildWorking, retainEncoded);

        // Smooth retainEncoded: keep EncodedRgba only — skip ScrgbRgba (~1GB @ 60MP).
        if (retainEncoded && encoded is { Length: > 0 } && workingOpts is not null)
        {
            return new HdrFrame
            {
                ScrgbRgba = [],
                Width = width,
                Height = height,
                NativeWidth = nativeWidth,
                NativeHeight = nativeHeight,
                MaxNits = 0,
                AvgNits = 0,
                MinNits = 0,
                MaxScrgb = 0,
                MaxScrgbChannel = '\0',
                Working = working,
                WorkingOptions = workingOpts,
                EncodedRgba = encoded
            };
        }

        var converted = Convert(data, format, width, height, probe, wantRgba: true, default);
        if (converted is null)
        {
            return null;
        }

        return new HdrFrame
        {
            ScrgbRgba = converted.Value.Rgba!,
            Width = width,
            Height = height,
            NativeWidth = nativeWidth,
            NativeHeight = nativeHeight,
            MaxNits = converted.Value.MaxNits,
            AvgNits = converted.Value.AvgNits,
            MinNits = converted.Value.MinNits,
            MaxScrgb = converted.Value.MaxScrgb,
            MaxScrgbChannel = converted.Value.MaxScrgbChannel,
            Working = working,
            WorkingOptions = workingOpts,
            EncodedRgba = encoded
        };
    }

    private static HdrStats? Measure(
        byte[] data,
        HdrPackedFormat format,
        int width,
        int height,
        int nativeWidth,
        int nativeHeight,
        HdrProbe probe,
        CancellationToken cancellation)
    {
        var converted = Convert(data, format, width, height, probe, wantRgba: false, cancellation);
        return converted is null
            ? null
            : new HdrStats(
                converted.Value.MaxNits,
                converted.Value.AvgNits,
                converted.Value.MinNits,
                converted.Value.MaxScrgb,
                nativeWidth,
                nativeHeight);
    }

    private static (float[]? Rgba, float MaxNits, float AvgNits, float MinNits, float MaxScrgb, char MaxScrgbChannel)? Convert(
        byte[] data,
        HdrPackedFormat format,
        int width,
        int height,
        HdrProbe probe,
        bool wantRgba,
        CancellationToken cancellation)
    {
        var count = width * height;
        if (count <= 0 || !HdrPixels.HasPackedData(data, format, width, height))
        {
            return null;
        }

        var identity = HdrColor.IsIdentityMatrix(probe.CicpMatrix);
        var yuv = HdrPixels.TreatAsYuv(format, HdrColor.NeedsYuvConvert(probe.Kind), identity);
        if (yuv && !HdrPixels.IsYuv(format) && IsRgbLumaOnly(data, format, count))
        {
            // Y in R, G=B=0 — WIC dropped chroma (common for matrix=0
            // 4:4:4: P010/Yuy2 unavailable, Rgba16 is luma-only). Do not
            // present Sacb0y’s red tint, or identity GBR’s green (Y→G).
            // Fall back to SDR preview until a real 3-channel buffer exists.
            return null;
        }

        var rgba = wantRgba ? new float[count * 4] : null;
        var maxY = 0f;
        var minY = float.MaxValue;
        var sumY = 0.0;
        var maxScrgb = 0f;
        var maxR = 0f;
        var maxG = 0f;
        var maxB = 0f;
        for (var i = 0; i < count; i++)
        {
            if (!wantRgba && (i & 0x3FFF) == 0)
            {
                cancellation.ThrowIfCancellationRequested();
            }

            float sr;
            float sg;
            float sb;
            float a;
            float nitsY;
            if (yuv)
            {
                var x = i % width;
                var y = i / width;
                HdrPixels.ReadYuvPackedRgb(data, width, height, x, y, format, out var luma, out var u, out var v);
                HdrColor.YuvToRgb(
                    luma,
                    u,
                    v,
                    probe.CicpMatrix ?? 9,
                    probe.FullRange ?? true,
                    out var er,
                    out var eg,
                    out var eb);
                HdrColor.EncodedRgbToScrgb(er, eg, eb, probe.Transfer, probe.CicpPrimaries, out sr, out sg, out sb);
                a = 1f;
                nitsY = HdrColor.SourcePrimaryNitsY(er, eg, eb, probe.Transfer, probe.CicpPrimaries);
            }
            else
            {
                HdrPixels.Read(data, i, format, out var r, out var g, out var b, out a);
                EncodedRgbToPresent(r, g, b, probe, out sr, out sg, out sb, out nitsY);
            }

            maxY = Math.Max(maxY, nitsY);
            minY = Math.Min(minY, nitsY);
            sumY += nitsY;
            maxScrgb = Math.Max(maxScrgb, Math.Max(sr, Math.Max(sg, sb)));
            maxR = Math.Max(maxR, sr);
            maxG = Math.Max(maxG, sg);
            maxB = Math.Max(maxB, sb);
            if (rgba is not null)
            {
                var o = i * 4;
                rgba[o] = sr;
                rgba[o + 1] = sg;
                rgba[o + 2] = sb;
                rgba[o + 3] = a;
            }
        }

        if (maxY <= 0)
        {
            maxY = 0;
            minY = 0;
        }
        else if (minY == float.MaxValue)
        {
            minY = 0;
        }

        return (rgba, maxY, (float)(sumY / count), minY, maxScrgb,
            maxScrgb <= 0 ? '\0' : GalleryPresent.PeakChannel(maxR, maxG, maxB));
    }

    /// <summary>
    /// PNG path stays EncodedToNits + BT.2020→709 (Sacb0y: HDR PNGs look
    /// right). AVIF/JXL/JXR/other use SKIV EncodedRgbToScrgb (JXR is
    /// already linear scRGB).
    /// </summary>
    private static void EncodedRgbToPresent(
        float r,
        float g,
        float b,
        HdrProbe probe,
        out float sr,
        out float sg,
        out float sb,
        out float nitsY)
    {
        var transfer = probe.Transfer;
        if (probe.Kind is HdrKind.HdrPng or HdrKind.WideGamutPng)
        {
            GalleryPresent.PngEncodedToScrgb(r, g, b, transfer, probe.CicpPrimaries, out sr, out sg, out sb, out nitsY);
            return;
        }

        HdrColor.EncodedRgbToScrgb(r, g, b, transfer, probe.CicpPrimaries, out sr, out sg, out sb);
        nitsY = HdrColor.SourcePrimaryNitsY(r, g, b, transfer, probe.CicpPrimaries);
    }

    private static bool IsRgbLumaOnly(byte[] data, HdrPackedFormat format, int count)
    {
        var maxR = 0f;
        var maxG = 0f;
        var maxB = 0f;
        var step = Math.Max(1, count / 4096);
        for (var i = 0; i < count; i += step)
        {
            HdrPixels.Read(data, i, format, out var r, out var g, out var b, out _);
            maxR = Math.Max(maxR, r);
            maxG = Math.Max(maxG, g);
            maxB = Math.Max(maxB, b);
        }

        return HdrColor.IsLumaInRedOnly([maxR], [maxG], [maxB]);
    }

    /// <summary>
    /// Native WIC factory / decoder. WinRT <c>BitmapDecoder.GetPixelDataAsync</c>
    /// cannot request float or half formats.
    /// </summary>
    private static class WicCom
    {
        private static readonly Guid ClsidFactory = new("cacaf262-9370-4615-a13b-9f5539da4c0a");
        private static readonly Guid ClsidFactory2 = new("317d06e8-5f24-433d-bdf7-79ce68d8abc2");
        private static readonly Guid IidFactory = new("ec5ec8a9-c395-4314-9c77-54d7a935ff70");
        private const uint GenericRead = 0x80000000;
        private const uint ClsctxInproc = 1;

        public static (byte[] Data, HdrPackedFormat Format, int Width, int Height, int NativeWidth, int NativeHeight, uint Orientation)? CopyRgba(
            string path,
            byte[]? bytes,
            CancellationToken cancellation)
        {
            WicNative.IWICImagingFactory? factory = null;
            WicNative.IWICBitmapDecoder? decoder = null;
            WicNative.IWICBitmapFrameDecode? frame = null;
            DecoderOpenHold? streamKeep = null;
            try
            {
                factory = CreateFactory();
                if (!TryOpenDecoder(factory, path, bytes, out decoder, out frame, out streamKeep)
                    || (decoder is null && frame is null))
                {
                    LastWicError ??= WicNative.WicDecoderOpen.Failed("open");
                    return null;
                }

                if (frame is null)
                {
                    decoder!.GetFrame(0, out frame);
                }

                return CopyOpenedFrame(factory, frame, cancellation);
            }
            finally
            {
                Release(frame);
                Release(decoder);
                Release(factory);
                streamKeep?.Dispose();
            }
        }

        /// <summary>
        /// Packaged: <c>CreateAsync(stream)</c> already opened JXR.
        /// QI <c>IWinRTObject.ThisPtr</c> to <c>IWICBitmapDecoder</c> /
        /// frame and CopyPixels float/half. Else wrap the RAS as
        /// <c>IStream</c> and <c>CreateDecoderFromStream</c>.
        /// </summary>
        public static HdrFrame? CopyFloatFromWinrt(
            BitmapDecoder sniffDecoder,
            BitmapFrame? sniffFrame,
            IRandomAccessStream ras,
            HdrProbe probe,
            int viewportPixelWidth,
            int viewportPixelHeight,
            ImageScaling scaling,
            bool wantRgba,
            bool measure,
            CancellationToken cancellation)
        {
            WicNative.IWICImagingFactory? factory = null;
            WicNative.IWICBitmapDecoder? decoder = null;
            WicNative.IWICBitmapFrameDecode? frame = null;
            IntPtr istream = IntPtr.Zero;
            try
            {
                factory = CreateFactory();
                var qiHr = unchecked((int)WicNative.WicDecoderOpen.NoInterface);
                decoder = QueryWinrtCom<WicNative.IWICBitmapDecoder>(
                    sniffDecoder, WicNative.IidBitmapDecoder, out qiHr);
                if (decoder is not null)
                {
                    try
                    {
                        decoder.GetFrame(0, out frame);
                    }
                    catch (Exception ex) when (ex is not OperationCanceledException)
                    {
                        frame = null;
                    }
                }

                if (frame is null && sniffFrame is not null)
                {
                    frame = QueryWinrtCom<WicNative.IWICBitmapFrameDecode>(
                        sniffFrame, WicNative.IidBitmapFrameDecode, out qiHr);
                }

                string? qiError = null;
                if (frame is not null)
                {
                    var packed = CopyOpenedFrame(factory, frame, cancellation);
                    if (packed is not null)
                    {
                        if (!GalleryPresent.JxrWinrtClampsHdr(packed.Value.Format))
                        {
                            LastWicError = null;
                            return FinishJxrFromPacked(packed.Value, probe, viewportPixelWidth, viewportPixelHeight, scaling, wantRgba, measure, cancellation);
                        }

                        qiError = WicNative.WicDecoderOpen.Failed(
                            WicNative.WicDecoderOpen.UnormClamp);
                    }
                    else if (!string.IsNullOrEmpty(LastWicError))
                    {
                        qiError = LastWicError;
                    }
                    else
                    {
                        qiError = WicNative.WicDecoderOpen.Failed(
                            WicNative.WicDecoderOpen.Qi,
                            qiHr);
                    }
                }
                else
                {
                    qiError = WicNative.WicDecoderOpen.Failed(
                        WicNative.WicDecoderOpen.Qi,
                        qiHr);
                }

                LastWicError = qiError;
                Release(frame);
                frame = null;
                Release(decoder);
                decoder = null;

                // CreateAsync may leave the RAS at EOF — seek before
                // CreateDecoderFromStream or sniff fails with E_FAIL.
                try
                {
                    ras.Seek(0);
                }
                catch
                {
                    // Still attempt RAS; stamp will show the HR.
                }

                if (!TryOpenFromRandomAccessStream(
                        factory, ras, out decoder, out istream, out var rasHr, out var rasStage)
                    || decoder is null)
                {
                    LastWicError = WicNative.WicDecoderOpen.Join(
                        qiError,
                        WicNative.WicDecoderOpen.Failed(
                            rasStage,
                            rasHr != 0 ? rasHr : qiHr));
                    return null;
                }

                decoder.GetFrame(0, out frame);
                if (frame is null)
                {
                    LastWicError = WicNative.WicDecoderOpen.Join(
                        qiError,
                        WicNative.WicDecoderOpen.Failed(
                            WicNative.WicDecoderOpen.RasDecoder));
                    return null;
                }

                var fromRas = CopyOpenedFrame(factory, frame, cancellation);
                if (fromRas is null)
                {
                    LastWicError = WicNative.WicDecoderOpen.Join(
                        qiError,
                        LastWicError ?? WicNative.WicDecoderOpen.Failed(
                            WicNative.WicDecoderOpen.RasDecoder));
                    return null;
                }

                if (GalleryPresent.JxrWinrtClampsHdr(fromRas.Value.Format))
                {
                    LastWicError = WicNative.WicDecoderOpen.Join(
                        qiError,
                        WicNative.WicDecoderOpen.Failed(
                            WicNative.WicDecoderOpen.UnormClamp));
                    return null;
                }

                LastWicError = null;
                return FinishJxrFromPacked(fromRas.Value, probe, viewportPixelWidth, viewportPixelHeight, scaling, wantRgba, measure, cancellation);
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (Exception ex)
            {
                LastWicError = WicNative.WicDecoderOpen.Join(
                    LastWicError,
                    WicNative.WicDecoderOpen.Failed(
                        WicNative.WicDecoderOpen.Qi,
                        ex));
                return null;
            }
            finally
            {
                Release(frame);
                Release(decoder);
                Release(factory);
                if (istream != IntPtr.Zero)
                {
                    Marshal.Release(istream);
                }
            }
        }

        private static HdrFrame? FinishJxrFromPacked(
            (byte[] Data, HdrPackedFormat Format, int Width, int Height, int NativeWidth, int NativeHeight, uint Orientation) packed,
            HdrProbe probe,
            int viewportPixelWidth,
            int viewportPixelHeight,
            ImageScaling scaling,
            bool wantRgba,
            bool measure,
            CancellationToken cancellation)
        {
            var converted = Convert(
                packed.Data,
                packed.Format,
                packed.Width,
                packed.Height,
                probe,
                wantRgba,
                cancellation);
            if (converted is null)
            {
                LastWicError = "WIC convert failed";
                return null;
            }

            var rgba = converted.Value.Rgba;
            var width = packed.Width;
            var height = packed.Height;
            if (wantRgba && rgba is not null && packed.Orientation is >= 2 and <= 8)
            {
                (rgba, width, height) = HdrPixels.OrientScrgbRgba(
                    rgba, packed.Width, packed.Height, packed.Orientation);
            }
            else
            {
                (width, height) = HdrPixels.OrientedSize(
                    packed.Width, packed.Height, packed.Orientation);
            }

            var (decodeW, decodeH) = measure
                ? GalleryPresent.MeasureDecodeSize(
                    packed.NativeWidth,
                    packed.NativeHeight,
                    viewportPixelWidth,
                    viewportPixelHeight)
                : GalleryPresent.PresentDecodeSize(
                    packed.NativeWidth,
                    packed.NativeHeight,
                    viewportPixelWidth,
                    viewportPixelHeight,
                    scaling);
            if (wantRgba && rgba is not null && decodeW > 0 && decodeH > 0
                && (decodeW != width || decodeH != height))
            {
                rgba = HdrPixels.FilteredScaleScrgb(rgba, width, height, decodeW, decodeH);
                width = decodeW;
                height = decodeH;
            }

            return new HdrFrame
            {
                ScrgbRgba = rgba ?? [],
                Width = width,
                Height = height,
                NativeWidth = packed.NativeWidth,
                NativeHeight = packed.NativeHeight,
                MaxNits = converted.Value.MaxNits,
                AvgNits = converted.Value.AvgNits,
                MinNits = converted.Value.MinNits,
                MaxScrgb = converted.Value.MaxScrgb,
                MaxScrgbChannel = converted.Value.MaxScrgbChannel
            };
        }

        private static T? QueryWinrtCom<T>(object? winrt, Guid iid, out int hr) where T : class
        {
            hr = unchecked((int)WicNative.WicDecoderOpen.NoInterface);
            if (winrt is null)
            {
                return null;
            }

            IntPtr unk;
            var releaseOuter = false;
            try
            {
                if (winrt is IWinRTObject obj)
                {
                    unk = obj.NativeObject.ThisPtr;
                }
                else
                {
                    unk = Marshal.GetIUnknownForObject(winrt);
                    releaseOuter = true;
                }
            }
            catch
            {
                return null;
            }

            if (unk == IntPtr.Zero)
            {
                return null;
            }

            try
            {
                var id = iid;
                hr = Marshal.QueryInterface(unk, in id, out var ppv);
                if (hr < 0 || ppv == IntPtr.Zero)
                {
                    return null;
                }

                try
                {
                    return WicNative.TypedUniqueFromIUnknown<T>(ppv);
                }
                finally
                {
                    Marshal.Release(ppv);
                }
            }
            finally
            {
                if (releaseOuter)
                {
                    Marshal.Release(unk);
                }
            }
        }

        private static bool TryOpenFromRandomAccessStream(
            WicNative.IWICImagingFactory factory,
            IRandomAccessStream ras,
            out WicNative.IWICBitmapDecoder? decoder,
            out IntPtr istreamHold,
            out int hr,
            out string stage)
        {
            decoder = null;
            istreamHold = IntPtr.Zero;
            hr = unchecked((int)0x80004005);
            stage = WicNative.WicDecoderOpen.RasStream;
            try
            {
                if (ras is not IWinRTObject winrt)
                {
                    return false;
                }

                var unk = winrt.NativeObject.ThisPtr;
                if (unk == IntPtr.Zero)
                {
                    return false;
                }

                var iid = WicNative.IidStream;
                hr = CreateStreamOverRandomAccessStream(unk, ref iid, out var istream);
                if (hr < 0 || istream == IntPtr.Zero)
                {
                    return false;
                }

                istreamHold = istream;
                object streamObj;
                try
                {
                    streamObj = Marshal.GetUniqueObjectForIUnknown(istream);
                }
                catch
                {
                    hr = unchecked((int)WicNative.WicDecoderOpen.NoInterface);
                    Marshal.Release(istream);
                    istreamHold = IntPtr.Zero;
                    return false;
                }

                stage = WicNative.WicDecoderOpen.RasDecoder;
                hr = factory.CreateDecoderFromStream(streamObj, IntPtr.Zero, 0, out decoder);
                if (hr < 0 || decoder is null)
                {
                    decoder = null;
                    Marshal.Release(istream);
                    istreamHold = IntPtr.Zero;
                    return false;
                }

                return true;
            }
            catch
            {
                decoder = null;
                if (istreamHold != IntPtr.Zero)
                {
                    Marshal.Release(istreamHold);
                    istreamHold = IntPtr.Zero;
                }

                hr = unchecked((int)0x80004005);
                return false;
            }
        }

        private static (byte[] Data, HdrPackedFormat Format, int Width, int Height, int NativeWidth, int NativeHeight, uint Orientation)? CopyOpenedFrame(
            WicNative.IWICImagingFactory factory,
            WicNative.IWICBitmapFrameDecode frame,
            CancellationToken cancellation)
        {
            var orientation = ReadOrientation(frame);
            return CopyOpenedSource(factory, WicNative.AsSource(frame), orientation, cancellation);
        }

        private static (byte[] Data, HdrPackedFormat Format, int Width, int Height, int NativeWidth, int NativeHeight, uint Orientation)? CopyOpenedSource(
            WicNative.IWICImagingFactory factory,
            WicNative.IWICBitmapSource source,
            uint orientation,
            CancellationToken cancellation)
        {
            WicNative.IWICFormatConverter? converter = null;
            try
            {
                source.GetSize(out var storedW, out var storedH);
                if (storedW == 0 || storedH == 0 || storedW > 16384 || storedH > 16384)
                {
                    LastWicError = "WIC size";
                    return null;
                }

                var (nativeW, nativeH) = HdrPixels.OrientedSize((int)storedW, (int)storedH, orientation);
                source.GetPixelFormat(out var format);
                if (!HdrPixels.TryMapWicPixelFormat(format, out var packed))
                {
                    cancellation.ThrowIfCancellationRequested();
                    if (!TryConvertNew(factory, source, HdrPixels.GuidRgbaFloat, out converter, out source)
                        && !TryConvertNew(factory, source, HdrPixels.GuidRgbaHalf, out converter, out source))
                    {
                        LastWicError = "WIC format " + format.ToString("N")[..8];
                        return null;
                    }

                    source.GetPixelFormat(out format);
                    if (!HdrPixels.TryMapWicPixelFormat(format, out packed))
                    {
                        LastWicError = "WIC convert format";
                        return null;
                    }
                }

                var bytesPer = HdrPixels.BytesPerPixel(packed);
                if (bytesPer <= 0)
                {
                    LastWicError = "WIC bpp";
                    return null;
                }

                cancellation.ThrowIfCancellationRequested();
                var stride = storedW * (uint)bytesPer;
                var buffer = new byte[stride * storedH];
                var pin = GCHandle.Alloc(buffer, GCHandleType.Pinned);
                try
                {
                    source.CopyPixels(IntPtr.Zero, stride, (uint)buffer.Length, pin.AddrOfPinnedObject());
                }
                finally
                {
                    pin.Free();
                }

                return (buffer, packed, (int)storedW, (int)storedH, nativeW, nativeH, orientation);
            }
            finally
            {
                Release(converter);
            }
        }

        private static WicNative.IWICImagingFactory CreateFactory()
        {
            foreach (var clsid in new[] { ClsidFactory2, ClsidFactory })
            {
                var cls = clsid;
                var iid = IidFactory;
                if (CoCreateInstance(ref cls, IntPtr.Zero, ClsctxInproc, ref iid, out var unk) >= 0
                    && unk != IntPtr.Zero)
                {
                    try
                    {
                        var factory = WicNative.TypedFromIUnknown<WicNative.IWICImagingFactory>(unk);
                        if (factory is not null)
                        {
                            return factory;
                        }
                    }
                    finally
                    {
                        Marshal.Release(unk);
                    }
                }
            }

            foreach (var clsid in new[] { ClsidFactory2, ClsidFactory })
            {
                var type = Type.GetTypeFromCLSID(clsid, throwOnError: false);
                if (type is not null && Activator.CreateInstance(type) is WicNative.IWICImagingFactory factory)
                {
                    return factory;
                }
            }

            throw new InvalidOperationException("WIC factory");
        }

        private static bool TryConvertNew(
            WicNative.IWICImagingFactory factory,
            WicNative.IWICBitmapSource source,
            Guid dst,
            out WicNative.IWICFormatConverter? converter,
            out WicNative.IWICBitmapSource converted)
        {
            converter = null;
            converted = source;
            WicNative.IWICFormatConverter? created = null;
            try
            {
                factory.CreateFormatConverter(out created);
                if (!TryConvert(created, source, dst))
                {
                    Release(created);
                    return false;
                }

                converter = created;
                converted = WicNative.AsSource(created);
                return true;
            }
            catch
            {
                Release(created);
                return false;
            }
        }

        private sealed class DecoderOpenHold : IDisposable
        {
            public object? Stream;
            public GCHandle Pin;
            public IntPtr FileHandle;
            public byte[]? Bytes;

            public void Dispose()
            {
                if (Stream is not null)
                {
                    Release(Stream);
                    Stream = null;
                }

                if (Pin.IsAllocated)
                {
                    Pin.Free();
                }

                if (FileHandle != IntPtr.Zero && FileHandle != InvalidHandle)
                {
                    CloseHandle(FileHandle);
                    FileHandle = IntPtr.Zero;
                }

                Bytes = null;
            }
        }

        private static bool TryOpenDecoder(
            WicNative.IWICImagingFactory factory,
            string path,
            byte[]? bytes,
            out WicNative.IWICBitmapDecoder? decoder,
            out WicNative.IWICBitmapFrameDecode? frame,
            out DecoderOpenHold? streamKeep)
        {
            decoder = null;
            frame = null;
            streamKeep = null;
            var lastHr = 0;
            var lastStage = WicNative.WicDecoderOpen.Filename;

            try
            {
                lastHr = factory.CreateDecoderFromFilename(
                    path, IntPtr.Zero, GenericRead, 0, out decoder);
                if (lastHr >= 0 && decoder is not null)
                {
                    return true;
                }
            }
            catch
            {
                decoder = null;
                lastHr = unchecked((int)0x80004005);
            }

            LastWicError = WicNative.WicDecoderOpen.Failed(lastStage, lastHr);

            if (TryOpenFromHandle(factory, path, out decoder, out streamKeep, out lastHr))
            {
                LastWicError = null;
                return true;
            }

            lastStage = WicNative.WicDecoderOpen.Handle;
            LastWicError = WicNative.WicDecoderOpen.Failed(lastStage, lastHr);

            bytes ??= TryReadLocalBytes(path);
            if (bytes is null || bytes.Length == 0)
            {
                LastWicError = WicNative.WicDecoderOpen.Failed("bytes");
                decoder = null;
                return false;
            }

            if (TryOpenFromPinnedMemory(factory, bytes, out decoder, out streamKeep, out lastHr))
            {
                LastWicError = null;
                return true;
            }

            lastStage = WicNative.WicDecoderOpen.Memory;
            LastWicError = WicNative.WicDecoderOpen.Failed(lastStage, lastHr);

            // Packaged factory catalog may omit HD Photo while the inbox
            // CLSID_WICWmpDecoder still loads via CoCreate / DllGetClassObject.
            if (TryOpenWmpDecoder(factory, bytes, out decoder, out streamKeep, out lastHr))
            {
                LastWicError = null;
                return true;
            }

            lastStage = WicNative.WicDecoderOpen.Wmp;
            LastWicError = WicNative.WicDecoderOpen.Failed(lastStage, lastHr);
            decoder = null;
            frame = null;
            return false;
        }

        private static bool TryOpenWmpDecoder(
            WicNative.IWICImagingFactory factory,
            byte[] bytes,
            out WicNative.IWICBitmapDecoder? decoder,
            out DecoderOpenHold? hold,
            out int hr)
        {
            decoder = null;
            hold = null;
            hr = unchecked((int)0x80004005);
            WicNative.IWICBitmapDecoder? created = null;
            WicNative.IWICStream? stream = null;
            var pin = default(GCHandle);
            try
            {
                if (!TryCreateWmpDecoderInstance(out created, out hr) || created is null)
                {
                    return false;
                }

                factory.CreateStream(out stream);
                if (stream is null)
                {
                    hr = unchecked((int)0x80004005);
                    Release(created);
                    created = null;
                    return false;
                }

                pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                hr = stream.InitializeFromMemory(pin.AddrOfPinnedObject(), (uint)bytes.Length);
                if (hr < 0)
                {
                    pin.Free();
                    Release(stream);
                    Release(created);
                    return false;
                }

                hr = created.Initialize(stream, 0);
                if (hr < 0)
                {
                    pin.Free();
                    Release(stream);
                    Release(created);
                    return false;
                }

                hold = new DecoderOpenHold
                {
                    Stream = stream,
                    Pin = pin,
                    Bytes = bytes
                };
                decoder = created;
                return true;
            }
            catch
            {
                if (pin.IsAllocated)
                {
                    pin.Free();
                }

                Release(stream);
                Release(created);
                decoder = null;
                hold = null;
                hr = unchecked((int)0x80004005);
                return false;
            }
        }

        private static bool TryCreateWmpDecoderInstance(
            out WicNative.IWICBitmapDecoder? decoder,
            out int hr)
        {
            decoder = null;
            hr = unchecked((int)0x80004005);
            var clsid = WicNative.ClsidWmpDecoder;
            var iid = WicNative.IidBitmapDecoder;

            hr = CoCreateInstance(ref clsid, IntPtr.Zero, ClsctxInproc, ref iid, out var unk);
            if (hr >= 0 && unk != IntPtr.Zero)
            {
                try
                {
                    decoder = WicNative.TypedUniqueFromIUnknown<WicNative.IWICBitmapDecoder>(unk);
                    if (decoder is not null)
                    {
                        return true;
                    }

                    hr = unchecked((int)WicNative.WicDecoderOpen.NoInterface);
                }
                finally
                {
                    Marshal.Release(unk);
                }
            }

            if (TryDllGetWmpDecoder(out decoder, out var dllHr) && decoder is not null)
            {
                hr = 0;
                return true;
            }

            if (hr >= 0)
            {
                hr = dllHr;
            }

            decoder = null;
            return false;
        }

        private static bool TryDllGetWmpDecoder(
            out WicNative.IWICBitmapDecoder? decoder,
            out int hr)
        {
            decoder = null;
            hr = unchecked((int)0x80004005);
            var lib = LoadLibraryExW(
                "windowscodecs.dll",
                IntPtr.Zero,
                LoadLibrarySearchSystem32);
            if (lib == IntPtr.Zero)
            {
                hr = Marshal.GetHRForLastWin32Error();
                if (hr == 0)
                {
                    hr = unchecked((int)0x8007007E);
                }

                return false;
            }

            try
            {
                var proc = GetProcAddress(lib, "DllGetClassObject");
                if (proc == IntPtr.Zero)
                {
                    hr = Marshal.GetHRForLastWin32Error();
                    if (hr == 0)
                    {
                        hr = unchecked((int)0x800401F3);
                    }

                    return false;
                }

                var dllGet = Marshal.GetDelegateForFunctionPointer<DllGetClassObjectFn>(proc);
                var clsid = WicNative.ClsidWmpDecoder;
                var iidFactory = WicNative.IidClassFactory;
                hr = dllGet(ref clsid, ref iidFactory, out var cfUnk);
                if (hr < 0 || cfUnk == IntPtr.Zero)
                {
                    return false;
                }

                WicNative.IClassFactory? factory = null;
                try
                {
                    factory = WicNative.TypedUniqueFromIUnknown<WicNative.IClassFactory>(cfUnk);
                    if (factory is null)
                    {
                        hr = unchecked((int)WicNative.WicDecoderOpen.NoInterface);
                        return false;
                    }

                    var iid = WicNative.IidBitmapDecoder;
                    hr = factory.CreateInstance(IntPtr.Zero, ref iid, out var decUnk);
                    if (hr < 0 || decUnk == IntPtr.Zero)
                    {
                        return false;
                    }

                    try
                    {
                        decoder = WicNative.TypedUniqueFromIUnknown<WicNative.IWICBitmapDecoder>(decUnk);
                        if (decoder is null)
                        {
                            hr = unchecked((int)WicNative.WicDecoderOpen.NoInterface);
                            return false;
                        }

                        return true;
                    }
                    finally
                    {
                        Marshal.Release(decUnk);
                    }
                }
                finally
                {
                    Marshal.Release(cfUnk);
                    if (factory is not null)
                    {
                        Marshal.ReleaseComObject(factory);
                    }
                }
            }
            catch
            {
                decoder = null;
                hr = unchecked((int)0x80004005);
                return false;
            }
        }

        private static byte[]? TryReadLocalBytes(string path)
        {
            try
            {
                var bytes = File.ReadAllBytes(path);
                return bytes.Length > 0 ? bytes : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool TryOpenFromHandle(
            WicNative.IWICImagingFactory factory,
            string path,
            out WicNative.IWICBitmapDecoder? decoder,
            out DecoderOpenHold? hold,
            out int hr)
        {
            decoder = null;
            hold = null;
            hr = 0;
            var handle = CreateFileW(
                path,
                GenericRead,
                FileShareReadWrite,
                IntPtr.Zero,
                OpenExisting,
                0,
                IntPtr.Zero);
            if (handle == IntPtr.Zero || handle == InvalidHandle)
            {
                hr = Marshal.GetHRForLastWin32Error();
                if (hr == 0)
                {
                    hr = unchecked((int)0x80070005);
                }

                return false;
            }

            try
            {
                hr = factory.CreateDecoderFromFileHandle(
                    unchecked((UIntPtr)(ulong)handle.ToInt64()),
                    IntPtr.Zero,
                    0,
                    out decoder);
                if (hr >= 0 && decoder is not null)
                {
                    hold = new DecoderOpenHold { FileHandle = handle };
                    return true;
                }

                decoder = null;
                CloseHandle(handle);
                return false;
            }
            catch
            {
                decoder = null;
                CloseHandle(handle);
                hr = unchecked((int)0x80004005);
                return false;
            }
        }

        private static bool TryOpenFromPinnedMemory(
            WicNative.IWICImagingFactory factory,
            byte[] bytes,
            out WicNative.IWICBitmapDecoder? decoder,
            out DecoderOpenHold? hold,
            out int hr)
        {
            decoder = null;
            hold = null;
            hr = 0;
            WicNative.IWICStream? stream = null;
            var pin = default(GCHandle);
            try
            {
                factory.CreateStream(out stream);
                if (stream is null)
                {
                    hr = unchecked((int)0x80004005);
                    return false;
                }

                pin = GCHandle.Alloc(bytes, GCHandleType.Pinned);
                hr = stream.InitializeFromMemory(pin.AddrOfPinnedObject(), (uint)bytes.Length);
                if (hr < 0)
                {
                    pin.Free();
                    Release(stream);
                    return false;
                }

                hold = new DecoderOpenHold
                {
                    Stream = stream,
                    Pin = pin,
                    Bytes = bytes
                };

                hr = factory.CreateDecoderFromStream(stream, IntPtr.Zero, 0, out decoder);
                if (hr < 0 || decoder is null)
                {
                    decoder = null;
                    hold.Dispose();
                    hold = null;
                    return false;
                }

                return true;
            }
            catch
            {
                decoder = null;
                if (hold is not null)
                {
                    hold.Dispose();
                    hold = null;
                }
                else
                {
                    if (pin.IsAllocated)
                    {
                        pin.Free();
                    }

                    Release(stream);
                }

                hr = unchecked((int)0x80004005);
                return false;
            }
        }


        private const uint FileShareReadWrite = 3;
        private const uint OpenExisting = 3;
        private const uint LoadLibrarySearchSystem32 = 0x00000800;
        private static readonly IntPtr InvalidHandle = new(-1);

        [UnmanagedFunctionPointer(CallingConvention.StdCall)]
        private delegate int DllGetClassObjectFn(ref Guid rclsid, ref Guid riid, out IntPtr ppv);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr LoadLibraryExW(
            string lpLibFileName,
            IntPtr hFile,
            uint dwFlags);

        [DllImport("kernel32.dll", CharSet = CharSet.Ansi, SetLastError = true, ExactSpelling = true)]
        private static extern IntPtr GetProcAddress(IntPtr hModule, string lpProcName);

        [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
        private static extern IntPtr CreateFileW(
            string lpFileName,
            uint dwDesiredAccess,
            uint dwShareMode,
            IntPtr lpSecurityAttributes,
            uint dwCreationDisposition,
            uint dwFlagsAndAttributes,
            IntPtr hTemplateFile);

        [DllImport("kernel32.dll", SetLastError = true)]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool CloseHandle(IntPtr hObject);

        private static bool TryConvert(
            WicNative.IWICFormatConverter converter,
            WicNative.IWICBitmapSource source,
            Guid dst)
        {
            try
            {
                converter.Initialize(source, ref dst, 0, IntPtr.Zero, 0, 0);
                return true;
            }
            catch
            {
                return false;
            }
        }

        private static uint ReadOrientation(WicNative.IWICBitmapFrameDecode frame)
        {
            WicNative.IWICMetadataQueryReader? reader = null;
            try
            {
                frame.GetMetadataQueryReader(out reader);
                foreach (var name in new[]
                         {
                             "System.Photo.Orientation",
                             "/ifd/{ushort=274}",
                             "/app1/ifd/{ushort=274}"
                         })
                {
                    var value = default(WicNative.PropVariant);
                    try
                    {
                        reader.GetMetadataByName(name, ref value);
                        var n = ReadUInt(value);
                        if (n is >= 1 and <= 8)
                        {
                            return n;
                        }
                    }
                    catch
                    {
                        // Next query name.
                    }
                    finally
                    {
                        PropVariantClear(ref value);
                    }
                }
            }
            catch
            {
                // JPEG XR without orientation metadata is upright.
            }
            finally
            {
                Release(reader);
            }

            return 1;
        }

        private static uint ReadUInt(WicNative.PropVariant value) =>
            value.vt switch
            {
                2 => (ushort)(long)value.data1, // VT_I2
                18 => (ushort)(ulong)value.data1, // VT_UI2
                3 => (uint)(int)(long)value.data1, // VT_I4
                19 => (uint)(ulong)value.data1, // VT_UI4
                _ => 0
            };

        private static void Release(object? com)
        {
            if (com is not null)
            {
                Marshal.ReleaseComObject(com);
            }
        }

        [DllImport("ole32.dll")]
        private static extern int PropVariantClear(ref WicNative.PropVariant pvar);

        [DllImport("ole32.dll")]
        private static extern int CoCreateInstance(
            ref Guid rclsid,
            IntPtr pUnkOuter,
            uint dwClsContext,
            ref Guid riid,
            out IntPtr ppv);

        [DllImport("shcore.dll", PreserveSig = true)]
        private static extern int CreateStreamOverRandomAccessStream(
            IntPtr punk,
            ref Guid riid,
            out IntPtr ppv);
    }

    [ComImport]
    [Guid("5b0d3235-4dba-4d44-865e-8f1d0e4fdd3d")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface IMemoryBufferByteAccess
    {
        void GetBuffer(out IntPtr buffer, out uint capacity);
    }
}
