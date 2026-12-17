<#
.SYNOPSIS
Regenerates THIRD-PARTY-NOTICES.txt from what the single-file exe really bundles.

.DESCRIPTION
Reads the packages and the runtime pack named in WinUiaMcp.deps.json (written by a self-contained publish), finds each package
in the NuGet cache and takes its license, copyright and, where the package has one, its license file. The .NET runtime's own
THIRD-PARTY-NOTICES.TXT and LICENSE.TXT come from the runtime pack. The Apache-2.0 text is packaging/licenses/Apache-2.0.txt.
Run it after a package version changes, then rebuild: the file is embedded in the exe (`WinUiaMcp.exe --license`).

.EXAMPLE
dotnet publish WinUiaMcp/WinUiaMcp.csproj -c Release -r win-x64 --self-contained -p:PublishSingleFile=true
pwsh scripts/update-third-party-notices.ps1
#>
param(
    [string] $Deps = 'WinUiaMcp\bin\Release\net10.0-windows\win-x64\WinUiaMcp.deps.json',
    [string] $Packages = $(if ($env:NUGET_PACKAGES) { $env:NUGET_PACKAGES } else { Join-Path $env:USERPROFILE '.nuget\packages' })
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$depsJson = Get-Content (Join-Path $root $Deps) -Raw | ConvertFrom-Json
$sb = [Text.StringBuilder]::new()
function Add([string]$s = '') { [void]$sb.AppendLine($s) }
$rule = '=' * 78

Add 'THIRD-PARTY NOTICES'
Add
Add 'WinUiaMcp is licensed under the MIT License (see LICENSE). The single-file exe bundles the .NET runtime and the'
Add 'NuGet packages below, each under its own license, reproduced here as those licenses require.'
Add

# --- packages --------------------------------------------------------------------------------------------------
$rows = foreach ($p in $depsJson.libraries.PSObject.Properties | Where-Object { $_.Value.type -eq 'package' }) {
    $id, $ver = $p.Name -split '/'
    $dir = Join-Path $Packages (Join-Path $id.ToLowerInvariant() $ver)
    $nuspec = Get-ChildItem $dir -Filter *.nuspec -ErrorAction Stop | Select-Object -First 1
    $x = [xml](Get-Content $nuspec.FullName -Raw)
    $m = $x.package.metadata
    $lic = $m.license
    [pscustomobject]@{
        Id = $id; Version = $ver; Authors = "$($m.authors)"; Copyright = "$($m.copyright)"; Url = "$($m.projectUrl)"
        Kind = if ($lic) { $lic.type } else { 'none' }; Expr = if ($lic) { $lic.'#text' } else { '' }; Dir = $dir
    }
}
Add 'PACKAGES'
Add $rule
foreach ($r in $rows | Sort-Object Id) {
    Add "$($r.Id) $($r.Version)"
    Add "  Authors:   $($r.Authors)"
    if ($r.Copyright) { Add "  Copyright: $($r.Copyright)" }
    if ($r.Url) { Add "  Project:   $($r.Url)" }
    Add "  License:   $(if ($r.Kind -eq 'file') { "see the text below ($($r.Expr))" } else { $r.Expr })"
    Add
}

# --- license texts, each once ----------------------------------------------------------------------------------
$runtimeVersion = ($depsJson.libraries.PSObject.Properties | Where-Object { $_.Name -like 'runtimepack*' } | Select-Object -First 1).Name.Split('/')[1]
$runtimeDir = Get-Item (Join-Path $Packages "microsoft.netcore.app.runtime.win-x64\$runtimeVersion") -ErrorAction SilentlyContinue
if (-not $runtimeDir) { throw 'The runtime pack named in the deps file is not in the NuGet cache.' }

Add 'LICENSE TEXTS'
Add $rule
Add
Add 'MIT License (Microsoft packages and the .NET runtime), from the .NET runtime pack:'
Add
Add (Get-Content (Join-Path $runtimeDir.FullName 'LICENSE.TXT') -Raw).Trim()
Add
$apache = $rows | Where-Object { $_.Expr -eq 'Apache-2.0' }
if ($apache) {
    Add $rule
    Add "Apache License 2.0 ($(($apache | ForEach-Object Id) -join ', ')):"
    Add
    Add (Get-Content (Join-Path $root 'packaging\licenses\Apache-2.0.txt') -Raw).Trim()
    Add
}
foreach ($r in $rows | Where-Object { $_.Kind -eq 'file' }) {
    $f = Join-Path $r.Dir $r.Expr
    Add $rule
    Add "$($r.Id) license file ($($r.Expr)):"
    Add
    Add (Get-Content $f -Raw).Trim()
    Add
}
$other = $rows | Where-Object { $_.Kind -eq 'expression' -and $_.Expr -notin 'MIT', 'Apache-2.0' }
if ($other) { throw "Unhandled license expression(s): $(($other | ForEach-Object { "$($_.Id) $($_.Expr)" }) -join '; ')" }
if ($rows | Where-Object { $_.Kind -eq 'none' }) { throw 'A package has no license metadata.' }

# --- the runtime's own notices --------------------------------------------------------------------------------
Add $rule
Add "THE .NET RUNTIME ($($runtimeDir.Name)), bundled in the exe"
Add $rule
Add
Add (Get-Content (Join-Path $runtimeDir.FullName 'THIRD-PARTY-NOTICES.TXT') -Raw).Trim()
Add

Set-Content -LiteralPath (Join-Path $root 'THIRD-PARTY-NOTICES.txt') -Value $sb.ToString() -Encoding utf8NoBOM
Write-Host "Wrote THIRD-PARTY-NOTICES.txt: $($rows.Count) packages and the .NET $($runtimeDir.Name) runtime."
