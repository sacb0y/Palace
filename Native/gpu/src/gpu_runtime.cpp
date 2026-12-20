#include "gpu_runtime.hpp"
#include "palace_gpu.h"

#include <d3d11on12.h>
#include <dxgi1_5.h>

#include <cstdio>
#include <cstring>
#include <mutex>

#if defined(PALACE_GPU_WITH_DILIGENT)
#  include "EngineFactoryD3D11.h"
#  include "EngineFactoryD3D12.h"
#  include "CommandQueueD3D12.h"
#  include "RenderDeviceD3D11.h"
using namespace Diligent;
#endif

using Microsoft::WRL::ComPtr;

namespace {

std::recursive_mutex g_lock;
int g_refs = 0;
bool g_lost = false;
int g_backend = PSG_BACKEND_AUTO;

ComPtr<ID3D12Device> g_d3d12;
ComPtr<ID3D12CommandQueue> g_queue;
ComPtr<ID3D11Device> g_d3d11;
ComPtr<ID3D11DeviceContext> g_d3d11Context;
ComPtr<ID3D11On12Device> g_d3d11On12;
ComPtr<ID3D11Device> g_composition11;
ComPtr<ID3D11DeviceContext> g_composition11Context;

#if defined(PALACE_GPU_WITH_DILIGENT)
RefCntAutoPtr<IRenderDevice> g_diligent;
RefCntAutoPtr<IDeviceContext> g_context;
RefCntAutoPtr<ICommandQueue> g_diligentQueue;
#endif

void SetErr(char* error, int errorBytes, const char* msg)
{
    if (!error || errorBytes <= 0) {
        return;
    }
    std::snprintf(error, static_cast<size_t>(errorBytes), "%s", msg ? msg : "");
}

bool DeviceRemoved()
{
    if (g_d3d12) {
        return g_d3d12->GetDeviceRemovedReason() != S_OK;
    }
    if (g_d3d11) {
        return g_d3d11->GetDeviceRemovedReason() != S_OK;
    }
    return g_lost;
}

void DestroyRuntime()
{
#if defined(PALACE_GPU_WITH_DILIGENT)
    if (g_context && !DeviceRemoved()) {
        g_context->Flush();
        g_context->FinishFrame();
    }
    g_context.Release();
    g_diligentQueue.Release();
    g_diligent.Release();
#endif
    g_composition11Context.Reset();
    g_composition11.Reset();
    g_d3d11On12.Reset();
    g_d3d11Context.Reset();
    g_d3d11.Reset();
    g_queue.Reset();
    g_d3d12.Reset();
    g_backend = PSG_BACKEND_AUTO;
    g_lost = false;
}

#if defined(PALACE_GPU_WITH_DILIGENT)

bool CreateD3D12(char* error, int errorBytes)
{
    HRESULT hr = D3D12CreateDevice(nullptr, D3D_FEATURE_LEVEL_11_0, IID_PPV_ARGS(&g_d3d12));
    if (FAILED(hr) || !g_d3d12) {
        SetErr(error, errorBytes, "D3D12CreateDevice failed");
        return false;
    }
    if (g_d3d12->GetDeviceRemovedReason() != S_OK) {
        SetErr(error, errorBytes, "device still removed");
        g_d3d12.Reset();
        return false;
    }
    D3D12_COMMAND_QUEUE_DESC qd{};
    qd.Type = D3D12_COMMAND_LIST_TYPE_DIRECT;
    hr = g_d3d12->CreateCommandQueue(&qd, IID_PPV_ARGS(&g_queue));
    if (FAILED(hr) || !g_queue) {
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
    factory->CreateCommandQueueD3D12(g_d3d12.Get(), g_queue.Get(), nullptr, &cmdQueue);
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
    factory->AttachToD3D12Device(g_d3d12.Get(), 1, queues, ci, &g_diligent, contexts);
    if (!g_diligent || !contexts[0]) {
        SetErr(error, errorBytes, "AttachToD3D12Device failed");
        return false;
    }
    g_context.Attach(contexts[0]);
    g_diligentQueue = cmdQueue;
    g_backend = PSG_BACKEND_D3D12;
    return true;
}

bool CreateD3D11(char* error, int errorBytes)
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
    factory->CreateDeviceAndContextsD3D11(ci, &g_diligent, contexts);
    if (!g_diligent || !contexts[0]) {
        SetErr(error, errorBytes, "CreateDeviceAndContextsD3D11 failed");
        return false;
    }
    g_context.Attach(contexts[0]);
    RefCntAutoPtr<IRenderDeviceD3D11> device11(g_diligent, IID_RenderDeviceD3D11);
    if (!device11) {
        SetErr(error, errorBytes, "QI IRenderDeviceD3D11 failed");
        return false;
    }
    g_d3d11 = device11->GetD3D11Device();
    if (!g_d3d11) {
        SetErr(error, errorBytes, "GetD3D11Device null");
        return false;
    }
    g_d3d11->GetImmediateContext(&g_d3d11Context);
    g_backend = PSG_BACKEND_D3D11;
    return true;
}

bool CreateRuntime(int prefer, char* error, int errorBytes)
{
    DestroyRuntime();
    if (prefer == PSG_BACKEND_D3D11) {
        return CreateD3D11(error, errorBytes);
    }
    if (prefer == PSG_BACKEND_D3D12) {
        return CreateD3D12(error, errorBytes);
    }
    if (CreateD3D12(error, errorBytes)) {
        return true;
    }
    DestroyRuntime();
    return CreateD3D11(error, errorBytes);
}

#endif

void FillView(GpuDeviceView* out)
{
    out->backend = g_backend;
    out->d3d12 = g_d3d12.Get();
    out->queue = g_queue.Get();
    out->d3d11 = g_d3d11.Get();
    out->d3d11Context = g_d3d11Context.Get();
#if defined(PALACE_GPU_WITH_DILIGENT)
    out->diligent = g_diligent;
    out->context = g_context;
#endif
}

bool EnsureComposition11(char* error, int errorBytes)
{
    if (g_composition11) {
        return true;
    }
    if (g_backend == PSG_BACKEND_D3D11 && g_d3d11) {
        g_composition11 = g_d3d11;
        g_composition11Context = g_d3d11Context;
        return true;
    }
    if (g_backend != PSG_BACKEND_D3D12 || !g_d3d12 || !g_queue) {
        SetErr(error, errorBytes, "no device for composition");
        return false;
    }
    IUnknown* queues[] = {g_queue.Get()};
    HRESULT hr = D3D11On12CreateDevice(
        g_d3d12.Get(),
        D3D11_CREATE_DEVICE_BGRA_SUPPORT,
        nullptr,
        0,
        queues,
        1,
        0,
        &g_composition11,
        &g_composition11Context,
        nullptr);
    if (FAILED(hr) || !g_composition11) {
        SetErr(error, errorBytes, "D3D11On12CreateDevice failed");
        return false;
    }
    hr = g_composition11.As(&g_d3d11On12);
    if (FAILED(hr)) {
        SetErr(error, errorBytes, "QI ID3D11On12Device failed");
        g_composition11.Reset();
        g_composition11Context.Reset();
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
    if (g_refs > 0 && DeviceRemoved()) {
        g_lost = true;
        SetErr(error, errorBytes, "device still removed");
        return false;
    }
    if (g_refs == 0) {
        if (!CreateRuntime(prefer, error, errorBytes)) {
            DestroyRuntime();
            return false;
        }
    }
    g_refs++;
    FillView(out);
    return true;
#endif
}

void GpuDetach()
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (g_refs > 0) {
        g_refs--;
    }
    if (g_refs == 0) {
        DestroyRuntime();
    }
}

bool GpuRuntimeLost()
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    if (g_refs == 0) {
        return false;
    }
    if (DeviceRemoved()) {
        g_lost = true;
    }
    return g_lost;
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
    if (g_d3d12) {
        return reinterpret_cast<unsigned long long>(g_d3d12.Get());
    }
    if (g_d3d11) {
        return reinterpret_cast<unsigned long long>(g_d3d11.Get());
    }
    return 0;
}

extern "C" {

PSG_API int psg_ensure(int backend)
{
    GpuDeviceView view{};
    char error[128]{};
    if (!GpuAttach(backend, &view, error, sizeof(error))) {
        return GpuRuntimeLost() ? PSG_DEVICE_LOST : PSG_FAILED;
    }
    return PSG_OK;
}

PSG_API void psg_release(void)
{
    GpuDetach();
}

PSG_API int psg_backend(void)
{
    std::lock_guard<std::recursive_mutex> lock(g_lock);
    return g_backend;
}

PSG_API int psg_device_lost(void)
{
    return GpuRuntimeLost() ? 1 : 0;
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
    if (g_refs == 0 || DeviceRemoved()) {
        return PSG_DEVICE_LOST;
    }
    char error[128]{};
    if (!EnsureComposition11(error, sizeof(error)) || !g_composition11) {
        return PSG_FAILED;
    }
    g_composition11->AddRef();
    *out_device = g_composition11.Get();
    return PSG_OK;
}

}
