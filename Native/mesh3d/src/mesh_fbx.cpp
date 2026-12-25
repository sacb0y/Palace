#include "mesh_internal.hpp"

#include "ufbx.h"

#include <wincodec.h>
#include <wrl/client.h>

#include <algorithm>
#include <cctype>
#include <cmath>
#include <cstdio>
#include <cstring>
#include <memory>
#include <string>
#include <unordered_map>
#include <vector>

namespace {

constexpr unsigned long long kMaxFileBytes = 512ull * 1024ull * 1024ull;
constexpr int kMaxTriangles = 20000000;
constexpr int kLargeTriangles = 5000000;
constexpr size_t kMemoryLimit = 1024ull * 1024ull * 1024ull;
constexpr unsigned long long kMaxTextureBytes = 256ull * 1024ull * 1024ull;

const char* AxisName(ufbx_coordinate_axis axis)
{
    switch (axis) {
    case UFBX_COORDINATE_AXIS_POSITIVE_X: return "+X";
    case UFBX_COORDINATE_AXIS_NEGATIVE_X: return "-X";
    case UFBX_COORDINATE_AXIS_POSITIVE_Y: return "+Y";
    case UFBX_COORDINATE_AXIS_NEGATIVE_Y: return "-Y";
    case UFBX_COORDINATE_AXIS_POSITIVE_Z: return "+Z";
    case UFBX_COORDINATE_AXIS_NEGATIVE_Z: return "-Z";
    default: return "?";
    }
}

void DescribeAxes(const ufbx_scene* scene, char* out, size_t cap)
{
    const char* up = "Y-up";
    if (scene->settings.axes.up == UFBX_COORDINATE_AXIS_POSITIVE_Z
        || scene->settings.axes.up == UFBX_COORDINATE_AXIS_NEGATIVE_Z) {
        up = "Z-up";
    } else if (scene->settings.axes.up == UFBX_COORDINATE_AXIS_POSITIVE_X
        || scene->settings.axes.up == UFBX_COORDINATE_AXIS_NEGATIVE_X) {
        up = "X-up";
    }

    const double meters = scene->settings.unit_meters;
    const char* unit = "units";
    char unitBuf[32];
    if (std::fabs(meters - 0.01) < 1e-6) {
        unit = "cm";
    } else if (std::fabs(meters - 0.001) < 1e-6) {
        unit = "mm";
    } else if (std::fabs(meters - 1.0) < 1e-6) {
        unit = "m";
    } else {
        std::snprintf(unitBuf, sizeof(unitBuf), "%.4g m", meters);
        unit = unitBuf;
    }

    std::snprintf(out, cap, "%s · %s", up, unit);
    (void)AxisName;
}

bool FileExistsUtf8(const char* path)
{
    if (!path || !path[0]) {
        return false;
    }
    const int need = MultiByteToWideChar(CP_UTF8, 0, path, -1, nullptr, 0);
    if (need <= 1) {
        return false;
    }
    std::wstring wide(static_cast<size_t>(need), L'\0');
    if (MultiByteToWideChar(CP_UTF8, 0, path, -1, wide.data(), need) <= 0) {
        return false;
    }
    const DWORD attr = GetFileAttributesW(wide.c_str());
    return attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY) == 0;
}

unsigned long long FileSizeUtf8(const char* path)
{
    const int need = MultiByteToWideChar(CP_UTF8, 0, path, -1, nullptr, 0);
    if (need <= 1) {
        return 0;
    }
    std::wstring wide(static_cast<size_t>(need), L'\0');
    if (MultiByteToWideChar(CP_UTF8, 0, path, -1, wide.data(), need) <= 0) {
        return 0;
    }
    WIN32_FILE_ATTRIBUTE_DATA data{};
    if (!GetFileAttributesExW(wide.c_str(), GetFileExInfoStandard, &data)) {
        return 0;
    }
    return (static_cast<unsigned long long>(data.nFileSizeHigh) << 32) | data.nFileSizeLow;
}

std::string DirOf(const char* path)
{
    std::string s = path ? path : "";
    const auto slash = s.find_last_of("\\/");
    if (slash == std::string::npos) {
        return ".";
    }
    return s.substr(0, slash);
}

std::string TextureKey(const ufbx_texture* tex, size_t index);

std::string FileNameOf(const char* path)
{
    std::string s = path ? path : "";
    const auto slash = s.find_last_of("\\/");
    if (slash == std::string::npos) {
        return s;
    }
    return s.substr(slash + 1);
}

bool IsRejectedTexturePath(const char* path)
{
    if (!path || !path[0]) {
        return true;
    }
    if (path[0] == '/' || path[0] == '\\') {
        return true;
    }
    return std::isalpha(static_cast<unsigned char>(path[0])) && path[1] == ':';
}

std::string NormalizeSlashes(const char* path)
{
    std::string name = path ? path : "";
    for (char& c : name) {
        if (c == '/') {
            c = '\\';
        }
    }
    return name;
}

bool FullPathUtf8(const std::string& path, std::string& out)
{
    const int need = MultiByteToWideChar(CP_UTF8, 0, path.c_str(), -1, nullptr, 0);
    if (need <= 1) {
        return false;
    }
    std::wstring wide(static_cast<size_t>(need), L'\0');
    if (MultiByteToWideChar(CP_UTF8, 0, path.c_str(), -1, wide.data(), need) <= 0) {
        return false;
    }
    wchar_t full[MAX_PATH];
    const DWORD n = GetFullPathNameW(wide.c_str(), MAX_PATH, full, nullptr);
    if (n == 0 || n >= MAX_PATH) {
        return false;
    }
    const int bytes = WideCharToMultiByte(CP_UTF8, 0, full, -1, nullptr, 0, nullptr, nullptr);
    if (bytes <= 1) {
        return false;
    }
    out.assign(static_cast<size_t>(bytes), '\0');
    WideCharToMultiByte(CP_UTF8, 0, full, -1, out.data(), bytes, nullptr, nullptr);
    if (!out.empty() && out.back() == '\0') {
        out.pop_back();
    }
    return true;
}

bool PathStaysUnder(const std::string& root, const std::string& path)
{
    std::string prefix = root;
    if (!prefix.empty() && prefix.back() != '\\') {
        prefix.push_back('\\');
    }
    if (path.size() < prefix.size()) {
        return false;
    }
    return _strnicmp(path.c_str(), prefix.c_str(), prefix.size()) == 0;
}

bool AcceptResolved(const std::string& modelDir, const std::string& fbmDir, const std::string& candidate, std::string& outPath)
{
    std::string full;
    std::string modelFull;
    std::string fbmFull;
    if (!FullPathUtf8(candidate, full) || !FullPathUtf8(modelDir, modelFull) || !FullPathUtf8(fbmDir, fbmFull)) {
        return false;
    }
    if (!PathStaysUnder(modelFull, full) && !PathStaysUnder(fbmFull, full)) {
        return false;
    }
    if (!FileExistsUtf8(full.c_str())) {
        return false;
    }
    outPath = full;
    return true;
}

bool TryTextureLeaf(const std::string& dir, const std::string& fbm, const std::string& leaf, std::string& outPath)
{
    if (leaf.empty() || leaf == "." || leaf == "..") {
        return false;
    }
    if (AcceptResolved(dir, fbm, dir + "\\" + leaf, outPath)) {
        return true;
    }
    if (AcceptResolved(dir, fbm, dir + "\\Textures\\" + leaf, outPath)) {
        return true;
    }
    return AcceptResolved(dir, fbm, fbm + "\\" + leaf, outPath);
}

