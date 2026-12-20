#include "palace_gpu.h"
#include "gpu_runtime.hpp"

#include <d3d11_1.h>
#include <d3dcompiler.h>
#include <algorithm>
#include <cstring>
#include <vector>

using Microsoft::WRL::ComPtr;

namespace {

constexpr int kAtlasSlots = PSG_MOSAIC_ATLAS_SLOTS;
constexpr int kSlotSize = PSG_MOSAIC_SLOT_SIZE;

const char kMosaicHlsl[] = R"HLSL(
cbuffer MosaicCB : register(b0) {
    float2 Viewport;
    float2 DrawOffset;
    float4 Backing;
    float4 Placeholder;
    float4 Accent;
    float OutlinePx;
    float InnerPx;
    float2 Pad;
};

struct TileIn {
    float4 Rect : TEXCOORD0;
    float4 Uv : TEXCOORD1;
    float Radius : TEXCOORD2;
    float ThumbOpacity : TEXCOORD3;
    float PlaceOpacity : TEXCOORD4;
    int Slot : TEXCOORD5;
    int Flags : TEXCOORD6;
};

struct VSOut {
    float4 Pos : SV_Position;
    float2 Local : TEXCOORD0;
    float2 Size : TEXCOORD1;
    float2 Uv : TEXCOORD2;
    float Radius : TEXCOORD3;
    float ThumbOpacity : TEXCOORD4;
    float PlaceOpacity : TEXCOORD5;
    nointerpolation int Slot : TEXCOORD6;
    nointerpolation int Flags : TEXCOORD7;
};

VSOut MosaicVS(uint vid : SV_VertexID, TileIn tile) {
    float2 corner = float2(vid & 1, (vid >> 1) & 1);
    float2 px = tile.Rect.xy + corner * tile.Rect.zw + DrawOffset;
    VSOut o;
    o.Pos = float4(px.x / Viewport.x * 2.0 - 1.0, 1.0 - px.y / Viewport.y * 2.0, 0.0, 1.0);
    o.Local = corner * tile.Rect.zw;
    o.Size = tile.Rect.zw;
    o.Uv = lerp(tile.Uv.xy, tile.Uv.zw, corner);
    o.Radius = tile.Radius;
    o.ThumbOpacity = tile.ThumbOpacity;
    o.PlaceOpacity = tile.PlaceOpacity;
    o.Slot = tile.Slot;
    o.Flags = tile.Flags;
    return o;
}

Texture2DArray Atlas : register(t0);
SamplerState LinearClamp : register(s0);

float RoundedBoxSdf(float2 local, float2 size, float radius) {
    float2 p = local - size * 0.5;
    float2 b = size * 0.5 - radius;
    float2 d = abs(p) - b;
    return length(max(d, 0.0)) + min(max(d.x, d.y), 0.0) - radius;
}

float4 Premul(float4 c) {
    return float4(c.rgb * c.a, c.a);
}

float4 MosaicPS(VSOut i) : SV_Target {
    float sdf = RoundedBoxSdf(i.Local, i.Size, i.Radius);
    float aa = saturate(0.5 - sdf);
    if (aa <= 0.0) {
        discard;
    }

    float4 color = Premul(Backing);
    if (i.PlaceOpacity > 0.001) {
        float4 place = Premul(Placeholder);
        color = lerp(color, place, saturate(i.PlaceOpacity));
    }
    if (i.Slot >= 0 && i.ThumbOpacity > 0.001) {
        float4 tex = Atlas.Sample(LinearClamp, float3(i.Uv, i.Slot));
        tex.rgb *= i.ThumbOpacity;
        tex.a *= i.ThumbOpacity;
        color.rgb = tex.rgb + color.rgb * (1.0 - tex.a);
        color.a = tex.a + color.a * (1.0 - tex.a);
    }

    if ((i.Flags & 2) != 0) {
        color.rgb = color.rgb + 0.06 * color.a;
    }

    if ((i.Flags & 1) != 0) {
        float outer = OutlinePx;
        float inner = InnerPx;
        float ring = saturate(sdf + outer) * saturate(0.5 - sdf);
        float innerLine = saturate(sdf + outer) * saturate(-(sdf + outer - inner) + 0.5);
        float4 accent = Premul(Accent);
        float4 white = float4(1, 1, 1, 1);
        color = lerp(color, accent, ring);
        color = lerp(color, white, innerLine * 0.9);
    }

    color *= aa;
    return color;
}
)HLSL";

