namespace Palace.Helpers;

/// <summary>
/// Only one Diligent presenter may own a device and swapchain at a time,
/// across every gallery window. Any claim is refused while a live token exists.
/// The current holder may re-enter with the token it already holds.
/// Release succeeds only for that holder's live token.
/// A waiting 3D view is offered a released slot before a still presenter may claim it.
/// The waiter count stays raised until that view claims or leaves, so a still
/// cannot take the slot in between. A separate reservation flag is unnecessary.
/// </summary>
public static class MeshGpuSlot
{
    public const string Still = "still";
    public const string Mesh = "mesh";

    public static string? Owner { get; private set; }

    public static event Action? Released;

    private static int _nextToken;
    private static int _liveToken;
    private static int _meshWaiters;

    public static int MeshWaiters => _meshWaiters;

    /// <summary>Returns a non-zero token when the claim is accepted, otherwise 0.</summary>
    public static int TryClaim(string owner) => TryClaim(owner, 0);

    /// <summary>
    /// Re-enter when <paramref name="heldToken"/> is the live token for this owner.
    /// Otherwise claim only when no device is live.
    /// A still claim is refused while a 3D view is waiting.
    /// </summary>
    public static int TryClaim(string owner, int heldToken)
    {
        if (_liveToken != 0)
        {
            if (heldToken != 0 && heldToken == _liveToken && Owner == owner)
            {
                return _liveToken;
            }

            return 0;
        }

        if (owner == Still && _meshWaiters > 0)
        {
            return 0;
        }

        Owner = owner;
        _liveToken = ++_nextToken;
        return _liveToken;
    }

    /// <summary>
    /// Claim for a view that is already waiting. The waiter count drops only
    /// after the claim succeeds, so a still handler cannot take the slot first.
    /// </summary>
    public static int ClaimWaitingMesh()
    {
        var token = TryClaim(Mesh, 0);
        if (token != 0 && _meshWaiters > 0)
        {
            _meshWaiters--;
        }

        return token;
    }

    public static void WaitForMesh() => _meshWaiters++;

    /// <summary>A waiter that leaves. The last one notifies still views that the slot is free.</summary>
    public static void CancelMeshWait()
    {
        if (_meshWaiters > 0)
        {
            _meshWaiters--;
        }

        if (_meshWaiters == 0)
        {
            Released?.Invoke();
        }
    }

    public static void Release(string owner, int token)
    {
        if (token != 0 && Owner == owner && _liveToken == token)
        {
            Owner = null;
            _liveToken = 0;
            Released?.Invoke();
        }
    }
}
