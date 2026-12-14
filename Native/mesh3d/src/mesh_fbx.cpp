#include "mesh_internal.hpp"

#include "ufbx.h"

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

void CountTextures(const ufbx_scene* scene, const char* fbxPath, MeshCpu& cpu)
{
    const std::string dir = DirOf(fbxPath);
    int missing = 0;
    int embedded = 0;
    for (size_t i = 0; i < scene->textures.count; ++i) {
        const ufbx_texture* tex = scene->textures.data[i];
        if (!tex) {
            continue;
        }
        if (tex->content.size > 0) {
            embedded++;
            continue;
        }
        const char* rel = tex->filename.data;
        if (!rel || !rel[0]) {
            rel = tex->relative_filename.data;
        }
        if (!rel || !rel[0]) {
            continue;
        }
        if (FileExistsUtf8(rel)) {
            continue;
        }
        std::string beside = dir + "\\" + rel;
        if (FileExistsUtf8(beside.c_str())) {
            continue;
        }
        std::string stem = fbxPath ? fbxPath : "";
        const auto dot = stem.find_last_of('.');
        if (dot != std::string::npos) {
            stem.resize(dot);
        }
        std::string inFbm = stem + ".fbm\\" + rel;
        if (FileExistsUtf8(inFbm.c_str())) {
            continue;
        }
        missing++;
        const char* name = rel;
        const char* slash = std::strrchr(rel, '\\');
        const char* slash2 = std::strrchr(rel, '/');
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
    cpu.info.missing_textures = missing;
    cpu.info.embedded_textures = embedded;
    cpu.info.textures = static_cast<int>(scene->textures.count);
    cpu.info.materials = static_cast<int>(scene->materials.count);
    cpu.info.animations = static_cast<int>(scene->anim_stacks.count);
}

void ConvertMaterial(const ufbx_material* mat, MeshDraw& draw)
{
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
            ufbx_vec3 p = ufbx_get_vertex_vec3(&mesh->vertex_position, ix);
            p = ufbx_transform_position(&world, p);
            ufbx_vec3 n{0, 1, 0};
            if (mesh->vertex_normal.exists) {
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

void Fail(MeshParsed& out, int status, const char* message)
{
    out.status = status;
    out.cpu.info.load_status = status;
    std::snprintf(out.error, sizeof(out.error), "%s", message ? message : "Couldn't open this model");
}

} // namespace

bool MeshParseFbx(const char* utf8Path, MeshParsed& out)
{
    out = {};
    if (!utf8Path || !utf8Path[0]) {
        Fail(out, PM3_LOAD_FAILED, "FBX path missing");
        return false;
    }
    const unsigned long long bytes = FileSizeUtf8(utf8Path);
    if (bytes > kMaxFileBytes) {
        Fail(out, PM3_TOO_LARGE, "Model too large to preview");
        return false;
    }

    ufbx_load_opts opts{};
    opts.target_axes = ufbx_axes_right_handed_y_up;
    opts.target_unit_meters = 1.0;
    opts.space_conversion = UFBX_SPACE_CONVERSION_MODIFY_GEOMETRY;
    opts.generate_missing_normals = true;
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
    if (!scene) {
        if (error.type == UFBX_ERROR_OUT_OF_MEMORY
            || error.type == UFBX_ERROR_MEMORY_LIMIT
            || error.type == UFBX_ERROR_ALLOCATION_LIMIT) {
            Fail(out, PM3_TOO_LARGE, "Model too large to preview");
            return false;
        }
        char msg[256];
        std::snprintf(msg, sizeof(msg), "Couldn't open this model: %s", error.description.data ? error.description.data : "FBX load failed");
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

        auto emitPart = [&](const ufbx_mesh_part* part, const ufbx_material* mat) {
            std::vector<MeshVertex> corners;
            MeshDraw material;
            ConvertMaterial(mat, material);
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
                const ufbx_material* mat = nullptr;
                if (part.index < mesh->materials.count) {
                    mat = mesh->materials.data[part.index];
                } else if (pi < mesh->materials.count) {
                    mat = mesh->materials.data[pi];
                }
                emitPart(&part, mat);
            }
        } else {
            emitPart(nullptr, mesh->materials.count > 0 ? mesh->materials.data[0] : nullptr);
        }
    }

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
        Fail(out, PM3_LOAD_FAILED, "Couldn't open this model");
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
