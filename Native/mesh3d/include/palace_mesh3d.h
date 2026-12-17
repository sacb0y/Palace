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

#ifdef __cplusplus
}
#endif