bool ResolveTextureFile(const ufbx_texture* tex, const char* fbxPath, std::string& outPath)
{
    if (!tex) {
        return false;
    }
    const std::string dir = DirOf(fbxPath);
    std::string stem = fbxPath ? fbxPath : "";
    const auto dot = stem.find_last_of('.');
    if (dot != std::string::npos) {
        stem.resize(dot);
    }
    const std::string fbm = stem + ".fbm";
    const char* candidates[] = {
        tex->relative_filename.data,
        tex->filename.data,
        tex->video ? tex->video->relative_filename.data : nullptr,
        tex->video ? tex->video->filename.data : nullptr,
    };
    for (const char* rel : candidates) {
        if (!rel || !rel[0]) {
            continue;
        }
        // Absolute, drive, and UNC paths are never opened directly.
        // Still look up the bare filename beside the model, in Textures\,
        // or in the .fbm folder. AcceptResolved keeps every read contained.
        if (!IsRejectedTexturePath(rel)) {
            const std::string joined = dir + "\\" + NormalizeSlashes(rel);
            if (AcceptResolved(dir, fbm, joined, outPath)) {
                return true;
            }
        }
        if (TryTextureLeaf(dir, fbm, FileNameOf(rel), outPath)) {
            return true;
        }
    }
    return false;
}

bool DecodeTextureBytes(const void* bytes, size_t size, MeshTextureCpu& out)
{
    if (!bytes || size == 0) {
        return false;
    }
    const HRESULT com = CoInitializeEx(nullptr, COINIT_MULTITHREADED);
    Microsoft::WRL::ComPtr<IWICImagingFactory> factory;
    if (FAILED(CoCreateInstance(CLSID_WICImagingFactory, nullptr, CLSCTX_INPROC_SERVER, IID_PPV_ARGS(&factory)))) {
        if (com == S_OK) {
            CoUninitialize();
        }
        return false;
    }
    Microsoft::WRL::ComPtr<IWICStream> stream;
    Microsoft::WRL::ComPtr<IWICBitmapDecoder> decoder;
    Microsoft::WRL::ComPtr<IWICBitmapFrameDecode> frame;
    Microsoft::WRL::ComPtr<IWICFormatConverter> converter;
    bool ok = false;
    if (SUCCEEDED(factory->CreateStream(&stream))
        && SUCCEEDED(stream->InitializeFromMemory(
            const_cast<BYTE*>(static_cast<const BYTE*>(bytes)),
            static_cast<DWORD>(size)))
        && SUCCEEDED(factory->CreateDecoderFromStream(stream.Get(), nullptr, WICDecodeMetadataCacheOnLoad, &decoder))
        && SUCCEEDED(decoder->GetFrame(0, &frame))
        && SUCCEEDED(factory->CreateFormatConverter(&converter))
        && SUCCEEDED(converter->Initialize(
            frame.Get(),
            GUID_WICPixelFormat32bppRGBA,
            WICBitmapDitherTypeNone,
            nullptr,
            0.0,
            WICBitmapPaletteTypeCustom))) {
        UINT w = 0;
        UINT h = 0;
        if (SUCCEEDED(converter->GetSize(&w, &h)) && w > 0 && h > 0 && w <= 8192 && h <= 8192) {
            out.width = w;
            out.height = h;
            out.rgba.resize(static_cast<size_t>(w) * h * 4);
            ok = SUCCEEDED(converter->CopyPixels(nullptr, w * 4, static_cast<UINT>(out.rgba.size()), out.rgba.data()));
        }
    }
    if (com == S_OK) {
        CoUninitialize();
    }
    return ok;
}

bool DecodeTextureFile(const std::string& path, MeshTextureCpu& out)
{
    std::wstring wide;
    const int need = MultiByteToWideChar(CP_UTF8, 0, path.c_str(), -1, nullptr, 0);
    if (need <= 1) {
        return false;
    }
    wide.assign(static_cast<size_t>(need), L'\0');
    MultiByteToWideChar(CP_UTF8, 0, path.c_str(), -1, wide.data(), need);
    FILE* file = _wfopen(wide.c_str(), L"rb");
    if (!file) {
        return false;
    }
    if (fseek(file, 0, SEEK_END) != 0) {
        fclose(file);
        return false;
    }
    const long size = ftell(file);
    if (size <= 0 || static_cast<unsigned long long>(size) > kMaxTextureBytes) {
        fclose(file);
        return false;
    }
    rewind(file);
    std::vector<unsigned char> bytes(static_cast<size_t>(size));
    const size_t read = fread(bytes.data(), 1, bytes.size(), file);
    fclose(file);
    if (read != bytes.size()) {
        return false;
    }
    return DecodeTextureBytes(bytes.data(), bytes.size(), out);
}

const void* EmbeddedBytes(const ufbx_texture* tex, size_t& size)
{
    size = 0;
    if (!tex) {
        return nullptr;
    }
    if (tex->content.size > 0 && tex->content.data) {
        size = tex->content.size;
        return tex->content.data;
    }
    if (tex->video && tex->video->content.size > 0 && tex->video->content.data) {
        size = tex->video->content.size;
        return tex->video->content.data;
    }
    return nullptr;
}

const char* TexturePath(const ufbx_texture* tex)
{
    if (!tex) {
        return "";
    }
    if (tex->relative_filename.data && tex->relative_filename.data[0]) {
        return tex->relative_filename.data;
    }
    if (tex->filename.data && tex->filename.data[0]) {
        return tex->filename.data;
    }
    if (tex->video) {
        if (tex->video->relative_filename.data && tex->video->relative_filename.data[0]) {
            return tex->video->relative_filename.data;
        }
        if (tex->video->filename.data && tex->video->filename.data[0]) {
            return tex->video->filename.data;
        }
    }
    return "";
}

bool LoadTexture(const ufbx_texture* tex, const char* fbxPath, MeshTextureCpu& out, std::string& key)
{
    if (!tex) {
        return false;
    }
    size_t embedded = 0;
    if (const void* bytes = EmbeddedBytes(tex, embedded)) {
        key = "embedded";
        return DecodeTextureBytes(bytes, embedded, out);
    }
    std::string path;
    if (!ResolveTextureFile(tex, fbxPath, path)) {
        return false;
    }
    key = path;
    return DecodeTextureFile(path, out);
}

const ufbx_texture* FileTexture(const ufbx_texture* tex)
{
    if (!tex) {
        return nullptr;
    }
    if (tex->type == UFBX_TEXTURE_FILE) {
        return tex;
    }
    if (tex->file_textures.count > 0) {
        return tex->file_textures.data[0];
    }
    return tex;
}

bool PropLooksLike(const char* prop, const char* token)
{
    if (!prop || !token) {
        return false;
    }
    for (const char* p = prop; *p; ++p) {
        const char* a = p;
        const char* b = token;
        while (*a && *b) {
            const unsigned char ca = static_cast<unsigned char>(*a);
            const unsigned char cb = static_cast<unsigned char>(*b);
            if (std::tolower(ca) != std::tolower(cb)) {
                break;
            }
            ++a;
            ++b;
        }
        if (!*b) {
            return true;
        }
    }
    return false;
}

const ufbx_texture* TextureFromMaterialList(const ufbx_material* mat, const char* a, const char* b, const char* c)
{
    if (!mat) {
        return nullptr;
    }
    for (size_t i = 0; i < mat->textures.count; ++i) {
        const ufbx_material_texture& entry = mat->textures.data[i];
        const char* prop = entry.material_prop.data;
        if (PropLooksLike(prop, a) || (b && PropLooksLike(prop, b)) || (c && PropLooksLike(prop, c))) {
            return FileTexture(entry.texture);
        }
    }
    return nullptr;
}

