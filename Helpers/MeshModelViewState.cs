namespace Palace.Helpers;

/// <summary>
/// Tracks mesh camera hand-off across <see cref="Controls.SmoothMeshSurface.ShowModel"/>
/// and same-path <c>StillRevision</c> reloads (WinUI-free for tests).
/// </summary>
public sealed class MeshModelViewState
{
    public string? LoadedPath { get; private set; }

    public MeshCameraSnapshot? PendingHandoff { get; private set; }

    /// <summary>After a hand-off applied, same-path reload without hand-off must not reset the camera.</summary>
    public bool PreserveCameraOnSamePathReload { get; private set; }

    public bool ShouldResetOrientationOnFrame { get; private set; } = true;

    public void ResetHandoffState()
    {
        PendingHandoff = null;
        PreserveCameraOnSamePathReload = false;
        ShouldResetOrientationOnFrame = true;
    }

    /// <returns>When true, the surface should skip starting <c>LoadCurrent</c>.</returns>
    public bool ShowModel(
        string? path,
        MeshCameraSnapshot? cameraHandoff,
        bool deviceLive,
        bool loadInFlight,
        bool surfaceLoaded)
    {
        var samePath = PathEquals(LoadedPath, path);
        LoadedPath = path;

        if (!samePath)
        {
            PreserveCameraOnSamePathReload = false;
            PendingHandoff = cameraHandoff;
            ShouldResetOrientationOnFrame = cameraHandoff is null;
            return false;
        }

        if (cameraHandoff is { } handoff)
        {
            if (deviceLive)
            {
                PendingHandoff = null;
                PreserveCameraOnSamePathReload = true;
                ShouldResetOrientationOnFrame = false;
                return true;
            }

            PendingHandoff = handoff;
            ShouldResetOrientationOnFrame = false;
            return false;
        }

        if (PendingHandoff is not null && (loadInFlight || !surfaceLoaded))
        {
            ShouldResetOrientationOnFrame = false;
            return true;
        }

        if (PreserveCameraOnSamePathReload && deviceLive)
        {
            ShouldResetOrientationOnFrame = false;
            return true;
        }

        PendingHandoff = null;
        ShouldResetOrientationOnFrame = true;
        return deviceLive ? true : false;
    }

    public void OnHandoffAppliedAfterFrame()
    {
        PendingHandoff = null;
        PreserveCameraOnSamePathReload = true;
        ShouldResetOrientationOnFrame = false;
    }

    public void OnFramedWithoutHandoff()
    {
        if (!PreserveCameraOnSamePathReload && PendingHandoff is null)
        {
            ShouldResetOrientationOnFrame = true;
        }
    }

    private static bool PathEquals(string? a, string? b) =>
        !string.IsNullOrEmpty(a)
        && !string.IsNullOrEmpty(b)
        && string.Equals(a, b, StringComparison.OrdinalIgnoreCase);
}