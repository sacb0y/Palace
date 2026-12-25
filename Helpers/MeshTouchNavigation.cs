namespace Palace.Helpers;

/// <summary>
/// Multi-contact touch / pen / mouse navigation for the 3D viewer.
/// WinUI-free so Palace.Tests can cover every transition.
/// </summary>
public sealed class MeshTouchNavigation
{
    public const float TouchSlopDip = 8f;
    public const float MouseSlopDip = 4f;
    public const int LongPressMs = 500;
    public const float OrbitHalfLifeMs = 180f;
    public const float PinchHalfLifeMs = 120f;
    public const float PinchInertiaMaxMs = 300f;
    public const float OrbitStopDegPerSec = 2f;
    public const float PanStopDipPerSec = 4f;
    public const float PinchStopRatioPerSec = 0.02f;

    private readonly Dictionary<uint, Contact> _contacts = [];
    private MeshNavPhase _phase = MeshNavPhase.Idle;
    private uint _primaryId;
    private float _downX;
    private float _downY;
    private float _lastX;
    private float _lastY;
    private long _downMs;
    private float _refMidX;
    private float _refMidY;
    private float _refSpan;
    private float _resumeX;
    private float _resumeY;
    private bool _movedPastSlop;
    private bool _longPressFired;
    private bool _suppressTap;
    private bool _penDown;
    private float _orbitVelX;
    private float _orbitVelY;
    private float _panVelX;
    private float _panVelY;
    private float _pinchVel;
    private long _lastMoveMs;
    private long _inertiaStartMs;
    private bool _orbitInertia;
    private bool _panInertia;
    private bool _pinchInertia;
    private MeshPointerKind _lastKind = MeshPointerKind.Mouse;

    public MeshNavPhase Phase => _phase;

    public int ContactCount => _contacts.Count;

    public bool LastInputWasTouch { get; private set; }

    public bool SuppressTap => _suppressTap;

    public bool PenInContact => _penDown;

    public MeshPointerKind LastKind => _lastKind;

    public bool HasInertia => _orbitInertia || _panInertia || _pinchInertia;

    public void Reset()
    {
        _contacts.Clear();
        StopInertia();
        _phase = MeshNavPhase.Idle;
        _primaryId = 0;
        _movedPastSlop = false;
        _longPressFired = false;
        _suppressTap = false;
        _penDown = false;
    }

    /// <summary>Drop live contacts after an unexpected capture loss. Leave release inertia running.</summary>
    public void CancelActiveContacts()
    {
        _contacts.Clear();
        _penDown = false;
        if (_phase != MeshNavPhase.Inertia)
        {
            _phase = MeshNavPhase.Idle;
        }
    }

    public void CancelInertia()
    {
        StopInertia();
        if (_phase == MeshNavPhase.Inertia)
        {
            _phase = MeshNavPhase.Idle;
        }
    }

    public MeshNavOutput PointerDown(in MeshPointerSample sample, in MeshNavOptions options)
    {
        StopInertia();
        NoteKind(sample.Kind);

        if (ShouldIgnoreTouch(sample, options))
        {
            return MeshNavOutput.Ignored;
        }

        _contacts[sample.Id] = Contact.From(sample);
        RefreshPenDown();

        if (sample.Kind == MeshPointerKind.Touch)
        {
            return TouchDown(sample, options);
        }

        if (sample.Kind == MeshPointerKind.Pen)
        {
            DropIgnoredTouches();
            return PenDown(sample, options);
        }

        return MouseDown(sample);
    }

    public MeshNavOutput PointerMove(in MeshPointerSample sample, in MeshNavOptions options)
    {
        if (ShouldIgnoreTouch(sample, options) || !_contacts.ContainsKey(sample.Id))
        {
            return MeshNavOutput.Ignored;
        }

        NoteKind(sample.Kind);
        var previous = _contacts[sample.Id];
        _contacts[sample.Id] = Contact.From(sample);
        RefreshPenDown();

        if (sample.Kind == MeshPointerKind.Touch)
        {
            return TouchMove(sample, previous, options);
        }

        if (sample.Kind == MeshPointerKind.Pen)
        {
            return PenMove(sample, previous, options);
        }

        return MouseMove(sample, previous);
    }

