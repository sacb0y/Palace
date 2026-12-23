namespace Palace.Helpers;

/// <summary>One live 3D slot: inline overlay or separate window (WWAS-20 §1.1).</summary>
public static class Mesh3dSlotPolicy
{
    public enum PopOutFromInline
    {
        HandOffToWindow,
        WindowAlreadyShowingOther
    }

    public enum OpenInlineWhileWindow
    {
        CloseWindowOpenInlineResetView,
        WindowStays
    }

    /// <summary>Opening inline while a mesh window is open closes the window (design default).</summary>
    public static OpenInlineWhileWindow ResolveOpenInlineWhileWindow(bool meshWindowOpen) =>
        meshWindowOpen ? OpenInlineWhileWindow.CloseWindowOpenInlineResetView : OpenInlineWhileWindow.WindowStays;

    public static PopOutFromInline ResolvePopOut(bool inlineOpen, bool sameModelInline) =>
        inlineOpen && sameModelInline
            ? PopOutFromInline.HandOffToWindow
            : PopOutFromInline.WindowAlreadyShowingOther;
}