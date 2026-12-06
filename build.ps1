# Builds MoveThisHere with the SDK vendored in _tools\dotnet.
#
# The SDK, NuGet/MBuild temp and CLI home all live under the project so the
# build does not depend on whatever is on PATH or on a writable %TEMP%.
param(
    [string]$ONIPath = "C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded",
    [string]$Configuration = "Debug"
)

$ErrorActionPreference = "Stop"
$root = Split-Path -Parent $MyInvocation.MyCommand.Path
$cache = Join-Path $root "_tools\.cache"
$tmp = Join-Path $cache "tmp"
$cliHome = Join-Path $cache "cli-home"

New-Item -ItemType Directory -Force -Path $tmp, $cliHome | Out-Null

$env:TEMP = $tmp
$env:TMP = $tmp
$env:DOTNET_CLI_HOME = $cliHome
$env:DOTNET_NOLOGO = "1"
$env:DOTNET_CLI_TELEMETRY_OPTOUT = "1"

$dotnet = Join-Path $root "_tools\dotnet\dotnet.exe"
$project = Join-Path $root "source\MoveThisHere\MoveThisHere.csproj"

& $dotnet build $project -c $Configuration "/p:ONIPath=$ONIPath"
exit $LASTEXITCODE
