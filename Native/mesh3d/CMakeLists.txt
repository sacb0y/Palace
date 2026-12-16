cmake_minimum_required(VERSION 3.24)

if(POLICY CMP0091)
  cmake_policy(SET CMP0091 NEW)
endif()
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

project(palace_mesh3d LANGUAGES C CXX)

if(NOT WIN32)
  message(FATAL_ERROR "palace_mesh3d is Windows-only (D3D12/D3D11 + SwapChainPanel)")
endif()

if(NOT CMAKE_SIZEOF_VOID_P EQUAL 8)
  message(FATAL_ERROR "palace_mesh3d is x64-only")
endif()

set(CMAKE_CXX_STANDARD 17)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
set(CMAKE_C_STANDARD 11)

option(PALACE_MESH3D_WITH_DILIGENT "Fetch and link DiligentCore" ON)
include("${CMAKE_CURRENT_SOURCE_DIR}/../cmake/PalaceDiligent.cmake")

set(MESH_SHADER_HEADER "${CMAKE_CURRENT_BINARY_DIR}/mesh_shader_src.h")
set_property(DIRECTORY APPEND PROPERTY CMAKE_CONFIGURE_DEPENDS
  "${CMAKE_CURRENT_SOURCE_DIR}/shaders/MeshSurface.hlsl")
file(READ "${CMAKE_CURRENT_SOURCE_DIR}/shaders/MeshSurface.hlsl" MESH_HLSL)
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

add_library(palace_mesh3d SHARED
  src/palace_mesh3d.cpp
  src/mesh_fbx.cpp
  third_party/ufbx/ufbx.c
)
set_property(TARGET palace_mesh3d PROPERTY
  MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
target_include_directories(palace_mesh3d PUBLIC include PRIVATE third_party/ufbx "${CMAKE_CURRENT_BINARY_DIR}" src)
set_property(SOURCE src/palace_mesh3d.cpp APPEND PROPERTY OBJECT_DEPENDS "${MESH_SHADER_HEADER}")
target_compile_definitions(palace_mesh3d PRIVATE
  PALACE_MESH3D_EXPORTS
  UNICODE
  _UNICODE
  NOMINMAX
  WIN32_LEAN_AND_MEAN
)
target_link_libraries(palace_mesh3d PRIVATE d3d12 d3d11 dxgi d3dcompiler windowscodecs ole32)

if(PALACE_MESH3D_WITH_DILIGENT)
  palace_diligent_fetch()
  target_compile_definitions(palace_mesh3d PRIVATE PALACE_MESH3D_WITH_DILIGENT=1)
  palace_diligent_link(palace_mesh3d)
endif()