const ufbx_texture* BaseColorTexture(const ufbx_material* mat)
{
    if (!mat) {
        return nullptr;
    }
    if (mat->pbr.base_color.texture) {
        return FileTexture(mat->pbr.base_color.texture);
    }
    if (mat->fbx.diffuse_color.texture) {
        return FileTexture(mat->fbx.diffuse_color.texture);
    }
    return TextureFromMaterialList(mat, "DiffuseColor", "BaseColor", "base_color");
}

const ufbx_texture* ChannelTexture(const ufbx_material* mat, int channel)
{
    if (!mat) {
        return nullptr;
    }
    switch (channel) {
    case PM3_CHANNEL_BASE_COLOR:
        return BaseColorTexture(mat);
    case PM3_CHANNEL_NORMAL:
        if (mat->pbr.normal_map.texture) {
            return FileTexture(mat->pbr.normal_map.texture);
        }
        if (mat->fbx.normal_map.texture) {
            return FileTexture(mat->fbx.normal_map.texture);
        }
        if (mat->fbx.bump.texture) {
            return FileTexture(mat->fbx.bump.texture);
        }
        return TextureFromMaterialList(mat, "NormalMap", "Bump", "normal");
    case PM3_CHANNEL_ROUGHNESS:
        return mat->pbr.roughness.texture ? FileTexture(mat->pbr.roughness.texture)
            : TextureFromMaterialList(mat, "Roughness", "roughness", nullptr);
    case PM3_CHANNEL_METALLIC:
        return mat->pbr.metalness.texture ? FileTexture(mat->pbr.metalness.texture)
            : TextureFromMaterialList(mat, "Metalness", "Metallic", nullptr);
    case PM3_CHANNEL_OCCLUSION:
        return mat->pbr.ambient_occlusion.texture ? FileTexture(mat->pbr.ambient_occlusion.texture)
            : TextureFromMaterialList(mat, "AmbientOcclusion", "Occlusion", nullptr);
    case PM3_CHANNEL_EMISSION:
        if (mat->pbr.emission_color.texture) {
            return FileTexture(mat->pbr.emission_color.texture);
        }
        if (mat->fbx.emission_color.texture) {
            return FileTexture(mat->fbx.emission_color.texture);
        }
        return TextureFromMaterialList(mat, "Emission", "Emissive", nullptr);
    case PM3_CHANNEL_OPACITY:
        if (mat->pbr.opacity.texture) {
            return FileTexture(mat->pbr.opacity.texture);
        }
        if (mat->fbx.transparency_color.texture) {
            return FileTexture(mat->fbx.transparency_color.texture);
        }
        return TextureFromMaterialList(mat, "Opacity", "Transparency", nullptr);
    default:
        return nullptr;
    }
}

std::string PackingOf(const char* path)
{
    std::string leaf = FileNameOf(path);
    for (char& c : leaf) {
        c = static_cast<char>(std::toupper(static_cast<unsigned char>(c)));
    }
    if (leaf.find("MRAO") != std::string::npos) {
        return "R metallic · G roughness · B occlusion";
    }
    if (leaf.find("RMA") != std::string::npos) {
        return "R roughness · G metallic · B occlusion";
    }
    if (leaf.find("ARM") != std::string::npos) {
        return "R occlusion · G roughness · B metallic";
    }
    if (leaf.find("ORM") != std::string::npos) {
        return "R occlusion · G roughness · B metallic";
    }
    if (leaf.find("PACKED") != std::string::npos) {
        return "Packed map · channel order unknown";
    }
    return "";
}

bool LooksPacked(const char* path)
{
    return !PackingOf(path).empty();
}

void CopyUtf8(char* dest, size_t cap, const std::string& value)
{
    if (!dest || cap == 0) {
        return;
    }
    std::snprintf(dest, cap, "%s", value.c_str());
}

int FindTextureIndex(const ufbx_scene* scene, const ufbx_texture* tex)
{
    if (!scene || !tex) {
        return -1;
    }
    for (size_t i = 0; i < scene->textures.count; ++i) {
        if (scene->textures.data[i] == tex) {
            return static_cast<int>(i);
        }
    }
    return -1;
}

int FindLoadedTexture(const MeshCpu& cpu, const std::string& key)
{
    if (key.empty()) {
        return -1;
    }
    for (size_t k = 0; k < cpu.textureKeys.size(); ++k) {
        if (cpu.textureKeys[k] == key) {
            return static_cast<int>(k);
        }
    }
    return -1;
}

bool MaterialReferenced(const ufbx_scene* scene, const ufbx_texture* tex)
{
    if (!scene || !tex) {
        return false;
    }
    for (size_t i = 0; i < scene->materials.count; ++i) {
        const ufbx_material* mat = scene->materials.data[i];
        if (!mat) {
            continue;
        }
        for (int channel = PM3_CHANNEL_BASE_COLOR; channel <= PM3_CHANNEL_OPACITY; ++channel) {
            if (ChannelTexture(mat, channel) == tex) {
                return true;
            }
        }
        for (size_t t = 0; t < mat->textures.count; ++t) {
            if (FileTexture(mat->textures.data[t].texture) == tex) {
                return true;
            }
        }
    }
    return false;
}

void NoteMissing(MeshCpu& cpu, const char* rel)
{
        const char* name = rel ? rel : "";
        const char* slash = std::strrchr(name, '\\');
        const char* slash2 = std::strrchr(name, '/');
        if (slash2 && (!slash || slash2 > slash)) {
            slash = slash2;
        }
        if (slash && slash[1]) {
            name = slash + 1;
        }
        const size_t used = std::strlen(cpu.info.missing_names);
        const size_t room = sizeof(cpu.info.missing_names) - used - 1;
        const size_t sep = used > 0 ? 2 : 0;
        if (room > sep) {
            if (used > 0) {
                std::memcpy(cpu.info.missing_names + used, ", ", 2);
            }
            size_t take = std::strlen(name);
            const size_t budget = room - sep;
            if (take > budget) {
                take = budget;
                while (take > 0 && (static_cast<unsigned char>(name[take]) & 0xC0) == 0x80) {
                    take--;
                }
            }
            std::memcpy(cpu.info.missing_names + used + sep, name, take);
            cpu.info.missing_names[used + sep + take] = 0;
        }
}

bool SeenName(const std::vector<std::string>& names, const std::string& name)
{
    for (const std::string& existing : names) {
        if (_stricmp(existing.c_str(), name.c_str()) == 0) {
            return true;
        }
    }
    return false;
}

