namespace Palace.Helpers;

/// <summary>
/// Production DecodeFileSourceAsync stage wiring (Wimbly R13).
/// <paramref name="loadToken"/> from StartAsync → LoadGalleryPathCoreAsync must
/// reach size probe and working decode; dropping it fails sequencer cancel tests.
/// </summary>
public static class SmoothStillFileDecode
{
    /// <summary>
    /// Size probe then working decode under the same <paramref name="loadToken"/>
    /// <c>LoadGalleryPathCoreAsync</c> received.
    /// </summary>
    public static Task<SmoothStillLoadSequencer.StageResult> RunStagesAsync(
        int loadEpoch,
        Func<int> getBindEpoch,
        Func<CancellationToken, Task> sizeProbeAsync,
        Func<CancellationToken, Task> workingDecodeAsync,
        CancellationToken loadToken) =>
        SmoothStillLoadSequencer.RunAsync(
            loadEpoch,
            getBindEpoch,
            sizeProbeAsync,
            workingDecodeAsync,
            loadToken);
}
