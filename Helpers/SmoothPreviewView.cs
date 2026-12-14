namespace Palace.Helpers;

/// <summary>
/// WinUI-free preview seed and panel-size state. A view is not established
/// until the panel has a real size, and Cover/Actual record the panel so a
/// later resize keeps the image centered.
/// </summary>
public sealed class SmoothPreviewView
{
    public bool Established { get; private set; }
    public bool PendingFrame { get; private set; }
    public float Zoom { get; private set; } = 1f;
    public float TargetZoom { get; private set; } = 1f;
    public float Tx { get; private set; }
    public float Ty { get; private set; }
    public float FitZoom { get; private set; } = 1f;
    public float PanelDevW { get; private set; } = 1f;
    public float PanelDevH { get; private set; } = 1f;

    public static bool PanelSized(float panelDevW, float panelDevH) =>
        panelDevW >= 2f && panelDevH >= 2f;

    public bool TrySeedFit(float panelW, float panelH, int orientedW, int orientedH)
    {
        if (!PanelSized(panelW, panelH))
        {
            Established = false;
            PendingFrame = true;
            return false;
        }

        var fit = SmoothViewportArmPolicy.FitCentered(panelW, panelH, orientedW, orientedH);
        Apply(fit.Zoom, fit.Zoom, fit.Tx, fit.Ty, fit.FitZoom, panelW, panelH);
        return true;
    }

    public bool TrySeedCover(float panelW, float panelH, int orientedW, int orientedH)
    {
        if (!PanelSized(panelW, panelH))
        {
            Established = false;
            PendingFrame = true;
            return false;
        }

        var cover = SmoothViewportArmPolicy.CoverCentered(panelW, panelH, orientedW, orientedH);
        Apply(cover.Zoom, cover.Zoom, cover.Tx, cover.Ty, cover.FitZoom, panelW, panelH);
        return true;
    }

    public bool TrySeedActual(float panelW, float panelH, int orientedW, int orientedH)
    {
        if (!TrySeedFit(panelW, panelH, orientedW, orientedH))
        {
            return false;
        }

        var aboutX = panelW * 0.5f;
        var aboutY = panelH * 0.5f;
        var next = SmoothViewport.ZoomAbout(Zoom, Tx, Ty, SmoothZoomHud.ActualZoom, aboutX, aboutY);
        Zoom = next.Zoom;
        TargetZoom = next.Zoom;
        Tx = next.Tx;
        Ty = next.Ty;
        return true;
    }

    public void RecordPanel(float panelW, float panelH)
    {
        if (!PanelSized(panelW, panelH))
        {
            return;
        }

        PanelDevW = panelW;
        PanelDevH = panelH;
    }

    public void ApplyRestored(float zoom, float tx, float ty, float panelW, float panelH)
    {
        Zoom = zoom;
        TargetZoom = zoom;
        Tx = tx;
        Ty = ty;
        RecordPanel(panelW, panelH);
        Established = PanelSized(PanelDevW, PanelDevH);
        PendingFrame = !Established;
    }

    public void Resize(float newPanelW, float newPanelH, int orientedW, int orientedH)
    {
        if (!Established || !PanelSized(newPanelW, newPanelH))
        {
            return;
        }

        var next = SmoothViewportArmPolicy.AfterPanelResize(
            PanelDevW,
            PanelDevH,
            newPanelW,
            newPanelH,
            Zoom,
            TargetZoom,
            Tx,
            Ty,
            FitZoom,
            orientedW,
            orientedH);
        Apply(next.Zoom, next.Zoom, next.Tx, next.Ty, next.FitZoom, newPanelW, newPanelH);
    }

    /// <summary>Image-space center stays under the panel center after a resize.</summary>
    public (float X, float Y) ImagePointUnderPanelCenter()
    {
        var cx = PanelDevW * 0.5f;
        var cy = PanelDevH * 0.5f;
        var z = Zoom > 1e-6f ? Zoom : 1f;
        return ((cx - Tx) / z, (cy - Ty) / z);
    }

    private void Apply(
        float zoom,
        float targetZoom,
        float tx,
        float ty,
        float fitZoom,
        float panelW,
        float panelH)
    {
        Zoom = zoom;
        TargetZoom = targetZoom;
        Tx = tx;
        Ty = ty;
        FitZoom = fitZoom;
        PanelDevW = panelW;
        PanelDevH = panelH;
        Established = true;
        PendingFrame = false;
    }
}