    public MeshNavOutput PointerUp(in MeshPointerSample sample, in MeshNavOptions options)
    {
        if (!_contacts.Remove(sample.Id))
        {
            return MeshNavOutput.Ignored;
        }

        NoteKind(sample.Kind);
        RefreshPenDown();

        if (sample.Kind == MeshPointerKind.Touch)
        {
            return TouchUp(sample, options);
        }

        if (sample.Kind == MeshPointerKind.Pen)
        {
            return PenUp(sample, options);
        }

        return MouseUp(sample, options);
    }

    public MeshNavOutput Tick(long timeMs, in MeshNavOptions options)
    {
        var output = MeshNavOutput.None;

        if (_phase == MeshNavPhase.Pending
            && !_movedPastSlop
            && !_longPressFired
            && options.HasContextMenu
            && timeMs - _downMs >= LongPressMs
            && PrimaryKind() is MeshPointerKind.Touch or MeshPointerKind.Pen)
        {
            if (PrimaryKind() == MeshPointerKind.Touch && !options.TouchGesturesEnabled)
            {
                return output;
            }

            _longPressFired = true;
            _suppressTap = true;
            _phase = MeshNavPhase.LongPress;
            output.OpenContextMenu = true;
            output.Consumed = true;
            return output;
        }

        if (_phase != MeshNavPhase.Inertia)
        {
            return output;
        }

        if (options.ReducedMotion)
        {
            StopInertia();
            _phase = MeshNavPhase.Idle;
            return output;
        }

        var dtMs = Math.Max(0, timeMs - _lastMoveMs);
        _lastMoveMs = timeMs;
        if (dtMs <= 0)
        {
            return output;
        }

        var dt = dtMs / 1000f;
        if (_orbitInertia)
        {
            var decay = HalfLifeDecay(dtMs, OrbitHalfLifeMs);
            _orbitVelX *= decay;
            _orbitVelY *= decay;
            var yawRate = MathF.Abs(_orbitVelX) / Math.Max(1f, options.ViewportWidth) * 360f;
            var pitchRate = MathF.Abs(_orbitVelY) / Math.Max(1f, options.ViewportHeight) * 180f;
            if (yawRate < OrbitStopDegPerSec && pitchRate < OrbitStopDegPerSec)
            {
                _orbitInertia = false;
            }
            else
            {
                output.OrbitDxDip = _orbitVelX * dt;
                output.OrbitDyDip = _orbitVelY * dt;
                output.PauseTurntable = true;
                output.Consumed = true;
            }
        }

        if (_panInertia)
        {
            var decay = HalfLifeDecay(dtMs, OrbitHalfLifeMs);
            _panVelX *= decay;
            _panVelY *= decay;
            var speed = MathF.Sqrt(_panVelX * _panVelX + _panVelY * _panVelY);
            if (speed < PanStopDipPerSec)
            {
                _panInertia = false;
            }
            else
            {
                output.PanDxDip = _panVelX * dt;
                output.PanDyDip = _panVelY * dt;
                output.PauseTurntable = true;
                output.Consumed = true;
            }
        }

        if (_pinchInertia)
        {
            if (timeMs - _inertiaStartMs >= PinchInertiaMaxMs)
            {
                _pinchInertia = false;
            }
            else
            {
                var decay = HalfLifeDecay(dtMs, PinchHalfLifeMs);
                _pinchVel *= decay;
                if (MathF.Abs(_pinchVel) < PinchStopRatioPerSec)
                {
                    _pinchInertia = false;
                }
                else
                {
                    output.ZoomFactor = MathF.Max(0.05f, 1f + _pinchVel * dt);
                    output.PinchCenterX = _refMidX;
                    output.PinchCenterY = _refMidY;
                    output.PauseTurntable = true;
                    output.Consumed = true;
                }
            }
        }

        if (!_orbitInertia && !_panInertia && !_pinchInertia)
        {
            _phase = MeshNavPhase.Idle;
        }

        return output;
    }

    public static float Span(float x0, float y0, float x1, float y1)
    {
        var dx = x1 - x0;
        var dy = y1 - y0;
        return MathF.Sqrt(dx * dx + dy * dy);
    }

    public static void Midpoint(float x0, float y0, float x1, float y1, out float mx, out float my)
    {
        mx = (x0 + x1) * 0.5f;
        my = (y0 + y1) * 0.5f;
    }

