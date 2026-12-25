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

    /// <summary>Precision touchpad scroll orbit — 0.40°/DIP of scroll (WWAS-20 §2.1).</summary>
    public void OrbitTouchpadScroll(float horizontalDip, float verticalDip, bool invertDirection)
    {
        const float degreesPerDip = 0.40f;
        if (invertDirection)
        {
            horizontalDip = -horizontalDip;
            verticalDip = -verticalDip;
        }

        OrbitDegrees(-horizontalDip * degreesPerDip, verticalDip * degreesPerDip);
    }

    public void ApplySnapshot(MeshCameraSnapshot snapshot, bool resetOrientation)
    {
        if (resetOrientation)
        {
            ResetView();
            return;
        }

        YawDeg = snapshot.YawDeg;
        PitchDeg = snapshot.PitchDeg;
        Distance = snapshot.Distance;
        PivotX = snapshot.PivotX;
        PivotY = snapshot.PivotY;
        PivotZ = snapshot.PivotZ;
        ClampDistance();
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

    /// <summary>
    /// Focus a world point: it becomes the pivot and the camera dollies so a
    /// local neighbourhood fills about 40% of viewport height.
    /// </summary>
    public void FocusPoint(float x, float y, float z)
    {
        PivotX = x;
        PivotY = y;
        PivotZ = z;
        Distance = MeshHitTest.FocusDistance(BoundsRadius);
        ClampDistance();
    }

    /// <summary>
    /// Zoom so <paramref name="factor"/> &gt; 1 dollies in, keeping the world
    /// target on the same view ray (pinch / wheel toward cursor).
    /// </summary>
    public void ZoomToward(float factor, float targetX, float targetY, float targetZ)
    {
        if (factor <= 0f)
        {
            return;
        }

        var old = Distance;
        Distance /= factor;
        ClampDistance();
        if (old <= 0.0001f)
        {
            return;
        }

        var scale = Distance / old;
        PivotX = targetX + (PivotX - targetX) * scale;
        PivotY = targetY + (PivotY - targetY) * scale;
        PivotZ = targetZ + (PivotZ - targetZ) * scale;
    }

    /// <summary>
    /// Unproject a viewport DIP point to a world ray. Origin is the camera eye.
    /// </summary>
    public void ScreenRay(
        float xDip,
        float yDip,
        float viewportW,
        float viewportH,
        out float ox, out float oy, out float oz,
        out float dx, out float dy, out float dz)
    {
        Eye(out ox, out oy, out oz);
        dx = 0f;
        dy = 0f;
        dz = 1f;
        if (viewportW < 1f || viewportH < 1f)
        {
            return;
        }

        var fx = PivotX - ox;
        var fy = PivotY - oy;
        var fz = PivotZ - oz;
        Normalize(ref fx, ref fy, ref fz);

        var yaw = YawDeg * MathF.PI / 180f;
        var rx = MathF.Cos(yaw);
        var ry = 0f;
        var rz = -MathF.Sin(yaw);
        Normalize(ref rx, ref ry, ref rz);

        // right × forward so +ndcY points toward the top of the viewport.
        var ux = ry * fz - rz * fy;
        var uy = rz * fx - rx * fz;
        var uz = rx * fy - ry * fx;
        Normalize(ref ux, ref uy, ref uz);

        var ndcX = xDip / viewportW * 2f - 1f;
        var ndcY = 1f - yDip / viewportH * 2f;
        var tanHalf = MathF.Tan(VerticalFovDeg * MathF.PI / 360f);
        var aspect = Math.Max(0.05f, Aspect);
        dx = fx + rx * ndcX * tanHalf * aspect + ux * ndcY * tanHalf;
        dy = fy + ry * ndcX * tanHalf * aspect + uy * ndcY * tanHalf;
        dz = fz + rz * ndcX * tanHalf * aspect + uz * ndcY * tanHalf;
        Normalize(ref dx, ref dy, ref dz);
    }

    /// <summary>World point on the plane through the pivot facing the camera.</summary>
    public void PivotPlanePoint(
        float xDip,
        float yDip,
        float viewportW,
        float viewportH,
        out float x, out float y, out float z)
    {
        ScreenRay(xDip, yDip, viewportW, viewportH, out var ox, out var oy, out var oz, out var dx, out var dy, out var dz);
        Eye(out var ex, out var ey, out var ez);
        var nx = PivotX - ex;
        var ny = PivotY - ey;
        var nz = PivotZ - ez;
        Normalize(ref nx, ref ny, ref nz);
        var denom = dx * nx + dy * ny + dz * nz;
        x = PivotX;
        y = PivotY;
        z = PivotZ;
        if (MathF.Abs(denom) < 1e-6f)
        {
            return;
        }

        var t = ((PivotX - ox) * nx + (PivotY - oy) * ny + (PivotZ - oz) * nz) / denom;
        if (t < 0f)
        {
            return;
        }

        x = ox + dx * t;
        y = oy + dy * t;
        z = oz + dz * t;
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

    /// <summary>
    /// Project a world point to clip space with the current view-projection.
    /// </summary>
    public void Project(float x, float y, float z, out float clipX, out float clipY, out float clipZ, out float clipW)
    {
        Span<float> m = stackalloc float[16];
        ViewProj(m);
        clipX = x * m[0] + y * m[4] + z * m[8] + m[12];
        clipY = x * m[1] + y * m[5] + z * m[9] + m[13];
        clipZ = x * m[2] + y * m[6] + z * m[10] + m[14];
        clipW = x * m[3] + y * m[7] + z * m[11] + m[15];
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

    /// <summary>
    /// Right-handed look-at. Camera axis is normalize(eye − target), so the camera looks down −Z.
    /// Stored row-major for row-vector multiplication.
    /// </summary>
    private static void LookAt(float ex, float ey, float ez, float tx, float ty, float tz, out float[] m)
    {
        var zx = ex - tx;
        var zy = ey - ty;
        var zz = ez - tz;
        Normalize(ref zx, ref zy, ref zz);

        // xaxis = normalize(cross(worldUp, zaxis))
        var xx = zz;
        var xy = 0f;
        var xz = -zx;
        Normalize(ref xx, ref xy, ref xz);

        // yaxis = cross(zaxis, xaxis)
        var yx = zy * xz - zz * xy;
        var yy = zz * xx - zx * xz;
        var yz = zx * xy - zy * xx;

        m =
        [
            xx, yx, zx, 0,
            xy, yy, zy, 0,
            xz, yz, zz, 0,
            -(xx * ex + xy * ey + xz * ez),
            -(yx * ex + yy * ey + yz * ez),
            -(zx * ex + zy * ey + zz * ez),
            1
        ];
    }

    /// <summary>Right-handed perspective, clip depth in [0, 1], stored row-major.</summary>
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
