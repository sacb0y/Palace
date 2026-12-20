namespace Palace.Helpers;

/// <summary>
/// GPU mosaic host selection. Toggle stays on after init / device-loss
/// recovery failure; the Library falls back to ItemsView and Settings
/// appends the fallback sentence. Off WinUI for Palace.Tests.
/// </summary>
public sealed class GpuMosaicHostState
{
    public const string FallbackSuffix = "Couldn't start the GPU grid, using the current grid.";

    public static bool SessionFallback { get; private set; }

    public static event EventHandler? SessionChanged;

    public bool ToggleOn { get; private set; }

    public bool GpuReady { get; private set; }

    public bool FallbackActive { get; private set; }

    public bool UseGpuHost => ToggleOn && GpuReady && !FallbackActive;

    public bool UseItemsView => !UseGpuHost;

    public void ApplyToggle(bool on)
    {
        ToggleOn = on;
        if (!on)
        {
            GpuReady = false;
            FallbackActive = false;
            SetSessionFallback(false);
        }
    }

    public void NotifyGpuStarted()
    {
        if (!ToggleOn)
        {
            return;
        }

        GpuReady = true;
        FallbackActive = false;
        SetSessionFallback(false);
    }

    public void NotifyGpuFailed()
    {
        GpuReady = false;
        if (ToggleOn)
        {
            FallbackActive = true;
            SetSessionFallback(true);
        }
    }

    public void NotifyDeviceLostRecoveryFailed() => NotifyGpuFailed();

    public string Description(string baseDescription) =>
        FallbackActive || SessionFallback ? baseDescription + " " + FallbackSuffix : baseDescription;

    public static string SessionDescription(string baseDescription) =>
        SessionFallback ? baseDescription + " " + FallbackSuffix : baseDescription;

    private static void SetSessionFallback(bool value)
    {
        if (SessionFallback == value)
        {
            return;
        }

        SessionFallback = value;
        SessionChanged?.Invoke(null, EventArgs.Empty);
    }
}
