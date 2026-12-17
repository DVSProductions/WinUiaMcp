<#
.SYNOPSIS
Builds the wxWidgets fixture: wxWidgets through vcpkg (manifest mode), then CMake and MSBuild.

.DESCRIPTION
Finds vcpkg in this order: the -VcpkgRoot parameter, the VCPKG_ROOT environment variable, then the vcpkg that comes
with a Visual Studio 2022 installation of any edition (found with vswhere.exe). Everything vcpkg builds stays in
this folder (build/vcpkg_installed and .vcpkg/, both ignored by git).

The first configure builds wxWidgets, debug and release (several minutes); later ones take seconds.
The program is build/Release/UiaFixtureWx.exe.

.EXAMPLE
pwsh Fixtures/UiaFixture.Wx/build.ps1
pwsh Fixtures/UiaFixture.Wx/build.ps1 -VcpkgRoot C:\src\vcpkg
#>
param([string] $VcpkgRoot = '', [string] $Configuration = 'Release')
$ErrorActionPreference = 'Stop'

function Find-VcpkgRoot {
    if ($VcpkgRoot) { return $VcpkgRoot }
    if ($env:VCPKG_ROOT) { return $env:VCPKG_ROOT }
    $vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
    if (Test-Path $vswhere) {
        # Any edition (Community, Professional, Enterprise, Build Tools) of Visual Studio 2022 that has a vcpkg.
        foreach ($path in @(& $vswhere -all -products * -version '[17.0,18.0)' -property installationPath)) {
            $candidate = Join-Path $path 'VC\vcpkg'
            if (Test-Path (Join-Path $candidate 'scripts\buildsystems\vcpkg.cmake')) { return $candidate }
        }
    }
    return $null
}

$vcpkg = Find-VcpkgRoot
if (-not $vcpkg -or -not (Test-Path (Join-Path $vcpkg 'scripts\buildsystems\vcpkg.cmake'))) {
    throw 'No vcpkg found: pass -VcpkgRoot <folder>, set VCPKG_ROOT, or install the "vcpkg package manager" component of Visual Studio 2022. See docs/Development.md.'
}
if (-not (Get-Command cmake -ErrorAction SilentlyContinue)) { throw 'cmake is not on PATH. See docs/Development.md.' }
$vcpkg = ($vcpkg -replace '\\', '/')
Write-Host "vcpkg: $vcpkg"

Push-Location $PSScriptRoot
try {
    $here = (Get-Location).Path -replace '\\', '/'
    $env:VCPKG_BINARY_SOURCES = "clear;files,$here/.vcpkg/cache,readwrite"
    cmake -S . -B build -G 'Visual Studio 17 2022' -A x64 `
        "-DCMAKE_TOOLCHAIN_FILE=$vcpkg/scripts/buildsystems/vcpkg.cmake" -DVCPKG_TARGET_TRIPLET=x64-windows `
        "-DVCPKG_INSTALL_OPTIONS=--x-buildtrees-root=$here/.vcpkg/bt;--x-packages-root=$here/.vcpkg/pk;--downloads-root=$here/.vcpkg/dl"
    if ($LASTEXITCODE -ne 0) { throw "cmake configure failed with exit code $LASTEXITCODE" }
    cmake --build build --config $Configuration
    if ($LASTEXITCODE -ne 0) { throw "cmake build failed with exit code $LASTEXITCODE" }
    Write-Host "Built $here/build/$Configuration/UiaFixtureWx.exe"
}
finally { Pop-Location }