    /// <summary>Pinch zoom: distance × (start span / current span).</summary>
    public static float PinchDistanceScale(float startSpan, float currentSpan)
    {
        if (startSpan <= 0.001f || currentSpan <= 0.001f)
        {
            return 1f;
        }

        return startSpan / currentSpan;
    }

    public static float HalfLifeDecay(float dtMs, float halfLifeMs)
    {
        if (halfLifeMs <= 0f)
        {
            return 0f;
        }

        return MathF.Pow(0.5f, dtMs / halfLifeMs);
    }

    private MeshNavOutput TouchDown(in MeshPointerSample sample, in MeshNavOptions options)
    {
        if (!options.TouchGesturesEnabled)
        {
            return new MeshNavOutput { Consumed = true };
        }

        var touches = TouchContacts();
        if (touches.Count >= 2)
        {
            BeginPanZoom(touches);
            return new MeshNavOutput
            {
                Consumed = true,
                PauseTurntable = true,
                StopInertia = true,
                PinchCenterX = _refMidX,
                PinchCenterY = _refMidY
            };
        }

        BeginPending(sample);
        return new MeshNavOutput { Consumed = true, StopInertia = true };
    }

    private MeshNavOutput TouchMove(in MeshPointerSample sample, Contact previous, in MeshNavOptions options)
    {
        if (!options.TouchGesturesEnabled)
        {
            return new MeshNavOutput { Consumed = true };
        }

        var touches = TouchContacts();
        if (_phase == MeshNavPhase.PanZoom && touches.Count >= 2)
        {
            return ApplyPanZoom(touches, sample.TimeMs, options);
        }

        if (_phase == MeshNavPhase.ResumeOrbitWait)
        {
            var dx = sample.X - _resumeX;
            var dy = sample.Y - _resumeY;
            if (!Exceeds(dx, dy, TouchSlopDip))
            {
                _lastX = sample.X;
                _lastY = sample.Y;
                return new MeshNavOutput { Consumed = true };
            }

            _phase = MeshNavPhase.Orbit;
            _movedPastSlop = true;
            _lastX = sample.X;
            _lastY = sample.Y;
            _resumeX = sample.X;
            _resumeY = sample.Y;
            _ = dx;
            _ = dy;
            _ = options;
            return new MeshNavOutput { Consumed = true };
        }

        if (_phase is MeshNavPhase.Pending or MeshNavPhase.LongPress or MeshNavPhase.Orbit)
        {
            return DragPrimary(sample, previous, TouchSlopDip, pan: false, options);
        }

        return new MeshNavOutput { Consumed = true };
    }

    private MeshNavOutput TouchUp(in MeshPointerSample sample, in MeshNavOptions options)
    {
        var output = new MeshNavOutput { Consumed = true };
        if (!options.TouchGesturesEnabled)
        {
            if (TouchContacts().Count == 0)
            {
                _phase = MeshNavPhase.Idle;
            }

            return output;
        }

        var remaining = TouchContacts();
        if (_phase == MeshNavPhase.PanZoom)
        {
            if (remaining.Count >= 2)
            {
                BeginPanZoom(remaining);
                return output;
            }

            if (remaining.Count == 1)
            {
                var stay = remaining[0];
                _primaryId = stay.Id;
                _resumeX = stay.X;
                _resumeY = stay.Y;
                _lastX = stay.X;
                _lastY = stay.Y;
                _phase = MeshNavPhase.ResumeOrbitWait;
                _movedPastSlop = false;
                return output;
            }

            StartReleaseInertia(options, orbit: false, pan: true, pinch: true);
            output.SuppressTap = true;
            return output;
        }

        if (_phase == MeshNavPhase.LongPress || _longPressFired)
        {
            output.SuppressTap = true;
            _suppressTap = true;
            if (remaining.Count == 0)
            {
                _phase = MeshNavPhase.Idle;
            }

            return output;
        }

        if (_phase == MeshNavPhase.Orbit && remaining.Count == 0)
        {
            StartReleaseInertia(options, orbit: true, pan: false, pinch: false);
            output.SuppressTap = true;
            return output;
        }

        if (_phase == MeshNavPhase.ResumeOrbitWait && remaining.Count == 0)
        {
            StartReleaseInertia(options, orbit: false, pan: true, pinch: true);
            output.SuppressTap = true;
            return output;
        }

        if (remaining.Count == 0)
        {
            _phase = MeshNavPhase.Idle;
            output.SuppressTap = _suppressTap || _movedPastSlop;
        }

        return output;
    }

