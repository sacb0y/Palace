namespace Palace.Helpers;

/// <summary>Tracks overlapping <c>LoadCurrent</c> runs (WinUI-free).</summary>
public sealed class MeshLoadRefCount
{
    private int _active;

    public void Enter() => _active++;

    public void Exit() => _active = Math.Max(0, _active - 1);

    public bool InFlight => _active > 0;
}