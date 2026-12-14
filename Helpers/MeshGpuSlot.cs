namespace Palace.Helpers;

/// <summary>
/// Only one Diligent presenter may own a device and swapchain at a time.
/// A claim returns a token. Release succeeds only for that owner's live token,
/// so a later claimant is not released by an earlier owner's cleanup.
/// </summary>
public static class MeshGpuSlot
{
    public const string Still = "still";
    public const string Mesh = "mesh";

    public static string? Owner { get; private set; }

    private static int _nextToken;
    private static int _liveToken;

    /// <summary>Returns a non-zero token when the claim is accepted, otherwise 0.</summary>
    public static int TryClaim(string owner)
    {
        if (Owner is not null && Owner != owner)
        {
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
