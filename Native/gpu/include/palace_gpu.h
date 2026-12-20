#pragma once

#ifdef __cplusplus
extern "C" {
#endif

#ifdef PALACE_GPU_EXPORTS
#  define PSG_API __declspec(dllexport)
#else
#  define PSG_API __declspec(dllimport)
#endif

enum psg_status {
    PSG_OK = 0,
    PSG_FAILED = 1,
    PSG_BAD_ARGUMENT = 2,
    PSG_DEVICE_LOST = 3
};

enum psg_backend {
    PSG_BACKEND_AUTO = 0,
    PSG_BACKEND_D3D12 = 1,
    PSG_BACKEND_D3D11 = 2
};

/* Creates the process-wide Diligent/D3D runtime on first success. Later calls
 * reuse that runtime and ignore a conflicting backend preference. A lost
 * runtime is detached so the next ensure creates a fresh generation while
 * stale holders release the old one on their own schedule. D3D12 recovery
 * opens an independent device when the lost singleton is still held. */
PSG_API int psg_ensure(int backend);
PSG_API void psg_release(void);
PSG_API int psg_backend(void);
PSG_API int psg_device_lost(void);
PSG_API int psg_ref_count(void);
/* Marks the current runtime lost and detaches it. Release CI stubs
 * psv_debug_remove_device, so recovery tests use this when RemoveDevice is unavailable. */
PSG_API void psg_mark_lost(void);
/* Stable identity of the live D3D device, or 0 when none is live. */
PSG_API unsigned long long psg_device_cookie(void);
/* AddRef'd ID3D11Device for CompositionGraphicsDevice. D3D12 runtimes return
 * an 11-on-12 device created on demand. Caller releases the pointer. */
PSG_API int psg_d3d11_device(void** out_device);

#ifdef __cplusplus
}
#endif
