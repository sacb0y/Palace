#pragma once

#ifdef __cplusplus
extern "C" {
#endif

#ifdef PALACE_MESH3D_EXPORTS
#  define PM3_API __declspec(dllexport)
#else
#  define PM3_API __declspec(dllimport)
#endif

enum pm3_status {
    PM3_OK = 0,
    PM3_FAILED = 1,
    PM3_MISSING_DILIGENT = 2,
    PM3_BAD_ARGUMENT = 3,
    PM3_NOT_ATTACHED = 4,
    PM3_DEVICE_LOST = 5,
    PM3_LOAD_FAILED = 6,
    PM3_TOO_LARGE = 7
};

enum pm3_backend {
    PM3_BACKEND_AUTO = 0,
    PM3_BACKEND_D3D12 = 1,
    PM3_BACKEND_D3D11 = 2
};

enum pm3_shading {
    PM3_SHADE_LIT = 0,
    PM3_SHADE_BASE = 1,
    PM3_SHADE_TOON = 2
};

enum pm3_background {
    PM3_BG_THEME = 0,
    PM3_BG_NEUTRAL = 1,
    PM3_BG_DARK = 2,
    PM3_BG_LIGHT = 3,
    PM3_BG_CHECKER = 4
};

enum pm3_slot_channel {
    PM3_CHANNEL_BASE_COLOR = 0,
    PM3_CHANNEL_NORMAL = 1,
    PM3_CHANNEL_ROUGHNESS = 2,
    PM3_CHANNEL_METALLIC = 3,
    PM3_CHANNEL_OCCLUSION = 4,
    PM3_CHANNEL_EMISSION = 5,
    PM3_CHANNEL_OPACITY = 6,
    PM3_CHANNEL_PACKED = 7
};

enum pm3_slot_source {
    PM3_SOURCE_NONE = 0,
    PM3_SOURCE_FILE = 1,
    PM3_SOURCE_EMBEDDED = 2
};

typedef struct pm3_camera {
    float view_proj[16];
    float eye[3];
    float pad;
} pm3_camera;

typedef struct pm3_mesh_info {
    int triangles;
    int vertices;
    int meshes;
    int missing_textures;
    int embedded_textures;
    float bounds_min[3];
    float bounds_max[3];
    char axis_units[64];
    int large;
    int load_status;
    int materials;
    int textures;
    int animations;
    char missing_names[256];
    float base_color[3];
} pm3_mesh_info;

/* One material channel on a parsed or attached mesh. Strings are UTF-8.
 * slot_key is stable for a given file: material name, channel, and mesh
 * name when the material name repeats. Only BASE_COLOR is drawn today. */
#pragma pack(push, 4)
typedef struct pm3_material_slot {
    int material_index;
    int channel;
    int source;
    int embedded_index;
    int resolved;
    int width;
    int height;
    int draw_bound;
    float base_r;
    float base_g;
    float base_b;
    char material_name[128];
    char mesh_names[256];
    char slot_key[160];
    char original_path[260];
    char resolved_path[512];
    char packing[64];
} pm3_material_slot;
#pragma pack(pop)

/*
 * Swapchain ownership: pm3_create_composition_swapchain returns an AddRef'd
 * IDXGISwapChain. The caller owns that reference. After the panel unbinds,
 * the caller releases it once. pm3_destroy releases the presenter's own
 * reference. The caller must not release the presenter's reference.
 */

PM3_API const char* pm3_version(void);
/* Returns null when device or pipeline creation fails. */
PM3_API void* pm3_create(int backend);
PM3_API int pm3_is_ready(void* host);
PM3_API int pm3_is_healthy(void* host);
PM3_API void pm3_destroy(void* host);
PM3_API int pm3_create_composition_swapchain(void* host, unsigned width, unsigned height, void** out_dxgi_swapchain);
PM3_API int pm3_resize(void* host, unsigned width, unsigned height);
/* Parse on a worker thread. Returns a parsed mesh, or null on failure. */
PM3_API void* pm3_parse_fbx(const char* utf8_path, pm3_mesh_info* out_info, char* error, int error_bytes);
PM3_API void pm3_free_parsed(void* parsed);
/* Attach a parsed mesh to a ready host. */
PM3_API int pm3_attach_mesh(void* host, void* parsed);
PM3_API int pm3_load_fbx(void* host, const char* utf8_path);
PM3_API int pm3_set_camera(void* host, const pm3_camera* camera);
PM3_API int pm3_set_view(void* host, int shading, int wireframe, int background, int light_theme);
PM3_API int pm3_set_gradient(void* host, float top_r, float top_g, float top_b, float bottom_r, float bottom_g, float bottom_b);
PM3_API int pm3_render(void* host);
PM3_API int pm3_mesh_info_get(void* host, pm3_mesh_info* out);
PM3_API int pm3_last_error(void* host, char* buffer, int buffer_bytes);
PM3_API int pm3_bounds(void* host, float* min_xyz, float* max_xyz);
/* Closest triangle hit along a world ray. Returns PM3_OK on hit. */
PM3_API int pm3_raycast(void* host, const float* origin_xyz, const float* dir_xyz, float* hit_xyz, float* out_t);
PM3_API int pm3_parsed_raycast(void* parsed, const float* origin_xyz, const float* dir_xyz, float* hit_xyz, float* out_t);

/* Slot listing. Parsed meshes work without a GPU host. Host listing is
 * valid after pm3_attach_mesh / pm3_load_fbx. */
PM3_API int pm3_parsed_slot_count(void* parsed);
PM3_API int pm3_parsed_slot_get(void* parsed, int index, pm3_material_slot* out);
PM3_API int pm3_host_slot_count(void* host);
PM3_API int pm3_host_slot_get(void* host, int index, pm3_material_slot* out);
/* Copy a downscaled RGBA thumb for a slot (max 40 px on the long edge).
 * Returns the required byte count when rgba is null. Embedded textures stay
 * in memory; nothing is written beside the model. */
PM3_API int pm3_parsed_slot_thumb(void* parsed, int index, unsigned char* rgba, int rgba_bytes, int* width, int* height);
PM3_API int pm3_host_slot_thumb(void* host, int index, unsigned char* rgba, int rgba_bytes, int* width, int* height);
/* Swap the drawn texture for one material channel. Empty utf8_path restores
 * the file or embedded texture. Only BASE_COLOR is drawn; other channels
 * store the assignment on the CPU mesh for later. */
PM3_API int pm3_set_slot_texture(void* host, int material_index, int channel, const char* utf8_path);
PM3_API int pm3_clear_slot_texture(void* host, int material_index, int channel);
/* Same CPU swap on a parsed mesh, for tests that have no GPU host. */
PM3_API int pm3_parsed_set_slot_texture(void* parsed, int material_index, int channel, const char* utf8_path);
PM3_API int pm3_parsed_clear_slot_texture(void* parsed, int material_index, int channel);

#ifdef __cplusplus
}
#endif
