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
    public float Zoom { get; set; } = 1f;
    public float TargetZoom { get; set; } = 1f;
    public float Tx { get; set; }
    public float Ty { get; set; }
    public float FitZoom { get; set; } = 1f;
    public float PanelDevW { get; set; } = 1f;
    public float PanelDevH { get; set; } = 1f;

    public bool ShouldShowPreview => Established && !PendingFrame;

    /// <summary>SizeChanged and host start must seed until this still has a framed view.</summary>
    public bool NeedsOpeningSeed => !Established || PendingFrame;

    public static bool PanelSized(float panelDevW, float panelDevH) =>
        panelDevW >= 2f && panelDevH >= 2f;

    public void Reset()
    {
        Established = false;
        PendingFrame = false;
        Zoom = 1f;
        TargetZoom = 1f;
        Tx = 0f;
        Ty = 0f;
        FitZoom = 1f;
        PanelDevW = 1f;
        PanelDevH = 1f;
    }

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

    /// <summary>
    /// Zoom the current view to actual pixels about the panel center and
    /// record the panel so a later resize keeps the image centered.
    /// </summary>
    public bool TryActual(float panelW, float panelH)
    {
        if (!PanelSized(panelW, panelH))
        {
            Established = false;
            PendingFrame = true;
            return false;
        }

        var aboutX = panelW * 0.5f;
        var aboutY = panelH * 0.5f;
        var next = SmoothViewport.ZoomAbout(Zoom, Tx, Ty, SmoothZoomHud.ActualZoom, aboutX, aboutY);
        Zoom = next.Zoom;
        TargetZoom = next.Zoom;
        Tx = next.Tx;
        Ty = next.Ty;
        PanelDevW = panelW;
        PanelDevH = panelH;
        Established = true;
        PendingFrame = false;
        return true;
    }

    public bool TryRestore(float zoom, float tx, float ty, float panelW, float panelH)
    {
        if (!PanelSized(panelW, panelH))
        {
            return false;
        }

        Zoom = zoom;
        TargetZoom = zoom;
        Tx = tx;
        Ty = ty;
        PanelDevW = panelW;
        PanelDevH = panelH;
        Established = true;
        PendingFrame = false;
        return true;
    }

    public void Resize(float newPanelW, float newPanelH, int orientedW, int orientedH)
    {
        if (!Established || !PanelSized(newPanelW, newPanelH))
        {
            return;
        }

        var cover = SmoothViewportArmPolicy.CoverCentered(
            PanelDevW, PanelDevH, orientedW, orientedH);
        var atCover = SmoothViewportArmPolicy.IsAtFit(Zoom, cover.Zoom)
            || SmoothViewportArmPolicy.IsAtFit(TargetZoom, cover.Zoom);
        var atActual = SmoothViewportArmPolicy.IsAtFit(Zoom, SmoothZoomHud.ActualZoom);
        if (atCover && !atActual)
        {
            var filled = SmoothViewportArmPolicy.CoverCentered(
                newPanelW, newPanelH, orientedW, orientedH);
            Apply(filled.Zoom, filled.Zoom, filled.Tx, filled.Ty, filled.FitZoom, newPanelW, newPanelH);
            return;
        }

        var atFit = SmoothViewportArmPolicy.IsAtFit(Zoom, FitZoom)
            || SmoothViewportArmPolicy.IsAtFit(TargetZoom, FitZoom);
        if (atFit)
        {
            var fitted = SmoothViewportArmPolicy.FitCentered(
                newPanelW, newPanelH, orientedW, orientedH);
            Apply(fitted.Zoom, fitted.Zoom, fitted.Tx, fitted.Ty, fitted.FitZoom, newPanelW, newPanelH);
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
