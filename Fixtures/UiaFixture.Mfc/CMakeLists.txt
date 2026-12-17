# The MFC fixture app of the WinUiaMcp scenario suite (see Fixtures/CONTRACT.md and README.md here).
#
#   cmake -S Fixtures/UiaFixture.Mfc -B Fixtures/UiaFixture.Mfc/obj -G "Visual Studio 17 2022" -A x64
#   cmake --build Fixtures/UiaFixture.Mfc/obj --config Release
#
# The program lands in bin/<Configuration>/UiaFixture.Mfc.exe, where fixture.json looks for it.
cmake_minimum_required(VERSION 3.20)
project(UiaFixtureMfc CXX)

# MFC linked statically (uafxcw.lib), so the static C runtime too.
set(CMAKE_MSVC_RUNTIME_LIBRARY "MultiThreaded$<$<CONFIG:Debug>:Debug>")

file(GLOB FIXTURE_SOURCES CONFIGURE_DEPENDS "${CMAKE_CURRENT_SOURCE_DIR}/src/*.cpp")
add_executable(UiaFixture.Mfc WIN32 ${FIXTURE_SOURCES} src/UiaFixture.rc)
target_compile_definitions(UiaFixture.Mfc PRIVATE _UNICODE UNICODE WINVER=0x0A00 _WIN32_WINNT=0x0A00)
target_compile_options(UiaFixture.Mfc PRIVATE /W3 /EHsc /utf-8 /MP)
target_compile_features(UiaFixture.Mfc PRIVATE cxx_std_17)
target_link_libraries(UiaFixture.Mfc PRIVATE oleacc comctl32 uxtheme)
target_link_options(UiaFixture.Mfc PRIVATE /ENTRY:wWinMainCRTStartup)

set_target_properties(UiaFixture.Mfc PROPERTIES
    RUNTIME_OUTPUT_DIRECTORY_RELEASE "${CMAKE_CURRENT_SOURCE_DIR}/bin/Release"
    RUNTIME_OUTPUT_DIRECTORY_DEBUG "${CMAKE_CURRENT_SOURCE_DIR}/bin/Debug")

# Where MFC's libraries are. CMAKE_MFC_FLAG would be the usual switch, but it makes MSBuild insist on
# the regular MFC libraries (MSB8041), and with SpectreMitigation also on the Spectre-mitigated C
# runtime (MSB8040). Some Visual Studio installs carry MFC only Spectre-mitigated,
# so the MFC libraries are linked by hand from whichever folder has them;
# afx.h names the library itself (#pragma comment(lib)).
get_filename_component(_msvc_bin "${CMAKE_CXX_COMPILER}" DIRECTORY)
get_filename_component(_msvc_root "${_msvc_bin}/../../.." ABSOLUTE)
if(CMAKE_SIZEOF_VOID_P EQUAL 8)
    set(_arch x64)
else()
    set(_arch x86)
endif()
if(EXISTS "${_msvc_root}/atlmfc/lib/${_arch}/uafxcw.lib")
    target_link_directories(UiaFixture.Mfc PRIVATE "${_msvc_root}/atlmfc/lib/${_arch}")
elseif(EXISTS "${_msvc_root}/atlmfc/lib/spectre/${_arch}/uafxcw.lib")
    target_link_directories(UiaFixture.Mfc PRIVATE "${_msvc_root}/atlmfc/lib/spectre/${_arch}")
else()
    message(FATAL_ERROR "No MFC libraries under ${_msvc_root}/atlmfc/lib: install 'C++ MFC for latest build tools' in the Visual Studio installer.")
endif()

target_include_directories(UiaFixture.Mfc PRIVATE "${CMAKE_CURRENT_SOURCE_DIR}/../Shared")
