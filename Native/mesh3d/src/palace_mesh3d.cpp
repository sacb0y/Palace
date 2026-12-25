#include "mesh_internal.hpp"
#include "gpu_runtime.hpp"
#include "mesh_shader_src.h"

#include <algorithm>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <memory>
#include <mutex>
#include <new>
#include <string>
#include <unordered_map>
#include <vector>

namespace {

constexpr char kVersion[] = "0.3.135-mesh3d-p1";
constexpr DXGI_FORMAT kScrgbFormat = DXGI_FORMAT_R16G16B16A16_FLOAT;

std::string ShaderSource()
{
    return kMeshSurfaceHlsl;
}

#if defined(PALACE_MESH3D_WITH_DILIGENT)
std::mutex g_shaderMutex;
std::unordered_map<std::string, std::vector<uint8_t>> g_shaderCache;
#endif

#if defined(PALACE_MESH3D_WITH_DILIGENT)

bool Compile(MeshHost* host, const std::string& src, SHADER_TYPE type, const char* entry, const char* name, IShader** out)
{
    ShaderCreateInfo sci{};
    sci.Desc.ShaderType = type;
    sci.EntryPoint = entry;
    sci.Desc.Name = name;
    {
        std::lock_guard<std::mutex> lock(g_shaderMutex);
        const std::string key = std::to_string(host->backend) + ":" + name;
        auto found = g_shaderCache.find(key);
        if (found != g_shaderCache.end() && !found->second.empty()) {
            sci.ByteCode = found->second.data();
            sci.ByteCodeSize = found->second.size();
            host->device->CreateShader(sci, out);
            if (*out) {
                return true;
            }
        }
    }
    sci.SourceLanguage = SHADER_SOURCE_LANGUAGE_HLSL;
    sci.Source = src.c_str();
    sci.ByteCode = nullptr;
    sci.ByteCodeSize = 0;
    host->device->CreateShader(sci, out);
    if (!*out) {
        MeshSetError(host, "CreateShader failed");
        return false;
    }
    const void* bytes = nullptr;
    Uint64 size = 0;
    (*out)->GetBytecode(&bytes, size);
    if (bytes && size > 0) {
        std::lock_guard<std::mutex> lock(g_shaderMutex);
        auto& slot = g_shaderCache[std::to_string(host->backend) + ":" + name];
        slot.assign(static_cast<const uint8_t*>(bytes), static_cast<const uint8_t*>(bytes) + size);
    }
    return true;
}

struct MeshCbCpu {
    float viewProj[16];
    float eye[4];
    float lightDir[4];
    float params[4];
    float baseColor[4];
    float material[4];
    float bgTop[4];
    float bgBottom[4];
    float bgMode[4];
};

void FillCb(MeshHost* host, MeshCbCpu& cb, const MeshDraw* draw)
{
    std::memcpy(cb.viewProj, host->camera.view_proj, sizeof(cb.viewProj));
    cb.eye[0] = host->camera.eye[0];
    cb.eye[1] = host->camera.eye[1];
    cb.eye[2] = host->camera.eye[2];
    cb.eye[3] = 1.f;
    cb.lightDir[0] = -0.45f;
    cb.lightDir[1] = 0.75f;
    cb.lightDir[2] = 0.55f;
    cb.lightDir[3] = 0.f;
    cb.params[0] = static_cast<float>(host->shading);
    cb.params[1] = host->wireframe ? 1.f : 0.f;
    cb.params[2] = 0.f;
    cb.params[3] = 0.f;
    if (draw) {
        cb.baseColor[0] = draw->baseColor[0];
        cb.baseColor[1] = draw->baseColor[1];
        cb.baseColor[2] = draw->baseColor[2];
        cb.baseColor[3] = draw->baseColor[3];
        cb.material[0] = draw->metallic;
        cb.material[1] = draw->roughness;
        cb.material[2] = draw->textureIndex >= 0 ? 1.f : 0.f;
    } else {
        cb.baseColor[0] = 0.72f;
        cb.baseColor[1] = 0.74f;
        cb.baseColor[2] = 0.78f;
        cb.baseColor[3] = 1.f;
        cb.material[0] = 0.f;
        cb.material[1] = 0.55f;
        cb.material[2] = 0.f;
    }
    cb.material[3] = 0.f;
    cb.bgMode[0] = static_cast<float>(host->background);
    cb.bgMode[1] = host->lightTheme ? 1.f : 0.f;
    cb.bgMode[2] = static_cast<float>(host->width);
    cb.bgMode[3] = static_cast<float>(host->height);
    cb.bgTop[0] = host->bgTop[0];
    cb.bgTop[1] = host->bgTop[1];
    cb.bgTop[2] = host->bgTop[2];
    cb.bgTop[3] = 1.f;
    cb.bgBottom[0] = host->bgBottom[0];
    cb.bgBottom[1] = host->bgBottom[1];
    cb.bgBottom[2] = host->bgBottom[2];
    cb.bgBottom[3] = 1.f;
}

bool MapCb(MeshHost* host, const MeshCbCpu& cb)
{
    void* ptr = nullptr;
    host->context->MapBuffer(host->meshCb, MAP_WRITE, MAP_FLAG_DISCARD, ptr);
    if (!ptr) {
        MeshSetError(host, "MapBuffer mesh CB failed");
        return false;
    }
    std::memcpy(ptr, &cb, sizeof(cb));
    host->context->UnmapBuffer(host->meshCb, MAP_WRITE);
    return true;
}

#endif

HRESULT EnsureFactory(MeshHost* host)
{
    if (host->factory) {
        return S_OK;
    }
    return CreateDXGIFactory2(0, IID_PPV_ARGS(&host->factory));
}

} // namespace

void MeshSetError(MeshHost* host, const char* msg)
{
    if (host) {
        host->lastError = msg ? msg : "";
    }
}

#if defined(PALACE_MESH3D_WITH_DILIGENT)