void CountTextures(const ufbx_scene* scene, const char* fbxPath, MeshCpu& cpu)
{
    int missing = 0;
    int embedded = 0;
    std::vector<std::string> loadedNames;
    std::vector<std::string> failedNames;
    for (size_t i = 0; i < scene->textures.count; ++i) {
        const ufbx_texture* tex = scene->textures.data[i];
        if (!tex) {
            continue;
        }
        size_t embeddedSize = 0;
        if (EmbeddedBytes(tex, embeddedSize)) {
            embedded++;
            MeshTextureCpu decoded;
            std::string key;
            if (LoadTexture(tex, fbxPath, decoded, key)) {
                const std::string cacheKey = "embedded:" + std::to_string(i);
                bool seen = false;
                for (const std::string& existing : cpu.textureKeys) {
                    if (existing == cacheKey) {
                        seen = true;
                        break;
                    }
                }
                if (!seen) {
                    cpu.textureKeys.push_back(cacheKey);
                    cpu.textures.push_back(std::move(decoded));
                }
            } else {
                missing++;
                NoteMissing(cpu, "embedded texture");
            }
            continue;
        }
        const char* rel = TexturePath(tex);
        if (!rel || !rel[0]) {
            if (MaterialReferenced(scene, tex)) {
                missing++;
                NoteMissing(cpu, tex->name.data && tex->name.data[0] ? tex->name.data : "unnamed texture");
            }
            continue;
        }
        MeshTextureCpu decoded;
        std::string key;
        if (LoadTexture(tex, fbxPath, decoded, key)) {
            const std::string leaf = FileNameOf(key.c_str());
            if (!leaf.empty() && !SeenName(loadedNames, leaf)) {
                loadedNames.push_back(leaf);
            }
            bool seen = false;
            for (const std::string& existing : cpu.textureKeys) {
                if (existing == key) {
                    seen = true;
                    break;
                }
            }
            if (!seen) {
                cpu.textureKeys.push_back(key);
                cpu.textures.push_back(std::move(decoded));
            }
            continue;
        }
        const std::string leaf = FileNameOf(rel);
        if (!leaf.empty() && !SeenName(failedNames, leaf)) {
            failedNames.push_back(leaf);
        }
    }
    for (const std::string& leaf : failedNames) {
        if (SeenName(loadedNames, leaf)) {
            continue;
        }
        missing++;
        NoteMissing(cpu, leaf.c_str());
    }
    cpu.info.missing_textures = missing;
    cpu.info.embedded_textures = embedded;
    cpu.info.textures = static_cast<int>(scene->textures.count);
    cpu.info.materials = static_cast<int>(scene->materials.count);
    cpu.info.animations = static_cast<int>(scene->anim_stacks.count);
}

std::string TextureKey(const ufbx_texture* tex, size_t index)
{
    if (!tex) {
        return "";
    }
    size_t embedded = 0;
    if (EmbeddedBytes(tex, embedded)) {
        return "embedded:" + std::to_string(index);
    }
    return TexturePath(tex);
}

void ConvertMaterial(const ufbx_material* mat, MeshDraw& draw, const ufbx_scene* scene, const MeshCpu& cpu, const char* fbxPath, int materialIndex)
{
    draw.materialIndex = materialIndex;
    if (!mat) {
        return;
    }
    if (mat->pbr.base_color.has_value) {
        draw.baseColor[0] = static_cast<float>(mat->pbr.base_color.value_vec4.x);
        draw.baseColor[1] = static_cast<float>(mat->pbr.base_color.value_vec4.y);
        draw.baseColor[2] = static_cast<float>(mat->pbr.base_color.value_vec4.z);
    } else if (mat->fbx.diffuse_color.has_value) {
        draw.baseColor[0] = static_cast<float>(mat->fbx.diffuse_color.value_vec3.x);
        draw.baseColor[1] = static_cast<float>(mat->fbx.diffuse_color.value_vec3.y);
        draw.baseColor[2] = static_cast<float>(mat->fbx.diffuse_color.value_vec3.z);
    }
    if (mat->pbr.metalness.has_value) {
        draw.metallic = static_cast<float>(mat->pbr.metalness.value_real);
    }
    if (mat->pbr.roughness.has_value) {
        draw.roughness = static_cast<float>(mat->pbr.roughness.value_real);
    } else if (mat->fbx.specular_exponent.has_value) {
        const float exp = static_cast<float>(mat->fbx.specular_exponent.value_real);
        draw.roughness = std::sqrt(2.f / (exp + 2.f));
        if (mat->fbx.specular_color.has_value) {
            const float spec = static_cast<float>(
                (mat->fbx.specular_color.value_vec3.x
                 + mat->fbx.specular_color.value_vec3.y
                 + mat->fbx.specular_color.value_vec3.z) / 3.0);
            draw.metallic = spec > 0.5f ? 0.15f : 0.f;
        }
    }

    const ufbx_texture* tex = BaseColorTexture(mat);
    if (!tex || !scene) {
        return;
    }
    const int texIndex = FindTextureIndex(scene, tex);
    std::string key;
    size_t embedded = 0;
    if (EmbeddedBytes(tex, embedded)) {
        key = "embedded:" + std::to_string(texIndex >= 0 ? texIndex : 0);
    } else {
        ResolveTextureFile(tex, fbxPath, key);
    }
    const int loaded = FindLoadedTexture(cpu, key);
    if (loaded < 0) {
        return;
    }
    draw.textureIndex = loaded;
    draw.originalTextureIndex = loaded;
    // A connected texture replaces the material colour. Keep only
    // the factor, so an exporter's default grey does not tint it.
    float factor = 1.f;
    if (mat->pbr.base_color.texture && mat->pbr.base_factor.has_value) {
        factor = static_cast<float>(mat->pbr.base_factor.value_real);
    } else if (mat->fbx.diffuse_color.texture && mat->fbx.diffuse_factor.has_value) {
        factor = static_cast<float>(mat->fbx.diffuse_factor.value_real);
    }
    draw.baseColor[0] = factor;
    draw.baseColor[1] = factor;
    draw.baseColor[2] = factor;
}

float Determinant3(const ufbx_matrix& m)
{
    return static_cast<float>(
        m.m00 * (m.m11 * m.m22 - m.m12 * m.m21)
        - m.m01 * (m.m10 * m.m22 - m.m12 * m.m20)
        + m.m02 * (m.m10 * m.m21 - m.m11 * m.m20));
}

ufbx_vec3 TransformNormal(const ufbx_matrix& nmat, ufbx_vec3 n)
{
    ufbx_vec3 t = ufbx_transform_direction(&nmat, n);
    const float len = std::sqrt(static_cast<float>(t.x * t.x + t.y * t.y + t.z * t.z));
    if (len > 1e-8f) {
        t.x /= len;
        t.y /= len;
        t.z /= len;
    }
    return t;
}

void AppendFace(
    MeshCpu& cpu,
    ufbx_mesh* mesh,
    const ufbx_matrix& world,
    const ufbx_matrix& nmat,
    bool flip,
    ufbx_face face,
    std::vector<uint32_t>& tri,
    std::vector<MeshVertex>& corners,
    float bmin[3],
    float bmax[3])
{
    if (face.num_indices < 3) {
        return;
    }
    tri.resize(static_cast<size_t>(mesh->max_face_triangles) * 3);
    const uint32_t ntri = ufbx_triangulate_face(tri.data(), tri.size(), mesh, face);
    for (uint32_t t = 0; t < ntri; ++t) {
        uint32_t order[3] = {
            tri[t * 3 + 0],
            tri[t * 3 + 1],
            tri[t * 3 + 2]
        };
        if (flip) {
            std::swap(order[1], order[2]);
        }
        for (uint32_t ix : order) {
            const bool skinned = mesh->skin_deformers.count > 0 && mesh->skinned_position.exists;
            ufbx_vec3 p = skinned
                ? ufbx_get_vertex_vec3(&mesh->skinned_position, ix)
                : ufbx_get_vertex_vec3(&mesh->vertex_position, ix);
            if (!skinned || mesh->skinned_is_local) {
                p = ufbx_transform_position(&world, p);
            }
            ufbx_vec3 n{0, 1, 0};
            if (skinned && mesh->skinned_normal.exists) {
                n = ufbx_get_vertex_vec3(&mesh->skinned_normal, ix);
                if (mesh->skinned_is_local) {
                    n = TransformNormal(nmat, n);
                }
            } else if (mesh->vertex_normal.exists) {
                n = TransformNormal(nmat, ufbx_get_vertex_vec3(&mesh->vertex_normal, ix));
            }
            ufbx_vec2 uv{0, 0};
            if (mesh->vertex_uv.exists) {
                uv = ufbx_get_vertex_vec2(&mesh->vertex_uv, ix);
            }
            MeshVertex v{};
            v.px = static_cast<float>(p.x);
            v.py = static_cast<float>(p.y);
            v.pz = static_cast<float>(p.z);
            v.nx = static_cast<float>(n.x);
            v.ny = static_cast<float>(n.y);
            v.nz = static_cast<float>(n.z);
            v.u = static_cast<float>(uv.x);
            v.v = static_cast<float>(uv.y);
            corners.push_back(v);
            bmin[0] = std::min(bmin[0], v.px);
            bmin[1] = std::min(bmin[1], v.py);
            bmin[2] = std::min(bmin[2], v.pz);
            bmax[0] = std::max(bmax[0], v.px);
            bmax[1] = std::max(bmax[1], v.py);
            bmax[2] = std::max(bmax[2], v.pz);
        }
    }
}

