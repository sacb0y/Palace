namespace Palace.Helpers;

/// <summary>
/// Only one Diligent presenter may own a device and swapchain at a time,
/// across every gallery window. Any claim is refused while a live token exists.
/// The current holder may re-enter with the token it already holds.
/// Release succeeds only for that holder's live token.
/// </summary>
public static class MeshGpuSlot
{
    public const string Still = "still";
    public const string Mesh = "mesh";

    public static string? Owner { get; private set; }

    private static int _nextToken;
    private static int _liveToken;

    /// <summary>Returns a non-zero token when the claim is accepted, otherwise 0.</summary>
    public static int TryClaim(string owner) => TryClaim(owner, 0);

    /// <summary>
    /// Re-enter when <paramref name="heldToken"/> is the live token for this owner.
    /// Otherwise claim only when no device is live.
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

        Owner = owner;
        _liveToken = ++_nextToken;
        return _liveToken;
    }

    public static void Release(string owner, int token)
    {
        if (token != 0 && Owner == owner && _liveToken == token)
        {
            Owner = null;
            _liveToken = 0;
        }
    }
}