bool MeshInitDevice(MeshHost* host, int prefer)
{
    GpuDeviceView view{};
    char error[160]{};
    if (!GpuAttach(prefer, &view, error, sizeof(error))) {
        MeshSetError(host, error[0] ? error : "shared GPU device failed");
        return false;
    }
    host->gpuAttached = true;
    host->gpuRuntime = view.runtime;
    host->backend = view.backend;
    host->d3d12Device = view.d3d12;
    host->d3d12Queue = view.queue;
    host->d3d11Device = view.d3d11;
    host->d3d11Context = view.d3d11Context;
    if (view.diligent) {
        view.diligent->AddRef();
        host->device.Attach(view.diligent);
    }
    if (view.context) {
        view.context->AddRef();
        host->context.Attach(view.context);
    }
    if (!host->device || !host->context) {
        MeshSetError(host, "shared Diligent device missing");
        return false;
    }
    return MeshCreatePipelines(host);
}

bool MeshCreatePipelines(MeshHost* host)
{
    const std::string src = ShaderSource();
    if (src.empty()) {
        MeshSetError(host, "MeshSurface.hlsl missing");
        return false;
    }

    RefCntAutoPtr<IShader> vs, ps, wirePs, bgVs, bgPs;
    if (!Compile(host, src, SHADER_TYPE_VERTEX, "MeshVS", "MeshVS", &vs)) return false;
    if (!Compile(host, src, SHADER_TYPE_PIXEL, "MeshPS", "MeshPS", &ps)) return false;
    if (!Compile(host, src, SHADER_TYPE_PIXEL, "WirePS", "WirePS", &wirePs)) return false;
    if (!Compile(host, src, SHADER_TYPE_VERTEX, "BgVS", "BgVS", &bgVs)) return false;
    if (!Compile(host, src, SHADER_TYPE_PIXEL, "BgPS", "BgPS", &bgPs)) return false;

    LayoutElement layout[] = {
        LayoutElement{0, 0, 3, VT_FLOAT32, False, 0, sizeof(MeshVertex)},
        LayoutElement{1, 0, 3, VT_FLOAT32, False, 12, sizeof(MeshVertex)},
        LayoutElement{2, 0, 2, VT_FLOAT32, False, 24, sizeof(MeshVertex)},
    };

    auto makeMesh = [&](IShader* pixel, FILL_MODE fill, const char* name, IPipelineState** out) {
        GraphicsPipelineStateCreateInfo pso{};
        pso.PSODesc.Name = name;
        pso.PSODesc.PipelineType = PIPELINE_TYPE_GRAPHICS;
        pso.GraphicsPipeline.NumRenderTargets = 1;
        pso.GraphicsPipeline.RTVFormats[0] = TEX_FORMAT_RGBA16_FLOAT;
        pso.GraphicsPipeline.DSVFormat = TEX_FORMAT_D32_FLOAT;
        pso.GraphicsPipeline.PrimitiveTopology = PRIMITIVE_TOPOLOGY_TRIANGLE_LIST;
        pso.GraphicsPipeline.RasterizerDesc.CullMode = CULL_MODE_NONE;
        pso.GraphicsPipeline.RasterizerDesc.FillMode = fill;
        pso.GraphicsPipeline.DepthStencilDesc.DepthEnable = True;
        pso.GraphicsPipeline.DepthStencilDesc.DepthWriteEnable = fill == FILL_MODE_SOLID ? True : False;
        if (fill == FILL_MODE_WIREFRAME) {
            pso.GraphicsPipeline.DepthStencilDesc.DepthFunc = COMPARISON_FUNC_LESS_EQUAL;
            pso.GraphicsPipeline.RasterizerDesc.DepthBias = -1;
            pso.GraphicsPipeline.RasterizerDesc.SlopeScaledDepthBias = -1.f;
        }
        pso.GraphicsPipeline.InputLayout.LayoutElements = layout;
        pso.GraphicsPipeline.InputLayout.NumElements = 3;
        pso.PSODesc.ResourceLayout.DefaultVariableType = SHADER_RESOURCE_VARIABLE_TYPE_STATIC;
        ShaderResourceVariableDesc vars[] = {
            // DYNAMIC: MeshRender rebinds g_Albedo for every draw and after a
            // live slot override. MUTABLE may be set only once on the SRB.
            {SHADER_TYPE_PIXEL, "g_Albedo", SHADER_RESOURCE_VARIABLE_TYPE_DYNAMIC},
        };
        ImmutableSamplerDesc samp{};
        samp.ShaderStages = SHADER_TYPE_PIXEL;
        samp.SamplerOrTextureName = "g_Albedo_sampler";
        samp.Desc.MinFilter = FILTER_TYPE_LINEAR;
        samp.Desc.MagFilter = FILTER_TYPE_LINEAR;
        samp.Desc.MipFilter = FILTER_TYPE_LINEAR;
        samp.Desc.AddressU = TEXTURE_ADDRESS_WRAP;
        samp.Desc.AddressV = TEXTURE_ADDRESS_WRAP;
        if (fill == FILL_MODE_SOLID) {
            pso.PSODesc.ResourceLayout.Variables = vars;
            pso.PSODesc.ResourceLayout.NumVariables = 1;
            pso.PSODesc.ResourceLayout.ImmutableSamplers = &samp;
            pso.PSODesc.ResourceLayout.NumImmutableSamplers = 1;
        }
        pso.pVS = vs;
        pso.pPS = pixel;
        host->device->CreateGraphicsPipelineState(pso, out);
        return *out != nullptr;
    };

    if (!makeMesh(ps, FILL_MODE_SOLID, "MeshLit", &host->meshPso)) {
        MeshSetError(host, "mesh pipeline failed");
        return false;
    }
    if (!makeMesh(wirePs, FILL_MODE_WIREFRAME, "MeshWire", &host->wirePso)) {
        MeshSetError(host, "wire pipeline failed");
        return false;
    }

    GraphicsPipelineStateCreateInfo bg{};
    bg.PSODesc.Name = "MeshBackground";
    bg.PSODesc.PipelineType = PIPELINE_TYPE_GRAPHICS;
    bg.GraphicsPipeline.NumRenderTargets = 1;
    bg.GraphicsPipeline.RTVFormats[0] = TEX_FORMAT_RGBA16_FLOAT;
    bg.GraphicsPipeline.DSVFormat = TEX_FORMAT_D32_FLOAT;
    bg.GraphicsPipeline.PrimitiveTopology = PRIMITIVE_TOPOLOGY_TRIANGLE_LIST;
    bg.GraphicsPipeline.RasterizerDesc.CullMode = CULL_MODE_NONE;
    bg.GraphicsPipeline.DepthStencilDesc.DepthEnable = False;
    bg.PSODesc.ResourceLayout.DefaultVariableType = SHADER_RESOURCE_VARIABLE_TYPE_STATIC;
    bg.pVS = bgVs;
    bg.pPS = bgPs;
    host->device->CreateGraphicsPipelineState(bg, &host->bgPso);
    if (!host->bgPso) {
        MeshSetError(host, "background pipeline failed");
        return false;
    }

    BufferDesc cbd{};
    cbd.Name = "MeshCB";
    cbd.Size = sizeof(MeshCbCpu);
    cbd.Usage = USAGE_DYNAMIC;
    cbd.BindFlags = BIND_UNIFORM_BUFFER;
    cbd.CPUAccessFlags = CPU_ACCESS_WRITE;
    host->device->CreateBuffer(cbd, nullptr, &host->meshCb);
    if (!host->meshCb) {
        MeshSetError(host, "mesh CB failed");
        return false;
    }
    if (auto* v = host->meshPso->GetStaticVariableByName(SHADER_TYPE_VERTEX, "MeshCB")) v->Set(host->meshCb);
    if (auto* v = host->meshPso->GetStaticVariableByName(SHADER_TYPE_PIXEL, "MeshCB")) v->Set(host->meshCb);
    if (auto* v = host->wirePso->GetStaticVariableByName(SHADER_TYPE_VERTEX, "MeshCB")) v->Set(host->meshCb);
    if (auto* v = host->wirePso->GetStaticVariableByName(SHADER_TYPE_PIXEL, "MeshCB")) v->Set(host->meshCb);
    if (auto* v = host->bgPso->GetStaticVariableByName(SHADER_TYPE_VERTEX, "MeshCB")) v->Set(host->meshCb);
    if (auto* v = host->bgPso->GetStaticVariableByName(SHADER_TYPE_PIXEL, "MeshCB")) v->Set(host->meshCb);

    host->meshPso->CreateShaderResourceBinding(&host->meshSrb, true);
    host->wirePso->CreateShaderResourceBinding(&host->wireSrb, true);
    host->bgPso->CreateShaderResourceBinding(&host->bgSrb, true);
    host->ready = true;
    return true;
}