struct MosaicHost {
    GpuRuntime* runtime = nullptr;
    ComPtr<ID3D11VertexShader> vs;
    ComPtr<ID3D11PixelShader> ps;
    ComPtr<ID3D11InputLayout> layout;
    ComPtr<ID3D11Buffer> tiles;
    ComPtr<ID3D11Buffer> constants;
    ComPtr<ID3D11Texture2D> atlas;
    ComPtr<ID3D11ShaderResourceView> atlasSrv;
    ComPtr<ID3D11SamplerState> sampler;
    ComPtr<ID3D11BlendState> blend;
    ComPtr<ID3D11RasterizerState> raster;
    ComPtr<ID3D11DepthStencilState> depth;
    int tileCapacity = 0;
    int slotW[kAtlasSlots]{};
    int slotH[kAtlasSlots]{};
    bool ready = false;
};

struct MosaicConstants {
    float viewport[2];
    float drawOffset[2];
    float backing[4];
    float placeholder[4];
    float accent[4];
    float outlinePx;
    float innerPx;
    float pad[2];
};

bool Compile(const char* entry, const char* target, ComPtr<ID3DBlob>& blob)
{
    ComPtr<ID3DBlob> error;
    HRESULT hr = D3DCompile(
        kMosaicHlsl,
        std::strlen(kMosaicHlsl),
        "mosaic.hlsl",
        nullptr,
        nullptr,
        entry,
        target,
        D3DCOMPILE_OPTIMIZATION_LEVEL3,
        0,
        &blob,
        &error);
    return SUCCEEDED(hr) && blob;
}

