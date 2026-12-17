<#
.SYNOPSIS
Reports what this machine has and lacks for building WinUiaMcp, running its unit tests and building each fixture app.

.DESCRIPTION
Read-only: it installs nothing, changes nothing and starts no fixture. For each tool it prints what it found
(path and version) or what is missing, then a table per fixture: ready, or the tools it still needs.
docs/Development.md says what each tool is, which version the repository was measured with and how to get it.

The exit code is 1 when the server itself cannot be built (no .NET 10 SDK), else 0: a missing fixture
toolchain only means that fixture cannot be built here.

.EXAMPLE
pwsh scripts/check-prerequisites.ps1
#>
$ErrorActionPreference = 'Continue'
$root = Split-Path $PSScriptRoot -Parent

# ---- The tools ------------------------------------------------------------------------------------------------
$tools = [ordered]@{}   # name -> @{ Ok = bool; Detail = string }
function Set-Tool([string]$name, [bool]$ok, [string]$detail) { $script:tools[$name] = @{ Ok = $ok; Detail = $detail } }

function Get-CommandVersionLine([string]$exe, [string[]]$arguments) {
    try { (& $exe @arguments 2>&1 | Select-Object -First 1 | Out-String).Trim() } catch { '' }
}

# .NET SDK 10
$sdk10 = $null
if (Get-Command dotnet -ErrorAction SilentlyContinue) {
    $sdk10 = @(& dotnet --list-sdks 2>$null | Where-Object { $_ -match '^10\.' } | ForEach-Object { ($_ -split ' ')[0] }) | Select-Object -Last 1
}
if ($sdk10) { Set-Tool '.NET 10 SDK' $true "$sdk10" } else { Set-Tool '.NET 10 SDK' $false 'dotnet --list-sdks shows no 10.x SDK' }

# PowerShell 7 (the scripts are run with pwsh)
$pwsh = Get-Command pwsh -ErrorAction SilentlyContinue
if ($pwsh) { Set-Tool 'PowerShell 7 (pwsh)' $true $pwsh.Source } else { Set-Tool 'PowerShell 7 (pwsh)' $false 'pwsh is not on PATH' }

# Visual Studio 2022, any edition, through vswhere
$vswhere = Join-Path ${env:ProgramFiles(x86)} 'Microsoft Visual Studio\Installer\vswhere.exe'
$vsPath = $null
$vsHasCpp = $false
$vsHasMfc = $false
$vsHasVcpkg = $false
if (Test-Path $vswhere) {
    $vs = @(& $vswhere -all -products * -version '[17.0,18.0)' -format json 2>$null | ConvertFrom-Json)
    foreach ($i in $vs) {
        $cpp = @(& $vswhere -products * -version '[17.0,18.0)' -path $i.installationPath -requires Microsoft.VisualStudio.Component.VC.Tools.x86.x64 -property installationPath 2>$null)
        $mfc = @(& $vswhere -products * -version '[17.0,18.0)' -path $i.installationPath -requires Microsoft.VisualStudio.Component.VC.ATLMFC -property installationPath 2>$null)
        if ($cpp.Count -gt 0 -and -not $vsPath) { $vsPath = "$($i.displayName) at $($i.installationPath)" }
        if ($cpp.Count -gt 0) { $vsHasCpp = $true }
        if ($mfc.Count -gt 0) { $vsHasMfc = $true }
        if (Test-Path (Join-Path $i.installationPath 'VC\vcpkg\scripts\buildsystems\vcpkg.cmake')) { $vsHasVcpkg = $true }
    }
    if ($vs.Count -eq 0) { Set-Tool 'Visual Studio 2022: C++ tools (MSVC v143)' $false 'no Visual Studio 2022 found by vswhere' }
    elseif ($vsHasCpp) { Set-Tool 'Visual Studio 2022: C++ tools (MSVC v143)' $true $vsPath }
    else { Set-Tool 'Visual Studio 2022: C++ tools (MSVC v143)' $false 'Visual Studio 2022 is installed without the "Desktop development with C++" workload' }
    Set-Tool 'Visual Studio 2022: C++ MFC (latest build tools)' $vsHasMfc $(if ($vsHasMfc) { 'component present' } else { 'component "C++ MFC for latest v143 build tools" is not installed' })
}
else {
    Set-Tool 'Visual Studio 2022: C++ tools (MSVC v143)' $false 'vswhere.exe not found (Visual Studio Installer is not installed)'
    Set-Tool 'Visual Studio 2022: C++ MFC (latest build tools)' $false 'vswhere.exe not found'
}

