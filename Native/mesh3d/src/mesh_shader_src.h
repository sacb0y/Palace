#pragma once
static const char kMeshSurfaceHlsl[] = R"HLSL(
// Phase 1 mesh shading. Scene-linear, PBR Neutral tonemap on output.
// Diligent maps vertex inputs to ATTRIB0..ATTRIB2.

cbuffer MeshCB : register(b0)
{
    row_major float4x4 ViewProj;
    float4 Eye;
    float4 LightDir;
    float4 Params;   // x shading, y wire, z unused, w unused
    float4 BaseColor;
    float4 Material; // x metallic, y roughness
    float4 BgTop;
    float4 BgBottom;
    float4 BgMode;   // x mode, y light theme, z width, w height
};

struct VSIn
{
    float3 pos : ATTRIB0;
    float3 nrm : ATTRIB1;
    float2 uv  : ATTRIB2;
};

struct VSOut
{
    float4 pos : SV_Position;
    float3 world : TEXCOORD0;
    float3 nrm : TEXCOORD1;
    float2 uv : TEXCOORD2;
};

VSOut MeshVS(VSIn input)
{
    VSOut o;
    o.world = input.pos;
    o.pos = mul(float4(input.pos, 1.0), ViewProj);
    o.nrm = input.nrm;
    o.uv = input.uv;
    return o;
}

float3 SrgbToLinear(float3 c)
{
    float3 lo = c / 12.92;
    float3 hi = pow(max(c + 0.055, 0.0) / 1.055, 2.4);
    return lerp(hi, lo, step(c, 0.04045));
}

float3 PbrNeutral(float3 color)
{
    const float startCompression = 0.8 - 0.04;
    const float desaturation = 0.15;
    float x = min(color.r, min(color.g, color.b));
    float offset = x < 0.08 ? x - 6.25 * x * x : 0.04;
    color -= offset;
    float peak = max(color.r, max(color.g, color.b));
    if (peak < startCompression)
        return color + offset;
    float d = 1.0 - startCompression;
    float newPeak = 1.0 - d * d / (peak + d - startCompression);
    color *= newPeak / peak;
    float g = 1.0 - 1.0 / (desaturation * (peak - newPeak) + 1.0);
    return lerp(color, newPeak.xxx, g) + offset;
}

float D_GGX(float NoH, float a)
{
    float a2 = a * a;
    float d = (NoH * a2 - NoH) * NoH + 1.0;
    return a2 / max(3.14159265 * d * d, 1e-5);
}

float V_Smith(float NoV, float NoL, float a)
{
    float a2 = a * a;
    float gv = NoL * sqrt(NoV * NoV * (1.0 - a2) + a2);
    float gl = NoV * sqrt(NoL * NoL * (1.0 - a2) + a2);
    return 0.5 / max(gv + gl, 1e-5);
}

float4 MeshPS(VSOut input) : SV_Target
{
    float3 N = normalize(input.nrm);
    float3 V = normalize(Eye.xyz - input.world);
    float3 L = normalize(LightDir.xyz);
    float3 albedo = BaseColor.rgb;
    int mode = (int)Params.x;
    float3 lit;
    if (mode == 1)
    {
        lit = albedo;
    }
    else if (mode == 2)
    {
        float ndl = saturate(dot(N, L));
        float ramp = ndl > 0.55 ? 1.0 : (ndl > 0.25 ? 0.62 : 0.32);
        float rim = pow(1.0 - saturate(dot(N, V)), 2.2) * 0.35;
        lit = albedo * ramp + rim;
    }
    else
    {
        float metallic = saturate(Material.x);
        float roughness = clamp(Material.y, 0.04, 1.0);
        float3 H = normalize(V + L);
        float NoL = saturate(dot(N, L));
        float NoV = saturate(dot(N, V));
        float NoH = saturate(dot(N, H));
        float VoH = saturate(dot(V, H));
        float a = roughness * roughness;
        float3 F0 = lerp(0.04.xxx, albedo, metallic);
        float3 F = F0 + (1.0 - F0) * pow(1.0 - VoH, 5.0);
        float spec = D_GGX(NoH, a) * V_Smith(NoV, NoL, a);
        float3 diffuse = albedo * (1.0 - metallic) / 3.14159265;
        float3 ambient = albedo * (1.0 - metallic) * 0.18 + F0 * 0.08;
        lit = ambient + (diffuse * (1.0 - F) + F * spec) * NoL * 2.4;
    }

    if (Params.y > 0.5)
        lit *= 0.92;

    float3 mapped = PbrNeutral(max(lit, 0.0));
    return float4(mapped, 1.0);
}

float4 WirePS(VSOut input) : SV_Target
{
    return float4(0.08, 0.09, 0.11, 1.0);
}

struct BgOut
{
    float4 pos : SV_Position;
    float2 uv : TEXCOORD0;
};

BgOut BgVS(uint id : SV_VertexID)
{
    BgOut o;
    float2 uv = float2((id << 1) & 2, id & 2);
    o.uv = uv;
    o.pos = float4(uv * float2(2.0, -2.0) + float2(-1.0, 1.0), 0.0, 1.0);
    return o;
}

float4 BgPS(BgOut input) : SV_Target
{
    int mode = (int)BgMode.x;
    float3 c;
    if (mode == 1)
        c = 0.50196.xxx;
    else if (mode == 2)
        c = float3(0.10196, 0.10196, 0.10196);
    else if (mode == 3)
        c = float3(0.90196, 0.90196, 0.90196);
    else if (mode == 4)
    {
        float2 px = input.uv * float2(BgMode.z, BgMode.w);
        float cell = fmod(floor(px.x / 16.0) + floor(px.y / 16.0), 2.0);
        if (BgMode.y > 0.5)
            c = cell < 0.5 ? float3(0.85098, 0.85098, 0.85098) : float3(0.78431, 0.78431, 0.78431);
        else
            c = cell < 0.5 ? float3(0.22745, 0.22745, 0.22745) : float3(0.18039, 0.18039, 0.18039);
    }
    else if (BgMode.y > 0.5)
        c = lerp(float3(0.35294, 0.38431, 0.43922), float3(0.13725, 0.15294, 0.18431), input.uv.y);
    else
        c = lerp(float3(0.17255, 0.20784, 0.31373), float3(0.04314, 0.05490, 0.08627), input.uv.y);

    return float4(SrgbToLinear(c), 1.0);
}

)HLSL";