    private MeshNavOutput PenDown(in MeshPointerSample sample, in MeshNavOptions options)
    {
        _ = options;
        BeginPending(sample);
        return new MeshNavOutput { Consumed = true, StopInertia = true };
    }

    private MeshNavOutput PenMove(in MeshPointerSample sample, Contact previous, in MeshNavOptions options)
    {
        var pan = sample.Barrel || sample.Eraser;
        return DragPrimary(sample, previous, TouchSlopDip, pan, options);
    }

    private MeshNavOutput PenUp(in MeshPointerSample sample, in MeshNavOptions options)
    {
        var output = new MeshNavOutput { Consumed = true };
        if (_phase == MeshNavPhase.LongPress || _longPressFired)
        {
            output.SuppressTap = true;
            _suppressTap = true;
            _phase = MeshNavPhase.Idle;
            return output;
        }

        if (sample.Barrel && !_movedPastSlop && options.HasContextMenu)
        {
            output.OpenContextMenu = true;
            output.SuppressTap = true;
            _suppressTap = true;
            _phase = MeshNavPhase.Idle;
            return output;
        }

        if (_phase is MeshNavPhase.Orbit or MeshNavPhase.Pan && !_penDown)
        {
            StartReleaseInertia(options, orbit: _phase == MeshNavPhase.Orbit, pan: _phase == MeshNavPhase.Pan, pinch: false);
            output.SuppressTap = true;
            return output;
        }

        _phase = MeshNavPhase.Idle;
        output.SuppressTap = _suppressTap || _movedPastSlop;
        return output;
    }

    private MeshNavOutput MouseDown(in MeshPointerSample sample)
    {
        if (_contacts.Count > 1 && _phase != MeshNavPhase.Idle && _phase != MeshNavPhase.Inertia)
        {
            return MeshNavOutput.Ignored;
        }

        BeginPending(sample);
        return new MeshNavOutput { Consumed = true, StopInertia = true };
    }

    private MeshNavOutput MouseMove(in MeshPointerSample sample, Contact previous)
    {
        if (sample.Id != _primaryId)
        {
            return MeshNavOutput.Ignored;
        }

        var pan = sample.MiddleButton || sample.RightButton;
        return DragPrimary(sample, previous, MouseSlopDip, pan, default);
    }

    private MeshNavOutput MouseUp(in MeshPointerSample sample, in MeshNavOptions options)
    {
        _ = options;
        if (sample.Id != _primaryId)
        {
            return MeshNavOutput.Ignored;
        }

        var output = new MeshNavOutput
        {
            Consumed = true,
            SuppressTap = _movedPastSlop
        };
        _phase = MeshNavPhase.Idle;
        _primaryId = 0;
        return output;
    }

    private MeshNavOutput DragPrimary(
        in MeshPointerSample sample,
        Contact previous,
        float slop,
        bool pan,
        in MeshNavOptions options)
    {
        if (sample.Id != _primaryId && _phase != MeshNavPhase.Idle)
        {
            return MeshNavOutput.Ignored;
        }

        var fromDownX = sample.X - _downX;
        var fromDownY = sample.Y - _downY;
        if (_phase == MeshNavPhase.LongPress)
        {
            return new MeshNavOutput { Consumed = true, SuppressTap = true };
        }

        if (!_movedPastSlop && !Exceeds(fromDownX, fromDownY, slop))
        {
            return new MeshNavOutput { Consumed = true };
        }

        if (!_movedPastSlop)
        {
            _movedPastSlop = true;
            _longPressFired = false;
            _phase = pan ? MeshNavPhase.Pan : MeshNavPhase.Orbit;
        }

        var dx = sample.X - previous.X;
        var dy = sample.Y - previous.Y;
        _lastX = sample.X;
        _lastY = sample.Y;
        _ = options;
        if (pan)
        {
            TrackVelocity(dx, dy, sample.TimeMs, pan: true, zoomRatio: 0f);
            return new MeshNavOutput
            {
                Consumed = true,
                PauseTurntable = true,
                PanDxDip = dx,
                PanDyDip = dy
            };
        }

        // Touch yaw is grab-the-model: a rightward finger spins the front right.
        // Mouse and pen keep the existing MeshCamera.Orbit sign.
        var orbitDx = sample.Kind == MeshPointerKind.Touch ? -dx : dx;
        TrackVelocity(orbitDx, dy, sample.TimeMs, pan: false, zoomRatio: 0f);
        return new MeshNavOutput
        {
            Consumed = true,
            PauseTurntable = true,
            OrbitDxDip = orbitDx,
            OrbitDyDip = dy
        };
    }

