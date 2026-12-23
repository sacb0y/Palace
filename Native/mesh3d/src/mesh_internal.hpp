#pragma once

#include "palace_mesh3d.h"
#include "gpu_runtime.hpp"

#include <windows.h>
#include <d3d11.h>
#include <d3d12.h>
#include <dxgi1_5.h>
#include <wrl/client.h>

#include <string>
#include <vector>

using Microsoft::WRL::ComPtr;

#if defined(PALACE_MESH3D_WITH_DILIGENT)
#  include "EngineFactoryD3D12.h"
#  include "RenderDeviceD3D12.h"
#  include "CommandQueueD3D12.h"
#  include "EngineFactoryD3D11.h"
#  include "RenderDeviceD3D11.h"
#  include "EngineFactory.h"
#  include "RenderDevice.h"
#  include "DeviceContext.h"
#  include "PipelineState.h"
#  include "Shader.h"
#  include "Texture.h"
#  include "Buffer.h"
#  include "ShaderResourceBinding.h"
#  include "RefCntAutoPtr.hpp"
#  include "InputLayout.h"
using namespace Diligent;
#endif

struct MeshVertex {
    float px, py, pz;
    float nx, ny, nz;
    float u, v;
};

struct MeshTextureCpu {
    unsigned width = 0;
    unsigned height = 0;
    std::vector<unsigned char> rgba;
};

struct MeshDraw {
    unsigned indexStart = 0;
    unsigned indexCount = 0;
    float baseColor[4] = {0.72f, 0.74f, 0.78f, 1.f};
    float metallic = 0.f;
    float roughness = 0.55f;
    int textureIndex = -1;
    int originalTextureIndex = -1;
    int materialIndex = -1;
    float originalBaseColor[4] = {0.72f, 0.74f, 0.78f, 1.f};
};

struct MeshSlotCpu {
    int materialIndex = -1;
    int channel = PM3_CHANNEL_BASE_COLOR;
    int source = PM3_SOURCE_NONE;
    int embeddedIndex = -1;
    int resolved = 0;
    int width = 0;
    int height = 0;
    int textureIndex = -1;
    int originalTextureIndex = -1;
    int originalResolved = 0;
    int originalWidth = 0;
    int originalHeight = 0;
    float baseColor[3] = {0.72f, 0.74f, 0.78f};
    std::string materialName;
    std::string meshNames;
    std::string slotKey;
    std::string originalPath;
    std::string resolvedPath;
    std::string originalResolvedPath;
    std::string packing;
};

struct MeshCpu {
    std::vector<MeshVertex> vertices;
    std::vector<unsigned> indices;
    std::vector<MeshDraw> draws;
    std::vector<MeshTextureCpu> textures;
    std::vector<std::string> textureKeys;
    std::vector<MeshSlotCpu> slots;
    pm3_mesh_info info{};
};

struct MeshParsed {
    MeshCpu cpu;
    int status = PM3_OK;
    char error[256]{};
};

struct MeshHost {
    int backend = PM3_BACKEND_D3D12;
    unsigned width = 2;
    unsigned height = 2;
    std::string lastError;
    bool deviceLost = false;
    int shading = PM3_SHADE_LIT;
    int wireframe = 0;
    int background = PM3_BG_THEME;
    int lightTheme = 0;
    float bgTop[3] = {0.17255f, 0.20784f, 0.31373f};
    float bgBottom[3] = {0.04314f, 0.05490f, 0.08627f};
    pm3_camera camera{};
    MeshCpu cpu;
    bool gpuDirty = true;

    ComPtr<IDXGIFactory2> factory;
    ComPtr<IDXGISwapChain3> swapChain;
    HANDLE frameLatencyWaitable = nullptr;
    ComPtr<ID3D12Device> d3d12Device;
    ComPtr<ID3D12CommandQueue> d3d12Queue;
    ComPtr<ID3D11Device> d3d11Device;
    ComPtr<ID3D11DeviceContext> d3d11Context;

#if defined(PALACE_MESH3D_WITH_DILIGENT)
    RefCntAutoPtr<IRenderDevice> device;
    RefCntAutoPtr<IDeviceContext> context;
    RefCntAutoPtr<IPipelineState> meshPso;
    RefCntAutoPtr<IPipelineState> wirePso;
    RefCntAutoPtr<IPipelineState> bgPso;
    RefCntAutoPtr<IShaderResourceBinding> meshSrb;
    RefCntAutoPtr<IShaderResourceBinding> wireSrb;
    RefCntAutoPtr<IShaderResourceBinding> bgSrb;
    RefCntAutoPtr<IBuffer> meshCb;
    RefCntAutoPtr<IBuffer> vb;
    RefCntAutoPtr<IBuffer> ib;
    RefCntAutoPtr<ITexture> whiteAlbedo;
    std::vector<RefCntAutoPtr<ITexture>> albedo;
    RefCntAutoPtr<ITexture> depth;
    bool ready = false;
#endif
    bool gpuAttached = false;
    GpuRuntime* gpuRuntime = nullptr;
};

void MeshSetError(MeshHost* host, const char* msg);
bool MeshParseFbx(const char* utf8Path, MeshParsed& out);
bool MeshLoadFbx(MeshHost* host, const char* utf8Path);
bool MeshDecodeTextureFile(const std::string& path, MeshTextureCpu& out);
int MeshSlotCount(const MeshCpu& cpu);
bool MeshSlotGet(const MeshCpu& cpu, int index, pm3_material_slot* out);
int MeshSlotThumb(const MeshCpu& cpu, int index, unsigned char* rgba, int rgbaBytes, int* width, int* height);
bool MeshSetSlotTexture(MeshHost* host, int materialIndex, int channel, const char* utf8Path);
bool MeshClearSlotTexture(MeshHost* host, int materialIndex, int channel);
bool MeshSetParsedSlotTexture(MeshParsed* parsed, int materialIndex, int channel, const char* utf8Path);
bool MeshClearParsedSlotTexture(MeshParsed* parsed, int materialIndex, int channel);
bool MeshDeviceRemoved(MeshHost* host);
void MeshUnbindAndIdle(MeshHost* host);
bool MeshInitDevice(MeshHost* host, int prefer);
bool MeshCreatePipelines(MeshHost* host);
bool MeshUpload(MeshHost* host);
int MeshRender(MeshHost* host);
void MeshReleaseGpuMesh(MeshHost* host);
void MeshReleaseDepth(MeshHost* host);
bool MeshEnsureDepth(MeshHost* host);
