cmake_minimum_required(VERSION 3.25)
project(UiaFixtureWx LANGUAGES CXX)

set(CMAKE_CXX_STANDARD 20)
set(CMAKE_CXX_STANDARD_REQUIRED ON)

# wxWidgets from vcpkg (manifest mode, vcpkg.json): configure with Visual Studio's vcpkg toolchain,
# see README.md.
find_package(wxWidgets CONFIG REQUIRED)

add_executable(UiaFixtureWx WIN32
    src/main.cpp
    src/settings.cpp
    src/huge.cpp
    src/controls.cpp
    src/fixture.h
    src/ids.h)
target_compile_definitions(UiaFixtureWx PRIVATE UNICODE _UNICODE NOMINMAX)
target_compile_options(UiaFixtureWx PRIVATE /W3 /utf-8 /permissive-)
target_link_libraries(UiaFixtureWx PRIVATE
    wx::core wx::base wx::adv wx::aui wx::propgrid wx::richtext wx::html wx::xml
    comctl32 oleacc)

target_include_directories(UiaFixtureWx PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/../Shared")
