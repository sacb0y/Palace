# palace_mesh3d (sources in palace_gpu.dll)

Diligent mesh presenter for the GalleryWindow 3D viewer and inline Library viewer overlay. Draws into the shared Smooth `SwapChainPanel` host via **MeshGpuSlot** on the same `palace_gpu.dll` runtime as still Smooth and GPU mosaic.

- D3D12 preferred, D3D11 fallback
- FBX via vendored ufbx 0.21.3 (MIT)
- DiligentCore v2.5.6 (Apache-2.0), shared pin in `Native/cmake/PalaceDiligent.cmake`

Sources under `Native/mesh3d/` compile into **`palace_gpu.dll`** from `Native/gpu` — there is no separate `palace_mesh3d.dll` in CI or MSIX.

## Build (Windows x64)

```powershell
cmake -S Native/gpu -B Native/gpu/build -A x64
cmake --build Native/gpu/build --config Release --target palace_gpu
Copy-Item Native\gpu\build\Release\palace_gpu.dll Native\gpu\win-x64\ -Force
```

Linux cannot build this DLL. CI builds it on Windows before package.

## WinUI surfaces (0.3.143+)

- **Gallery window** — full 3D viewer (`GalleryWindow` + `SmoothMeshSurface`).
- **Library overlay** — same `SmoothMeshSurface` inline in the main viewer overlay; one 3D slot (inline or window, not both). Pop-out uses camera hand-off when the same model path was open inline.
- **Navigation** — Settings → Viewer → 3D viewer → Navigation (Blender vs Classic touchpad); pointer orbit/pan on mouse, touch, and pen; precision touchpad via wheel deltas. See `Helpers/MeshNavigationSettings.cs` and WWAS-20 spec.