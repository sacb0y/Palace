# Shared DiligentCore pin and build flags for palace_smooth and palace_mesh3d.
# Both native presenters must include this file so the version and flags cannot drift.
#
# Tag: DiligentCore v2.5.6
# Flags: D3D11/D3D12 + HLSL only; no GL/Vk/Metal/WebGPU/Archiver/samples/tools/FX/tests.
# CRT: static /MT (inherited by FetchContent targets).

set(PALACE_DILIGENT_TAG "v2.5.6" CACHE STRING "DiligentCore git tag")

macro(palace_diligent_apply_flags)
  set(DILIGENT_NO_GLSLANG ON CACHE BOOL "" FORCE)
  set(DILIGENT_NO_HLSL OFF CACHE BOOL "" FORCE)
  set(DILIGENT_NO_OPENGL ON CACHE BOOL "" FORCE)
  set(DILIGENT_NO_VULKAN ON CACHE BOOL "" FORCE)
  set(DILIGENT_NO_METAL ON CACHE BOOL "" FORCE)
  set(DILIGENT_NO_WEBGPU ON CACHE BOOL "" FORCE)
  set(DILIGENT_NO_ARCHIVER ON CACHE BOOL "" FORCE)
  set(DILIGENT_NO_SUPER_RESOLUTION ON CACHE BOOL "" FORCE)
  set(DILIGENT_BUILD_SAMPLES OFF CACHE BOOL "" FORCE)
  set(DILIGENT_BUILD_TOOLS OFF CACHE BOOL "" FORCE)
  set(DILIGENT_BUILD_FX OFF CACHE BOOL "" FORCE)
  set(DILIGENT_BUILD_TESTS OFF CACHE BOOL "" FORCE)
  set(DILIGENT_INSTALL_CORE OFF CACHE BOOL "" FORCE)
  set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>" CACHE STRING "" FORCE)
endmacro()

macro(palace_diligent_fetch)
  include(FetchContent)
  palace_diligent_apply_flags()
  FetchContent_Declare(
    DiligentCore
    GIT_REPOSITORY https://github.com/DiligentGraphics/DiligentCore.git
    GIT_TAG ${PALACE_DILIGENT_TAG}
    GIT_SHALLOW TRUE
  )
  FetchContent_MakeAvailable(DiligentCore)

  foreach(_palace_diligent_shared
      Diligent-GraphicsEngineD3D11-shared
      Diligent-GraphicsEngineD3D12-shared
      Diligent-GraphicsEngineOpenGL-shared
      Diligent-GraphicsEngineVk-shared
      Diligent-GraphicsEngineWebGPU-shared
      Diligent-Archiver-shared)
    if(TARGET ${_palace_diligent_shared})
      set_target_properties(${_palace_diligent_shared} PROPERTIES EXCLUDE_FROM_ALL TRUE)
    endif()
  endforeach()
endmacro()

macro(palace_diligent_link target_name)
  target_link_libraries(${target_name} PRIVATE
    Diligent-BuildSettings
    Diligent-Common
    Diligent-Primitives
    Diligent-GraphicsEngineD3D12-static
    Diligent-GraphicsEngineD3D11-static
  )
endmacro()
