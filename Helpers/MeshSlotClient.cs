namespace Palace.Helpers;

/// <summary>
/// Slot state for one mesh surface: waiting, claim, token, and which release
/// gives the token back. Native teardown stays with the surface.
/// </summary>
public sealed class MeshSlotClient
{
    public bool Waiting { get; private set; }

    public int Token { get; private set; }

    public void BeginWait()
    {
        if (Waiting)
        {
            return;
        }

        Waiting = true;
        MeshGpuSlot.WaitForMesh();
    }

    public void CancelWait()
    {
        if (!Waiting)
        {
            return;
        }

        Waiting = false;
        MeshGpuSlot.CancelMeshWait();
    }

    /// <summary>
    /// A released slot is offered to this waiter. The waiting flag clears only
    /// after the claim succeeds. A refused claim stays registered.
    /// </summary>
    public bool OnReleased()
    {
        if (!Waiting)
        {
            return false;
        }

        var token = MeshGpuSlot.ClaimWaitingMesh();
        if (token == 0)
        {
            return false;
        }

        Waiting = false;
        Token = token;
        return true;
    }

    /// <summary>
    /// Start of a load. Returns true when native state should be dropped.
    /// An unhealthy device keeps its slot token until the surface has destroyed it.
    /// A load that does not keep a live device drops native state only.
    /// </summary>
    public bool PrepareLoad(bool nativeExists, bool deviceLive, string? path, bool dllAvailable, out bool keepDevice)
    {
        CancelWait();
        keepDevice = MeshDeviceReuse.KeepsLiveDevice(deviceLive, path, dllAvailable);
        if (nativeExists && !deviceLive)
        {
            return true;
        }

        return !keepDevice && nativeExists;
    }

    public bool ClaimForLoad()
    {
        var token = MeshGpuSlot.TryClaim(MeshGpuSlot.Mesh, Token);
        if (token == 0)
        {
            BeginWait();
            return false;
        }

        Token = token;
        return true;
    }

    public void ReleaseSlot()
    {
        MeshGpuSlot.Release(MeshGpuSlot.Mesh, Token);
        Token = 0;
        CancelWait();
    }
}