# CMake
$cmake = Get-Command cmake -ErrorAction SilentlyContinue
if ($cmake) { Set-Tool 'CMake 3.25 or later' $true "$($cmake.Source) ($((Get-CommandVersionLine cmake @('--version'))))" }
else { Set-Tool 'CMake 3.25 or later' $false 'cmake is not on PATH' }
if ($cmake) {
    $m = [regex]::Match((Get-CommandVersionLine cmake @('--version')), '(\d+)\.(\d+)')
    if ($m.Success -and ([int]$m.Groups[1].Value -lt 3 -or ([int]$m.Groups[1].Value -eq 3 -and [int]$m.Groups[2].Value -lt 25))) {
        Set-Tool 'CMake 3.25 or later' $false "$($cmake.Source) is older than 3.25 (the wxWidgets fixture needs 3.25; Win32 and MFC need 3.20)"
    }
}

# vcpkg: VCPKG_ROOT, else the one of a Visual Studio 2022 edition
$vcpkgRoot = $null
if ($env:VCPKG_ROOT -and (Test-Path (Join-Path $env:VCPKG_ROOT 'scripts\buildsystems\vcpkg.cmake'))) { $vcpkgRoot = $env:VCPKG_ROOT }
elseif (Test-Path $vswhere) {
    foreach ($p in @(& $vswhere -all -products * -version '[17.0,18.0)' -property installationPath 2>$null)) {
        $c = Join-Path $p 'VC\vcpkg'
        if (Test-Path (Join-Path $c 'scripts\buildsystems\vcpkg.cmake')) { $vcpkgRoot = $c; break }
    }
}
if ($vcpkgRoot) { Set-Tool 'vcpkg' $true $vcpkgRoot } else { Set-Tool 'vcpkg' $false 'VCPKG_ROOT is not set and no Visual Studio 2022 edition has the "vcpkg package manager" component' }

# Python 3 and PySide6
$py = Get-Command python -ErrorAction SilentlyContinue
if ($py) {
    $pyVer = Get-CommandVersionLine python @('--version')
    if ($pyVer -match 'Python 3') { Set-Tool 'Python 3' $true "$($py.Source) ($pyVer)" } else { Set-Tool 'Python 3' $false "python on PATH answers '$pyVer'" }
    $ps = (& python -c 'import PySide6; print(PySide6.__version__)' 2>$null | Out-String).Trim()
    if ($LASTEXITCODE -eq 0 -and $ps) { Set-Tool 'PySide6 (pip)' $true "PySide6 $ps" } else { Set-Tool 'PySide6 (pip)' $false 'not importable: python -m pip install --user PySide6' }
}
else {
    Set-Tool 'Python 3' $false 'python is not on PATH'
    Set-Tool 'PySide6 (pip)' $false 'needs Python 3 first'
}

# JDK 21 with the Java Access Bridge: JAVA_HOME, else PATH
$javaHome = $null
if ($env:JAVA_HOME -and (Test-Path (Join-Path $env:JAVA_HOME 'bin\javac.exe'))) { $javaHome = $env:JAVA_HOME }
else {
    $javac = Get-Command javac.exe -ErrorAction SilentlyContinue
    if ($javac) { $javaHome = Split-Path (Split-Path $javac.Source -Parent) -Parent }
}
if ($javaHome) {
    $ver = Get-CommandVersionLine (Join-Path $javaHome 'bin\java.exe') @('-version')
    $major = if ($ver -match '"(\d+)') { [int]$Matches[1] } else { 0 }
    if ($major -ge 21) { Set-Tool 'JDK 21 or later (javac)' $true "$javaHome ($ver)" } else { Set-Tool 'JDK 21 or later (javac)' $false "$javaHome is a JDK older than 21 ($ver)" }
    $bridge = Test-Path (Join-Path $javaHome 'bin\javaaccessbridge.dll')
    Set-Tool 'Java Access Bridge (in the JDK)' $bridge $(if ($bridge) { 'bin\javaaccessbridge.dll present' } else { 'bin\javaaccessbridge.dll is missing from this JDK' })
}
else {
    Set-Tool 'JDK 21 or later (javac)' $false 'JAVA_HOME has no bin\javac.exe and javac.exe is not on PATH (a JRE is not enough)'
    Set-Tool 'Java Access Bridge (in the JDK)' $false 'needs a JDK first'
}