bool MeshDeviceRemoved(MeshHost* host)
{
    if (!host) {
        return true;
    }
    if (host->deviceLost) {
        return true;
    }
    if (host->d3d12Device) {
        return host->d3d12Device->GetDeviceRemovedReason() != S_OK;
    }
    if (host->d3d11Device) {
        return host->d3d11Device->GetDeviceRemovedReason() != S_OK;
    }
    return false;
}

void MeshUnbindAndIdle(MeshHost* host)
{
    if (!host || !host->context) {
        return;
    }
    if (MeshDeviceRemoved(host)) {
        return;
    }
    host->context->SetRenderTargets(0, nullptr, nullptr, RESOURCE_STATE_TRANSITION_MODE_NONE);
    host->context->Flush();
    host->context->WaitForIdle();
    if (host->device) {
        host->device->ReleaseStaleResources(true);
    }
}

void MeshReleaseGpuMesh(MeshHost* host)
{
    if (!host) return;
    host->vb.Release();
    host->ib.Release();
    host->albedo.clear();
}

void MeshReleaseDepth(MeshHost* host)
{
    if (host) host->depth.Release();
}

bool MeshEnsureDepth(MeshHost* host)
{
    if (host->depth) {
        const auto& d = host->depth->GetDesc();
        if (d.Width == host->width && d.Height == host->height) {
            return true;
        }
        host->depth.Release();
    }
    TextureDesc td{};
    td.Name = "MeshDepth";
    td.Type = RESOURCE_DIM_TEX_2D;
    td.Width = host->width;
    td.Height = host->height;
    td.Format = TEX_FORMAT_D32_FLOAT;
    td.BindFlags = BIND_DEPTH_STENCIL;
    td.Usage = USAGE_DEFAULT;
    host->device->CreateTexture(td, nullptr, &host->depth);
    return host->depth != nullptr;
}