void EmitIndexed(MeshCpu& cpu, std::vector<MeshVertex>& corners, const MeshDraw& material)
{
    if (corners.empty()) {
        return;
    }
    std::vector<uint32_t> generated(corners.size());
    ufbx_vertex_stream stream{};
    stream.data = corners.data();
    stream.vertex_count = corners.size();
    stream.vertex_size = sizeof(MeshVertex);
    ufbx_error err{};
    const size_t unique = ufbx_generate_indices(&stream, 1, generated.data(), generated.size(), nullptr, &err);
    if (err.type == UFBX_ERROR_OUT_OF_MEMORY
        || err.type == UFBX_ERROR_MEMORY_LIMIT
        || err.type == UFBX_ERROR_ALLOCATION_LIMIT) {
        cpu.info.load_status = PM3_TOO_LARGE;
        return;
    }
    if (unique == 0 || err.type != UFBX_ERROR_NONE && unique == 0) {
        // Fall back to the corner list when indexing fails.
        MeshDraw draw = material;
        draw.indexStart = static_cast<unsigned>(cpu.indices.size());
        for (const MeshVertex& v : corners) {
            cpu.indices.push_back(static_cast<unsigned>(cpu.vertices.size()));
            cpu.vertices.push_back(v);
        }
        draw.indexCount = static_cast<unsigned>(cpu.indices.size()) - draw.indexStart;
        cpu.draws.push_back(draw);
        return;
    }

    MeshDraw draw = material;
    draw.indexStart = static_cast<unsigned>(cpu.indices.size());
    const unsigned base = static_cast<unsigned>(cpu.vertices.size());
    for (size_t i = 0; i < unique; ++i) {
        cpu.vertices.push_back(corners[i]);
    }
    // generate_indices writes unique vertices into the stream prefix and indices for every corner.
    for (uint32_t idx : generated) {
        cpu.indices.push_back(base + idx);
    }
    draw.indexCount = static_cast<unsigned>(generated.size());
    cpu.draws.push_back(draw);
}

bool RetryWithoutAnimation(ufbx_error_type type)
{
    switch (type) {
    case UFBX_ERROR_UNKNOWN:
    case UFBX_ERROR_TRUNCATED_FILE:
    case UFBX_ERROR_UNRECOGNIZED_FILE_FORMAT:
    case UFBX_ERROR_INVALID_UTF8:
    case UFBX_ERROR_BAD_NURBS:
    case UFBX_ERROR_BAD_INDEX:
    case UFBX_ERROR_NODE_DEPTH_LIMIT:
    case UFBX_ERROR_THREADED_ASCII_PARSE:
    case UFBX_ERROR_UNSUPPORTED_VERSION:
        return true;
    default:
        return false;
    }
}

void Fail(MeshParsed& out, int status, const char* message)
{
    out.status = status;
    out.cpu.info.load_status = status;
    std::snprintf(out.error, sizeof(out.error), "%s", message ? message : "Couldn't open this model");
}

void AppendMeshName(std::string& names, const char* meshName)
{
    if (!meshName || !meshName[0]) {
        return;
    }
    if (names.empty()) {
        names = meshName;
        return;
    }
    if (names.find(meshName) != std::string::npos) {
        return;
    }
    names += ", ";
    names += meshName;
}

