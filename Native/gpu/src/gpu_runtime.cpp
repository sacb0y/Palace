#include "gpu_runtime.hpp"
#include "palace_gpu.h"

#include <d3d11on12.h>
#include <dxgi1_5.h>

#include <cstdio>
#include <cstring>
#include <mutex>
#include <vector>

#if defined(PALACE_GPU_WITH_DILIGENT)
#  include "EngineFactoryD3D11.h"
#  include "EngineFactoryD3D12.h"
#  include "CommandQueueD3D12.h"
#  include "RenderDeviceD3D11.h"
using namespace Diligent;
#endif

using Microsoft::WRL::ComPtr;

struct GpuRuntime {
    int refs = 0;
    bool lost = false;
    int backend = PSG_BACKEND_AUTO;
    ComPtr<ID3D12Device> d3d12;
    ComPtr<ID3D12CommandQueue> queue;
    ComPtr<ID3D11Device> d3d11;
    ComPtr<ID3D11DeviceContext> d3d11Context;
    ComPtr<ID3D11On12Device> d3d11On12;
    ComPtr<ID3D11Device> composition11;
    ComPtr<ID3D11DeviceContext> composition11Context;
#if defined(PALACE_GPU_WITH_DILIGENT)
    RefCntAutoPtr<IRenderDevice> diligent;
    RefCntAutoPtr<IDeviceContext> context;
    RefCntAutoPtr<ICommandQueue> diligentQueue;
#endif
};