bool MeshUpload(MeshHost* host)
{
    MeshReleaseGpuMesh(host);
    if (host->cpu.vertices.empty()) {
        host->gpuDirty = false;
        return true;
    }
    BufferDesc vb{};
    vb.Name = "MeshVB";
    vb.Size = static_cast<Uint64>(host->cpu.vertices.size() * sizeof(MeshVertex));
    vb.Usage = USAGE_IMMUTABLE;
    vb.BindFlags = BIND_VERTEX_BUFFER;
    BufferData vd{host->cpu.vertices.data(), vb.Size};
    host->device->CreateBuffer(vb, &vd, &host->vb);

    BufferDesc ib{};
    ib.Name = "MeshIB";
    ib.Size = static_cast<Uint64>(host->cpu.indices.size() * sizeof(unsigned));
    ib.Usage = USAGE_IMMUTABLE;
    ib.BindFlags = BIND_INDEX_BUFFER;
    BufferData id{host->cpu.indices.data(), ib.Size};
    host->device->CreateBuffer(ib, &id, &host->ib);
    host->albedo.clear();
    host->albedo.resize(host->cpu.textures.size());
    for (size_t i = 0; i < host->cpu.textures.size(); ++i) {
        const MeshTextureCpu& src = host->cpu.textures[i];
        if (src.width == 0 || src.height == 0 || src.rgba.size() < static_cast<size_t>(src.width) * src.height * 4) {
            continue;
        }
        TextureDesc td{};
        td.Name = "MeshAlbedo";
        td.Type = RESOURCE_DIM_TEX_2D;
        td.Width = src.width;
        td.Height = src.height;
        td.Format = TEX_FORMAT_RGBA8_UNORM;
        td.BindFlags = BIND_SHADER_RESOURCE;
        td.Usage = USAGE_IMMUTABLE;
        TextureSubResData sub{src.rgba.data(), static_cast<Uint64>(src.width) * 4};
        TextureData data{&sub, 1};
        host->device->CreateTexture(td, &data, &host->albedo[i]);
    }
    if (!host->whiteAlbedo) {
        const unsigned char white[4] = {255, 255, 255, 255};
        TextureDesc td{};
        td.Name = "MeshAlbedoWhite";
        td.Type = RESOURCE_DIM_TEX_2D;
        td.Width = 1;
        td.Height = 1;
        td.Format = TEX_FORMAT_RGBA8_UNORM;
        td.BindFlags = BIND_SHADER_RESOURCE;
        td.Usage = USAGE_IMMUTABLE;
        TextureSubResData sub{white, 4};
        TextureData data{&sub, 1};
        host->device->CreateTexture(td, &data, &host->whiteAlbedo);
    }
    host->gpuDirty = false;
    return host->vb && host->ib;
}