bool EnsurePipeline(MosaicHost* host, ID3D11Device* device)
{
    if (host->ready) {
        return true;
    }

    ComPtr<ID3DBlob> vsBlob;
    ComPtr<ID3DBlob> psBlob;
    if (!Compile("MosaicVS", "vs_5_0", vsBlob) || !Compile("MosaicPS", "ps_5_0", psBlob)) {
        return false;
    }
    if (FAILED(device->CreateVertexShader(vsBlob->GetBufferPointer(), vsBlob->GetBufferSize(), nullptr, &host->vs))
        || FAILED(device->CreatePixelShader(psBlob->GetBufferPointer(), psBlob->GetBufferSize(), nullptr, &host->ps))) {
        return false;
    }

    D3D11_INPUT_ELEMENT_DESC elems[] = {
        {"TEXCOORD", 0, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 0, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TEXCOORD", 1, DXGI_FORMAT_R32G32B32A32_FLOAT, 0, 16, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TEXCOORD", 2, DXGI_FORMAT_R32_FLOAT, 0, 32, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TEXCOORD", 3, DXGI_FORMAT_R32_FLOAT, 0, 36, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TEXCOORD", 4, DXGI_FORMAT_R32_FLOAT, 0, 40, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TEXCOORD", 5, DXGI_FORMAT_R32_SINT, 0, 44, D3D11_INPUT_PER_INSTANCE_DATA, 1},
        {"TEXCOORD", 6, DXGI_FORMAT_R32_SINT, 0, 48, D3D11_INPUT_PER_INSTANCE_DATA, 1},
    };
    if (FAILED(device->CreateInputLayout(
            elems,
            7,
            vsBlob->GetBufferPointer(),
            vsBlob->GetBufferSize(),
            &host->layout))) {
        return false;
    }

    D3D11_TEXTURE2D_DESC td{};
    td.Width = kSlotSize;
    td.Height = kSlotSize;
    td.MipLevels = 1;
    td.ArraySize = kAtlasSlots;
    td.Format = DXGI_FORMAT_B8G8R8A8_UNORM;
    td.SampleDesc.Count = 1;
    td.Usage = D3D11_USAGE_DEFAULT;
    td.BindFlags = D3D11_BIND_SHADER_RESOURCE;
    if (FAILED(device->CreateTexture2D(&td, nullptr, &host->atlas))) {
        return false;
    }

    D3D11_SHADER_RESOURCE_VIEW_DESC srv{};
    srv.Format = td.Format;
    srv.ViewDimension = D3D11_SRV_DIMENSION_TEXTURE2DARRAY;
    srv.Texture2DArray.MipLevels = 1;
    srv.Texture2DArray.ArraySize = kAtlasSlots;
    if (FAILED(device->CreateShaderResourceView(host->atlas.Get(), &srv, &host->atlasSrv))) {
        return false;
    }

    D3D11_SAMPLER_DESC samp{};
    samp.Filter = D3D11_FILTER_MIN_MAG_MIP_LINEAR;
    samp.AddressU = D3D11_TEXTURE_ADDRESS_CLAMP;
    samp.AddressV = D3D11_TEXTURE_ADDRESS_CLAMP;
    samp.AddressW = D3D11_TEXTURE_ADDRESS_CLAMP;
    samp.MaxLOD = D3D11_FLOAT32_MAX;
    if (FAILED(device->CreateSamplerState(&samp, &host->sampler))) {
        return false;
    }

    D3D11_BLEND_DESC blend{};
    blend.RenderTarget[0].BlendEnable = TRUE;
    blend.RenderTarget[0].SrcBlend = D3D11_BLEND_ONE;
    blend.RenderTarget[0].DestBlend = D3D11_BLEND_INV_SRC_ALPHA;
    blend.RenderTarget[0].BlendOp = D3D11_BLEND_OP_ADD;
    blend.RenderTarget[0].SrcBlendAlpha = D3D11_BLEND_ONE;
    blend.RenderTarget[0].DestBlendAlpha = D3D11_BLEND_INV_SRC_ALPHA;
    blend.RenderTarget[0].BlendOpAlpha = D3D11_BLEND_OP_ADD;
    blend.RenderTarget[0].RenderTargetWriteMask = D3D11_COLOR_WRITE_ENABLE_ALL;
    if (FAILED(device->CreateBlendState(&blend, &host->blend))) {
        return false;
    }

    D3D11_RASTERIZER_DESC rast{};
    rast.FillMode = D3D11_FILL_SOLID;
    rast.CullMode = D3D11_CULL_NONE;
    rast.ScissorEnable = TRUE;
    rast.DepthClipEnable = TRUE;
    if (FAILED(device->CreateRasterizerState(&rast, &host->raster))) {
        return false;
    }

    D3D11_DEPTH_STENCIL_DESC ds{};
    ds.DepthEnable = FALSE;
    ds.StencilEnable = FALSE;
    if (FAILED(device->CreateDepthStencilState(&ds, &host->depth))) {
        return false;
    }

    D3D11_BUFFER_DESC cbd{};
    cbd.ByteWidth = sizeof(MosaicConstants);
    cbd.Usage = D3D11_USAGE_DYNAMIC;
    cbd.BindFlags = D3D11_BIND_CONSTANT_BUFFER;
    cbd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    if (FAILED(device->CreateBuffer(&cbd, nullptr, &host->constants))) {
        return false;
    }

    host->ready = true;
    return true;
}

bool EnsureTileBuffer(MosaicHost* host, ID3D11Device* device, int count)
{
    if (count <= host->tileCapacity && host->tiles) {
        return true;
    }
    int cap = std::max(32, count);
    D3D11_BUFFER_DESC bd{};
    bd.ByteWidth = static_cast<UINT>(cap * sizeof(psg_mosaic_tile));
    bd.Usage = D3D11_USAGE_DYNAMIC;
    bd.BindFlags = D3D11_BIND_VERTEX_BUFFER;
    bd.CPUAccessFlags = D3D11_CPU_ACCESS_WRITE;
    host->tiles.Reset();
    if (FAILED(device->CreateBuffer(&bd, nullptr, &host->tiles))) {
        host->tileCapacity = 0;
        return false;
    }
    host->tileCapacity = cap;
    return true;
}

void ReleasePipeline(MosaicHost* host)
{
    host->vs.Reset();
    host->ps.Reset();
    host->layout.Reset();
    host->tiles.Reset();
    host->constants.Reset();
    host->atlas.Reset();
    host->atlasSrv.Reset();
    host->sampler.Reset();
    host->blend.Reset();
    host->raster.Reset();
    host->depth.Reset();
    host->tileCapacity = 0;
    host->ready = false;
    std::memset(host->slotW, 0, sizeof(host->slotW));
    std::memset(host->slotH, 0, sizeof(host->slotH));
}

MosaicHost* AsHost(void* handle)
{
    return static_cast<MosaicHost*>(handle);
}

} // namespace

