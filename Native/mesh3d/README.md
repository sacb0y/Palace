# palace_mesh3d

Diligent mesh presenter for the GalleryWindow 3D viewer. Draws into the shared Smooth `SwapChainPanel` host.

- D3D12 preferred, D3D11 fallback
- FBX via vendored ufbx 0.21.3 (MIT)
- DiligentCore v2.5.6 (Apache-2.0), same pin as `palace_smooth`

## Build (Windows x64)

```powershell
cmake -S Native/mesh3d -B Native/mesh3d/build -A x64 -DCMAKE_BUILD_TYPE=Release
cmake --build Native/mesh3d/build --config Release --target palace_mesh3d
```

Linux cannot build this DLL. CI builds it on Windows.