int MeshRender(MeshHost* host)
{
    if (MeshDeviceRemoved(host)) {
        host->deviceLost = true;
        return PM3_DEVICE_LOST;
    }
    if (!host->ready || !host->swapChain) {
        MeshSetError(host, "mesh presenter not ready");
        return PM3_NOT_ATTACHED;
    }
    if (host->gpuDirty && !MeshUpload(host)) {
        MeshSetError(host, "mesh upload failed");
        return PM3_FAILED;
    }
    if (!MeshEnsureDepth(host)) {
        MeshSetError(host, "depth target failed");
        return PM3_FAILED;
    }

    RefCntAutoPtr<ITexture> backTex;
    if (host->backend == PM3_BACKEND_D3D12) {
        ComPtr<ID3D12Resource> bb;
        HRESULT hr = host->swapChain->GetBuffer(host->swapChain->GetCurrentBackBufferIndex(), IID_PPV_ARGS(&bb));
        if (FAILED(hr) || !bb) {
            MeshSetError(host, "GetBuffer D3D12 failed");
            return PM3_FAILED;
        }
        RefCntAutoPtr<IRenderDeviceD3D12> device12(host->device, IID_RenderDeviceD3D12);
        device12->CreateTextureFromD3DResource(bb.Get(), RESOURCE_STATE_PRESENT, &backTex);
    } else {
        ComPtr<ID3D11Texture2D> bb;
        HRESULT hr = host->swapChain->GetBuffer(0, IID_PPV_ARGS(&bb));
        if (FAILED(hr) || !bb) {
            MeshSetError(host, "GetBuffer D3D11 failed");
            return PM3_FAILED;
        }
        RefCntAutoPtr<IRenderDeviceD3D11> device11(host->device, IID_RenderDeviceD3D11);
        device11->CreateTexture2DFromD3DResource(bb.Get(), RESOURCE_STATE_UNKNOWN, &backTex);
    }
    if (!backTex) {
        MeshSetError(host, "backbuffer wrap failed");
        return PM3_FAILED;
    }

    auto* rtv = backTex->GetDefaultView(TEXTURE_VIEW_RENDER_TARGET);
    auto* dsv = host->depth->GetDefaultView(TEXTURE_VIEW_DEPTH_STENCIL);
    ITextureView* rtvs[] = {rtv};
    host->context->SetRenderTargets(1, rtvs, dsv, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
    const float clear[4] = {0.02f, 0.02f, 0.03f, 1.f};
    host->context->ClearRenderTarget(rtv, clear, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
    host->context->ClearDepthStencil(dsv, CLEAR_DEPTH_FLAG, 1.f, 0, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);

    Viewport vp{};
    vp.Width = static_cast<float>(host->width);
    vp.Height = static_cast<float>(host->height);
    vp.MaxDepth = 1.f;
    host->context->SetViewports(1, &vp, host->width, host->height);

    MeshCbCpu cb{};
    FillCb(host, cb, nullptr);
    if (!MapCb(host, cb)) {
        return PM3_FAILED;
    }
    host->context->SetPipelineState(host->bgPso);
    if (host->bgSrb) {
        host->context->CommitShaderResources(host->bgSrb, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
    }
    DrawAttribs bgDraw{};
    bgDraw.NumVertices = 3;
    host->context->Draw(bgDraw);

    if (host->vb && host->ib) {
        IBuffer* bufs[] = {host->vb};
        Uint64 offsets[] = {0};
        host->context->SetVertexBuffers(0, 1, bufs, offsets, RESOURCE_STATE_TRANSITION_MODE_TRANSITION, SET_VERTEX_BUFFERS_FLAG_RESET);
        host->context->SetIndexBuffer(host->ib, 0, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
        host->context->SetPipelineState(host->meshPso);
        if (host->meshSrb) {
            host->context->CommitShaderResources(host->meshSrb, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
        }
        for (const MeshDraw& draw : host->cpu.draws) {
            FillCb(host, cb, &draw);
            if (!MapCb(host, cb)) {
                return PM3_FAILED;
            }
            ITextureView* view = nullptr;
            if (draw.textureIndex >= 0
                && static_cast<size_t>(draw.textureIndex) < host->albedo.size()
                && host->albedo[static_cast<size_t>(draw.textureIndex)]) {
                view = host->albedo[static_cast<size_t>(draw.textureIndex)]->GetDefaultView(TEXTURE_VIEW_SHADER_RESOURCE);
            } else if (host->whiteAlbedo) {
                view = host->whiteAlbedo->GetDefaultView(TEXTURE_VIEW_SHADER_RESOURCE);
            }
            if (view && host->meshSrb) {
                if (auto* var = host->meshSrb->GetVariableByName(SHADER_TYPE_PIXEL, "g_Albedo")) {
                    var->Set(view);
                }
                host->context->CommitShaderResources(host->meshSrb, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
            }
            DrawIndexedAttribs di{};
            di.NumIndices = draw.indexCount;
            di.IndexType = VT_UINT32;
            di.FirstIndexLocation = draw.indexStart;
            di.Flags = DRAW_FLAG_VERIFY_ALL;
            host->context->DrawIndexed(di);
        }
        if (host->wireframe) {
            host->context->SetPipelineState(host->wirePso);
            if (host->wireSrb) {
                host->context->CommitShaderResources(host->wireSrb, RESOURCE_STATE_TRANSITION_MODE_TRANSITION);
            }
            for (const MeshDraw& draw : host->cpu.draws) {
                DrawIndexedAttribs di{};
                di.NumIndices = draw.indexCount;
                di.IndexType = VT_UINT32;
                di.FirstIndexLocation = draw.indexStart;
                di.Flags = DRAW_FLAG_VERIFY_ALL;
                host->context->DrawIndexed(di);
            }
        }
    }

    host->context->SetRenderTargets(0, nullptr, nullptr, RESOURCE_STATE_TRANSITION_MODE_NONE);
    if (host->backend == PM3_BACKEND_D3D12 && backTex) {
        StateTransitionDesc barrier{backTex, RESOURCE_STATE_UNKNOWN, RESOURCE_STATE_PRESENT, STATE_TRANSITION_FLAG_UPDATE_STATE};
        host->context->TransitionResourceStates(1, &barrier);
    }
    host->context->Flush();
    host->context->SetRenderTargets(0, nullptr, nullptr, RESOURCE_STATE_TRANSITION_MODE_NONE);
    backTex.Release();

    if (host->frameLatencyWaitable) {
        WaitForSingleObjectEx(host->frameLatencyWaitable, 1000, TRUE);
    }
    const HRESULT phr = host->swapChain->Present(1, 0);
    if (phr == DXGI_ERROR_DEVICE_REMOVED || phr == DXGI_ERROR_DEVICE_RESET || MeshDeviceRemoved(host)) {
        host->deviceLost = true;
        MeshSetError(host, "device lost");
        return PM3_DEVICE_LOST;
    }
    host->context->Flush();
    host->context->FinishFrame();
    if (host->device) {
        host->device->ReleaseStaleResources();
    }
    if (MeshDeviceRemoved(host)) {
        host->deviceLost = true;
        MeshSetError(host, "device lost");
        return PM3_DEVICE_LOST;
    }
    return SUCCEEDED(phr) ? PM3_OK : PM3_FAILED;
}

#else

bool MeshDeviceRemoved(MeshHost* host)
{
    if (!host) {
        return true;
    }
    if (host->deviceLost) {
        return true;
    }
    if (host->d3d12Device) {
        return host->d3d12Device->GetDeviceRemovedReason() != S_OK;
    }
    if (host->d3d11Device) {
        return host->d3d11Device->GetDeviceRemovedReason() != S_OK;
    }
    return false;
}

void MeshUnbindAndIdle(MeshHost*) {}

bool MeshInitDevice(MeshHost* host, int)
{
    MeshSetError(host, "palace_mesh3d built without Diligent");
    return false;
}
bool MeshCreatePipelines(MeshHost*) { return false; }
void MeshReleaseGpuMesh(MeshHost*) {}
void MeshReleaseDepth(MeshHost*) {}
bool MeshEnsureDepth(MeshHost*) { return false; }
bool MeshUpload(MeshHost*) { return false; }
int MeshRender(MeshHost* host)
{
    MeshSetError(host, "palace_mesh3d built without Diligent");
    return PM3_MISSING_DILIGENT;
}

#endif

extern "C" {

PM3_API const char* pm3_version(void)
{
    return kVersion;
}

PM3_API void* pm3_create(int backend)
{
    auto* host = new MeshHost();
    host->camera.view_proj[0] = 1.f;
    host->camera.view_proj[5] = 1.f;
    host->camera.view_proj[10] = 1.f;
    host->camera.view_proj[15] = 1.f;
    host->camera.eye[2] = 3.f;
    if (!MeshInitDevice(host, backend)) {
        pm3_destroy(host);
        return nullptr;
    }
    return host;
}

PM3_API int pm3_is_healthy(void* raw)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || MeshDeviceRemoved(host)) {
        return 0;
    }
    return 1;
}

PM3_API int pm3_is_ready(void* raw)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) {
        return 0;
    }
#if defined(PALACE_MESH3D_WITH_DILIGENT)
    return host->ready ? 1 : 0;
#else
    return 0;
#endif
}

PM3_API void pm3_destroy(void* raw)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return;
    GpuLock();
#if defined(PALACE_MESH3D_WITH_DILIGENT)
    MeshReleaseGpuMesh(host);
    MeshReleaseDepth(host);
    host->meshSrb.Release();
    host->wireSrb.Release();
    host->bgSrb.Release();
    host->meshPso.Release();
    host->wirePso.Release();
    host->bgPso.Release();
    host->meshCb.Release();
    MeshUnbindAndIdle(host);
    host->context.Release();
    host->device.Release();
    host->ready = false;
#endif
    if (host->frameLatencyWaitable) {
        CloseHandle(host->frameLatencyWaitable);
        host->frameLatencyWaitable = nullptr;
    }
    host->swapChain.Reset();
    host->factory.Reset();
    host->d3d11Context.Reset();
    host->d3d11Device.Reset();
    host->d3d12Queue.Reset();
    host->d3d12Device.Reset();
    if (host->gpuAttached) {
        host->gpuAttached = false;
        GpuDetach(host->gpuRuntime);
        host->gpuRuntime = nullptr;
    }
    delete host;
    GpuUnlock();
}

PM3_API int pm3_create_composition_swapchain(void* raw, unsigned width, unsigned height, void** outSwap)
{
    GpuLock();
    struct Unlock {
        ~Unlock() { GpuUnlock(); }
    } unlock;
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !outSwap) return PM3_BAD_ARGUMENT;
    *outSwap = nullptr;
    if (FAILED(EnsureFactory(host))) {
        MeshSetError(host, "DXGI factory failed");
        return PM3_FAILED;
    }
    width = width < 2 ? 2 : width;
    height = height < 2 ? 2 : height;

    IUnknown* deviceOrQueue = nullptr;
    if (host->backend == PM3_BACKEND_D3D12 && host->d3d12Queue) {
        deviceOrQueue = host->d3d12Queue.Get();
    } else if (host->d3d11Device) {
        deviceOrQueue = host->d3d11Device.Get();
    }
    if (!deviceOrQueue) {
        MeshSetError(host, "no device for swapchain");
        return PM3_FAILED;
    }

    DXGI_SWAP_CHAIN_DESC1 desc{};
    desc.Width = width;
    desc.Height = height;
    desc.Format = kScrgbFormat;
    desc.SampleDesc.Count = 1;
    desc.BufferUsage = DXGI_USAGE_RENDER_TARGET_OUTPUT;
    desc.BufferCount = 2;
    desc.SwapEffect = DXGI_SWAP_EFFECT_FLIP_SEQUENTIAL;
    desc.Scaling = DXGI_SCALING_STRETCH;
    desc.AlphaMode = DXGI_ALPHA_MODE_IGNORE;
    desc.Flags = DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT;

    ComPtr<IDXGISwapChain1> sc1;
    HRESULT hr = host->factory->CreateSwapChainForComposition(deviceOrQueue, &desc, nullptr, &sc1);
    if (FAILED(hr)) {
        MeshSetError(host, "CreateSwapChainForComposition failed");
        return PM3_FAILED;
    }
    ComPtr<IDXGISwapChain3> sc3;
    if (FAILED(sc1.As(&sc3))) {
        MeshSetError(host, "QI IDXGISwapChain3 failed");
        return PM3_FAILED;
    }
    sc3->SetMaximumFrameLatency(1);
    if (host->frameLatencyWaitable) {
        CloseHandle(host->frameLatencyWaitable);
    }
    host->frameLatencyWaitable = sc3->GetFrameLatencyWaitableObject();
    sc3->SetColorSpace1(DXGI_COLOR_SPACE_RGB_FULL_G10_NONE_P709);
    host->swapChain = sc3;
    host->width = width;
    host->height = height;
    MeshReleaseDepth(host);
    sc3->AddRef();
    *outSwap = sc3.Get();
    return PM3_OK;
}

PM3_API int pm3_resize(void* raw, unsigned width, unsigned height)
{
    GpuLock();
    struct Unlock {
        ~Unlock() { GpuUnlock(); }
    } unlock;
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !host->swapChain) return PM3_NOT_ATTACHED;
    width = width < 2 ? 2 : width;
    height = height < 2 ? 2 : height;
    if (width == host->width && height == host->height) {
        return PM3_OK;
    }
    if (MeshDeviceRemoved(host)) {
        host->deviceLost = true;
        MeshSetError(host, "device lost");
        return PM3_DEVICE_LOST;
    }
#if defined(PALACE_MESH3D_WITH_DILIGENT)
    MeshUnbindAndIdle(host);
    MeshReleaseDepth(host);
#endif
    const HRESULT hr = host->swapChain->ResizeBuffers(0, width, height, DXGI_FORMAT_UNKNOWN, DXGI_SWAP_CHAIN_FLAG_FRAME_LATENCY_WAITABLE_OBJECT);
    if (hr == DXGI_ERROR_DEVICE_REMOVED || hr == DXGI_ERROR_DEVICE_RESET) {
        host->deviceLost = true;
        MeshSetError(host, "device lost");
        return PM3_DEVICE_LOST;
    }
    if (FAILED(hr)) {
        MeshSetError(host, "ResizeBuffers failed");
        return PM3_FAILED;
    }
    host->width = width;
    host->height = height;
    return PM3_OK;
}

