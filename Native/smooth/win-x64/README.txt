palace_gpu.dll (Smooth + mesh + mosaic) is built on Windows (CI / FENRIR-STUDIO):

  cmake -S Native/gpu -B Native/gpu/build -A x64
  cmake --build Native/gpu/build --config Release --target palace_gpu
  copy Native\gpu\build\Release\palace_gpu.dll Native\gpu\win-x64\

Native/gpu/build is gitignored and DefaultItemExcluded so Diligent FetchContent .cs
are not compiled by Palace.csproj. Static Diligent + static CRT (/MT); runtime HLSL
via D3DCompile — no dxcompiler/dxil/MSVCP140/VCRUNTIME140 loose deps.
See Native/gpu and SOURCE.txt / THIRD_PARTY.md under smooth\win-x64 for Diligent license.