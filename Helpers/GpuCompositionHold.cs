namespace Palace.Helpers;

/// <summary>
/// Holds one shared-runtime ref for a composition surface. Each surface owns
/// its own hold so disposing one surface cannot release another's runtime ref.
/// Every path after a successful ensure releases that ref, including a
/// device-lost early return.
/// </summary>
public sealed class GpuCompositionHold
{
    public bool Held { get; private set; }

    public bool TryHold(Func<int> ensure, Func<bool> deviceLost, Action release)
    {
        Release(release);
        if (ensure() != 0)
        {
            return false;
        }

        Held = true;
        if (deviceLost())
        {
            Release(release);
            return false;
        }

        return true;
    }

    public void Release(Action release)
    {
        if (!Held)
        {
            return;
        }

        Held = false;
        release();
    }
}