PM3_API void* pm3_parse_fbx(const char* utf8Path, pm3_mesh_info* outInfo, char* error, int errorBytes)
{
    try {
    std::unique_ptr<MeshParsed> parsed(new MeshParsed());
    if (!MeshParseFbx(utf8Path, *parsed)) {
        if (outInfo) {
            *outInfo = parsed->cpu.info;
            outInfo->load_status = parsed->status;
        }
        if (error && errorBytes > 0) {
            std::snprintf(error, static_cast<size_t>(errorBytes), "%s", parsed->error);
        }
        return nullptr;
    }
    if (outInfo) {
        *outInfo = parsed->cpu.info;
    }
    if (error && errorBytes > 0) {
        error[0] = 0;
    }
    return parsed.release();
    } catch (const std::bad_alloc&) {
        if (outInfo) {
            outInfo->load_status = PM3_TOO_LARGE;
        }
        if (error && errorBytes > 0) {
            std::snprintf(error, static_cast<size_t>(errorBytes), "%s", "Model too large to preview");
        }
        return nullptr;
    } catch (...) {
        if (outInfo) {
            outInfo->load_status = PM3_LOAD_FAILED;
        }
        if (error && errorBytes > 0) {
            std::snprintf(error, static_cast<size_t>(errorBytes), "%s", "Couldn't open this model");
        }
        return nullptr;
    }
}

PM3_API void pm3_free_parsed(void* parsed)
{
    delete static_cast<MeshParsed*>(parsed);
}

