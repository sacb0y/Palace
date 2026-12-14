namespace Palace.Helpers;

/// <summary>
/// Only one Diligent presenter may own a device and swapchain at a time.
/// Gallery paging claims the slot after the previous presenter has released.
/// </summary>
public static class MeshGpuSlot
{
    public const string Still = "still";
    public const string Mesh = "mesh";

    public static string? Owner { get; private set; }

    public static bool TryClaim(string owner)
    {
        if (Owner is null || Owner == owner)
        {
            Owner = owner;
            return true;
        }

        return false;
    }

    public static void Release(string owner)
    {
        if (Owner == owner)
        {
            Owner = null;
        }
    }
}
