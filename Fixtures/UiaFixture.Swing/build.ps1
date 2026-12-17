<#
.SYNOPSIS
Builds the Swing fixture: javac into out/ (gitignored).

.DESCRIPTION
Finds the JDK in this order: the -Jdk parameter, JAVA_HOME, then javac.exe on PATH. It needs a JDK 21 or later
(the sources are compiled with --release 21); a JRE has no javac.exe.

.EXAMPLE
pwsh Fixtures/UiaFixture.Swing/build.ps1
pwsh Fixtures/UiaFixture.Swing/build.ps1 -Jdk C:\Path\To\jdk-21
#>
param([string] $Jdk = '')
$ErrorActionPreference = 'Stop'
$javac = $null
if ($Jdk) { $javac = Join-Path $Jdk 'bin\javac.exe' }
elseif ($env:JAVA_HOME) { $javac = Join-Path $env:JAVA_HOME 'bin\javac.exe' }
if (-not $javac -or -not (Test-Path $javac)) {
    $onPath = Get-Command javac.exe -ErrorAction SilentlyContinue
    if ($onPath) { $javac = $onPath.Source }
}
if (-not $javac -or -not (Test-Path $javac)) {
    throw 'No JDK found: pass -Jdk <folder>, set JAVA_HOME to a JDK 21, or put its bin folder on PATH (javac.exe is missing). See docs/Development.md.'
}
$out = Join-Path $PSScriptRoot 'out'
if (Test-Path $out) { Remove-Item $out -Recurse -Force }
$sources = @(Get-ChildItem (Join-Path $PSScriptRoot 'src') -Recurse -Filter *.java | ForEach-Object FullName)
& $javac --release 21 -encoding UTF-8 -Xlint:all,-serial,-auxiliaryclass -d $out @sources
if ($LASTEXITCODE -ne 0) { throw "javac failed with exit code $LASTEXITCODE" }
Write-Host "Built $($sources.Count) source files into $out with $javac"
