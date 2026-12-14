namespace Palace.Helpers;

/// <summary>
/// Only one Diligent presenter may own a device and swapchain at a time,
/// across every gallery window. Any claim is refused while a live token exists.
/// The current holder may re-enter with the token it already holds.
/// Release succeeds only for that holder's live token.
/// A waiting 3D view is offered a released slot before a still presenter may claim it.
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
    private static bool _meshReserved;

    public static int MeshWaiters => _meshWaiters;

    /// <summary>Returns a non-zero token when the claim is accepted, otherwise 0.</summary>
    public static int TryClaim(string owner) => TryClaim(owner, 0);

    /// <summary>
    /// Re-enter when <paramref name="heldToken"/> is the live token for this owner.
    /// Otherwise claim only when no device is live.
    /// A still claim is refused while a 3D view is waiting or reserved for that view.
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

        if (owner == Still && (_meshWaiters > 0 || _meshReserved))
        {
            return 0;
        }

        if (owner == Mesh)
        {
            _meshReserved = false;
        }

        Owner = owner;
        _liveToken = ++_nextToken;
        return _liveToken;
    }

    public static void WaitForMesh() => _meshWaiters++;

    public static void CancelMeshWait()
    {
        if (_meshWaiters > 0)
        {
            _meshWaiters--;
        }

        if (_meshWaiters == 0)
        {
            _meshReserved = false;
            Released?.Invoke();
        }
    }

    public static void Release(string owner, int token)
    {
        if (token != 0 && Owner == owner && _liveToken == token)
        {
            Owner = null;
            _liveToken = 0;
            _meshReserved = _meshWaiters > 0;
            Released?.Invoke();
        }
    }
}