PM3_API int pm3_attach_mesh(void* raw, void* parsedRaw)
{
    auto* host = static_cast<MeshHost*>(raw);
    auto* parsed = static_cast<MeshParsed*>(parsedRaw);
    if (!host || !parsed) return PM3_BAD_ARGUMENT;
    if (MeshDeviceRemoved(host)) {
        host->deviceLost = true;
        return PM3_DEVICE_LOST;
    }
    try {
#if defined(PALACE_MESH3D_WITH_DILIGENT)
        if (!host->ready || !host->swapChain) {
            MeshSetError(host, "mesh presenter not attached");
            return PM3_NOT_ATTACHED;
        }
#endif
        if (parsed->status != PM3_OK) {
            MeshSetError(host, parsed->error);
            return parsed->status;
        }
        host->cpu = std::move(parsed->cpu);
        host->gpuDirty = true;
        MeshSetError(host, "");
        return PM3_OK;
    } catch (const std::bad_alloc&) {
        MeshSetError(host, "Model too large to preview");
        return PM3_TOO_LARGE;
    } catch (...) {
        MeshSetError(host, "Couldn't open this model");
        return PM3_LOAD_FAILED;
    }
}

PM3_API int pm3_load_fbx(void* raw, const char* utf8Path)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return PM3_BAD_ARGUMENT;
#if defined(PALACE_MESH3D_WITH_DILIGENT)
    if (!host->ready || !host->swapChain) {
        MeshSetError(host, "mesh presenter not attached");
        return PM3_NOT_ATTACHED;
    }
#endif
    if (!MeshLoadFbx(host, utf8Path)) {
        const int status = host->cpu.info.load_status;
        return status == PM3_TOO_LARGE ? PM3_TOO_LARGE : PM3_LOAD_FAILED;
    }
    return PM3_OK;
}

PM3_API int pm3_set_camera(void* raw, const pm3_camera* camera)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !camera) return PM3_BAD_ARGUMENT;
    host->camera = *camera;
    return PM3_OK;
}

static bool MeshGradientChannel(float value, float* out)
{
    if (!std::isfinite(value)) return false;
    if (value < 0.f) value = 0.f;
    if (value > 1.f) value = 1.f;
    *out = value;
    return true;
}

PM3_API int pm3_set_gradient(void* raw, float topR, float topG, float topB, float bottomR, float bottomG, float bottomB)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return PM3_BAD_ARGUMENT;
    float top[3];
    float bottom[3];
    if (!MeshGradientChannel(topR, &top[0]) || !MeshGradientChannel(topG, &top[1]) || !MeshGradientChannel(topB, &top[2])
        || !MeshGradientChannel(bottomR, &bottom[0]) || !MeshGradientChannel(bottomG, &bottom[1]) || !MeshGradientChannel(bottomB, &bottom[2]))
    {
        return PM3_BAD_ARGUMENT;
    }
    host->bgTop[0] = top[0];
    host->bgTop[1] = top[1];
    host->bgTop[2] = top[2];
    host->bgBottom[0] = bottom[0];
    host->bgBottom[1] = bottom[1];
    host->bgBottom[2] = bottom[2];
    return PM3_OK;
}

PM3_API int pm3_set_view(void* raw, int shading, int wireframe, int background, int lightTheme)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return PM3_BAD_ARGUMENT;
    host->shading = shading;
    host->wireframe = wireframe ? 1 : 0;
    host->background = background;
    host->lightTheme = lightTheme ? 1 : 0;
    return PM3_OK;
}

PM3_API int pm3_render(void* raw)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return PM3_BAD_ARGUMENT;
    GpuLock();
    const int status = MeshRender(host);
    GpuUnlock();
    return status;
}

PM3_API int pm3_mesh_info_get(void* raw, pm3_mesh_info* out)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !out) return PM3_BAD_ARGUMENT;
    *out = host->cpu.info;
    return PM3_OK;
}

PM3_API int pm3_last_error(void* raw, char* buffer, int bufferBytes)
{
    auto* host = static_cast<MeshHost*>(raw);
    const char* msg = host ? host->lastError.c_str() : "no host";
    const int need = static_cast<int>(std::strlen(msg)) + 1;
    if (buffer && bufferBytes > 0) {
        std::snprintf(buffer, static_cast<size_t>(bufferBytes), "%s", msg);
    }
    return need;
}

PM3_API int pm3_bounds(void* raw, float* minXyz, float* maxXyz)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !minXyz || !maxXyz) return PM3_BAD_ARGUMENT;
    for (int i = 0; i < 3; ++i) {
        minXyz[i] = host->cpu.info.bounds_min[i];
        maxXyz[i] = host->cpu.info.bounds_max[i];
    }
    return PM3_OK;
}

static bool MeshRayTriangle(
    float ox, float oy, float oz,
    float dx, float dy, float dz,
    float ax, float ay, float az,
    float bx, float by, float bz,
    float cx, float cy, float cz,
    float* tHit)
{
    const float eps = 1e-7f;
    const float e1x = bx - ax, e1y = by - ay, e1z = bz - az;
    const float e2x = cx - ax, e2y = cy - ay, e2z = cz - az;
    const float px = dy * e2z - dz * e2y;
    const float py = dz * e2x - dx * e2z;
    const float pz = dx * e2y - dy * e2x;
    const float det = e1x * px + e1y * py + e1z * pz;
    if (std::fabs(det) < eps) return false;
    const float inv = 1.f / det;
    const float tx = ox - ax, ty = oy - ay, tz = oz - az;
    const float u = (tx * px + ty * py + tz * pz) * inv;
    if (u < 0.f || u > 1.f) return false;
    const float qx = ty * e1z - tz * e1y;
    const float qy = tz * e1x - tx * e1z;
    const float qz = tx * e1y - ty * e1x;
    const float v = (dx * qx + dy * qy + dz * qz) * inv;
    if (v < 0.f || u + v > 1.f) return false;
    const float t = (e2x * qx + e2y * qy + e2z * qz) * inv;
    if (t < eps) return false;
    *tHit = t;
    return true;
}