void MeshCollectSlots(const ufbx_scene* scene, const char* fbxPath, MeshCpu& cpu)
{
    cpu.slots.clear();
    if (!scene) {
        return;
    }

    std::vector<std::string> meshNames(scene->materials.count);
    std::vector<int> nameUses(scene->materials.count, 0);
    for (size_t ni = 0; ni < scene->nodes.count; ++ni) {
        ufbx_node* node = scene->nodes.data[ni];
        if (!node || !node->mesh) {
            continue;
        }
        const ufbx_material_list& mats = node->materials.count > 0 ? node->materials : node->mesh->materials;
        const char* meshName = node->mesh->name.data && node->mesh->name.data[0]
            ? node->mesh->name.data
            : (node->name.data ? node->name.data : "");
        for (size_t mi = 0; mi < mats.count; ++mi) {
            const ufbx_material* mat = mats.data[mi];
            if (!mat) {
                continue;
            }
            for (size_t si = 0; si < scene->materials.count; ++si) {
                if (scene->materials.data[si] == mat) {
                    AppendMeshName(meshNames[si], meshName);
                    nameUses[si] = 1;
                    break;
                }
            }
        }
    }

    std::unordered_map<std::string, int> materialNameCount;
    for (size_t si = 0; si < scene->materials.count; ++si) {
        if (!nameUses[si]) {
            continue;
        }
        const ufbx_material* mat = scene->materials.data[si];
        const char* name = mat && mat->name.data ? mat->name.data : "";
        materialNameCount[name]++;
    }

    for (size_t si = 0; si < scene->materials.count; ++si) {
        if (!nameUses[si]) {
            continue;
        }
        const ufbx_material* mat = scene->materials.data[si];
        if (!mat) {
            continue;
        }
        const std::string materialName = mat->name.data ? mat->name.data : "";
        bool anyChannel = false;
        for (int channel = PM3_CHANNEL_BASE_COLOR; channel <= PM3_CHANNEL_OPACITY; ++channel) {
            const ufbx_texture* tex = ChannelTexture(mat, channel);
            if (!tex && channel != PM3_CHANNEL_BASE_COLOR) {
                continue;
            }
            anyChannel = anyChannel || tex != nullptr || channel == PM3_CHANNEL_BASE_COLOR;
            MeshSlotCpu slot;
            slot.materialIndex = static_cast<int>(si);
            slot.channel = channel;
            slot.materialName = materialName;
            slot.meshNames = meshNames[si];
            slot.baseColor[0] = 0.72f;
            slot.baseColor[1] = 0.74f;
            slot.baseColor[2] = 0.78f;
            if (mat->pbr.base_color.has_value) {
                slot.baseColor[0] = static_cast<float>(mat->pbr.base_color.value_vec4.x);
                slot.baseColor[1] = static_cast<float>(mat->pbr.base_color.value_vec4.y);
                slot.baseColor[2] = static_cast<float>(mat->pbr.base_color.value_vec4.z);
            } else if (mat->fbx.diffuse_color.has_value) {
                slot.baseColor[0] = static_cast<float>(mat->fbx.diffuse_color.value_vec3.x);
                slot.baseColor[1] = static_cast<float>(mat->fbx.diffuse_color.value_vec3.y);
                slot.baseColor[2] = static_cast<float>(mat->fbx.diffuse_color.value_vec3.z);
            }
            const char* channelName = "baseColor";
            switch (channel) {
            case PM3_CHANNEL_NORMAL: channelName = "normal"; break;
            case PM3_CHANNEL_ROUGHNESS: channelName = "roughness"; break;
            case PM3_CHANNEL_METALLIC: channelName = "metallic"; break;
            case PM3_CHANNEL_OCCLUSION: channelName = "occlusion"; break;
            case PM3_CHANNEL_EMISSION: channelName = "emission"; break;
            case PM3_CHANNEL_OPACITY: channelName = "opacity"; break;
            default: break;
            }
            slot.slotKey = materialName + "|" + channelName;
            if (materialNameCount[materialName] > 1 && !slot.meshNames.empty()) {
                slot.slotKey += "|" + slot.meshNames;
            }
            if (tex) {
                const int texIndex = FindTextureIndex(scene, tex);
                size_t embedded = 0;
                if (EmbeddedBytes(tex, embedded)) {
                    slot.source = PM3_SOURCE_EMBEDDED;
                    slot.embeddedIndex = texIndex;
                    slot.originalPath = "embedded:" + std::to_string(texIndex >= 0 ? texIndex : 0);
                    const std::string key = slot.originalPath;
                    slot.textureIndex = FindLoadedTexture(cpu, key);
                    slot.resolved = slot.textureIndex >= 0 ? 1 : 0;
                    if (slot.resolved) {
                        slot.width = static_cast<int>(cpu.textures[static_cast<size_t>(slot.textureIndex)].width);
                        slot.height = static_cast<int>(cpu.textures[static_cast<size_t>(slot.textureIndex)].height);
                    }
                    const char* embeddedName = TexturePath(tex);
                    if (embeddedName && embeddedName[0]) {
                        slot.originalPath += " · ";
                        slot.originalPath += FileNameOf(embeddedName);
                    } else if (tex->name.data && tex->name.data[0]) {
                        slot.originalPath += " · ";
                        slot.originalPath += tex->name.data;
                    }
                } else {
                    slot.source = PM3_SOURCE_FILE;
                    slot.originalPath = TexturePath(tex);
                    std::string resolved;
                    if (ResolveTextureFile(tex, fbxPath, resolved)) {
                        slot.resolvedPath = resolved;
                        slot.textureIndex = FindLoadedTexture(cpu, resolved);
                        slot.resolved = slot.textureIndex >= 0 ? 1 : 0;
                        if (slot.resolved) {
                            slot.width = static_cast<int>(cpu.textures[static_cast<size_t>(slot.textureIndex)].width);
                            slot.height = static_cast<int>(cpu.textures[static_cast<size_t>(slot.textureIndex)].height);
                        }
                    }
                    slot.packing = PackingOf(slot.originalPath.c_str());
                }
                slot.originalTextureIndex = slot.textureIndex;
                slot.originalResolved = slot.resolved;
                slot.originalWidth = slot.width;
                slot.originalHeight = slot.height;
                slot.originalResolvedPath = slot.resolvedPath;
            } else {
                slot.source = PM3_SOURCE_NONE;
            }
            cpu.slots.push_back(std::move(slot));
        }
        (void)anyChannel;
    }
}

void MeshRecountMissingFromSlots(MeshCpu& cpu)
{
    int missing = 0;
    std::vector<std::string> names;
    cpu.info.missing_names[0] = 0;
    for (const MeshSlotCpu& slot : cpu.slots) {
        if (slot.source == PM3_SOURCE_NONE) {
            continue;
        }
        if (slot.resolved) {
            continue;
        }
        const std::string leaf = slot.source == PM3_SOURCE_EMBEDDED
            ? slot.originalPath
            : FileNameOf(slot.originalPath.c_str());
        if (leaf.empty() || SeenName(names, leaf)) {
            if (!leaf.empty()) {
                continue;
            }
        }
        if (!leaf.empty() && !SeenName(names, leaf)) {
            names.push_back(leaf);
        }
        missing++;
        NoteMissing(cpu, leaf.empty() ? slot.materialName.c_str() : leaf.c_str());
    }
    cpu.info.missing_textures = missing;
}

} // namespace

bool MeshDecodeTextureFile(const std::string& path, MeshTextureCpu& out)
{
    return DecodeTextureFile(path, out);
}

int MeshSlotCount(const MeshCpu& cpu)
{
    return static_cast<int>(cpu.slots.size());
}

bool MeshSlotGet(const MeshCpu& cpu, int index, pm3_material_slot* out)
{
    if (!out || index < 0 || static_cast<size_t>(index) >= cpu.slots.size()) {
        return false;
    }
    const MeshSlotCpu& slot = cpu.slots[static_cast<size_t>(index)];
    *out = {};
    out->material_index = slot.materialIndex;
    out->channel = slot.channel;
    out->source = slot.source;
    out->embedded_index = slot.embeddedIndex;
    out->resolved = slot.resolved;
    out->width = slot.width;
    out->height = slot.height;
    out->draw_bound = slot.channel == PM3_CHANNEL_BASE_COLOR ? 1 : 0;
    out->base_r = slot.baseColor[0];
    out->base_g = slot.baseColor[1];
    out->base_b = slot.baseColor[2];
    CopyUtf8(out->material_name, sizeof(out->material_name), slot.materialName);
    CopyUtf8(out->mesh_names, sizeof(out->mesh_names), slot.meshNames);
    CopyUtf8(out->slot_key, sizeof(out->slot_key), slot.slotKey);
    CopyUtf8(out->original_path, sizeof(out->original_path), slot.originalPath);
    CopyUtf8(out->resolved_path, sizeof(out->resolved_path), slot.resolvedPath);
    CopyUtf8(out->packing, sizeof(out->packing), slot.packing);
    return true;
}

int MeshSlotThumb(const MeshCpu& cpu, int index, unsigned char* rgba, int rgbaBytes, int* width, int* height)
{
    if (index < 0 || static_cast<size_t>(index) >= cpu.slots.size()) {
        return 0;
    }
    const MeshSlotCpu& slot = cpu.slots[static_cast<size_t>(index)];
    if (slot.textureIndex < 0 || static_cast<size_t>(slot.textureIndex) >= cpu.textures.size()) {
        return 0;
    }
    const MeshTextureCpu& src = cpu.textures[static_cast<size_t>(slot.textureIndex)];
    if (src.width == 0 || src.height == 0 || src.rgba.empty()) {
        return 0;
    }
    const unsigned maxEdge = 40;
    unsigned tw = src.width;
    unsigned th = src.height;
    if (tw > maxEdge || th > maxEdge) {
        if (tw >= th) {
            th = std::max(1u, th * maxEdge / tw);
            tw = maxEdge;
        } else {
            tw = std::max(1u, tw * maxEdge / th);
            th = maxEdge;
        }
    }
    const int need = static_cast<int>(tw * th * 4);
    if (width) {
        *width = static_cast<int>(tw);
    }
    if (height) {
        *height = static_cast<int>(th);
    }
    if (!rgba || rgbaBytes < need) {
        return need;
    }
    for (unsigned y = 0; y < th; ++y) {
        const unsigned sy = y * src.height / th;
        for (unsigned x = 0; x < tw; ++x) {
            const unsigned sx = x * src.width / tw;
            const size_t di = (static_cast<size_t>(y) * tw + x) * 4;
            const size_t si = (static_cast<size_t>(sy) * src.width + sx) * 4;
            rgba[di + 0] = src.rgba[si + 0];
            rgba[di + 1] = src.rgba[si + 1];
            rgba[di + 2] = src.rgba[si + 2];
            rgba[di + 3] = src.rgba[si + 3];
        }
    }
    return need;
}

