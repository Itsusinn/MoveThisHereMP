<#
.SYNOPSIS
    Starts an Oxygen Not Included host and LAN client for scripted MoveThisHere
    multiplayer tests, using the file harnesses of both mods.

.DESCRIPTION
    The fake Steam environment from AGENTS.md plus the harness variables:

      ONI_TOGETHER_AUTO        host|<save>|<ip>|<port> | join|<ip>|<port>
      ONI_TOGETHER_TEST_DIR    ONI Together command/dump directory per instance
      MOVETHISHERE_TEST_DIR    this mod's command/dump directory per instance
      ONI_TOGETHER_TEST_LOSS   share of unreliable datagrams to drop (0..1)
      ONI_TOGETHER_KLEI_ROOT   profile redirect (saves, prefs, mods)

    Commands are written with harness.ps1. Nothing here touches saves or the
    mods directory: the host loads the save you pass in -SavePath, and with
    -KleiRoot the game writes to that profile instead of Documents\Klei.

.EXAMPLE
    .\scripts\launch-two-instances.ps1 -SavePath "$env:USERPROFILE\Documents\Klei\OxygenNotIncluded\cloud_save_files\76561198281338889\测试\测试.sav"

.EXAMPLE
    .\scripts\launch-two-instances.ps1 -SavePath <save> -Loss 0.1 -KleiRoot "$env:TEMP\mth_profile"
#>
[CmdletBinding()]
param(
    [string]$GamePath = 'C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded',

    # Junction path for the client: the repack only starts one instance per exe path.
    [string]$ClientPath = 'C:\Games\ONI2',

    # Defaults to a fresh timestamped folder under %TEMP%.
    [string]$TestRoot,

    # Colony .sav to load on the host. Without it the host stays at the main menu.
    [string]$SavePath,

    [int]$Port = 8080,

    [ValidateRange(0.0, 1.0)]
    [double]$Loss = 0,

    # Profile redirect: saves, preferences and mods.json go here after the main menu.
    [string]$KleiRoot,

    [switch]$NoClient,
    [switch]$RecreateJunction,

    [int]$HostStartTimeoutSeconds = 180,
    [switch]$PassThru
)

$ErrorActionPreference = 'Stop'

function Resolve-GameExe([string]$root) {
    $exe = Join-Path $root 'OxygenNotIncluded.exe'
    if (-not (Test-Path -LiteralPath $exe)) {
        throw "OxygenNotIncluded.exe not found under '$root'. Pass -GamePath."
    }
    return $exe
}

function Ensure-Junction([string]$link, [string]$target, [switch]$recreate) {
    $item = Get-Item -LiteralPath $link -Force -ErrorAction SilentlyContinue
    if ($item -and $recreate) {
        # Directory.Delete(link, recursive: false) removes the junction, not the target.
        [System.IO.Directory]::Delete($link, $false)
        $item = $null
    }
    if ($item) {
        if ($item.LinkType -eq 'Junction' -and $item.Target -and $item.Target -ne $target) {
            throw "'$link' is a junction to '$($item.Target)', expected '$target'. Pass -RecreateJunction."
        }
        return
    }
    if ($link -eq $target) { return }

    $parent = Split-Path -Parent $link
    if ($parent -and -not (Test-Path -LiteralPath $parent)) {
        New-Item -ItemType Directory -Path $parent | Out-Null
    }
    cmd /c mklink /J "$link" "$target" | Out-Null
    if ($LASTEXITCODE -ne 0) { throw "mklink /J '$link' '$target' failed with exit code $LASTEXITCODE." }
}

function Set-HarnessEnvironment([string]$testDir) {
    $env:MOVETHISHERE_TEST_DIR = $testDir
    $env:ONI_TOGETHER_TEST_DIR = $testDir
    $env:ONI_TOGETHER_TEST_LOSS = $Loss.ToString([System.Globalization.CultureInfo]::InvariantCulture)
    if ($KleiRoot) { $env:ONI_TOGETHER_KLEI_ROOT = $KleiRoot }
    else { Remove-Item Env:ONI_TOGETHER_KLEI_ROOT -ErrorAction SilentlyContinue }
}

function Start-Oni([string]$exe, [string]$workingDir, [string]$logPath, [string]$auto) {
    if ($auto) { $env:ONI_TOGETHER_AUTO = $auto }
    else { Remove-Item Env:ONI_TOGETHER_AUTO -ErrorAction SilentlyContinue }

    $process = Start-Process -FilePath $exe -WorkingDirectory $workingDir -PassThru `
        -ArgumentList @('-logFile', "`"$logPath`"")
    Write-Host "started $exe (pid=$($process.Id)) workingDir=$workingDir log=$logPath"
    return $process
}

