using System.Diagnostics;

namespace Palace.Helpers;

/// <summary>Release-visible GPU composition init diagnostics (no WinUI).</summary>
public static class GpuCompositionDiag
{
    public static void LogFailure(string step, int hr = 0)
    {
        var detail = hr == 0
            ? step
            : $"{step} HRESULT 0x{hr:X8}";
        Trace.WriteLine($"Palace.GpuComposition {detail}");
        ErrorReporter.LogOnly("GpuComposition", new InvalidOperationException(detail));
    }
}