namespace {

std::recursive_mutex g_lock;
GpuRuntime* g_current = nullptr;
std::vector<GpuRuntime*> g_retired;
std::vector<GpuRuntime*> g_ensureHolds;

void SetErr(char* error, int errorBytes, const char* msg)
{
    if (!error || errorBytes <= 0) {
        return;
    }
    std::snprintf(error, static_cast<size_t>(errorBytes), "%s", msg ? msg : "");
}

bool RuntimeRemoved(GpuRuntime* runtime)
{
    if (!runtime) {
        return false;
    }
    if (runtime->d3d12) {
        return runtime->d3d12->GetDeviceRemovedReason() != S_OK;
    }
    if (runtime->d3d11) {
        return runtime->d3d11->GetDeviceRemovedReason() != S_OK;
    }
    return runtime->lost;
}

void DestroyRuntime(GpuRuntime* runtime)
{
    if (!runtime) {
        return;
    }
#if defined(PALACE_GPU_WITH_DILIGENT)
    if (runtime->context && !RuntimeRemoved(runtime)) {
        runtime->context->Flush();
        runtime->context->FinishFrame();
    }
    runtime->context.Release();
    runtime->diligentQueue.Release();
    runtime->diligent.Release();
#endif
    runtime->composition11Context.Reset();
    runtime->composition11.Reset();
    runtime->d3d11On12.Reset();
    runtime->d3d11Context.Reset();
    runtime->d3d11.Reset();
    runtime->queue.Reset();
    runtime->d3d12.Reset();
    delete runtime;
}

void RetireCurrent()
{
    if (!g_current) {
        return;
    }
    g_current->lost = true;
    g_retired.push_back(g_current);
    g_current = nullptr;
}

void ReleaseRuntime(GpuRuntime* runtime)
{
    if (!runtime) {
        return;
    }
    if (runtime->refs > 0) {
        runtime->refs--;
    }
    if (runtime->refs > 0) {
        return;
    }
    if (g_current == runtime) {
        g_current = nullptr;
    }
    for (auto it = g_retired.begin(); it != g_retired.end(); ++it) {
        if (*it == runtime) {
            g_retired.erase(it);
            break;
        }
    }
    DestroyRuntime(runtime);
}

#if defined(PALACE_GPU_WITH_DILIGENT)

bool D3D12PointerHeld(ID3D12Device* device)
{
    if (!device) {
        return false;
    }
    if (g_current && g_current->d3d12.Get() == device) {
        return true;
    }
    for (GpuRuntime* retired : g_retired) {
        if (retired && retired->d3d12.Get() == device) {
            return true;
        }
    }
    return false;
}

bool RetiredHoldsD3D12()
{
    for (GpuRuntime* retired : g_retired) {
        if (retired && retired->d3d12) {
            return true;
        }
    }
    return false;
}

bool CreateIndependentD3D12Device(ID3D12Device** outDevice, char* error, int errorBytes)
{
    if (!outDevice) {
        SetErr(error, errorBytes, "missing D3D12 device out");
        return false;
    }
    *outDevice = nullptr;
#if defined(__ID3D12DeviceFactory_INTERFACE_DEFINED__)
    /* Local GUID: the CI Windows SDK declares CLSID_D3D12DeviceFactory but its
     * import library does not export that symbol, and this link does not use dxguid. */
    static const GUID kClsidD3D12DeviceFactory = {
        0x114863bf, 0xc386, 0x4aee, {0xb3, 0x9d, 0x8f, 0x0b, 0xbb, 0x06, 0x29, 0x55}};
    ComPtr<ID3D12DeviceFactory> factory;
    HRESULT hr = D3D12GetInterface(kClsidD3D12DeviceFactory, IID_PPV_ARGS(&factory));
    if (FAILED(hr) || !factory) {
        SetErr(error, errorBytes, "D3D12 device factory unavailable");
        return false;
    }
    hr = factory->SetFlags(D3D12_DEVICE_FACTORY_FLAG_NONE);
    if (FAILED(hr)) {
        SetErr(error, errorBytes, "D3D12 device factory flags failed");
        return false;
    }
    hr = factory->CreateDevice(nullptr, D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(outDevice));
    if (FAILED(hr) || !*outDevice) {
        ComPtr<IDXGIFactory4> dxgi;
        ComPtr<IDXGIAdapter1> adapter;
        if (SUCCEEDED(CreateDXGIFactory1(IID_PPV_ARGS(&dxgi))) && dxgi
            && SUCCEEDED(dxgi->EnumAdapters1(0, &adapter)) && adapter) {
            hr = factory->CreateDevice(adapter.Get(), D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(outDevice));
        }
    }
    if (FAILED(hr) || !*outDevice) {
        SetErr(error, errorBytes, "independent D3D12CreateDevice failed");
        return false;
    }
    return true;
#else
    SetErr(error, errorBytes, "independent D3D12 devices unsupported");
    return false;
#endif
}

bool CreateD3D12(GpuRuntime* runtime, char* error, int errorBytes)
{
    /* D3D12 devices are singletons per adapter. While a lost generation is still
     * held by the other presenter, D3D12CreateDevice returns that same pointer.
     * Recovery must open an independent device so the new generation is distinct. */
    HRESULT hr = S_OK;
    ID3D12Device* independent = nullptr;
    if (RetiredHoldsD3D12()) {
        if (!CreateIndependentD3D12Device(&independent, error, errorBytes)) {
            return false;
        }
        runtime->d3d12.Attach(independent);
    } else {
        hr = D3D12CreateDevice(nullptr, D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&runtime->d3d12));
        if (FAILED(hr) || !runtime->d3d12) {
            SetErr(error, errorBytes, "D3D12CreateDevice failed");
            return false;
        }
        if (D3D12PointerHeld(runtime->d3d12.Get())) {
            runtime->d3d12.Reset();
            if (!CreateIndependentD3D12Device(&independent, error, errorBytes)) {
                return false;
            }
            runtime->d3d12.Attach(independent);
        }
    }
    if (!runtime->d3d12 || D3D12PointerHeld(runtime->d3d12.Get())) {
        runtime->d3d12.Reset();
        SetErr(error, errorBytes, "D3D12 device still held by a lost runtime");
        return false;
    }
    if (runtime->d3d12->GetDeviceRemovedReason() != S_OK) {
        SetErr(error, errorBytes, "device still removed");
        runtime->d3d12.Reset();
        return false;
    }
    D3D12_COMMAND_QUEUE_DESC qd{};
    qd.Type = D3D12_COMMAND_LIST_TYPE_DIRECT;
    hr = runtime->d3d12->CreateCommandQueue(&qd, IID_PPV_ARGS(&runtime->queue));
    if (FAILED(hr) || !runtime->queue) {
        SetErr(error, errorBytes, "CreateCommandQueue failed");
        return false;
    }
    auto* factory = GetEngineFactoryD3D12();
    if (!factory) {
        SetErr(error, errorBytes, "GetEngineFactoryD3D12 failed");
        return false;
    }
    factory->LoadD3D12();
    RefCntAutoPtr<ICommandQueueD3D12> cmdQueue;
    factory->CreateCommandQueueD3D12(runtime->d3d12.Get(), runtime->queue.Get(), nullptr, &cmdQueue);
    if (!cmdQueue) {
        SetErr(error, errorBytes, "CreateCommandQueueD3D12 failed");
        return false;
    }
    EngineD3D12CreateInfo ci{};
#if defined(_DEBUG)
    ci.EnableValidation = true;
#endif
    ICommandQueueD3D12* queues[] = {cmdQueue};
    IDeviceContext* contexts[1] = {};
    factory->AttachToD3D12Device(runtime->d3d12.Get(), 1, queues, ci, &runtime->diligent, contexts);
    if (!runtime->diligent || !contexts[0]) {
        SetErr(error, errorBytes, "AttachToD3D12Device failed");
        return false;
    }
    runtime->context.Attach(contexts[0]);
    runtime->diligentQueue = cmdQueue;
    runtime->backend = PSG_BACKEND_D3D12;
    return true;
}

