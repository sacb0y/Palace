namespace Palace.Helpers;

/// <summary>
/// Turntable camera for the 3D viewer. WinUI-free so Palace.Tests can cover rates.
/// Yaw is around the up axis; pitch is clamped to ±89°. No roll.
/// </summary>
public sealed class MeshCamera
{
    public const float DefaultYawDeg = 30f;
    public const float DefaultPitchDeg = 15f;
    public const float VerticalFovDeg = 35f;
    public const float PitchLimitDeg = 89f;
    public const float FrameMargin = 1.10f;

    public float YawDeg { get; private set; } = DefaultYawDeg;
    public float PitchDeg { get; private set; } = DefaultPitchDeg;
    public float Distance { get; private set; } = 3f;
    public float PivotX { get; private set; }
    public float PivotY { get; private set; }
    public float PivotZ { get; private set; }
    public float FramedDistance { get; private set; } = 3f;
    public float BoundsRadius { get; private set; } = 1f;
    public float Aspect { get; set; } = 1f;

    public float MinDistance => Math.Max(0.001f, BoundsRadius * 0.05f);
    public float MaxDistance => Math.Max(MinDistance + 0.001f, FramedDistance * 8f);

    public void Frame(float minX, float minY, float minZ, float maxX, float maxY, float maxZ, bool resetOrientation)
    {
        var cx = (minX + maxX) * 0.5f;
        var cy = (minY + maxY) * 0.5f;
        var cz = (minZ + maxZ) * 0.5f;
        var dx = maxX - minX;
        var dy = maxY - minY;
        var dz = maxZ - minZ;
        BoundsRadius = Math.Max(0.001f, 0.5f * MathF.Sqrt(dx * dx + dy * dy + dz * dz));
        PivotX = cx;
        PivotY = cy;
        PivotZ = cz;
        var half = VerticalFovDeg * MathF.PI / 360f;
        FramedDistance = BoundsRadius * FrameMargin / MathF.Max(0.05f, MathF.Tan(half));
        Distance = FramedDistance;
        if (resetOrientation)
        {
            YawDeg = DefaultYawDeg;
            PitchDeg = DefaultPitchDeg;
        }

        ClampDistance();
    }

    public void ResetView()
    {
        YawDeg = DefaultYawDeg;
        PitchDeg = DefaultPitchDeg;
        Distance = FramedDistance;
        ClampDistance();
    }

    /// <summary>Yaw 360° per viewport width; pitch 180° per viewport height. Drag down tilts the camera up.</summary>
    public void Orbit(float dxDip, float dyDip, float viewportW, float viewportH)
    {
        if (viewportW > 1f)
        {
            YawDeg += dxDip / viewportW * 360f;
        }

        if (viewportH > 1f)
        {
            PitchDeg += dyDip / viewportH * 180f;
        }

        PitchDeg = Math.Clamp(PitchDeg, -PitchLimitDeg, PitchLimitDeg);
        YawDeg = WrapYaw(YawDeg);
    }

    public void OrbitDegrees(float yawDelta, float pitchDelta)
    {
        YawDeg = WrapYaw(YawDeg + yawDelta);
        PitchDeg = Math.Clamp(PitchDeg + pitchDelta, -PitchLimitDeg, PitchLimitDeg);
    }

    /// <summary>Pan 1:1 under the pointer on the plane through the pivot facing the camera.</summary>
    public void Pan(float dxDip, float dyDip, float viewportH)
    {
        if (viewportH < 1f)
        {
            return;
        }

        var worldPerDip = 2f * Distance * MathF.Tan(VerticalFovDeg * MathF.PI / 360f) / viewportH;
        var yaw = YawDeg * MathF.PI / 180f;
        var rightX = MathF.Cos(yaw);
        var rightZ = -MathF.Sin(yaw);
        PivotX -= dxDip * worldPerDip * rightX;
        PivotZ -= dxDip * worldPerDip * rightZ;
        PivotY += dyDip * worldPerDip;
    }

    /// <summary>Wheel zoom: 10% of distance per notch (1.1^n). Positive notches zoom in.</summary>
    public void ZoomNotches(float notches)
    {
        Distance *= MathF.Pow(1.1f, -notches);
        ClampDistance();
    }