function Wait-LogPattern([string]$logPath, [string]$pattern, [int]$timeoutSeconds) {
    $deadline = (Get-Date).AddSeconds($timeoutSeconds)
    while ((Get-Date) -lt $deadline) {
        if (Test-Path -LiteralPath $logPath) {
            $match = Select-String -LiteralPath $logPath -Pattern $pattern -Quiet -ErrorAction SilentlyContinue
            if ($match) { return $true }
        }
        Start-Sleep -Milliseconds 500
    }
    return $false
}

$gameExe = Resolve-GameExe $GamePath
if (-not $TestRoot) {
    $TestRoot = Join-Path $env:TEMP ('mth_test_' + (Get-Date -Format 'yyyyMMdd_HHmmss'))
}
New-Item -ItemType Directory -Path $TestRoot -Force | Out-Null

$hostDir = Join-Path $TestRoot 'host'
$clientDir = Join-Path $TestRoot 'client'
New-Item -ItemType Directory -Path $hostDir, $clientDir -Force | Out-Null

$hostLog = Join-Path $TestRoot 'host.log'
$clientLog = Join-Path $TestRoot 'client.log'

# Same emulated Steam account as the manual recipe: Steam lobbies stay unusable,
# LAN 127.0.0.1 is the transport.
$env:SteamAppId = '457140'
$env:SteamGameId = '457140'
$env:SteamClientLaunch = '1'
$env:SteamPath = 'C:\Program Files (x86)\Steam'

if ($SavePath) {
    if (-not (Test-Path -LiteralPath $SavePath)) { throw "Save file not found: $SavePath" }
    $SavePath = (Resolve-Path -LiteralPath $SavePath).Path
    $hostAuto = "host|$SavePath|127.0.0.1|$Port"
} else {
    Write-Warning 'No -SavePath: the host will stay at the main menu (harness only).'
    $hostAuto = $null
}

$state = [ordered]@{
    testRoot  = (Resolve-Path -LiteralPath $TestRoot).Path
    port      = $Port
    loss      = $Loss
    gameExe   = $gameExe
    save      = $SavePath
    kleiRoot  = $KleiRoot
    startedAt = (Get-Date).ToString('o')
    host      = $null
    client    = $null
}

Set-HarnessEnvironment $hostDir
# $host is a read-only automatic variable in PowerShell; use $hostProcess.
$hostProcess = Start-Oni $gameExe $GamePath $hostLog $hostAuto
$state.host = [ordered]@{ pid = $hostProcess.Id; log = $hostLog; testDir = $hostDir }

if ($hostAuto) {
    Write-Host "waiting for the host to start the LAN server (up to ${HostStartTimeoutSeconds}s)..."
    if (-not (Wait-LogPattern $hostLog 'Game Server started' $HostStartTimeoutSeconds)) {
        Write-Warning "host log never showed 'Game Server started'. Check $hostLog"
    }
}

if (-not $NoClient) {
    $clientExe = $gameExe
    if ($ClientPath -ne $GamePath) {
        Ensure-Junction $ClientPath $GamePath -RecreateJunction:$RecreateJunction
        $clientExe = Resolve-GameExe $ClientPath
        $clientWorkingDir = $ClientPath
    } else {
        $clientWorkingDir = $GamePath
    }

    Set-HarnessEnvironment $clientDir
    $clientProcess = Start-Oni $clientExe $clientWorkingDir $clientLog "join|127.0.0.1|$Port"
    $state.client = [ordered]@{ pid = $clientProcess.Id; log = $clientLog; testDir = $clientDir }
}

$statePath = Join-Path $TestRoot 'state.json'
$state | ConvertTo-Json -Depth 5 | Set-Content -LiteralPath $statePath -Encoding utf8

Write-Host ''
Write-Host "test root : $TestRoot"
Write-Host "state     : $statePath"
Write-Host "host log  : $hostLog"
if (-not $NoClient) { Write-Host "client log: $clientLog" }
Write-Host ''
Write-Host 'Next:'
Write-Host "  .\scripts\harness.ps1 -TestRoot `"$TestRoot`" -Instance host -Send 'hp status' -Wait"
Write-Host "  .\scripts\harness.ps1 -TestRoot `"$TestRoot`" -Instance client -Send 'hp list' -Wait"

if ($PassThru) { [pscustomobject]$state }
