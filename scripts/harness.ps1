<#
.SYNOPSIS
    Sends commands to one instance's file harness and (optionally) waits for the
    matching result line.

.DESCRIPTION
    Two harnesses read command files in the instance directory:

      ONI Together   commands.txt -> results.txt      (dump, build, dig, sandbox, ...)
      MoveThisHere   mth_commands.txt -> mth_results.txt  (hp list, hp cap, ...)

    Lines starting with "hp " (or "mth ") go to the mod harness, everything else
    to ONI Together's. -Wait blocks until that many new result lines appear, so a
    script can act as a synchronous remote control:

      .\harness.ps1 -TestRoot $root -Instance host -Send 'hp cap 145751 "Marker #1" 1500' -Wait
      .\harness.ps1 -TestRoot $root -Instance client -Send 'dump site 100 100 140 140' -Wait

.EXAMPLE
    .\scripts\harness.ps1 -TestRoot "$env:TEMP\mth_test_1" -Instance both -Send 'hp status' -Wait

.EXAMPLE
    .\scripts\harness.ps1 -TestRoot "$env:TEMP\mth_test_1" -Instance host -Tail 20
#>
[CmdletBinding(DefaultParameterSetName = 'Send')]
param(
    [Parameter(Mandatory)]
    [string]$TestRoot,

    [ValidateSet('host', 'client', 'both')]
    [string]$Instance = 'host',

    [Parameter(Mandatory, ParameterSetName = 'Send')]
    # One command per string; ";" or newlines inside one string also split.
    # Passing several strings works too when the script is dot-invoked, but
    # "powershell -File" joins them, so "a; b" is the portable form.
    [string[]]$Send,

    [Parameter(ParameterSetName = 'Send')]
    [switch]$Wait,

    [Parameter(ParameterSetName = 'Send')]
    [int]$TimeoutSeconds = 30,

    [Parameter(Mandatory, ParameterSetName = 'Tail')]
    [switch]$Tail,

    [int]$TailLines = 20,

    [switch]$PassThru
)

$ErrorActionPreference = 'Stop'
$utf8 = New-Object System.Text.UTF8Encoding($false)

# Flatten "cmd1; cmd2" (portable through -File) and real arrays into single lines.
$Send = @($Send | ForEach-Object { $_ -split '[\r\n;]' } | ForEach-Object { $_.Trim() } | Where-Object { $_.Length -gt 0 })

function Get-Instances {
    if ($Instance -eq 'both') { return @('host', 'client') }
    return @($Instance)
}

function Get-ResultPath([string]$instanceDir, [bool]$modCommand) {
    $name = if ($modCommand) { 'mth_results.txt' } else { 'results.txt' }
    return Join-Path $instanceDir $name
}

function Send-HarnessLine([string]$instanceDir, [string]$line, [bool]$modCommand) {
    $commands = Join-Path $instanceDir $(if ($modCommand) { 'mth_commands.txt' } else { 'commands.txt' })

    # A harness consumes complete lines: never glue a new command onto a
    # half-written one left by an earlier run.
    if (Test-Path -LiteralPath $commands) {
        $bytes = [System.IO.File]::ReadAllBytes($commands)
        if ($bytes.Length -gt 0 -and $bytes[$bytes.Length - 1] -ne 10) {
            [System.IO.File]::AppendAllText($commands, "`n", $utf8)
        }
    }
    [System.IO.File]::AppendAllText($commands, $line + "`n", $utf8)
}

function Read-ResultLines([string]$path) {
    if (-not (Test-Path -LiteralPath $path)) { return @() }
    return @(Get-Content -LiteralPath $path -Encoding utf8 -ErrorAction SilentlyContinue)
}

function Invoke-Instance([string]$instance) {
    $instanceDir = Join-Path $TestRoot $instance
    if (-not (Test-Path -LiteralPath $instanceDir)) {
        throw "No instance directory '$instanceDir'. Start the game with launch-two-instances.ps1."
    }

    $modCommand = $Send[0] -match '^\s*(hp|mth)\b'
    foreach ($line in $Send) {
        $isMod = $line -match '^\s*(hp|mth)\b'
        if ($isMod -ne $modCommand) {
            throw 'Keep the batch on one harness: prefix every line with "hp" or none of them.'
        }
        Send-HarnessLine $instanceDir $line $isMod
    }

    $resultsPath = Get-ResultPath $instanceDir $modCommand
    # @() keeps a single-line result file an array; without it PowerShell
    # unwraps it to a string and indexing would return characters.
    $before = @(Read-ResultLines $resultsPath).Count

    if (-not $Wait) {
        return [pscustomobject]@{ instance = $instance; sent = $Send; result = @() }
    }

    $deadline = (Get-Date).AddSeconds($TimeoutSeconds)
    $new = @()
    while ((Get-Date) -lt $deadline) {
        $lines = @(Read-ResultLines $resultsPath)
        if ($lines.Count -gt $before) {
            $new = @($lines[$before..($lines.Count - 1)])
            if ($new.Count -ge $Send.Count) { break }
        }
        Start-Sleep -Milliseconds 200
    }

    if ($new.Count -eq 0) {
        throw "No result from '$instance' within ${TimeoutSeconds}s. Check the game log or the harness directory."
    }
    foreach ($line in $new) { Write-Host "[$instance] $line" }
    return [pscustomobject]@{ instance = $instance; sent = $Send; result = $new }
}

if ($PSCmdlet.ParameterSetName -eq 'Tail') {
    foreach ($name in (Get-Instances)) {
        $instanceDir = Join-Path $TestRoot $name
        foreach ($file in @('mth_results.txt', 'results.txt')) {
            $path = Join-Path $instanceDir $file
            if (-not (Test-Path -LiteralPath $path)) { continue }
            Write-Host "[$name] $file (last $TailLines)"
            Get-Content -LiteralPath $path -Encoding utf8 -Tail $TailLines | ForEach-Object { Write-Host "  $_" }
        }
    }
    return
}

$output = @()
foreach ($name in (Get-Instances)) {
    $output += Invoke-Instance $name
}
if ($PassThru) { $output }
