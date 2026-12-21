# Third-party (palace_mesh3d → palace_gpu.dll)

Mesh3d object files link into the shared **`palace_gpu.dll`** built from `Native/gpu`. Third-party licenses below ship with the app via the Smooth/Diligent package paths in `Palace.csproj`.

## Diligent Core

- Tag: v2.5.6
- License: Apache-2.0
- FetchContent pin: `Native/cmake/PalaceDiligent.cmake` (same runtime as Smooth still presenter). License text ships at `ThirdParty/DiligentCore/LICENSE` (from `Native/smooth/win-x64/`).

## ufbx

- Version: 0.21.3
- License: MIT (dual MIT / public domain; Palace uses MIT)
- Files: `third_party/ufbx/`