using System.Runtime.InteropServices;
using Microsoft.UI.Xaml.Controls;
using Palace.Helpers;
using Palace.Services;
using WinRT;

namespace Palace.Controls;

/// <summary>
/// Owns a WinUI <see cref="SwapChainPanel"/> plus Diligent composition swapchain
/// lifecycle (attach / detach / resize / DPI <c>SetMatrixTransform</c> / device-lost
/// recreate / latency-1). Still decode and 3D mesh bind later — this host has neither.
/// </summary>
public sealed partial class SmoothSwapChainHost : UserControl, IDisposable
{
    private readonly SmoothPresenterLifecycle _life = new();
    private nint _nativeHost;
    private nint _swapChain;
    private float _matrixScaleX = 1f;
    private float _matrixScaleY = 1f;
    private bool _disposed;
    private string? _logDataDir;

    public SmoothSwapChainHost()
    {
        InitializeComponent();
    }

    /// <summary>Composition panel presenters attach input handlers to.</summary>
    public SwapChainPanel Panel => ScpSmooth;

    public SmoothPresenterLifecycle Lifecycle => _life;

    /// <summary>Diligent device host (`psv_create`). 0 when not attached.</summary>
    public nint NativeHost => _nativeHost;

    public nint SwapChain => _swapChain;

    public string Status { get; private set; } = "idle";

    /// <summary>
    /// True when the last attach failed because the adapter was still removed (TDR sticky).
    /// </summary>
    public bool LastCreateWasDeviceLost { get; private set; }

    public bool IsAttached =>
        _nativeHost != 0
        && _swapChain != 0
        && _life.Phase is SmoothPresenterPhase.Attached or SmoothPresenterPhase.Running;

    /// <summary>
    /// Create Diligent host + composition swapchain, bind to the panel, apply DPI matrix.
    /// Tears down any prior device first.
    /// </summary>
    public bool TryAttach(double dipW, double dipH, float scaleX, float scaleY, string? logDataDir)
    {
        if (_disposed)
        {
            Status = "disposed";
            return false;
        }

        if (!SmoothPresenterNative.IsSupportedArchitecture)
        {
            Status = "x64 only — " + SmoothPresenterNative.ArchitectureCaption;
            return false;
        }

        if (!SmoothPresenterNative.IsAvailable)
        {
            Status = SmoothPresenterNative.AvailabilityCaption;
            return false;
        }

        _logDataDir = logDataDir;
        ReleaseDevice();

        var runStamp = DateTime.UtcNow.ToString("yyyyMMdd-HHmmss");
        var debugLogDir = string.IsNullOrWhiteSpace(logDataDir)
            ? Path.GetTempPath()
            : logDataDir;
        var debugLog = Path.Combine(debugLogDir, "smooth-diligent-debug-" + runStamp + ".log");
        _ = SmoothPresenterNative.SetDebugLogPath(debugLog);
        AppendSmoothEnvNote(debugLog, "PALACE_SMOOTH_DRED");
        AppendSmoothEnvNote(debugLog, "PALACE_SMOOTH_GPU_EVIDENCE");
#if DEBUG
        AppendSmoothEnvNote(debugLog, "PALACE_SMOOTH_TEST_REMOVE_DEVICE");
#endif
        try
        {
            File.AppendAllText(
                debugLog,
                "smooth-debug source=palace severity=NOTE psv=- msg=debugLogPath="
                + debugLog
                + " func=- file=- line=0"
                + Environment.NewLine);
        }
        catch
        {
            // logging must not block start
        }

        _nativeHost = SmoothPresenterNative.CreateHost(SmoothPresenterNative.Backend.Auto);
        if (_nativeHost == 0)
        {
            var createErr = SmoothPresenterNative.LastError(0);
            Status = "psv_create failed: " + createErr;
            if (createErr.Contains("device still removed", StringComparison.Ordinal))
            {
                LastCreateWasDeviceLost = true;
            }

            return false;
        }

        LastCreateWasDeviceLost = false;
        _life.MarkCreated();

        _ = SmoothPresenterNative.SetDpiScale(_nativeHost, scaleX, scaleY);
        _ = _life.TrySetDpi(scaleX, scaleY);

        var (w, h) = SmoothPresenterLifecycle.PhysicalSize(dipW, dipH, scaleX, scaleY);
        var create = SmoothPresenterNative.CreateCompositionSwapChain(_nativeHost, w, h, out _swapChain);
        if (create == SmoothPresenterNative.StatusCode.DeviceLost)
        {
            LastCreateWasDeviceLost = true;
            Status = $"composition swapchain device lost: {SmoothPresenterNative.LastError(_nativeHost)}";
            ReleaseDevice();
            return false;
        }

        if (create != SmoothPresenterNative.StatusCode.Ok || _swapChain == 0)
        {
            Status = $"composition swapchain failed ({create}): {SmoothPresenterNative.LastError(_nativeHost)}";
            ReleaseDevice();
            return false;
        }

        try
        {
            var native = ScpSmooth.As<ISwapChainPanelNative>();
            int hr;
            try
            {
                hr = native.SetSwapChain(_swapChain);
            }
            finally
            {
                ReleasePanelNative(native);
            }
            if (hr != 0)
            {
                Status = $"SetSwapChain HRESULT 0x{hr:X8}";
                ReleaseDevice();
                return false;
            }
        }
        catch (Exception ex)
        {
            Status = "SetSwapChain threw " + ex.GetType().Name + ": " + ex.Message;
            ReleaseDevice();
            return false;
        }

        ApplyCompositionScaleTransform(scaleX, scaleY);
        _life.MarkAttached(w, h);
        Status = $"attached {w}x{h} {SmoothPresenterNative.GetBackend(_nativeHost)}";
        return true;
    }

