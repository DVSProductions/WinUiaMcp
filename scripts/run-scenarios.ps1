<#
.SYNOPSIS
Runs the scenario suite: the frameworks in parallel lanes, the timing scenarios alone, then one matrix.

.DESCRIPTION
Several agents (each in its own worktree) may want to run scenarios at once; two whole runs on one desktop
would skew each other's timings, so this takes a machine-wide lock first and waits for it.

Inside one run:
1. Lanes. One process per framework (or -Lanes of them), all at the same time, each with its own results folder.
   A lane starts only while -MinFreeGB of memory are free (the PC is shared with other work).
2. Alone. The input guard's own test, which injects a mouse move on purpose, and the heavy scenarios (the huge
   window, churning controls), whose lookups ran past their time limits under the load of every lane at once.
3. Recheck. Injected input of any kind fails the requirement, whichever call caused it ("system wide input is
   not valid for our requirements"). The input guard sees every injected event on the desktop but not which
   process sent it, so with lanes running at once an event can land in another lane's scenario too. Every
   scenario that saw injected input is run again, alone, and that run's verdict counts. (A foreground change
   names its process, so the lanes cannot confuse it.)
4. Merge. artifacts/scenarios/matrix.md and matrix.jsonl hold every step of every phase; the lanes' folders
   (artifacts/scenarios/lane-*) keep their console output and fixture logs.

Build first (dotnet build WinUiaMcp.slnx -c Release); fixtures outside the solution are built as their
fixture.json says.

.EXAMPLE
pwsh scripts/run-scenarios.ps1                        # everything, one lane per framework
pwsh scripts/run-scenarios.ps1 -Framework wpf-net10   # one framework (one lane)
pwsh scripts/run-scenarios.ps1 -Framework wpf-net10 -Class ControlScenarios
pwsh scripts/run-scenarios.ps1 -Lanes 1               # the old way: one scenario at a time
#>
param(
    [string[]] $Framework = @(),
    [string] $Class,
    [string] $Method,
    [string] $Configuration = 'Release',
    # Lanes at once; 0: one per framework. A lane starts only while -MinFreeGB of memory are free.
    [int] $Lanes = 0,
    [double] $MinFreeGB = 1,
    # Run the heavy scenarios in the lanes too (faster, but their lookups may run out of time).
    [switch] $HeavyInLanes,
    # Only the Office scenarios, one at a time: Word, Excel, PowerPoint on throwaway files, and the user's own
    # Outlook (a draft closed without saving) and Teams (read, a search typed and cleared).
    [switch] $Office,
    # The fixtures keep their windows minimized, cloaked or on another virtual desktop (their --minimized,
    # --cloaked or --desktop option; a fixture without it is skipped). The matrix is also copied to matrix-<state>.md.
    [ValidateSet('', 'minimized', 'cloaked', 'desktop')] [string] $State = '',
    # The apps are started by a launcher outside VS Code's process tree (an app started inside it may take the
    # foreground, a user's own app may not). -InTree starts them from the suite itself, as before.
    [switch] $InTree
)
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot -Parent
$exe = Join-Path $root "WinUiaMcp.Scenarios\bin\$Configuration\net10.0-windows\WinUiaMcp.Scenarios.exe"
if (-not (Test-Path $exe)) { throw "Build first: dotnet build WinUiaMcp.slnx -c $Configuration ($exe is missing)" }
$results = Join-Path $root 'artifacts\scenarios'

# Scenarios too heavy to share the desktop: under the load of all lanes their lookups ran past the 60 s limit
# (measured 2026-12-15: the huge window's 10,000-item list and deep tree, churning controls). They run alone,
# after the lanes. The other timing scenarios (busy, slow, frozen, hung) mostly wait and kept their verdicts.
$timing = 'churning-controls', 'huge-window'

# The frameworks, in their fixture.json order.
$catalog = Get-ChildItem (Join-Path $root 'Fixtures') -Recurse -Filter fixture.json |
    ForEach-Object { Get-Content $_.FullName -Raw | ConvertFrom-Json } | Sort-Object order
