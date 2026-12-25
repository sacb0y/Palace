namespace Palace.Helpers;

/// <summary>
/// Ray / mesh hit-testing and double-tap focus policy for the 3D viewer.
/// WinUI-free so Palace.Tests can cover hit, miss, and repeat-focus.
/// </summary>
public static class MeshHitTest
{
    public const float FocusFillFraction = 0.40f;
    public const float FocusAreaRadiusFraction = 0.20f;
    public const int FocusAnimMs = 220;
    public const float SamePointWorldFraction = 0.02f;
    public const float SamePointDip = 8f;

    public static bool RayAabb(
        float ox, float oy, float oz,
        float dx, float dy, float dz,
        float minX, float minY, float minZ,
        float maxX, float maxY, float maxZ,
        out float tHit)
    {
        tHit = 0f;
        var tMin = 0f;
        var tMax = float.PositiveInfinity;
        if (!Slab(ox, dx, minX, maxX, ref tMin, ref tMax)
            || !Slab(oy, dy, minY, maxY, ref tMin, ref tMax)
            || !Slab(oz, dz, minZ, maxZ, ref tMin, ref tMax))
        {
            return false;
        }

        tHit = tMin >= 0f ? tMin : tMax;
        return tHit >= 0f && float.IsFinite(tHit);
    }

    public static bool RayTriangle(
        float ox, float oy, float oz,
        float dx, float dy, float dz,
        float ax, float ay, float az,
        float bx, float by, float bz,
        float cx, float cy, float cz,
        out float tHit)
    {
        tHit = 0f;
        const float eps = 1e-7f;
        var e1x = bx - ax;
        var e1y = by - ay;
        var e1z = bz - az;
        var e2x = cx - ax;
        var e2y = cy - ay;
        var e2z = cz - az;
        var px = dy * e2z - dz * e2y;
        var py = dz * e2x - dx * e2z;
        var pz = dx * e2y - dy * e2x;
        var det = e1x * px + e1y * py + e1z * pz;
        if (MathF.Abs(det) < eps)
        {
            return false;
        }

        var inv = 1f / det;
        var tx = ox - ax;
        var ty = oy - ay;
        var tz = oz - az;
        var u = (tx * px + ty * py + tz * pz) * inv;
        if (u < 0f || u > 1f)
        {
            return false;
        }

        var qx = ty * e1z - tz * e1y;
        var qy = tz * e1x - tx * e1z;
        var qz = tx * e1y - ty * e1x;
        var v = (dx * qx + dy * qy + dz * qz) * inv;
        if (v < 0f || u + v > 1f)
        {
            return false;
        }

        var t = (e2x * qx + e2y * qy + e2z * qz) * inv;
        if (t < eps)
        {
            return false;
        }

        tHit = t;
        return true;
    }

    public static bool RaycastMesh(
        float ox, float oy, float oz,
        float dx, float dy, float dz,
        ReadOnlySpan<float> positionsXyz,
        ReadOnlySpan<int> indices,
        out float hitX, out float hitY, out float hitZ)
    {
        hitX = hitY = hitZ = 0f;
        var best = float.PositiveInfinity;
        var hit = false;
        for (var i = 0; i + 2 < indices.Length; i += 3)
        {
            var ia = indices[i] * 3;
            var ib = indices[i + 1] * 3;
            var ic = indices[i + 2] * 3;
            if (ia < 0 || ib < 0 || ic < 0
                || ia + 2 >= positionsXyz.Length
                || ib + 2 >= positionsXyz.Length
                || ic + 2 >= positionsXyz.Length)
            {
                continue;
            }

            if (!RayTriangle(
                    ox, oy, oz, dx, dy, dz,
                    positionsXyz[ia], positionsXyz[ia + 1], positionsXyz[ia + 2],
                    positionsXyz[ib], positionsXyz[ib + 1], positionsXyz[ib + 2],
                    positionsXyz[ic], positionsXyz[ic + 1], positionsXyz[ic + 2],
                    out var t)
                || t >= best)
            {
                continue;
            }

            best = t;
            hit = true;
            hitX = ox + dx * t;
            hitY = oy + dy * t;
            hitZ = oz + dz * t;
        }

        return hit;
    }

    public static MeshDoubleTapAction ClassifyDoubleTap(
        bool hitModel,
        bool hasFocus,
        float hitX, float hitY, float hitZ,
        float focusX, float focusY, float focusZ,
        float boundsRadius)
    {
        if (!hitModel)
        {
            return MeshDoubleTapAction.Frame;
        }

        if (hasFocus && SameFocusedPoint(hitX, hitY, hitZ, focusX, focusY, focusZ, boundsRadius))
        {
            return MeshDoubleTapAction.Frame;
        }

        return MeshDoubleTapAction.Focus;
    }

    public static bool SameFocusedPoint(
        float ax, float ay, float az,
        float bx, float by, float bz,
        float boundsRadius)
    {
        var dx = ax - bx;
        var dy = ay - by;
        var dz = az - bz;
        var limit = Math.Max(0.001f, boundsRadius * SamePointWorldFraction);
        return dx * dx + dy * dy + dz * dz <= limit * limit;
    }

    public static float FocusDistance(float boundsRadius)
    {
        var area = Math.Max(0.001f, boundsRadius * FocusAreaRadiusFraction);
        var half = MeshCamera.VerticalFovDeg * MathF.PI / 360f;
        return area / (FocusFillFraction * MathF.Max(0.05f, MathF.Tan(half)));
    }

    /// <summary>CSS cubic-bezier(0.1, 0.9, 0.2, 1) used by Frame / focus / Reset.</summary>
    public static float ProgrammaticEase(float t)
    {
        t = Math.Clamp(t, 0f, 1f);
        return CubicBezier(t, 0.1f, 0.9f, 0.2f, 1f);
    }

    private static bool Slab(float origin, float dir, float min, float max, ref float tMin, ref float tMax)
    {
        if (MathF.Abs(dir) < 1e-8f)
        {
            return origin >= min && origin <= max;
        }

        var inv = 1f / dir;
        var t0 = (min - origin) * inv;
        var t1 = (max - origin) * inv;
        if (t0 > t1)
        {
            (t0, t1) = (t1, t0);
        }

        tMin = Math.Max(tMin, t0);
        tMax = Math.Min(tMax, t1);
        return tMin <= tMax;
    }

    private static float CubicBezier(float t, float x1, float y1, float x2, float y2)
    {
        var guess = t;
        for (var i = 0; i < 6; i++)
        {
            var x = Bezier(guess, x1, x2) - t;
            var dx = BezierDx(guess, x1, x2);
            if (MathF.Abs(dx) < 1e-5f)
            {
                break;
            }

            guess = Math.Clamp(guess - x / dx, 0f, 1f);
        }

        return Bezier(guess, y1, y2);
    }

    private static float Bezier(float t, float a, float b)
    {
        var u = 1f - t;
        return 3f * u * u * t * a + 3f * u * t * t * b + t * t * t;
    }

    private static float BezierDx(float t, float a, float b)
    {
        var u = 1f - t;
        return 3f * u * u * a + 6f * u * t * (b - a) + 3f * t * t * (1f - b);
    }
}

public enum MeshDoubleTapAction
{
    Frame,
    Focus
}
