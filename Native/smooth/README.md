# palace_smooth (Smooth Viewer V0–V2)

Native Diligent presenter for WinUI `SwapChainPanel`:

- D3D12 preferred, D3D11 fallback
- RGBA16F scRGB composition swap chain (**panel-sized** — zoom is a transform; no 8192 DIP cap)
- Max frame latency 1 + waitable object
- Clear + HDR scRGB test pattern (V0); V1 tile pool + mip CS; **V2 SmoothImage viewport**
- Real frame-time stats (`psv_last_frame_stats`)

## V1 tiles

- `Texture2DArray` RGBA16F Working (BT.2020 linear, 1.0 = 203 nits, premultiplied)
- Slot 512², **Border=2** (508 content) — Catmull-Rom gutter
- `SmoothMipDownsampleCS` (`shaders/SmoothMipDownsample.hlsl`): box filter, AntiRing ON, `SMOOTH_SRGB8=0`
- Scratch 512² then `CopyTexture` into array slot (never same SRV+UAV)
- Coarse levels ≤2048 pinned in LRU (C#)
- `ToneMap.hlsl` included from `Palace.Imaging/Shaders` (no copy); `linear`→`v` patch applied in-repo

## V2 viewport

- `SmoothImageVS` / `SmoothImagePS` (`shaders/SmoothImage.hlsl` + `include/smooth_image_cb.h`)
- Per-frame view affine, filter-by-zoom, tile instances with 80–120 ms sharpen cross-fade
- Tone map **only** in the final PS (repo `ToneMap.hlsl`); LUT + present params fixed per image
- C#: `SmoothViewport`, `SmoothViewportFrame`, `SmoothTileCrossfade`, `SmoothWorkingDecode`
- Real Palace.Imaging Working decode on a background Task; cancel on image change

## Build (Windows x64)

Smooth sources link into the shared **`palace_gpu.dll`** from `Native/gpu` (not a separate `palace_smooth.dll`):

```powershell
cmake -S Native/gpu -B Native/gpu/build -A x64
cmake --build Native/gpu/build --config Release --target palace_gpu
Copy-Item Native\gpu\build\Release\palace_gpu.dll Native\gpu\win-x64\ -Force
```

Runtime HLSL: Diligent + `D3DCompile` / FXC `*_5_0`. Static `/MT` CRT. Diligent backends static-linked into `palace_gpu.dll`.