$keys = @($catalog | ForEach-Object key)
if ($Framework) {
    $wanted = $Framework | ForEach-Object { $_ -split ',' } | Where-Object { $_ }
    $unknown = $wanted | Where-Object { $_ -notin $keys }
    if ($unknown) { throw "Unknown framework(s): $($unknown -join ', '). Known: $($keys -join ', ')" }
    $keys = @($keys | Where-Object { $_ -in $wanted })
}

function Get-Argv {
    $argv = @('-noLogo')
    if ($Class) { $argv += @('-class', "WinUiaMcp.Scenarios.$Class") }
    if ($Method) { $argv += @('-method', "WinUiaMcp.Scenarios.$Method") }
    $argv
}

# Starts the suite in a process of its own; returns the process. Environment: frameworks, scenario filters, folder.
function Start-Suite([string]$name, [string[]]$frameworks, [string]$only, [string]$skip, [switch]$Lane) {
    $dir = Join-Path $results $name
    New-Item -ItemType Directory -Force $dir | Out-Null
    # The child inherits these; set for each start, then cleared. Its output goes straight into files.
    $env:WINUIA_FRAMEWORKS = ($frameworks -join ',')
    $env:WINUIA_SCENARIOS = $only
    $env:WINUIA_SKIP_SCENARIOS = $skip
    $env:WINUIA_RESULTS = $dir
    # Set in the lanes and the rechecks: the input guard's own test injects input and runs only in the alone phase.
    $env:WINUIA_LANE = $(if ($Lane) { $name } else { '' })
    try {
        $p = Start-Process -FilePath $exe -ArgumentList (Get-Argv) -NoNewWindow -PassThru `
            -RedirectStandardOutput (Join-Path $dir 'console.txt') -RedirectStandardError (Join-Path $dir 'errors.txt')
    }
    finally {
        Remove-Item Env:WINUIA_FRAMEWORKS, Env:WINUIA_SCENARIOS, Env:WINUIA_SKIP_SCENARIOS, Env:WINUIA_RESULTS, Env:WINUIA_LANE -ErrorAction SilentlyContinue
    }
    [void]$p.Handle   # keeps the exit code readable after the process ends
    [pscustomobject]@{ Name = $name; Process = $p; Dir = $dir; Frameworks = $frameworks }
}

function Wait-Suites($suites) {
    foreach ($s in $suites) {
        $s.Process.WaitForExit()
        $summary = Select-String -Path (Join-Path $s.Dir 'console.txt') -Pattern 'Total: \d+' | Select-Object -Last 1
        Write-Host ("  {0,-10} exit {1}  {2}" -f $s.Name, $s.Process.ExitCode, ($(if ($summary) { $summary.Line.Trim() } else { '(no summary)' })))
    }
}

function Read-Rows([string]$dir) {
    $file = Join-Path $dir 'matrix.jsonl'
    if (Test-Path $file) { Get-Content $file | ForEach-Object { $_ | ConvertFrom-Json } }
}

$mutex = New-Object System.Threading.Mutex($false, 'Global\WinUiaMcpScenarioSuite')
Write-Host "Waiting for the desktop (another scenario run may hold it)..."
try { $null = $mutex.WaitOne() } catch [System.Threading.AbandonedMutexException] { }
$clock = [Diagnostics.Stopwatch]::StartNew()
$runStart = Get-Date
# Inherited by every suite process this run starts (the harness reads it in TargetState).
if ($State) { $env:WINUIA_TARGET_STATE = $State; Write-Host "Targets kept: $State" }
else { Remove-Item Env:WINUIA_TARGET_STATE -ErrorAction SilentlyContinue }

# The apps are started outside VS Code's process tree. Windows lets a process take
# the foreground when the foreground app started it, down the tree; this run descends from VS Code, a user's own apps
# do not (measured 2026-12-16). A one-off scheduled task starts the launcher in this session, outside the tree, and is
# deleted as soon as the launcher's pipe is up; the harness asks the launcher to start each app.
function Start-Launcher {
    $launcher = Join-Path $root "WinUiaMcp.Scenarios.Launcher\bin\$Configuration\net10.0-windows\WinUiaMcp.Scenarios.Launcher.exe"
    if (-not (Test-Path $launcher)) { throw "Build first: dotnet build WinUiaMcp.slnx -c $Configuration ($launcher is missing)" }
    $pipe = "winuia-launcher-$PID-$([guid]::NewGuid().ToString('N').Substring(0, 8))"
    # What it may start: the repository, and the programs the fixtures name by command (Python, Java) and Office.
    $allowed = @($root)
    if ($env:JAVA_HOME -and (Test-Path (Join-Path $env:JAVA_HOME 'bin\java.exe'))) { $allowed += (Join-Path $env:JAVA_HOME 'bin\java.exe') } # the Swing fixture's {java}
    foreach ($cmd in 'python', 'java') { $c = Get-Command $cmd -CommandType Application -ErrorAction SilentlyContinue | Select-Object -First 1; if ($c) { $allowed += $c.Source } }
    Get-ChildItem (Join-Path $root 'Fixtures') -Recurse -Filter fixture.json | ForEach-Object {
        $command = (Get-Content $_.FullName -Raw | ConvertFrom-Json).command
        if ($command -and [IO.Path]::IsPathFullyQualified($command)) { foreach ($c in $command, "$command.exe") { if (Test-Path $c -PathType Leaf) { $allowed += (Resolve-Path $c).Path } } }
    }
    foreach ($office in 'C:\Program Files\Microsoft Office\root\Office16', 'C:\Program Files (x86)\Microsoft Office\root\Office16') { if (Test-Path $office) { $allowed += $office } }
    $argLine = (@($pipe) + $allowed | ForEach-Object { '"' + $_ + '"' }) -join ' '
    $task = "WinUiaMcp-launcher-$PID"
    $action = New-ScheduledTaskAction -Execute $launcher -Argument $argLine
    $principal = New-ScheduledTaskPrincipal -UserId "$env:USERDOMAIN\$env:USERNAME" -LogonType Interactive
    $settings = New-ScheduledTaskSettingsSet -ExecutionTimeLimit (New-TimeSpan -Hours 4) -AllowStartIfOnBatteries -DontStopIfGoingOnBatteries
    Register-ScheduledTask -TaskName $task -Action $action -Principal $principal -Settings $settings -Force | Out-Null
    try {
        Start-ScheduledTask -TaskName $task
        for ($i = 0; $i -lt 100 -and -not (Test-Path "\\.\pipe\$pipe"); $i++) { Start-Sleep -Milliseconds 100 }
    }
    finally { Unregister-ScheduledTask -TaskName $task -Confirm:$false }
    if (-not (Test-Path "\\.\pipe\$pipe")) { throw "The app launcher did not start (pipe $pipe); use -InTree to run without it." }
    [pscustomobject]@{ Exe = $launcher; Pipe = $pipe }
}
$launcherInfo = $null
if (-not $InTree) {
    $launcherInfo = Start-Launcher
    $env:WINUIA_LAUNCHER = $launcherInfo.Pipe
    Write-Host "Apps started outside VS Code's process tree (launcher $($launcherInfo.Pipe))"
}
else { Remove-Item Env:WINUIA_LAUNCHER -ErrorAction SilentlyContinue; Write-Host "Apps started inside the suite's process tree (-InTree)" }
try {
    Get-ChildItem $results -Directory -ErrorAction SilentlyContinue | Where-Object Name -match '^(lane-|alone|timing|recheck-)' |
        Remove-Item -Recurse -Force -ErrorAction SilentlyContinue
    $timingList = $timing -join ','

    if ($Office) {
        $Class = 'OfficeScenarios'
        $env:WINUIA_OFFICE = '1'
        try { $suite = Start-Suite 'office' @() '' '' } finally { Remove-Item Env:WINUIA_OFFICE -ErrorAction SilentlyContinue }
        Wait-Suites @($suite)
        $rows = @(Read-Rows $suite.Dir)
        Copy-Item (Join-Path $suite.Dir 'matrix.md') (Join-Path $results 'office-matrix.md') -Force -ErrorAction SilentlyContinue
        $bad = @($rows | Where-Object { $_.Verdict -in 'FAIL', 'SETUP-FAIL', 'FIXED' })
        Write-Host ("Office done in {0:N1} min: {1} steps, {2} failing. Matrix: {3}" -f $clock.Elapsed.TotalMinutes, $rows.Count, $bad.Count, (Join-Path $results 'office-matrix.md'))
        exit ($(if ($bad.Count -gt 0) { 1 } else { 0 }))
    }

    # 1. Lanes: one per framework by default (round-robin when fewer), each started once enough memory is free.
    $laneCount = if ($Lanes -le 0) { $keys.Count } else { [Math]::Min($Lanes, $keys.Count) }
    $laneCount = [Math]::Max(1, $laneCount)
    $laneKeys = @(for ($i = 0; $i -lt $laneCount; $i++) { , @($keys | Where-Object { [array]::IndexOf($keys, $_) % $laneCount -eq $i }) })
    Write-Host ("Lanes: {0} for {1} frameworks; timing scenarios {2}" -f $laneCount, $keys.Count, $(if ($HeavyInLanes) { 'in the lanes' } else { 'alone afterwards' }))
    $suites = @()
    for ($i = 0; $i -lt $laneCount; $i++) {
        $waited = $false
        while (((Get-CimInstance Win32_OperatingSystem).FreePhysicalMemory / 1MB) -lt $MinFreeGB -and ($suites | Where-Object { -not $_.Process.HasExited })) {
            if (-not $waited) { Write-Host ("  waiting for {0} GB of free memory before lane-{1}" -f $MinFreeGB, ($i + 1)); $waited = $true }
            Start-Sleep -Seconds 2
        }
        Write-Host ("  lane-{0}: {1}" -f ($i + 1), ($laneKeys[$i] -join ', '))
        $suites += Start-Suite ("lane-{0}" -f ($i + 1)) $laneKeys[$i] '' $(if ($HeavyInLanes) { '' } else { $timingList }) -Lane
    }
    Wait-Suites $suites
    Write-Host ("Lanes done after {0:N0} s" -f $clock.Elapsed.TotalSeconds)

    # 2. Alone: the input guard's own test (it injects a mouse move on purpose) and the heavy scenarios.
    $alone = Start-Suite 'alone' $keys $(if ($HeavyInLanes) { 'none' } else { $timingList }) ''
    Wait-Suites @($alone)
    Write-Host ("Alone phase done after {0:N0} s" -f $clock.Elapsed.TotalSeconds)

    # 3. Recheck, alone, every scenario that saw injected input.
    $rows = @(@($suites) + @($alone) | ForEach-Object { Read-Rows $_.Dir })
    # (A foreground change names its process, so the lanes cannot confuse it; it needs no recheck.)
    $suspects = @($rows | Where-Object { $_.Step -eq 'no synthetic mouse or keyboard input' -and $_.Outcome -eq 'injected' } |
        ForEach-Object { "$($_.Scenario)|$($_.Framework)" } | Sort-Object -Unique)
    $rechecked = @()
    $n = 0
    foreach ($s in $suspects) {
        $scenario, $fw = $s -split '\|'
        $n++
        Write-Host "Recheck alone (injected input seen): $scenario on $fw"
        $r = Start-Suite "recheck-$n" @($fw) $scenario '' -Lane
        Wait-Suites @($r)
        $again = @(Read-Rows $r.Dir | Where-Object { $_.Scenario -eq $scenario -and $_.Framework -eq $fw })
        if ($again.Count -gt 0) {
            $rows = @($rows | Where-Object { -not ($_.Scenario -eq $scenario -and $_.Framework -eq $fw) }) + $again
            $guard = $again | Where-Object Step -eq 'no synthetic mouse or keyboard input' | Select-Object -Last 1
            $rechecked += "$scenario on $fw`: alone, $($guard.Verdict) ($($guard.Outcome))"
        }
    }

    # 4. One matrix from every phase.
    $frameworks = @($rows | ForEach-Object Framework | Sort-Object -Unique)
    $md = [Text.StringBuilder]::new()
    [void]$md.AppendLine("# win-uia scenario matrix, $(Get-Date -Format 'yyyy-MM-dd HH:mm')")
    [void]$md.AppendLine()
    [void]$md.AppendLine("Server: ``$(Join-Path $root "WinUiaMcp\bin\$Configuration\net10.0-windows\WinUiaMcp.exe")``; $laneCount lane(s) in parallel, the heavy scenarios ($($timing -join ', ')) $(if ($HeavyInLanes) { 'in the lanes' } else { 'alone' }); $([int]$clock.Elapsed.TotalMinutes) min.$(if ($State) { " Target windows kept $State." }) Apps started $(if ($launcherInfo) { 'outside VS Code''s process tree (launcher)' } else { 'inside the suite''s process tree (-InTree)' }).")
    [void]$md.AppendLine()
    if ($rechecked) { [void]$md.AppendLine("Run again alone because a lane saw injected input: " + ($rechecked -join '; ') + '.'); [void]$md.AppendLine() }
    [void]$md.AppendLine('Cell: verdict, outcome, duration. Verdicts: pass, FAIL, gap (a known gap, see KnownGaps.cs and the fixtures'' gaps.json), probe (recorded, not judged), unclear (injected input or a foreground change outside every server call: another program''s), focus (a window of the target took the foreground during a call: recorded, not failed yet).')
    [void]$md.AppendLine()
    [void]$md.AppendLine('| Scenario | Step | ' + ($frameworks -join ' | ') + ' |')
    [void]$md.AppendLine('|---|---|' + (($frameworks | ForEach-Object { '---|' }) -join ''))
    foreach ($scenario in ($rows | ForEach-Object Scenario | Select-Object -Unique)) {
        $inScenario = @($rows | Where-Object Scenario -eq $scenario)
        foreach ($step in ($inScenario | ForEach-Object Step | Select-Object -Unique)) {
            $cells = foreach ($f in $frameworks) {
                $r = $inScenario | Where-Object { $_.Step -eq $step -and $_.Framework -eq $f } | Select-Object -Last 1
                if ($r) { "$($r.Verdict) $($r.Outcome) $($r.Ms) ms" } else { '' }
            }
            [void]$md.AppendLine("| $scenario | $step | " + ($cells -join ' | ') + ' |')
        }
    }
    Set-Content -LiteralPath (Join-Path $results 'matrix.md') -Value $md.ToString() -Encoding utf8
    $rows | ForEach-Object { $_ | ConvertTo-Json -Compress -Depth 4 } | Set-Content -LiteralPath (Join-Path $results 'matrix.jsonl') -Encoding utf8
    if ($State) {
        Copy-Item (Join-Path $results 'matrix.md') (Join-Path $results "matrix-$State.md") -Force
        Copy-Item (Join-Path $results 'matrix.jsonl') (Join-Path $results "matrix-$State.jsonl") -Force
    }

    # A fixture app still open after its scenario stays on the person's desktop and holds this run's output open:
    # closed the normal way (WM_CLOSE), and named here so the harness bug behind it gets fixed.
    $leftovers = @(Get-CimInstance Win32_Process | Where-Object {
        $_.CreationDate -gt $runStart -and ("$($_.ExecutablePath) $($_.CommandLine)" -like "*$root\Fixtures\*") })
    foreach ($l in $leftovers) {
        $p = Get-Process -Id $l.ProcessId -ErrorAction SilentlyContinue
        if (-not $p) { continue }
        [void]$p.CloseMainWindow()
        $closed = $p.WaitForExit(5000)
        Write-Host ("Fixture left open by a scenario: {0} (pid {1}), {2}" -f $l.Name, $l.ProcessId, $(if ($closed) { 'closed' } else { 'still open: close it by hand' }))
    }

    $bad = @($rows | Where-Object { $_.Verdict -in 'FAIL', 'SETUP-FAIL', 'FIXED' })
    Write-Host ("Done in {0:N1} min: {1} steps, {2} failing (FAIL, SETUP-FAIL or FIXED). Matrix: {3}" -f $clock.Elapsed.TotalMinutes, $rows.Count, $bad.Count, (Join-Path $results 'matrix.md'))
    exit ($(if ($bad.Count -gt 0) { 1 } else { 0 }))
}
finally {
    Remove-Item Env:WINUIA_TARGET_STATE -ErrorAction SilentlyContinue
    if ($launcherInfo) { & $launcherInfo.Exe --stop $launcherInfo.Pipe | Out-Null; Remove-Item Env:WINUIA_LAUNCHER -ErrorAction SilentlyContinue }
    $mutex.ReleaseMutex()
    $mutex.Dispose()
}
