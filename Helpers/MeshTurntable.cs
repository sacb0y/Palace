namespace Palace.Helpers;

public enum MeshTurntableState
{
    Off,
    Running,
    Paused
}

/// <summary>
/// Fixed 12°/s turntable. User input pauses it. Once paused, only T or the
/// Turntable button resumes. While rotating, the same press turns it off.
/// </summary>
public sealed class MeshTurntable
{
    public const float DegreesPerSecond = 12f;

    public MeshTurntableState State { get; private set; } = MeshTurntableState.Off;

    public bool EnabledByMotion { get; set; } = true;

    public void Toggle()
    {
        if (!EnabledByMotion)
        {
            State = MeshTurntableState.Off;
            return;
        }

        State = State switch
        {
            MeshTurntableState.Off => MeshTurntableState.Running,
            MeshTurntableState.Paused => MeshTurntableState.Running,
            _ => MeshTurntableState.Off
        };
    }

    public void PauseFromUser()
    {
        if (State == MeshTurntableState.Running)
        {
            State = MeshTurntableState.Paused;
        }
    }

    /// <summary>Opening another model keeps the session on/off state and starts rotating if on.</summary>
    public void OnModelOpened()
    {
        if (!EnabledByMotion)
        {
            State = MeshTurntableState.Off;
            return;
        }

        if (State != MeshTurntableState.Off)
        {
            State = MeshTurntableState.Running;
        }
    }

    /// <summary>Reset keeps the on/off state but stays paused.</summary>
    public void OnReset()
    {
        if (State == MeshTurntableState.Running)
        {
            State = MeshTurntableState.Paused;
        }
    }

    public float Advance(float seconds)
    {
        if (State != MeshTurntableState.Running || seconds <= 0f || !EnabledByMotion)
        {
            return 0f;
        }

        // Counter-clockwise from above, same direction as dragging right.
        return DegreesPerSecond * seconds;
    }

    public string NarratorState => State switch
    {
        MeshTurntableState.Running => "on",
        MeshTurntableState.Paused => "paused",
        _ => "off"
    };
}
