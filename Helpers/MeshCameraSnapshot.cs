namespace Palace.Helpers;

/// <summary>Camera state for inline ↔ window hand-off.</summary>
public readonly struct MeshCameraSnapshot
{
    public float YawDeg { get; init; }
    public float PitchDeg { get; init; }
    public float Distance { get; init; }
    public float PivotX { get; init; }
    public float PivotY { get; init; }
    public float PivotZ { get; init; }

    public static MeshCameraSnapshot From(MeshCamera camera) => new()
    {
        YawDeg = camera.YawDeg,
        PitchDeg = camera.PitchDeg,
        Distance = camera.Distance,
        PivotX = camera.PivotX,
        PivotY = camera.PivotY,
        PivotZ = camera.PivotZ
    };
}