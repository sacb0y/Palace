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
set(PALACE_MESH3D_DILIGENT_TAG "v2.5.6" CACHE STRING "DiligentCore git tag")

add_library(palace_mesh3d SHARED
  src/palace_mesh3d.cpp
  src/mesh_fbx.cpp
  third_party/ufbx/ufbx.c
)
set_property(TARGET palace_mesh3d PROPERTY
  MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")
target_include_directories(palace_mesh3d PUBLIC include PRIVATE third_party/ufbx src)
target_compile_definitions(palace_mesh3d PRIVATE
  PALACE_MESH3D_EXPORTS
  UNICODE
  _UNICODE
  NOMINMAX
  WIN32_LEAN_AND_MEAN
)
target_link_libraries(palace_mesh3d PRIVATE d3d12 d3d11 dxgi d3dcompiler)

if(PALACE_MESH3D_WITH_DILIGENT)
  include(FetchContent)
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

  FetchContent_Declare(
    DiligentCore
    GIT_REPOSITORY https://github.com/DiligentGraphics/DiligentCore.git
    GIT_TAG ${PALACE_MESH3D_DILIGENT_TAG}
    GIT_SHALLOW TRUE
  )
  FetchContent_MakeAvailable(DiligentCore)

  foreach(_palace_mesh_shared
      Diligent-GraphicsEngineD3D11-shared
      Diligent-GraphicsEngineD3D12-shared
      Diligent-GraphicsEngineOpenGL-shared
      Diligent-GraphicsEngineVk-shared
      Diligent-GraphicsEngineWebGPU-shared
      Diligent-Archiver-shared)
    if(TARGET ${_palace_mesh_shared})
      set_target_properties(${_palace_mesh_shared} PROPERTIES EXCLUDE_FROM_ALL TRUE)
    endif()
  endforeach()

  target_compile_definitions(palace_mesh3d PRIVATE PALACE_MESH3D_WITH_DILIGENT=1)
  target_link_libraries(palace_mesh3d PRIVATE
    Diligent-BuildSettings
    Diligent-Common
    Diligent-Primitives
    Diligent-GraphicsEngineD3D12-static
    Diligent-GraphicsEngineD3D11-static
  )
endif()