    private MeshNavOutput OrbitDelta(float dx, float dy, long timeMs, in MeshNavOptions options)
    {
        // Resume-orbit after a two-finger lift is still a one-finger touch drag.
        var orbitDx = -dx;
        TrackVelocity(orbitDx, dy, timeMs, pan: false, zoomRatio: 0f);
        _ = options;
        return new MeshNavOutput
        {
            Consumed = true,
            PauseTurntable = true,
            OrbitDxDip = orbitDx,
            OrbitDyDip = dy
        };
    }

    private MeshNavOutput ApplyPanZoom(List<Contact> touches, long timeMs, in MeshNavOptions options)
    {
        var a = touches[0];
        var b = touches[1];
        Midpoint(a.X, a.Y, b.X, b.Y, out var mx, out var my);
        var span = Span(a.X, a.Y, b.X, b.Y);
        var panDx = mx - _refMidX;
        var panDy = my - _refMidY;
        var scale = PinchDistanceScale(_refSpan, span);
        var zoomFactor = scale <= 0.001f ? 1f : 1f / scale;
        var dt = Math.Max(8, timeMs - _lastMoveMs);
        TrackVelocity(panDx, panDy, timeMs, pan: true, zoomRatio: (zoomFactor - 1f) / (dt / 1000f));
        _refMidX = mx;
        _refMidY = my;
        _refSpan = span;
        _ = options;
        return new MeshNavOutput
        {
            Consumed = true,
            PauseTurntable = true,
            PanDxDip = panDx,
            PanDyDip = panDy,
            ZoomFactor = zoomFactor,
            PinchCenterX = mx,
            PinchCenterY = my
        };
    }

    private void BeginPending(in MeshPointerSample sample)
    {
        _primaryId = sample.Id;
        _downX = sample.X;
        _downY = sample.Y;
        _lastX = sample.X;
        _lastY = sample.Y;
        _downMs = sample.TimeMs;
        _movedPastSlop = false;
        _longPressFired = false;
        _suppressTap = false;
        _phase = MeshNavPhase.Pending;
        _lastMoveMs = sample.TimeMs;
        _orbitVelX = 0;
        _orbitVelY = 0;
        _panVelX = 0;
        _panVelY = 0;
        _pinchVel = 0;
    }

    private void BeginPanZoom(List<Contact> touches)
    {
        var a = touches[0];
        var b = touches[1];
        Midpoint(a.X, a.Y, b.X, b.Y, out _refMidX, out _refMidY);
        _refSpan = Math.Max(0.001f, Span(a.X, a.Y, b.X, b.Y));
        _phase = MeshNavPhase.PanZoom;
        _movedPastSlop = true;
        _longPressFired = false;
        _orbitVelX = 0;
        _orbitVelY = 0;
        StopInertia();
    }

    private void StartReleaseInertia(in MeshNavOptions options, bool orbit, bool pan, bool pinch)
    {
        _phase = MeshNavPhase.Idle;
        if (options.ReducedMotion)
        {
            StopInertia();
            return;
        }

        _orbitInertia = orbit && (MathF.Abs(_orbitVelX) > 0.01f || MathF.Abs(_orbitVelY) > 0.01f);
        _panInertia = pan && (MathF.Abs(_panVelX) > 0.01f || MathF.Abs(_panVelY) > 0.01f);
        _pinchInertia = pinch && MathF.Abs(_pinchVel) > 0.001f;
        if (_orbitInertia || _panInertia || _pinchInertia)
        {
            _phase = MeshNavPhase.Inertia;
            _inertiaStartMs = _lastMoveMs;
        }
    }