extern "C" {

PSG_API int psg_mosaic_create(void** out_handle)
{
    if (!out_handle) {
        return PSG_BAD_ARGUMENT;
    }
    *out_handle = nullptr;
    GpuDeviceView view{};
    char error[128]{};
    if (!GpuAttach(PSG_BACKEND_AUTO, &view, error, sizeof(error))) {
        return PSG_FAILED;
    }
    auto* host = new MosaicHost();
    host->runtime = view.runtime;
    *out_handle = host;
    return PSG_OK;
}

PSG_API void psg_mosaic_destroy(void* handle)
{
    auto* host = AsHost(handle);
    if (!host) {
        return;
    }
    GpuLock();
    ReleasePipeline(host);
    GpuUnlock();
    GpuDetach(host->runtime);
    delete host;
}

PSG_API int psg_mosaic_reset(void* handle)
{
    auto* host = AsHost(handle);
    if (!host) {
        return PSG_BAD_ARGUMENT;
    }
    GpuLock();
    ReleasePipeline(host);
    GpuUnlock();
    if (GpuRuntimeLost(host->runtime) || GpuRuntimeLost()) {
        GpuDetach(host->runtime);
        GpuDeviceView view{};
        char error[128]{};
        if (!GpuAttach(PSG_BACKEND_AUTO, &view, error, sizeof(error))) {
            host->runtime = nullptr;
            return PSG_DEVICE_LOST;
        }
        host->runtime = view.runtime;
    }
    return PSG_OK;
}

PSG_API int psg_mosaic_upload(
    void* handle,
    int slot,
    int width,
    int height,
    const unsigned char* bgra,
    int stride)
{
    auto* host = AsHost(handle);
    if (!host || !bgra || slot < 0 || slot >= kAtlasSlots || width <= 0 || height <= 0) {
        return PSG_BAD_ARGUMENT;
    }

    GpuLock();
    ID3D11Device* device = nullptr;
    ID3D11DeviceContext* context = nullptr;
    if (GpuRuntimeLost(host->runtime) || !GpuComposition11(&device, &context) || !device || !context) {
        GpuUnlock();
        return PSG_DEVICE_LOST;
    }
    if (!EnsurePipeline(host, device)) {
        GpuUnlock();
        return PSG_FAILED;
    }

    const int copyW = std::min(width, kSlotSize);
    const int copyH = std::min(height, kSlotSize);
    D3D11_BOX box{};
    box.right = static_cast<UINT>(copyW);
    box.bottom = static_cast<UINT>(copyH);
    box.back = 1;
    context->UpdateSubresource(
        host->atlas.Get(),
        D3D11CalcSubresource(0, static_cast<UINT>(slot), 1),
        &box,
        bgra,
        static_cast<UINT>(stride > 0 ? stride : width * 4),
        0);
    host->slotW[slot] = copyW;
    host->slotH[slot] = copyH;
    GpuUnlock();
    return PSG_OK;
}

PSG_API int psg_mosaic_draw(
    void* handle,
    void* d3d11_texture,
    int offset_x,
    int offset_y,
    int pixel_width,
    int pixel_height,
    const struct psg_mosaic_tile* tiles,
    int tile_count,
    const float* backing_rgba,
    const float* placeholder_rgba,
    const float* accent_rgba,
    float outline_px,
    float inner_px)
{
    auto* host = AsHost(handle);
    auto* texture = static_cast<ID3D11Texture2D*>(d3d11_texture);
    if (!host || !texture || pixel_width <= 0 || pixel_height <= 0) {
        return PSG_BAD_ARGUMENT;
    }

    GpuLock();
    ID3D11Device* device = nullptr;
    ID3D11DeviceContext* context = nullptr;
    if (GpuRuntimeLost(host->runtime) || !GpuComposition11(&device, &context) || !device || !context) {
        GpuUnlock();
        return PSG_DEVICE_LOST;
    }
    if (!EnsurePipeline(host, device)) {
        GpuUnlock();
        return PSG_FAILED;
    }

    ComPtr<ID3D11RenderTargetView> rtv;
    if (FAILED(device->CreateRenderTargetView(texture, nullptr, &rtv))) {
        GpuUnlock();
        return PSG_FAILED;
    }

    const float clear[4] = {0, 0, 0, 0};
    context->OMSetRenderTargets(1, rtv.GetAddressOf(), nullptr);
    const D3D11_RECT clearRect{
        offset_x,
        offset_y,
        offset_x + pixel_width,
        offset_y + pixel_height};
    bool cleared = false;
    ComPtr<ID3D11DeviceContext1> context1;
    if (SUCCEEDED(context->QueryInterface(IID_PPV_ARGS(&context1)))) {
        context1->ClearView(rtv.Get(), clear, &clearRect, 1);
        cleared = true;
    }
    if (!cleared) {
        context->RSSetScissorRects(1, &clearRect);
        context->RSSetState(host->raster.Get());
        context->ClearRenderTargetView(rtv.Get(), clear);
    }

    D3D11_VIEWPORT vp{};
    vp.TopLeftX = static_cast<float>(offset_x);
    vp.TopLeftY = static_cast<float>(offset_y);
    vp.Width = static_cast<float>(pixel_width);
    vp.Height = static_cast<float>(pixel_height);
    vp.MaxDepth = 1;
    context->RSSetViewports(1, &vp);

    D3D11_RECT scissor{offset_x, offset_y, offset_x + pixel_width, offset_y + pixel_height};
    context->RSSetScissorRects(1, &scissor);

    MosaicConstants cb{};
    cb.viewport[0] = static_cast<float>(pixel_width);
    cb.viewport[1] = static_cast<float>(pixel_height);
    cb.drawOffset[0] = 0;
    cb.drawOffset[1] = 0;
    auto copy4 = [](float* dst, const float* src, float a, float b, float c, float d) {
        dst[0] = src ? src[0] : a;
        dst[1] = src ? src[1] : b;
        dst[2] = src ? src[2] : c;
        dst[3] = src ? src[3] : d;
    };
    copy4(cb.backing, backing_rgba, 0.12f, 0.12f, 0.12f, 1);
    copy4(cb.placeholder, placeholder_rgba, 0.2f, 0.2f, 0.2f, 1);
    copy4(cb.accent, accent_rgba, 0.0f, 0.47f, 0.84f, 1);
    cb.outlinePx = outline_px;
    cb.innerPx = inner_px;

    auto unbindRenderTarget = [&]() {
        ID3D11RenderTargetView* nullRtv = nullptr;
        context->OMSetRenderTargets(1, &nullRtv, nullptr);
    };

    D3D11_MAPPED_SUBRESOURCE mapped{};
    if (FAILED(context->Map(host->constants.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped))) {
        unbindRenderTarget();
        GpuUnlock();
        return PSG_FAILED;
    }
    std::memcpy(mapped.pData, &cb, sizeof(cb));
    context->Unmap(host->constants.Get(), 0);

    if (tile_count > 0 && tiles) {
        if (!EnsureTileBuffer(host, device, tile_count)) {
            unbindRenderTarget();
            GpuUnlock();
            return PSG_FAILED;
        }
        if (FAILED(context->Map(host->tiles.Get(), 0, D3D11_MAP_WRITE_DISCARD, 0, &mapped))) {
            unbindRenderTarget();
            GpuUnlock();
            return PSG_FAILED;
        }
        std::memcpy(mapped.pData, tiles, static_cast<size_t>(tile_count) * sizeof(psg_mosaic_tile));
        context->Unmap(host->tiles.Get(), 0);

        UINT stride = sizeof(psg_mosaic_tile);
        UINT offset = 0;
        ID3D11Buffer* vb = host->tiles.Get();
        context->IASetInputLayout(host->layout.Get());
        context->IASetVertexBuffers(0, 1, &vb, &stride, &offset);
        context->IASetPrimitiveTopology(D3D11_PRIMITIVE_TOPOLOGY_TRIANGLESTRIP);
        context->VSSetShader(host->vs.Get(), nullptr, 0);
        context->PSSetShader(host->ps.Get(), nullptr, 0);
        ID3D11Buffer* cbs = host->constants.Get();
        context->VSSetConstantBuffers(0, 1, &cbs);
        context->PSSetConstantBuffers(0, 1, &cbs);
        ID3D11ShaderResourceView* srv = host->atlasSrv.Get();
        context->PSSetShaderResources(0, 1, &srv);
        ID3D11SamplerState* samp = host->sampler.Get();
        context->PSSetSamplers(0, 1, &samp);
        context->OMSetBlendState(host->blend.Get(), nullptr, 0xffffffff);
        context->OMSetDepthStencilState(host->depth.Get(), 0);
        context->RSSetState(host->raster.Get());
        context->DrawInstanced(4, static_cast<UINT>(tile_count), 0, 0);

        ID3D11ShaderResourceView* none = nullptr;
        context->PSSetShaderResources(0, 1, &none);
    }

    ID3D11RenderTargetView* nullRtv = nullptr;
    context->OMSetRenderTargets(1, &nullRtv, nullptr);
    context->Flush();
    GpuUnlock();
    return PSG_OK;
}

PSG_API unsigned long long psg_mosaic_device_cookie(void* handle)
{
    auto* host = AsHost(handle);
    if (!host) {
        return 0;
    }
    return GpuDeviceCookie();
}

}
