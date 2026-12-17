<#
.SYNOPSIS
Fills the winget manifest template for a release and writes it to a folder, ready to validate and submit.

.EXAMPLE
pwsh packaging/winget/New-WingetManifest.ps1 -Version 0.1.0 -ExeFolder .\dist -Output .\manifests
The exes must be named as the release workflow names them: WinUiaMcp-win-x64.exe and WinUiaMcp-win-arm64.exe.
#>
param(
    [Parameter(Mandatory)] [string] $Version,
    # The GitHub account that owns the repository (the winget publisher part of the package id).
    [string] $Owner = 'DVSProductions',
    [Parameter(Mandatory)] [string] $ExeFolder,
    [Parameter(Mandatory)] [string] $Output,
    # The GitHub repository name, if it is not WinUiaMcp.
    [string] $Repository = 'WinUiaMcp'
)
$ErrorActionPreference = 'Stop'
$id = "$Owner.WinUiaMcp"
New-Item -ItemType Directory -Force $Output | Out-Null
foreach ($t in Get-ChildItem (Join-Path $PSScriptRoot 'template') -Filter 'DVSProductions.WinUiaMcp*.yaml') {
    $text = Get-Content $t.FullName -Raw
    foreach ($rid in 'x64', 'arm64') {
        $exe = Join-Path $ExeFolder "WinUiaMcp-win-$rid.exe"
        if (-not (Test-Path $exe)) { throw "Missing $exe" }
        $hash = (Get-FileHash $exe -Algorithm SHA256).Hash
        $text = $text -replace "(win-$rid\.exe\r?\n\s+InstallerSha256: )0{64}", "`${1}$hash"
    }
    $text = $text -replace 'github\.com/DVSProductions/WinUiaMcp', "github.com/$Owner/$Repository" -replace 'github\.com/DVSProductions', "github.com/$Owner"
    $text = $text -replace 'v0\.0\.0', "v$Version" -replace 'PackageVersion: 0\.0\.0', "PackageVersion: $Version"
    $text = $text -replace 'DVSProductions\.WinUiaMcp', $id -replace 'Publisher: DVSProductions', "Publisher: $Owner"
    Set-Content -LiteralPath (Join-Path $Output ($t.Name -replace '^DVSProductions\.WinUiaMcp', $id)) -Value $text -Encoding utf8NoBOM
}
Write-Host "Wrote the manifest for $id $Version to $Output. Next: winget validate `"$Output`""
