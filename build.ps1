# Build both mods and optionally run their tests. Prefer the local SDK when available.
param(
    [string]$ONIPath = "C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded",
    [string]$Configuration = "Debug",
    [string]$GameManaged,
    [switch]$Test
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
if (-not (Test-Path -LiteralPath $dotnet -PathType Leaf)) {
    $dotnet = (Get-Command dotnet -CommandType Application -TotalCount 1 -ErrorAction Stop).Source
}

$buildArgs = @("-c", $Configuration, "/p:ONIPath=$ONIPath")
if ($GameManaged) {
    $referenceDirectory = (Resolve-Path -LiteralPath $GameManaged).Path
    $buildArgs += "/p:GameManaged=$referenceDirectory"
}

foreach ($mod in "MoveThisHere", "OniMutiplayerPatch") {
    $project = Join-Path $root "$mod\$mod.csproj"
    & $dotnet build $project @buildArgs
    if ($LASTEXITCODE -ne 0) {
        exit $LASTEXITCODE
    }
}

if (-not $Test) {
    exit 0
}

$testProject = Join-Path $root "tests\MoveThisHere.Tests\MoveThisHere.Tests.csproj"
$modFolder = Join-Path $root "dist\MoveThisHere"
& $dotnet run --project $testProject -c $Configuration -- $modFolder
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$multiplayerTests = Join-Path $root "tests\MoveThisHere.Multiplayer.Tests\MoveThisHere.Multiplayer.Tests.csproj"
& $dotnet run --project $multiplayerTests -c $Configuration
if ($LASTEXITCODE -ne 0) {
    exit $LASTEXITCODE
}

$patchTests = Join-Path $root "tests\OniMutiplayerPatch.Tests\OniMutiplayerPatch.Tests.csproj"
& $dotnet run --project $patchTests -c $Configuration -- (Join-Path $root "dist\OniMutiplayerPatch")
exit $LASTEXITCODE