    public void ZoomByFactor(float factor)
    {
        if (factor <= 0f)
        {
            return;
        }

        Distance /= factor;
        ClampDistance();
    }

    public void Dolly(float deltaDistance)
    {
        Distance += deltaDistance;
        ClampDistance();
    }

    public void AddYaw(float degrees)
    {
        YawDeg = WrapYaw(YawDeg + degrees);
    }

    public float ZoomPercent => FramedDistance <= 0.001f ? 100f : Distance <= 0.001f ? 100f : FramedDistance / Distance * 100f;

    public void Eye(out float x, out float y, out float z)
    {
        var yaw = YawDeg * MathF.PI / 180f;
        var pitch = PitchDeg * MathF.PI / 180f;
        var cp = MathF.Cos(pitch);
        x = PivotX + Distance * cp * MathF.Sin(yaw);
        y = PivotY + Distance * MathF.Sin(pitch);
        z = PivotZ + Distance * cp * MathF.Cos(yaw);
    }

    /// <summary>Row-major view-projection matching HLSL <c>mul(float4(pos,1), ViewProj)</c>.</summary>
    public void ViewProj(Span<float> m)
    {
        if (m.Length < 16)
        {
            throw new ArgumentException("Need 16 floats.", nameof(m));
        }

        Eye(out var ex, out var ey, out var ez);
        LookAt(ex, ey, ez, PivotX, PivotY, PivotZ, out var view);
        Perspective(VerticalFovDeg, Math.Max(0.05f, Aspect), Math.Max(0.001f, Distance * 0.01f), Distance + BoundsRadius * 8f + 1f, out var proj);
        Mul(view, proj, m);
    }

    private void ClampDistance()
    {
        Distance = Math.Clamp(Distance, MinDistance, MaxDistance);
    }

    private static float WrapYaw(float yaw)
    {
        yaw %= 360f;
        if (yaw < 0f)
        {
            yaw += 360f;
        }

        return yaw;
    }

    private static void LookAt(float ex, float ey, float ez, float tx, float ty, float tz, out float[] m)
    {
        var fx = tx - ex;
        var fy = ty - ey;
        var fz = tz - ez;
        Normalize(ref fx, ref fy, ref fz);
        // right = normalize(cross(up, forward)) for a Y-up look-at, row-vector convention.
        var rx = fz;
        var ry = 0f;
        var rz = -fx;
        Normalize(ref rx, ref ry, ref rz);
        var ux = ry * fz - rz * fy;
        var uy = rz * fx - rx * fz;
        var uz = rx * fy - ry * fx;
        m =
        [
            rx, ux, fx, 0,
            ry, uy, fy, 0,
            rz, uz, fz, 0,
            -(rx * ex + ry * ey + rz * ez),
            -(ux * ex + uy * ey + uz * ez),
            -(fx * ex + fy * ey + fz * ez),
            1
        ];
    }

    private static void Perspective(float fovDeg, float aspect, float near, float far, out float[] m)
    {
        var f = 1f / MathF.Tan(fovDeg * MathF.PI / 360f);
        var nf = near - far;
        m =
        [
            f / aspect, 0, 0, 0,
            0, f, 0, 0,
            0, 0, far / nf, -1,
            0, 0, near * far / nf, 0
        ];
    }

    private static void Mul(float[] a, float[] b, Span<float> o)
    {
        for (var r = 0; r < 4; r++)
        {
            for (var c = 0; c < 4; c++)
            {
                o[r * 4 + c] =
                    a[r * 4 + 0] * b[0 * 4 + c]
                    + a[r * 4 + 1] * b[1 * 4 + c]
                    + a[r * 4 + 2] * b[2 * 4 + c]
                    + a[r * 4 + 3] * b[3 * 4 + c];
            }
        }
    }

    private static void Normalize(ref float x, ref float y, ref float z)
    {
        var len = MathF.Sqrt(x * x + y * y + z * z);
        if (len < 1e-8f)
        {
            x = 1;
            y = 0;
            z = 0;
            return;
        }

        x /= len;
        y /= len;
        z /= len;
    }
}