bool CreateD3D11(GpuRuntime* runtime, char* error, int errorBytes)
{
    auto* factory = GetEngineFactoryD3D11();
    if (!factory) {
        SetErr(error, errorBytes, "GetEngineFactoryD3D11 failed");
        return false;
    }
    EngineD3D11CreateInfo ci{};
#if defined(_DEBUG)
    ci.EnableValidation = true;
#endif
    IDeviceContext* contexts[1] = {};
    factory->CreateDeviceAndContextsD3D11(ci, &runtime->diligent, contexts);
    if (!runtime->diligent || !contexts[0]) {
        SetErr(error, errorBytes, "CreateDeviceAndContextsD3D11 failed");
        return false;
    }
    runtime->context.Attach(contexts[0]);
    RefCntAutoPtr<IRenderDeviceD3D11> device11(runtime->diligent, IID_RenderDeviceD3D11);
    if (!device11) {
        SetErr(error, errorBytes, "QI IRenderDeviceD3D11 failed");
        return false;
    }
    runtime->d3d11 = device11->GetD3D11Device();
    if (!runtime->d3d11) {
        SetErr(error, errorBytes, "GetD3D11Device null");
        return false;
    }
    runtime->d3d11->GetImmediateContext(&runtime->d3d11Context);
    runtime->backend = PSG_BACKEND_D3D11;
    return true;
}

GpuRuntime* CreateRuntime(int prefer, char* error, int errorBytes)
{
    auto* runtime = new GpuRuntime();
    bool ok = false;
    if (prefer == PSG_BACKEND_D3D11) {
        ok = CreateD3D11(runtime, error, errorBytes);
    } else if (prefer == PSG_BACKEND_D3D12) {
        ok = CreateD3D12(runtime, error, errorBytes);
    } else if (CreateD3D12(runtime, error, errorBytes)) {
        ok = true;
    } else {
        DestroyRuntime(runtime);
        runtime = new GpuRuntime();
        ok = CreateD3D11(runtime, error, errorBytes);
    }
    if (!ok) {
        DestroyRuntime(runtime);
        return nullptr;
    }
    return runtime;
}

#endif

void FillView(GpuRuntime* runtime, GpuDeviceView* out)
{
    out->backend = runtime->backend;
    out->d3d12 = runtime->d3d12.Get();
    out->queue = runtime->queue.Get();
    out->d3d11 = runtime->d3d11.Get();
    out->d3d11Context = runtime->d3d11Context.Get();
    out->runtime = runtime;
#if defined(PALACE_GPU_WITH_DILIGENT)
    out->diligent = runtime->diligent;
    out->context = runtime->context;
#endif
}

bool EnsureComposition11(GpuRuntime* runtime, char* error, int errorBytes)
{
    if (!runtime) {
        SetErr(error, errorBytes, "no device for composition");
        return false;
    }
    if (runtime->composition11) {
        return true;
    }
    if (runtime->backend == PSG_BACKEND_D3D11 && runtime->d3d11) {
        runtime->composition11 = runtime->d3d11;
        runtime->composition11Context = runtime->d3d11Context;
        return true;
    }
    if (runtime->backend != PSG_BACKEND_D3D12 || !runtime->d3d12 || !runtime->queue) {
        SetErr(error, errorBytes, "no device for composition");
        return false;
    }
    IUnknown* queues[] = {runtime->queue.Get()};
    HRESULT hr = D3D11On12CreateDevice(
        runtime->d3d12.Get(),
        D3D11_CREATE_DEVICE_BGRA_SUPPORT,
        nullptr,
        0,
        queues,
        1,
        0,
        &runtime->composition11,
        &runtime->composition11Context,
        nullptr);
    if (FAILED(hr) || !runtime->composition11) {
        SetErr(error, errorBytes, "D3D11On12CreateDevice failed");
        return false;
    }
    hr = runtime->composition11.As(&runtime->d3d11On12);
    if (FAILED(hr)) {
        SetErr(error, errorBytes, "QI ID3D11On12Device failed");
        runtime->composition11.Reset();
        runtime->composition11Context.Reset();
        return false;
    }
    return true;
}

} // namespace

