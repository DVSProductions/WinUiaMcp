# Guest-side runner for the end-to-end test in a Windows test VM (e.g. through your VM tooling,
# after copying uia-e2e.zip to C:\Users\Public). UI Automation needs the interactive
# desktop, and a guest-control process does not have one, so the test runs as a one-shot
# scheduled task in the logged-on user's session (/IT). Prints the report when done.
#
# Build the zip on the host (self-contained, no .NET needed in the guest):
#   dotnet publish WinUiaMcp          -c Release -r win-x64 --self-contained -o publish
#   dotnet publish WinUiaMcp.TestApp  -c Release -r win-x64 --self-contained -o publish
#   dotnet publish WinUiaMcp.E2E      -c Release -r win-x64 --self-contained -o publish
#   Compress-Archive publish\* uia-e2e.zip
param(
    [string]$Zip = 'C:\Users\Public\uia-e2e.zip',
    [string]$Only = '',
    [int]$TimeoutSeconds = 900,
    # Start the run and return at once; poll C:\Users\Public\uia-e2e\e2e.log with further calls.
    [switch]$NoWait
)
$ErrorActionPreference = 'Stop'
$root = 'C:\Users\Public\uia-e2e'
$bin = Join-Path $root 'bin'
$work = Join-Path $root 'work'
if (Test-Path $root) { Remove-Item $root -Recurse -Force }
New-Item -ItemType Directory -Force $bin, $work | Out-Null
Expand-Archive -Path $Zip -DestinationPath $bin -Force

$e2eArgs = "--server `"$bin\WinUiaMcp.exe`" --app `"$bin\WinUiaMcp.TestApp.exe`" --work `"$work`""
if ($Only) { $e2eArgs += " --only $Only" }
$cmd = Join-Path $root 'run.cmd'
Set-Content -Path $cmd -Encoding ASCII -Value "@echo off`r`n`"$bin\WinUiaMcp.E2E.exe`" $e2eArgs > `"$root\e2e.log`" 2>&1`r`necho %ERRORLEVEL% > `"$root\exitcode.txt`""

schtasks /Create /TN UiaE2E /TR $cmd /SC ONCE /ST 00:00 /IT /F | Out-Null
schtasks /Run /TN UiaE2E | Out-Null
if ($NoWait) { "started; log: $root\e2e.log"; return }

$deadline = (Get-Date).AddSeconds($TimeoutSeconds)
while (-not (Test-Path (Join-Path $root 'exitcode.txt')) -and (Get-Date) -lt $deadline) { Start-Sleep -Seconds 2 }
schtasks /Delete /TN UiaE2E /F | Out-Null

if (Test-Path (Join-Path $root 'exitcode.txt')) {
    "exit code: " + (Get-Content (Join-Path $root 'exitcode.txt'))
} else {
    "TIMEOUT after $TimeoutSeconds s"
}
if (Test-Path (Join-Path $work 'report.txt')) { Get-Content (Join-Path $work 'report.txt') }
elseif (Test-Path (Join-Path $root 'e2e.log')) { Get-Content (Join-Path $root 'e2e.log') -Tail 80 }
