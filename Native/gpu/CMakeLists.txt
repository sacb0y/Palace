cmake_minimum_required(VERSION 3.24)

if(POLICY CMP0091)
  cmake_policy(SET CMP0091 NEW)
endif()
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

project(palace_gpu LANGUAGES C CXX)

if(NOT WIN32)
  message(FATAL_ERROR "palace_gpu is Windows-only (D3D12/D3D11 + SwapChainPanel)")
endif()

if(NOT CMAKE_SIZEOF_VOID_P EQUAL 8)
  message(FATAL_ERROR "palace_gpu is x64-only")
endif()

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_C_STANDARD 11)

include("${CMAKE_CURRENT_SOURCE_DIR}/../cmake/PalaceDiligent.cmake")

set(MESH_SHADER_HEADER "${CMAKE_CURRENT_BINARY_DIR}/mesh_shader_src.h")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS
  "${CMAKE_CURRENT_SOURCE_DIR}/../mesh3d/shaders/MeshSurface.hlsl")
file(READ "${CMAKE_CURRENT_SOURCE_DIR}/../mesh3d/shaders/MeshSurface.hlsl" MESH_HLSL)
set(MESH_SHADER_CONTENT "#pragma once\nstatic const char kMeshSurfaceHlsl[] = R\"HLSL(\n${MESH_HLSL}\n)HLSL\";\n")
set(MESH_SHADER_WRITE TRUE)
if(EXISTS "${MESH_SHADER_HEADER}")
  file(READ "${MESH_SHADER_HEADER}" MESH_SHADER_EXISTING)
  if(MESH_SHADER_EXISTING STREQUAL MESH_SHADER_CONTENT)
    set(MESH_SHADER_WRITE FALSE)
  endif()
endif()
if(MESH_SHADER_WRITE)
  file(WRITE "${MESH_SHADER_HEADER}" "${MESH_SHADER_CONTENT}")
endif()

add_library(palace_gpu SHARED
  src/gpu_runtime.cpp
  src/mosaic_renderer.cpp
  ../smooth/src/palace_smooth.cpp
  ../smooth/src/palace_smooth_tiles.cpp
  ../smooth/src/palace_smooth_image.cpp
  ../smooth/src/palace_smooth_debug.cpp
  ../mesh3d/src/palace_mesh3d.cpp
  ../mesh3d/src/mesh_fbx.cpp
  ../mesh3d/third_party/ufbx/ufbx.c
)
set_property(TARGET palace_gpu PROPERTY
  MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
target_include_directories(palace_gpu PUBLIC include
  PRIVATE
    ../smooth/include
    ../smooth/src
    ../mesh3d/include
    ../mesh3d/src
    ../mesh3d/third_party/ufbx
    "${CMAKE_CURRENT_BINARY_DIR}")
set_property(SOURCE ../mesh3d/src/palace_mesh3d.cpp APPEND PROPERTY OBJECT_DEPENDS "${MESH_SHADER_HEADER}")
target_compile_definitions(palace_gpu PRIVATE
  PALACE_GPU_EXPORTS
  PALACE_SMOOTH_EXPORTS
  PALACE_MESH3D_EXPORTS
  PALACE_GPU_WITH_DILIGENT=1
  PALACE_SMOOTH_WITH_DILIGENT=1
  PALACE_MESH3D_WITH_DILIGENT=1
  UNICODE
  _UNICODE
  NOMINMAX
  WIN32_LEAN_AND_MEAN
  $<$<CONFIG:Debug>:PSV_TEST_HOOKS=1>
)
# D3D11On12CreateDevice is exported by d3d11.lib. There is no d3d11on12.lib in the Windows SDK.
target_link_libraries(palace_gpu PRIVATE d3d12 d3d11 d2d1 dxgi d3dcompiler windowscodecs ole32)

palace_diligent_fetch()
palace_diligent_link(palace_gpu)
message(STATUS "palace_gpu: one DiligentCore ${PALACE_DILIGENT_TAG} runtime for still and 3D")