# WebView2 runtime (Evergreen)
$wv = $null
foreach ($key in 'HKLM:\SOFTWARE\WOW6432Node\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
                 'HKLM:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}',
                 'HKCU:\SOFTWARE\Microsoft\EdgeUpdate\Clients\{F3017226-FE2A-4295-8BDF-00C3A9A7E4C5}') {
    $v = (Get-ItemProperty -Path $key -Name pv -ErrorAction SilentlyContinue).pv
    if ($v) { $wv = $v; break }
}
if ($wv) { Set-Tool 'WebView2 Runtime (Evergreen)' $true "version $wv" } else { Set-Tool 'WebView2 Runtime (Evergreen)' $false 'not registered (https://developer.microsoft.com/microsoft-edge/webview2/)' }

# ---- The report -----------------------------------------------------------------------------------------------
Write-Host ''
Write-Host 'Tools' -ForegroundColor Cyan
foreach ($name in $tools.Keys) {
    $t = $tools[$name]
    if ($t.Ok) { Write-Host ('  [ok]      {0,-48} {1}' -f $name, $t.Detail) -ForegroundColor Green }
    else { Write-Host ('  [missing] {0,-48} {1}' -f $name, $t.Detail) -ForegroundColor Yellow }
}

# Which tools each part needs. The keys are the fixtures' keys in Fixtures/**/fixture.json; the first two lines
# are not fixtures.
$net = '.NET 10 SDK'
$needs = [ordered]@{
    'server (WinUiaMcp.slnx, unit tests)' = @($net)
    'netfx-x86, netfx45-x86, net10-x64 (WinForms)' = @($net)
    'wpf-net10, wpf-netfx'                = @($net)
    'avalonia12'                          = @($net)
    'winui3'                              = @($net)
    'webview2'                            = @($net, 'WebView2 Runtime (Evergreen)')
    'win32-native'                        = @('Visual Studio 2022: C++ tools (MSVC v143)', 'CMake 3.25 or later')
    'mfc'                                 = @('Visual Studio 2022: C++ tools (MSVC v143)', 'Visual Studio 2022: C++ MFC (latest build tools)', 'CMake 3.25 or later')
    'wxwidgets'                           = @('Visual Studio 2022: C++ tools (MSVC v143)', 'CMake 3.25 or later', 'vcpkg')
    'qt6-pyside'                          = @('Python 3', 'PySide6 (pip)')
    'java-swing'                          = @('JDK 21 or later (javac)', 'Java Access Bridge (in the JDK)')
}
Write-Host ''
Write-Host 'Per fixture (what is needed to build and run it here)' -ForegroundColor Cyan
foreach ($k in $needs.Keys) {
    $missing = @($needs[$k] | Where-Object { -not $tools[$_].Ok })
    if ($missing.Count -eq 0) { Write-Host ('  [ready]   {0}' -f $k) -ForegroundColor Green }
    else { Write-Host ('  [blocked] {0}' -f $k) -ForegroundColor Yellow; foreach ($m in $missing) { Write-Host "              missing: $m" } }
}

# Fixtures already built (their fixture.json command exists)?
Write-Host ''
Write-Host 'Built fixture programs' -ForegroundColor Cyan
foreach ($f in (Get-ChildItem (Join-Path $root 'Fixtures') -Recurse -Filter fixture.json | Where-Object { $_.FullName -notmatch '\\(bin|obj)\\' })) {
    $def = Get-Content $f.FullName -Raw | ConvertFrom-Json
    $folder = Split-Path $f.FullName -Parent
    $built = $false; $shown = $def.command -replace '\{Configuration\}', 'Release'
    if ($def.command -eq '{java}') { $built = Test-Path (Join-Path $folder 'out\uiafixture\Main.class'); $shown = 'out\uiafixture\Main.class' }
    elseif ($def.command -notmatch '[\\/]') { $built = Test-Path (Join-Path $folder 'fixture.py'); $shown = 'fixture.py (no build step)' }
    else {
        foreach ($cfg in 'Release', 'Debug') {
            $p = Join-Path $folder ($def.command -replace '\{Configuration\}', $cfg)
            if (Test-Path $p) { $built = $true; $shown = $p.Substring($root.Length + 1); break }
        }
    }
    Write-Host ('  {0,-9} {1,-14} {2}' -f $(if ($built) { '[built]' } else { '[not built]' }), $def.key, $shown) -ForegroundColor $(if ($built) { 'Green' } else { 'Gray' })
}
Write-Host ''
Write-Host 'Nothing was installed or changed. See docs/Development.md for what each tool is and how to get it.'

if (-not $tools['.NET 10 SDK'].Ok) { exit 1 }
exit 0