    private void TrackVelocity(float dx, float dy, long timeMs, bool pan, float zoomRatio)
    {
        var dt = Math.Max(8, timeMs - _lastMoveMs) / 1000f;
        _lastMoveMs = timeMs;
        if (pan)
        {
            _panVelX = dx / dt;
            _panVelY = dy / dt;
            _pinchVel = zoomRatio;
        }
        else
        {
            _orbitVelX = dx / dt;
            _orbitVelY = dy / dt;
        }
    }

    private void StopInertia()
    {
        _orbitInertia = false;
        _panInertia = false;
        _pinchInertia = false;
        if (_phase == MeshNavPhase.Inertia)
        {
            _phase = MeshNavPhase.Idle;
        }
    }

    private bool ShouldIgnoreTouch(in MeshPointerSample sample, in MeshNavOptions options)
    {
        if (sample.Kind != MeshPointerKind.Touch)
        {
            return false;
        }

        if (_penDown)
        {
            return true;
        }

        return !options.TouchGesturesEnabled && !_contacts.ContainsKey(sample.Id);
    }

    private void DropIgnoredTouches()
    {
        if (!_penDown)
        {
            return;
        }

        var drop = new List<uint>();
        foreach (var pair in _contacts)
        {
            if (pair.Value.Kind == MeshPointerKind.Touch)
            {
                drop.Add(pair.Key);
            }
        }

        foreach (var id in drop)
        {
            _contacts.Remove(id);
        }
    }

    private void RefreshPenDown()
    {
        _penDown = false;
        foreach (var contact in _contacts.Values)
        {
            if (contact.Kind == MeshPointerKind.Pen)
            {
                _penDown = true;
                return;
            }
        }
    }

    private List<Contact> TouchContacts()
    {
        var list = new List<Contact>();
        foreach (var contact in _contacts.Values)
        {
            if (contact.Kind == MeshPointerKind.Touch)
            {
                list.Add(contact);
            }
        }

        list.Sort((a, b) => a.Id.CompareTo(b.Id));
        return list;
    }

    private MeshPointerKind PrimaryKind()
    {
        if (_contacts.TryGetValue(_primaryId, out var contact))
        {
            return contact.Kind;
        }

        return _lastKind;
    }

    private void NoteKind(MeshPointerKind kind)
    {
        _lastKind = kind;
        LastInputWasTouch = kind == MeshPointerKind.Touch;
    }

    private static bool Exceeds(float dx, float dy, float slop) =>
        dx * dx + dy * dy >= slop * slop;

    private struct Contact
    {
        public uint Id;
        public float X;
        public float Y;
        public MeshPointerKind Kind;

        public static Contact From(in MeshPointerSample sample) => new()
        {
            Id = sample.Id,
            X = sample.X,
            Y = sample.Y,
            Kind = sample.Kind
        };
    }
}

public enum MeshPointerKind
{
    Mouse,
    Touch,
    Pen,
    Touchpad
}

public enum MeshNavPhase
{
    Idle,
    Pending,
    Orbit,
    Pan,
    PanZoom,
    ResumeOrbitWait,
    LongPress,
    Inertia
}

public struct MeshPointerSample
{
    public uint Id;
    public float X;
    public float Y;
    public long TimeMs;
    public MeshPointerKind Kind;
    public bool Barrel;
    public bool Eraser;
    public bool MiddleButton;
    public bool RightButton;
}

public struct MeshNavOptions
{
    public bool TouchGesturesEnabled;
    public bool ReducedMotion;
    public bool HasContextMenu;
    public float ViewportWidth;
    public float ViewportHeight;
}

public struct MeshNavOutput
{
    public static MeshNavOutput None => default;

    public static MeshNavOutput Ignored => default;

    public bool Consumed;
    public bool PauseTurntable;
    public bool StopInertia;
    public bool OpenContextMenu;
    public bool SuppressTap;
    public float OrbitDxDip;
    public float OrbitDyDip;
    public float PanDxDip;
    public float PanDyDip;
    public float ZoomFactor;
    public float PinchCenterX;
    public float PinchCenterY;

    public bool HasCameraDelta =>
        OrbitDxDip != 0f
        || OrbitDyDip != 0f
        || PanDxDip != 0f
        || PanDyDip != 0f
        || (ZoomFactor != 0f && MathF.Abs(ZoomFactor - 1f) > 0.0001f);
}
