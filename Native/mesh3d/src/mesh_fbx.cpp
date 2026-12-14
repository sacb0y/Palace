#include "mesh_internal.hpp"

#include "ufbx.h"

#include <cmath>
#include <cstdio>
#include <cstring>
#include <string>

namespace {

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

    std::snprintf(
        out,
        cap,
        "%s · %s (up %s)",
        up,
        unit,
        AxisName(scene->settings.axes.up));
}

bool FileExistsUtf8(const char* path)
{
    if (!path || !path[0]) {
        return false;
    }
    const DWORD attr = GetFileAttributesA(path);
    return attr != INVALID_FILE_ATTRIBUTES && (attr & FILE_ATTRIBUTE_DIRECTORY) == 0;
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
        std::string fbm = dir + "\\" ;
        // External textures often sit in a sibling .fbm folder.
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
    }
    cpu.info.missing_textures = missing;
    cpu.info.embedded_textures = embedded;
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

ufbx_vec3 TransformPoint(const ufbx_matrix& m, ufbx_vec3 p)
{
    return ufbx_transform_position(&m, p);
}

ufbx_vec3 TransformNormal(const ufbx_matrix& m, ufbx_vec3 n)
{
    ufbx_vec3 t = ufbx_transform_direction(&m, n);
    const float len = std::sqrt(static_cast<float>(t.x * t.x + t.y * t.y + t.z * t.z));
    if (len > 1e-8f) {
        t.x /= len;
        t.y /= len;
        t.z /= len;
    }
    return t;
}

} // namespace

bool MeshLoadFbx(MeshHost* host, const char* utf8Path)
{
    if (!host || !utf8Path || !utf8Path[0]) {
        MeshSetError(host, "FBX path missing");
        return false;
    }

    ufbx_load_opts opts{};
    opts.target_axes = ufbx_axes_right_handed_y_up;
    opts.target_unit_meters = 1.0;
    opts.space_conversion = UFBX_SPACE_CONVERSION_MODIFY_GEOMETRY;
    opts.generate_missing_normals = true;

    ufbx_error error{};
    ufbx_scene* scene = ufbx_load_file(utf8Path, &opts, &error);
    if (!scene) {
        char msg[256];
        std::snprintf(msg, sizeof(msg), "Couldn't open this model: %s", error.description.data ? error.description.data : "FBX load failed");
        MeshSetError(host, msg);
        return false;
    }

    MeshCpu cpu;
    DescribeAxes(scene, cpu.info.axis_units, sizeof(cpu.info.axis_units));
    CountTextures(scene, utf8Path, cpu);

    float bmin[3] = {1e30f, 1e30f, 1e30f};
    float bmax[3] = {-1e30f, -1e30f, -1e30f};
    int meshCount = 0;

    std::vector<uint32_t> tri;
    for (size_t ni = 0; ni < scene->nodes.count; ++ni) {
        ufbx_node* node = scene->nodes.data[ni];
        if (!node || !node->mesh) {
            continue;
        }
        ufbx_mesh* mesh = node->mesh;
        meshCount++;
        const ufbx_matrix world = node->geometry_to_world;

        for (size_t fi = 0; fi < mesh->faces.count; ++fi) {
            const ufbx_face face = mesh->faces.data[fi];
            if (face.num_indices < 3) {
                continue;
            }
            tri.resize(mesh->max_face_triangles * 3);
            const uint32_t ntri = ufbx_triangulate_face(tri.data(), tri.size(), mesh, face);
            const ufbx_material* mat = nullptr;
            if (mesh->face_material.count > fi && mesh->materials.count > 0) {
                const uint32_t mi = mesh->face_material.data[fi];
                if (mi < mesh->materials.count) {
                    mat = mesh->materials.data[mi];
                }
            }

            MeshDraw draw;
            draw.indexStart = static_cast<unsigned>(cpu.indices.size());
            ConvertMaterial(mat, draw);

            for (uint32_t t = 0; t < ntri; ++t) {
                for (int k = 0; k < 3; ++k) {
                    const uint32_t ix = tri[t * 3 + static_cast<uint32_t>(k)];
                    ufbx_vec3 p = ufbx_get_vertex_vec3(&mesh->vertex_position, ix);
                    p = TransformPoint(world, p);
                    ufbx_vec3 n{0, 1, 0};
                    if (mesh->vertex_normal.exists) {
                        n = TransformNormal(world, ufbx_get_vertex_vec3(&mesh->vertex_normal, ix));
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
                    cpu.indices.push_back(static_cast<unsigned>(cpu.vertices.size()));
                    cpu.vertices.push_back(v);
                    bmin[0] = std::min(bmin[0], v.px);
                    bmin[1] = std::min(bmin[1], v.py);
                    bmin[2] = std::min(bmin[2], v.pz);
                    bmax[0] = std::max(bmax[0], v.px);
                    bmax[1] = std::max(bmax[1], v.py);
                    bmax[2] = std::max(bmax[2], v.pz);
                }
            }
            draw.indexCount = static_cast<unsigned>(cpu.indices.size()) - draw.indexStart;
            if (draw.indexCount > 0) {
                cpu.draws.push_back(draw);
            }
        }
    }

    ufbx_free_scene(scene);

    if (cpu.vertices.empty()) {
        MeshSetError(host, "Couldn't open this model");
        return false;
    }

    // Ground the bind-pose bounds (min Y = 0) and centre X/Z.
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
    cpu.info.bounds_min[0] = bmin[0];
    cpu.info.bounds_min[1] = bmin[1];
    cpu.info.bounds_min[2] = bmin[2];
    cpu.info.bounds_max[0] = bmax[0];
    cpu.info.bounds_max[1] = bmax[1];
    cpu.info.bounds_max[2] = bmax[2];

    host->cpu = std::move(cpu);
    host->gpuDirty = true;
    MeshSetError(host, "");
    return true;
}
