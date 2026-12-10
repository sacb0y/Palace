namespace Palace.Helpers;

/// <summary>
/// Shared Info histogram path: analyze presented scRGB (never Working floats).
/// Smooth and legacy stills both decode to Scrgb then call <see cref="AnalyzeScrgb"/>.
/// </summary>
public static class GalleryHistogramDecode
{
    /// <summary>
    /// One shared pass over presented scRGB — histogram + light + gamut + CIE.
    /// </summary>
    public static HdrAnalysisResult AnalyzeScrgb(
        float[] scrgbRgba,
        int width,
        int height,
        HdrProbe probe)
    {
        if (scrgbRgba is null || width <= 0 || height <= 0)
        {
            return HdrAnalysisResult.Empty;
        }

        return HdrAnalysis.Analyze(
            scrgbRgba,
            width,
            height,
            GalleryPresent.AnalysisPrimaries(probe),
            probe.CanPresentHdr);
    }

    /// <summary>
    /// Load Scrgb via <paramref name="loadScrgb"/> then analyze. Used by Smooth
    /// and legacy so Info peaks share one entry (cancellable on paging).
    /// </summary>
    public static async Task<HdrAnalysisResult> AnalyzeAfterLoadAsync(
        Func<CancellationToken, Task<(float[]? Rgba, int Width, int Height)?>> loadScrgb,
        HdrProbe probe,
        CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(loadScrgb);
        try
        {
            var loaded = await loadScrgb(cancellation).ConfigureAwait(false);
            if (loaded is null || loaded.Value.Rgba is null)
            {
                return HdrAnalysisResult.Empty;
            }

            return AnalyzeScrgb(
                loaded.Value.Rgba,
                loaded.Value.Width,
                loaded.Value.Height,
                probe);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch
        {
            return HdrAnalysisResult.Empty;
        }
    }
}