    /// <summary>
    /// DPI + physical resize. Caller presents after this returns. Does not rebuild still pyramids.
    /// </summary>
    public bool TryResize(double dipW, double dipH, float scaleX, float scaleY)
    {
        if (_disposed || _nativeHost == 0)
        {
            return false;
        }

        _ = SmoothPresenterNative.SetDpiScale(_nativeHost, scaleX, scaleY);
        if (_life.TrySetDpi(scaleX, scaleY))
        {
            Status = $"dpi {_life.DpiScaleX:F2}x{_life.DpiScaleY:F2}";
        }

        ApplyCompositionScaleTransform(scaleX, scaleY);

        if (dipW < 2 || dipH < 2)
        {
            return false;
        }

        var (w, h) = SmoothPresenterLifecycle.PhysicalSize(dipW, dipH, scaleX, scaleY);
        if (!_life.TryResize(w, h))
        {
            return false;
        }

        var resize = SmoothPresenterNative.Resize(_nativeHost, w, h);
        if (resize == SmoothPresenterNative.StatusCode.DeviceLost)
        {
            DetachForDeviceLost();
            return false;
        }

        if (resize != SmoothPresenterNative.StatusCode.Ok)
        {
            Status = $"resize failed ({resize}): {SmoothPresenterNative.LastError(_nativeHost)}";
            return false;
        }

        ApplyCompositionScaleTransform(scaleX, scaleY);
        _life.CommitResize(w, h);
        return true;
    }

    /// <summary>
    /// Detach the panel, destroy the Diligent device, mark <see cref="SmoothPresenterPhase.DeviceLost"/>.
    /// Still presenters clear viewport/tile state before or after this call.
    /// </summary>
    public void DetachForDeviceLost()
    {
        if (_disposed)
        {
            return;
        }

        _life.MarkDeviceLost();
        Status = "device lost — recreate required";
        UnbindAndReleaseDevice();
    }

    /// <summary>
    /// Clean unbind (presenter Dispose / Bind(null)) — does not mark DeviceLost.
    /// </summary>
    public void ReleaseAttach()
    {
        if (_disposed)
        {
            return;
        }

        UnbindAndReleaseDevice();
        Status = "idle";
    }