bool SlotIsOriginal(const MeshSlotCpu& slot)
{
    return slot.textureIndex == slot.originalTextureIndex
        && slot.resolved == slot.originalResolved
        && slot.width == slot.originalWidth
        && slot.height == slot.originalHeight
        && slot.resolvedPath == slot.originalResolvedPath;
}

bool DrawIsOriginal(const MeshDraw& draw)
{
    return draw.textureIndex == draw.originalTextureIndex
        && draw.baseColor[0] == draw.originalBaseColor[0]
        && draw.baseColor[1] == draw.originalBaseColor[1]
        && draw.baseColor[2] == draw.originalBaseColor[2]
        && draw.baseColor[3] == draw.originalBaseColor[3];
}

bool MeshSetCpuSlotTexture(MeshCpu& cpu, int materialIndex, int channel, const char* utf8Path, bool* drawChanged)
{
    if (drawChanged) {
        *drawChanged = false;
    }
    if (materialIndex < 0 || !utf8Path || !utf8Path[0]) {
        return false;
    }
    MeshTextureCpu decoded;
    if (!DecodeTextureFile(utf8Path, decoded)) {
        return false;
    }
    const std::string key = utf8Path;
    int textureIndex = FindLoadedTexture(cpu, key);
    if (textureIndex < 0) {
        textureIndex = static_cast<int>(cpu.textures.size());
        cpu.textureKeys.push_back(key);
        cpu.textures.push_back(std::move(decoded));
    }
    bool found = false;
    for (MeshSlotCpu& slot : cpu.slots) {
        if (slot.materialIndex == materialIndex && slot.channel == channel) {
            slot.textureIndex = textureIndex;
            slot.resolved = 1;
            slot.resolvedPath = utf8Path;
            slot.width = static_cast<int>(cpu.textures[static_cast<size_t>(textureIndex)].width);
            slot.height = static_cast<int>(cpu.textures[static_cast<size_t>(textureIndex)].height);
            found = true;
        }
    }
    if (!found) {
        return false;
    }
    if (channel == PM3_CHANNEL_BASE_COLOR) {
        for (MeshDraw& draw : cpu.draws) {
            if (draw.materialIndex == materialIndex) {
                draw.textureIndex = textureIndex;
                draw.baseColor[0] = 1.f;
                draw.baseColor[1] = 1.f;
                draw.baseColor[2] = 1.f;
                if (drawChanged) {
                    *drawChanged = true;
                }
            }
        }
    }
    return true;
}

bool MeshClearCpuSlotTexture(MeshCpu& cpu, int materialIndex, int channel, bool* drawChanged)
{
    if (drawChanged) {
        *drawChanged = false;
    }
    if (materialIndex < 0) {
        return false;
    }
    bool found = false;
    for (MeshSlotCpu& slot : cpu.slots) {
        if (slot.materialIndex == materialIndex && slot.channel == channel) {
            found = true;
            if (SlotIsOriginal(slot)) {
                continue;
            }
            slot.textureIndex = slot.originalTextureIndex;
            slot.resolved = slot.originalResolved;
            slot.width = slot.originalWidth;
            slot.height = slot.originalHeight;
            slot.resolvedPath = slot.originalResolvedPath;
        }
    }
    if (!found) {
        return false;
    }
    if (channel == PM3_CHANNEL_BASE_COLOR) {
        for (MeshDraw& draw : cpu.draws) {
            if (draw.materialIndex == materialIndex && !DrawIsOriginal(draw)) {
                draw.textureIndex = draw.originalTextureIndex;
                draw.baseColor[0] = draw.originalBaseColor[0];
                draw.baseColor[1] = draw.originalBaseColor[1];
                draw.baseColor[2] = draw.originalBaseColor[2];
                draw.baseColor[3] = draw.originalBaseColor[3];
                if (drawChanged) {
                    *drawChanged = true;
                }
            }
        }
    }
    return true;
}

bool MeshSetSlotTexture(MeshHost* host, int materialIndex, int channel, const char* utf8Path)
{
    if (!host || materialIndex < 0) {
        return false;
    }
    if (!utf8Path || !utf8Path[0]) {
        return MeshClearSlotTexture(host, materialIndex, channel);
    }
    bool drawChanged = false;
    if (!MeshSetCpuSlotTexture(host->cpu, materialIndex, channel, utf8Path, &drawChanged)) {
        MeshSetError(host, "Couldn't read that texture");
        return false;
    }
    if (drawChanged) {
        host->gpuDirty = true;
    }
    MeshSetError(host, "");
    return true;
}

bool MeshClearSlotTexture(MeshHost* host, int materialIndex, int channel)
{
    if (!host || materialIndex < 0) {
        return false;
    }
    bool drawChanged = false;
    if (!MeshClearCpuSlotTexture(host->cpu, materialIndex, channel, &drawChanged)) {
        return false;
    }
    if (drawChanged) {
        host->gpuDirty = true;
    }
    MeshSetError(host, "");
    return true;
}

bool MeshSetParsedSlotTexture(MeshParsed* parsed, int materialIndex, int channel, const char* utf8Path)
{
    if (!parsed) {
        return false;
    }
    if (!utf8Path || !utf8Path[0]) {
        return MeshClearParsedSlotTexture(parsed, materialIndex, channel);
    }
    return MeshSetCpuSlotTexture(parsed->cpu, materialIndex, channel, utf8Path, nullptr);
}

bool MeshClearParsedSlotTexture(MeshParsed* parsed, int materialIndex, int channel)
{
    return parsed && MeshClearCpuSlotTexture(parsed->cpu, materialIndex, channel, nullptr);
}