static bool MeshFinite3(const float* xyz)
{
    return xyz
        && std::isfinite(xyz[0])
        && std::isfinite(xyz[1])
        && std::isfinite(xyz[2]);
}

static int MeshCpuRaycast(const MeshCpu& cpu, const float* originXyz, const float* dirXyz, float* hitXyz, float* outT)
{
    if (!MeshFinite3(originXyz) || !MeshFinite3(dirXyz)) return PM3_BAD_ARGUMENT;
    const auto& verts = cpu.vertices;
    const auto& indices = cpu.indices;
    if (verts.empty() || indices.size() < 3) return PM3_FAILED;

    float best = 1e30f;
    bool hit = false;
    for (size_t i = 0; i + 2 < indices.size(); i += 3) {
        const unsigned ia = indices[i];
        const unsigned ib = indices[i + 1];
        const unsigned ic = indices[i + 2];
        if (ia >= verts.size() || ib >= verts.size() || ic >= verts.size()) continue;
        const MeshVertex& a = verts[ia];
        const MeshVertex& b = verts[ib];
        const MeshVertex& c = verts[ic];
        float t = 0.f;
        if (!MeshRayTriangle(
                originXyz[0], originXyz[1], originXyz[2],
                dirXyz[0], dirXyz[1], dirXyz[2],
                a.px, a.py, a.pz, b.px, b.py, b.pz, c.px, c.py, c.pz, &t)
            || t >= best)
        {
            continue;
        }
        best = t;
        hit = true;
    }

    if (!hit) return PM3_FAILED;
    hitXyz[0] = originXyz[0] + dirXyz[0] * best;
    hitXyz[1] = originXyz[1] + dirXyz[1] * best;
    hitXyz[2] = originXyz[2] + dirXyz[2] * best;
    if (outT) *outT = best;
    return PM3_OK;
}

PM3_API int pm3_raycast(void* raw, const float* originXyz, const float* dirXyz, float* hitXyz, float* outT)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !originXyz || !dirXyz || !hitXyz) return PM3_BAD_ARGUMENT;
    return MeshCpuRaycast(host->cpu, originXyz, dirXyz, hitXyz, outT);
}

PM3_API int pm3_parsed_raycast(void* parsed, const float* originXyz, const float* dirXyz, float* hitXyz, float* outT)
{
    auto* mesh = static_cast<MeshParsed*>(parsed);
    if (!mesh || !originXyz || !dirXyz || !hitXyz) return PM3_BAD_ARGUMENT;
    return MeshCpuRaycast(mesh->cpu, originXyz, dirXyz, hitXyz, outT);
}

PM3_API int pm3_parsed_slot_count(void* parsed)
{
    auto* mesh = static_cast<MeshParsed*>(parsed);
    return mesh ? MeshSlotCount(mesh->cpu) : 0;
}

PM3_API int pm3_parsed_slot_get(void* parsed, int index, pm3_material_slot* out)
{
    auto* mesh = static_cast<MeshParsed*>(parsed);
    if (!mesh || !out) return PM3_BAD_ARGUMENT;
    return MeshSlotGet(mesh->cpu, index, out) ? PM3_OK : PM3_BAD_ARGUMENT;
}

PM3_API int pm3_host_slot_count(void* raw)
{
    auto* host = static_cast<MeshHost*>(raw);
    return host ? MeshSlotCount(host->cpu) : 0;
}

PM3_API int pm3_host_slot_get(void* raw, int index, pm3_material_slot* out)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host || !out) return PM3_BAD_ARGUMENT;
    return MeshSlotGet(host->cpu, index, out) ? PM3_OK : PM3_BAD_ARGUMENT;
}

PM3_API int pm3_parsed_slot_thumb(void* parsed, int index, unsigned char* rgba, int rgbaBytes, int* width, int* height)
{
    auto* mesh = static_cast<MeshParsed*>(parsed);
    return mesh ? MeshSlotThumb(mesh->cpu, index, rgba, rgbaBytes, width, height) : 0;
}

PM3_API int pm3_host_slot_thumb(void* raw, int index, unsigned char* rgba, int rgbaBytes, int* width, int* height)
{
    auto* host = static_cast<MeshHost*>(raw);
    return host ? MeshSlotThumb(host->cpu, index, rgba, rgbaBytes, width, height) : 0;
}

PM3_API int pm3_set_slot_texture(void* raw, int materialIndex, int channel, const char* utf8Path)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return PM3_BAD_ARGUMENT;
    GpuLock();
    const bool ok = MeshSetSlotTexture(host, materialIndex, channel, utf8Path);
    GpuUnlock();
    return ok ? PM3_OK : PM3_FAILED;
}

PM3_API int pm3_clear_slot_texture(void* raw, int materialIndex, int channel)
{
    auto* host = static_cast<MeshHost*>(raw);
    if (!host) return PM3_BAD_ARGUMENT;
    GpuLock();
    const bool ok = MeshClearSlotTexture(host, materialIndex, channel);
    GpuUnlock();
    return ok ? PM3_OK : PM3_FAILED;
}

PM3_API int pm3_parsed_set_slot_texture(void* parsed, int materialIndex, int channel, const char* utf8Path)
{
    auto* mesh = static_cast<MeshParsed*>(parsed);
    if (!mesh) return PM3_BAD_ARGUMENT;
    return MeshSetParsedSlotTexture(mesh, materialIndex, channel, utf8Path) ? PM3_OK : PM3_FAILED;
}

PM3_API int pm3_parsed_clear_slot_texture(void* parsed, int materialIndex, int channel)
{
    auto* mesh = static_cast<MeshParsed*>(parsed);
    if (!mesh) return PM3_BAD_ARGUMENT;
    return MeshClearParsedSlotTexture(mesh, materialIndex, channel) ? PM3_OK : PM3_FAILED;
}

}