bool GpuAttach(int prefer, GpuDeviceView* out, char* error, int errorBytes)
{
    if (!out) {
        SetErr(error, errorBytes, "missing device view");
        return false;
    }
    std::lock_guard<std::recursive_mutex> lock(g_lock);
#if !defined(PALACE_GPU_WITH_DILIGENT)
    SetErr(error, errorBytes, "palace_gpu built without Diligent");
    return false;
#else
    if (g_current && (g_current->lost || RuntimeRemoved(g_current))) {
        RetireCurrent();
    }
    if (!g_current) {
        g_current = CreateRuntime(prefer, error, errorBytes);
        if (!g_current) {
            return false;
        }
    }
    g_current->refs++;
    FillView(g_current, out);
    return true;
#endif
}

void GpuDetach(GpuRuntime* runtime)
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    ReleaseRuntime(runtime);
}

bool GpuRuntimeLost(GpuRuntime* runtime)
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (!runtime) {
        return false;
    }
    if (RuntimeRemoved(runtime)) {
        runtime->lost = true;
        if (g_current == runtime) {
            RetireCurrent();
        }
    }
    return runtime->lost;
}

bool GpuRuntimeLost()
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (!g_current) {
        return false;
    }
    return GpuRuntimeLost(g_current);
}

void GpuMarkLost()
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (g_current) {
        RetireCurrent();
    }
}

int GpuRefCount()
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    int refs = g_current ? g_current->refs : 0;
    for (GpuRuntime* runtime : g_retired) {
        refs += runtime->refs;
    }
    return refs;
}

void GpuLock()
{
    g_lock.lock();
}

void GpuUnlock()
{
    g_lock.unlock();
}

unsigned long long GpuDeviceCookie()
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (!g_current) {
        return 0;
    }
    if (g_current->d3d12) {
        return reinterpret_cast<unsigned long long>(g_current->d3d12.Get());
    }
    if (g_current->d3d11) {
        return reinterpret_cast<unsigned long long>(g_current->d3d11.Get());
    }
    return 0;
}

extern "C" {

PSG_API int psg_ensure(int backend)
{
    GpuDeviceView view{};
    char error[128]{};
    if (!GpuAttach(backend, &view, error, sizeof(error))) {
        return PSG_FAILED;
    }
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    g_ensureHolds.push_back(view.runtime);
    return PSG_OK;
}

PSG_API void psg_release(void)
{
    GpuRuntime* runtime = nullptr;
    {
        std::lock_guard<std::recursive_mutex> lock(g_lock);
        if (g_ensureHolds.empty()) {
            return;
        }
        runtime = g_ensureHolds.back();
        g_ensureHolds.pop_back();
    }
    GpuDetach(runtime);
}

PSG_API int psg_backend(void)
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    return g_current ? g_current->backend : PSG_BACKEND_AUTO;
}

PSG_API int psg_device_lost(void)
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (g_current) {
        return (g_current->lost || RuntimeRemoved(g_current)) ? 1 : 0;
    }
    return g_retired.empty() ? 0 : 1;
}

PSG_API int psg_ref_count(void)
{
    return GpuRefCount();
}

PSG_API void psg_mark_lost(void)
{
    GpuMarkLost();
}

PSG_API unsigned long long psg_device_cookie(void)
{
    return GpuDeviceCookie();
}

PSG_API int psg_d3d11_device(void** out_device)
{
    if (!out_device) {
        return PSG_BAD_ARGUMENT;
    }
    *out_device = nullptr;
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (!g_current || g_current->lost || RuntimeRemoved(g_current)) {
        return PSG_DEVICE_LOST;
    }
    char error[128]{};
    if (!EnsureComposition11(g_current, error, sizeof(error)) || !g_current->composition11) {
        return PSG_FAILED;
    }
    g_current->composition11->AddRef();
    *out_device = g_current->composition11.Get();
    return PSG_OK;
}

}

bool GpuComposition11(ID3D11Device** device, ID3D11DeviceContext** context)
{
    if (device) {
        *device = nullptr;
    }
    if (context) {
        *context = nullptr;
    }
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (!g_current || g_current->lost || RuntimeRemoved(g_current)) {
        return false;
    }
    char error[128]{};
    if (!EnsureComposition11(g_current, error, sizeof(error))
        || !g_current->composition11
        || !g_current->composition11Context) {
        return false;
    }
    if (device) {
        *device = g_current->composition11.Get();
    }
    if (context) {
        *context = g_current->composition11Context.Get();
    }
    return true;
}