    private void UnbindAndReleaseDevice()
    {
        try
        {
            if (_swapChain != 0)
            {
                var native = ScpSmooth.As<ISwapChainPanelNative>();
                try
                {
                    _ = native.SetSwapChain(IntPtr.Zero);
                }
                finally
                {
                    ReleasePanelNative(native);
                }
            }
        }
        catch
        {
            // panel may already be gone
        }

        ReleaseDevice();
    }

    /// <summary>
    /// After device lost: <see cref="SmoothPresenterLifecycle.BeginRecreate"/> then <see cref="TryAttach"/>.
    /// </summary>
    public bool TryRecreateAfterDeviceLost(
        double dipW,
        double dipH,
        float scaleX,
        float scaleY,
        string? logDataDir)
    {
        if (_disposed || !_life.NeedsRecreate)
        {
            return false;
        }

        _life.BeginRecreate();
        if (!TryAttach(dipW, dipH, scaleX, scaleY, logDataDir ?? _logDataDir))
        {
            if (_life.Phase != SmoothPresenterPhase.DeviceLost)
            {
                _life.MarkDeviceLost();
            }

            if (LastCreateWasDeviceLost)
            {
                Status = "device lost — recreate deferred (device still removed)";
            }

            return false;
        }

        return true;
    }

    /// <summary>
    /// Bind a composition swapchain created by the mesh presenter to this panel.
    /// Does not create the still Diligent device.
    /// </summary>
    public bool BindExternalSwapChain(nint swapChain, float scaleX, float scaleY)
    {
        if (_disposed || swapChain == 0)
        {
            Status = "mesh swapchain missing";
            if (swapChain != 0)
            {
                Marshal.Release(swapChain);
            }

            return false;
        }

        ReleaseAttach();
        _swapChain = swapChain;
        try
        {
            var native = ScpSmooth.As<ISwapChainPanelNative>();
            int hr;
            try
            {
                hr = native.SetSwapChain(_swapChain);
            }
            finally
            {
                ReleasePanelNative(native);
            }
            if (hr != 0)
            {
                Status = $"mesh SetSwapChain HRESULT 0x{hr:X8}";
                Marshal.Release(_swapChain);
                _swapChain = 0;
                return false;
            }
        }
        catch (Exception ex)
        {
            Status = "mesh SetSwapChain threw " + ex.GetType().Name + ": " + ex.Message;
            if (_swapChain != 0)
            {
                Marshal.Release(_swapChain);
            }

            _swapChain = 0;
            return false;
        }

        _life.MarkCreated();
        _life.MarkAttached(2, 2);
        ApplyCompositionScaleTransform(scaleX <= 0 ? 1f : scaleX, scaleY <= 0 ? 1f : scaleY);
        Status = "mesh attached";
        return true;
    }

    public void UnbindExternalSwapChain()
    {
        if (_disposed)
        {
            return;
        }

        try
        {
            var native = ScpSmooth.As<ISwapChainPanelNative>();
            try
            {
                _ = native.SetSwapChain(IntPtr.Zero);
            }
            finally
            {
                ReleasePanelNative(native);
            }
        }
        catch
        {
            // panel may already be gone
        }

        // Ownership rule: pm3_create_composition_swapchain returns an AddRef'd
        // swapchain. This host holds that reference, releases it once after
        // unbinding, then the caller destroys the mesh presenter.
        if (_swapChain != 0)
        {
            Marshal.Release(_swapChain);
        }

        _swapChain = 0;
        Status = "idle";
    }

    public void MarkRunning() => _life.MarkRunning();

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        try
        {
            if (_swapChain != 0)
            {
                var native = ScpSmooth.As<ISwapChainPanelNative>();
                try
                {
                    _ = native.SetSwapChain(IntPtr.Zero);
                }
                finally
                {
                    ReleasePanelNative(native);
                }
            }
        }
        catch
        {
            // panel may already be gone
        }

