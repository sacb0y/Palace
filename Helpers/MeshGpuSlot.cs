namespace Palace.Helpers;

/// <summary>
/// Still and 3D presenters share one GPU device, so both may be live at once.
/// Each claim gets its own token. Release drops only that token.
/// </summary>
public static class MeshGpuSlot
{
    public const string Still = "still";
    public const string Mesh = "mesh";

    public static event Action? Released;

    private static int _nextToken;
    private static readonly Dictionary<int, string> Live = [];

    public static int LiveCount => Live.Count;

    public static int TryClaim(string owner) => TryClaim(owner, 0);

    public static int TryClaim(string owner, int heldToken)
    {
        if (heldToken != 0 && Live.TryGetValue(heldToken, out var heldOwner) && heldOwner == owner)
        {
            return heldToken;
        }

        var token = ++_nextToken;
        Live[token] = owner;
        return token;
    }

    public static int ClaimWaitingMesh() => TryClaim(Mesh, 0);

    public static void WaitForMesh()
    {
    }

    public static void CancelMeshWait()
    {
    }

    public static void Release(string owner, int token)
    {
        if (token != 0 && Live.TryGetValue(token, out var held) && held == owner)
        {
            Live.Remove(token);
            Released?.Invoke();
        }
    }
}
