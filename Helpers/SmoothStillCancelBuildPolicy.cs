namespace Palace.Helpers;

/// <summary>
/// CancelBuildOnly must not call shared <c>SmoothWorkingDecode.Cancel()</c> —
/// that kills the current per-load CTS job (Wimbly R9/R11).
/// </summary>
public static class SmoothStillCancelBuildPolicy
{
    /// <summary>
    /// Production <c>CancelBuildOnlyAsync</c> must keep this false. A test fails
    /// if someone reintroduces <c>_workingDecode?.Cancel()</c> there without
    /// flipping this (and fixing the race).
    /// </summary>
    public const bool CancelsSharedWorkingDecode = false;
}
