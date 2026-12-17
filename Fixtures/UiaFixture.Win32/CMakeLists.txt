cmake_minimum_required(VERSION 3.20)
project(UiaFixtureWin32 LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)
# The static runtime: the exe runs on a clean machine without the VC++ redistributable.
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

add_executable(UiaFixture.Win32 WIN32
    src/fixture.h
    src/app.cpp
    src/settings.cpp
    src/huge.cpp
    src/controls.cpp
    src/access.cpp
    app.manifest)

target_compile_definitions(UiaFixture.Win32 PRIVATE UNICODE _UNICODE NOMINMAX _WIN32_WINNT=0x0A00 WINVER=0x0A00)
target_compile_options(UiaFixture.Win32 PRIVATE /W4 /permissive- /utf-8 /EHsc)
target_link_libraries(UiaFixture.Win32 PRIVATE comctl32 uxtheme oleacc ole32 oleaut32 comdlg32 shell32)

target_include_directories(UiaFixture.Win32 PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/../Shared")