        ReleaseDevice();
        _life.MarkDisposed();
    }

    /// <summary>
    /// Invert CompositionScale so a physical-pixel buffer is not scaled again by XAML.
    /// </summary>
    private void ApplyCompositionScaleTransform(float scaleX, float scaleY)
    {
        if (_swapChain == 0 || scaleX <= 0 || scaleY <= 0)
        {
            return;
        }

        _matrixScaleX = scaleX;
        _matrixScaleY = scaleY;
        var matrix = new DxgiMatrix3x2F
        {
            _11 = 1f / scaleX,
            _12 = 0,
            _21 = 0,
            _22 = 1f / scaleY,
            _31 = 0,
            _32 = 0
        };
        var hr = CallSetMatrixTransform(_swapChain, ref matrix);
        SmoothPresenterLog.AppendNote(
            _logDataDir,
            $"SetMatrixTransform hr=0x{unchecked((uint)hr):X8} scale={scaleX:0.###}x{scaleY:0.###}");
    }

    private static void ReleasePanelNative(ISwapChainPanelNative native)
    {
        if (native is not null && Marshal.IsComObject(native))
        {
            Marshal.ReleaseComObject(native);
        }
    }

    private void ReleaseDevice()
    {
        if (_swapChain != 0)
        {
            Marshal.Release(_swapChain);
            _swapChain = 0;
        }

        if (_nativeHost != 0)
        {
            SmoothPresenterNative.DestroyHost(_nativeHost);
            _nativeHost = 0;
        }
    }

    private static void AppendSmoothEnvNote(string debugLog, string name)
    {
        var value = Environment.GetEnvironmentVariable(name);
        var shown = string.IsNullOrEmpty(value) ? "(unset)" : value;
        try
        {
            File.AppendAllText(
                debugLog,
                "smooth-debug source=palace severity=NOTE psv=- msg="
                + name
                + "="
                + shown
                + " func=- file=- line=0"
                + Environment.NewLine);
        }
        catch
        {
            // logging must not block start
        }
    }

    private const int ENoInterface = unchecked((int)0x80004002);
    private static readonly Guid IidDxgiSwapChain2 = new("a8be2ac4-199f-4946-b331-79599fb98de7");

    private static int CallSetMatrixTransform(nint swapChain, ref DxgiMatrix3x2F matrix)
    {
        var swap2 = TryQuery(swapChain, IidDxgiSwapChain2);
        if (swap2 == 0)
        {
            return ENoInterface;
        }

        try
        {
            var fn = Marshal.GetDelegateForFunctionPointer<SetMatrixTransformDelegate>(
                Vtbl(swap2, GalleryPresent.DxgiSwapChain2SetMatrixTransformVtbl));
            return fn(swap2, ref matrix);
        }
        finally
        {
            Release(ref swap2);
        }
    }

    private static nint TryQuery(nint unk, Guid iid)
    {
        if (unk == 0)
        {
            return 0;
        }

        try
        {
            var fn = Marshal.GetDelegateForFunctionPointer<QueryInterfaceDelegate>(Vtbl(unk, 0));
            var hr = fn(unk, ref iid, out var ppv);
            return hr < 0 ? 0 : ppv;
        }
        catch
        {
            return 0;
        }
    }

    private static void Release(ref nint unk)
    {
        if (unk == 0)
        {
            return;
        }

        var fn = Marshal.GetDelegateForFunctionPointer<ReleaseDelegate>(Vtbl(unk, 2));
        fn(unk);
        unk = 0;
    }

    private static nint Vtbl(nint unk, int index)
    {
        var table = Marshal.ReadIntPtr(unk);
        return Marshal.ReadIntPtr(table, index * nint.Size);
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct DxgiMatrix3x2F
    {
        public float _11;
        public float _12;
        public float _21;
        public float _22;
        public float _31;
        public float _32;
    }

    private delegate int QueryInterfaceDelegate(nint self, ref Guid iid, out nint ppv);
    private delegate uint ReleaseDelegate(nint self);
    private delegate int SetMatrixTransformDelegate(nint self, ref DxgiMatrix3x2F matrix);

    [ComImport]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    [Guid("63aad0b8-7c24-40ff-85a8-640d944cc325")]
    private interface ISwapChainPanelNative
    {
        [PreserveSig]
        int SetSwapChain(IntPtr swapChain);
    }
}