bool MeshParseFbx(const char* utf8Path, MeshParsed& out)
{
    out = {};
    if (!utf8Path || !utf8Path[0]) {
        Fail(out, PM3_LOAD_FAILED, "FBX path missing");
        return false;
    }
    const unsigned long long bytes = FileSizeUtf8(utf8Path);
    if (bytes == 0) {
        Fail(out, PM3_LOAD_FAILED, "Couldn't open this model: file is empty");
        return false;
    }
    if (bytes > kMaxFileBytes) {
        Fail(out, PM3_TOO_LARGE, "Model too large to preview");
        return false;
    }

    ufbx_load_opts opts{};
    opts.target_axes = ufbx_axes_right_handed_y_up;
    opts.target_unit_meters = 1.0;
    opts.space_conversion = UFBX_SPACE_CONVERSION_MODIFY_GEOMETRY;
    opts.generate_missing_normals = true;
    opts.evaluate_skinning = true;
    opts.use_blender_pbr_material = true;
    opts.temp_allocator.memory_limit = kMemoryLimit;
    opts.result_allocator.memory_limit = kMemoryLimit;

    ufbx_error error{};
    struct SceneFree {
        void operator()(ufbx_scene* value) const
        {
            if (value) {
                ufbx_free_scene(value);
            }
        }
    };
    std::unique_ptr<ufbx_scene, SceneFree> scene(ufbx_load_file(utf8Path, &opts, &error));
    if (!scene && RetryWithoutAnimation(error.type)) {
        // Animation curves are not played in this preview. A parse or
        // animation failure is retried without those curves.
        ufbx_error retryError{};
        opts.ignore_animation = true;
        scene.reset(ufbx_load_file(utf8Path, &opts, &retryError));
        if (!scene) {
            error = retryError;
        }
    }
    if (!scene) {
        if (error.type == UFBX_ERROR_OUT_OF_MEMORY
            || error.type == UFBX_ERROR_MEMORY_LIMIT
            || error.type == UFBX_ERROR_ALLOCATION_LIMIT) {
            Fail(out, PM3_TOO_LARGE, "Model too large to preview");
            return false;
        }
        char detail[192];
        ufbx_format_error(detail, sizeof(detail), &error);
        char msg[256];
        std::snprintf(msg, sizeof(msg), "Couldn't open this model: %s", detail[0] ? detail : "FBX load failed");
        Fail(out, PM3_LOAD_FAILED, msg);
        return false;
    }

    MeshCpu& cpu = out.cpu;
    DescribeAxes(scene.get(), cpu.info.axis_units, sizeof(cpu.info.axis_units));
    CountTextures(scene.get(), utf8Path, cpu);

    float bmin[3] = {1e30f, 1e30f, 1e30f};
    float bmax[3] = {-1e30f, -1e30f, -1e30f};
    int meshCount = 0;
    int triangles = 0;
    std::vector<uint32_t> tri;

    long long estimated = 0;
    for (size_t ni = 0; ni < scene->nodes.count; ++ni) {
        ufbx_node* node = scene->nodes.data[ni];
        if (!node || !node->mesh) {
            continue;
        }
        const ufbx_mesh* mesh = node->mesh;
        if (mesh->num_triangles > 0) {
            estimated += static_cast<long long>(mesh->num_triangles);
        } else {
            for (size_t fi = 0; fi < mesh->faces.count; ++fi) {
                const uint32_t n = mesh->faces.data[fi].num_indices;
                if (n >= 3) {
                    estimated += static_cast<long long>(n - 2);
                }
            }
        }
        if (estimated > kMaxTriangles) {
            Fail(out, PM3_TOO_LARGE, "Model too large to preview");
            return false;
        }
    }

    for (size_t ni = 0; ni < scene->nodes.count; ++ni) {
        ufbx_node* node = scene->nodes.data[ni];
        if (!node || !node->mesh) {
            continue;
        }
        ufbx_mesh* mesh = node->mesh;
        meshCount++;
        const ufbx_matrix world = node->geometry_to_world;
        const ufbx_matrix nmat = ufbx_matrix_for_normals(&world);
        const bool flip = Determinant3(world) < 0.f;

        auto materialFor = [&](const ufbx_mesh_part* part, size_t partIndex) -> const ufbx_material* {
            const ufbx_material_list& mats = node->materials.count > 0 ? node->materials : mesh->materials;
            if (part && part->index < mats.count) {
                return mats.data[part->index];
            }
            if (partIndex < mats.count) {
                return mats.data[partIndex];
            }
            return mats.count > 0 ? mats.data[0] : nullptr;
        };

        auto materialIndexOf = [&](const ufbx_material* mat) -> int {
            if (!mat) {
                return -1;
            }
            for (size_t i = 0; i < scene->materials.count; ++i) {
                if (scene->materials.data[i] == mat) {
                    return static_cast<int>(i);
                }
            }
            return -1;
        };

        auto emitPart = [&](const ufbx_mesh_part* part, const ufbx_material* mat) {
            std::vector<MeshVertex> corners;
            MeshDraw material;
            ConvertMaterial(mat, material, scene.get(), cpu, utf8Path, materialIndexOf(mat));
            material.originalBaseColor[0] = material.baseColor[0];
            material.originalBaseColor[1] = material.baseColor[1];
            material.originalBaseColor[2] = material.baseColor[2];
            material.originalBaseColor[3] = material.baseColor[3];
            if (part) {
                for (size_t fi = 0; fi < part->face_indices.count; ++fi) {
                    const uint32_t faceIndex = part->face_indices.data[fi];
                    if (faceIndex >= mesh->faces.count) {
                        continue;
                    }
                    AppendFace(cpu, mesh, world, nmat, flip, mesh->faces.data[faceIndex], tri, corners, bmin, bmax);
                }
            } else {
                for (size_t fi = 0; fi < mesh->faces.count; ++fi) {
                    AppendFace(cpu, mesh, world, nmat, flip, mesh->faces.data[fi], tri, corners, bmin, bmax);
                }
            }
            triangles += static_cast<int>(corners.size() / 3);
            EmitIndexed(cpu, corners, material);
        };

        if (mesh->material_parts.count > 0) {
            for (size_t pi = 0; pi < mesh->material_parts.count; ++pi) {
                const ufbx_mesh_part& part = mesh->material_parts.data[pi];
                emitPart(&part, materialFor(&part, pi));
            }
        } else {
            emitPart(nullptr, materialFor(nullptr, 0));
        }
    }

    MeshCollectSlots(scene.get(), utf8Path, cpu);
    MeshRecountMissingFromSlots(cpu);

    scene.reset();

    if (cpu.info.load_status == PM3_TOO_LARGE) {
        Fail(out, PM3_TOO_LARGE, "Model too large to preview");
        return false;
    }

    if (triangles > kMaxTriangles) {
        Fail(out, PM3_TOO_LARGE, "Model too large to preview");
        return false;
    }
    if (cpu.vertices.empty()) {
        Fail(out, PM3_LOAD_FAILED, "This model has no mesh to preview");
        return false;
    }

    const float cx = 0.5f * (bmin[0] + bmax[0]);
    const float cz = 0.5f * (bmin[2] + bmax[2]);
    const float dy = bmin[1];
    bmin[0] -= cx; bmax[0] -= cx;
    bmin[2] -= cz; bmax[2] -= cz;
    bmin[1] -= dy; bmax[1] -= dy;
    for (MeshVertex& v : cpu.vertices) {
        v.px -= cx;
        v.py -= dy;
        v.pz -= cz;
    }

    cpu.info.triangles = static_cast<int>(cpu.indices.size() / 3);
    cpu.info.vertices = static_cast<int>(cpu.vertices.size());
    cpu.info.meshes = meshCount;
    cpu.info.large = triangles > kLargeTriangles ? 1 : 0;
    cpu.info.bounds_min[0] = bmin[0];
    cpu.info.bounds_min[1] = bmin[1];
    cpu.info.bounds_min[2] = bmin[2];
    cpu.info.bounds_max[0] = bmax[0];
    cpu.info.bounds_max[1] = bmax[1];
    cpu.info.bounds_max[2] = bmax[2];
    if (!cpu.draws.empty()) {
        cpu.info.base_color[0] = cpu.draws[0].baseColor[0];
        cpu.info.base_color[1] = cpu.draws[0].baseColor[1];
        cpu.info.base_color[2] = cpu.draws[0].baseColor[2];
    }
    cpu.info.load_status = PM3_OK;
    out.status = PM3_OK;
    return true;
}

bool MeshLoadFbx(MeshHost* host, const char* utf8Path)
{
    if (!host) {
        return false;
    }
    MeshParsed parsed;
    if (!MeshParseFbx(utf8Path, parsed)) {
        MeshSetError(host, parsed.error);
        host->cpu.info.load_status = parsed.status;
        return false;
    }
    host->cpu = std::move(parsed.cpu);
    host->gpuDirty = true;
    MeshSetError(host, "");
    return true;
}
