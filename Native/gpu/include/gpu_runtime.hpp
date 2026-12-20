#pragma once

#include <d3d11.h>
#include <d3d12.h>
#include <wrl/client.h>

#if defined(PALACE_GPU_WITH_DILIGENT)
#  include "RenderDevice.h"
#  include "DeviceContext.h"
#  include "RefCntAutoPtr.hpp"
#endif

struct GpuRuntime;

struct GpuDeviceView {
    int backend = 0;
    ID3D12Device* d3d12 = nullptr;
    ID3D12CommandQueue* queue = nullptr;
    ID3D11Device* d3d11 = nullptr;
    ID3D11DeviceContext* d3d11Context = nullptr;
    GpuRuntime* runtime = nullptr;
#if defined(PALACE_GPU_WITH_DILIGENT)
    Diligent::IRenderDevice* diligent = nullptr;
    Diligent::IDeviceContext* context = nullptr;
#endif
};

bool GpuAttach(int prefer, GpuDeviceView* out, char* error, int errorBytes);
void GpuDetach(GpuRuntime* runtime);
bool GpuRuntimeLost();
bool GpuRuntimeLost(GpuRuntime* runtime);
unsigned long long GpuDeviceCookie();
int GpuRefCount();
void GpuMarkLost();
void GpuLock();
void GpuUnlock();
/* Composition D3D11 device + immediate context for the live runtime.
 * D3D12 creates an 11-on-12 device on demand. Pointers are not AddRef'd. */
bool GpuComposition11(ID3D11Device** device, ID3D11DeviceContext** context);
