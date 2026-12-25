namespace Palace.Helpers;

/// <summary>Programmatic camera glide (Frame, Reset, focus). WinUI-free.</summary>
public sealed class MeshCameraMotion
{
    private MeshCameraSnapshot _from;
    private MeshCameraSnapshot _to;
    private float _elapsedMs;
    private bool _active;

    public bool Active => _active;

    public void Begin(MeshCameraSnapshot from, MeshCameraSnapshot to, bool reducedMotion)
    {
        if (reducedMotion)
        {
            _active = false;
            return;
        }

        _from = from;
        _to = to;
        _elapsedMs = 0f;
        _active = true;
    }

    public void Cancel() => _active = false;

    public bool Tick(MeshCamera camera, float dtMs, bool reducedMotion)
    {
        if (!_active)
        {
            return false;
        }

        if (reducedMotion)
        {
            camera.ApplySnapshot(_to, resetOrientation: false);
            _active = false;
            return true;
        }

        _elapsedMs += Math.Max(0f, dtMs);
        var t = Math.Clamp(_elapsedMs / MeshHitTest.FocusAnimMs, 0f, 1f);
        var e = MeshHitTest.ProgrammaticEase(t);
        camera.ApplySnapshot(Lerp(_from, _to, e), resetOrientation: false);
        if (t >= 1f)
        {
            camera.ApplySnapshot(_to, resetOrientation: false);
            _active = false;
        }

        return true;
    }

    public static MeshCameraSnapshot Lerp(MeshCameraSnapshot a, MeshCameraSnapshot b, float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return new MeshCameraSnapshot
        {
            YawDeg = LerpYaw(a.YawDeg, b.YawDeg, t),
            PitchDeg = a.PitchDeg + (b.PitchDeg - a.PitchDeg) * t,
            Distance = a.Distance + (b.Distance - a.Distance) * t,
            PivotX = a.PivotX + (b.PivotX - a.PivotX) * t,
            PivotY = a.PivotY + (b.PivotY - a.PivotY) * t,
            PivotZ = a.PivotZ + (b.PivotZ - a.PivotZ) * t
        };
    }

    private static float LerpYaw(float from, float to, float t)
    {
        var delta = to - from;
        if (delta > 180f)
        {
            delta -= 360f;
        }
        else if (delta < -180f)
        {
            delta += 360f;
        }

        var yaw = from + delta * t;
        yaw %= 360f;
        if (yaw < 0f)
        {
            yaw += 360f;
        }

        return yaw;
    }
}
