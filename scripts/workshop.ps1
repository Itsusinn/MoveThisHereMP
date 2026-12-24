<#
.SYNOPSIS
    Prepare, verify or update an existing Oxygen Not Included Workshop item.
.DESCRIPTION
    Items use the Klei legacy ZIP format. Prepare is offline and prints the
    staged ZIP and VDF. Desktop publishing uploads the ZIP through the signed-in
    Steam client's legacy RemoteStorage API; SteamCMD is only used for Verify.
#>
[CmdletBinding()]
param(
    [Parameter(Mandatory)]
    [ValidateSet('MoveThisHere', 'OniMutiplayerPatch')]
    [string]$Mod,
    [ValidateSet('Prepare', 'Verify', 'Publish')]
    [string]$Action = 'Prepare',
    [ValidatePattern('^[A-Za-z0-9_]+$')]
    [string]$Account,
    [switch]$Desktop,
    [switch]$NoBuild,
    [string]$SteamCmd = "$env:LOCALAPPDATA\SteamCMD\steamcmd.exe",
    [string]$GameManaged
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$appId = '457140'
$files = @('mod.yaml', 'mod_info.yaml', 'preview.png')
if ($Mod -eq 'MoveThisHere') {
    $item = '3860247527'
    $files += @('MoveThisHere.dll', 'MoveThisHere.pdb', 'ONI_Together_API.dll',
        'locales/en.po', 'locales/zh.po', 'anim/assets/haulingpoint/haulingpoint_0.png',
        'anim/assets/haulingpoint/haulingpoint_anim.bytes', 'anim/assets/haulingpoint/haulingpoint_build.bytes')
} else {
    $item = '3858840375'
    $files += 'OniMutiplayerPatch.dll'
}

function Get-FolderHashes([string]$Directory) {
    $hashes = @{}
    $prefix = $Directory.TrimEnd('\', '/') + '\'
    foreach ($file in Get-ChildItem -LiteralPath $Directory -Recurse -File -Force) {
        $name = $file.FullName.Substring($prefix.Length).Replace('\', '/')
        $hashes.Add($name, (Get-FileHash -LiteralPath $file.FullName).Hash)
    }
    return $hashes
}

function Get-LegacyHashes([string]$Archive) {
    # The Klei uploader publishes a single ZIP. Compare entries without extracting them.
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $zip = [IO.Compression.ZipFile]::OpenRead($Archive)
    $hashes = @{}
    try {
        foreach ($entry in $zip.Entries) {
            if (!$entry.Name) { continue }
            $stream = $entry.Open()
            try { $hashes.Add($entry.FullName.Replace('\', '/'), (Get-FileHash -InputStream $stream).Hash) }
            finally { $stream.Dispose() }
        }
    } finally { $zip.Dispose() }
    return $hashes
}

function New-LegacyZip([string]$Content, [string]$ZipPath) {
    Add-Type -AssemblyName System.IO.Compression.FileSystem
    $prefix = $Content.TrimEnd([char[]]@('\', '/')) + [IO.Path]::DirectorySeparatorChar
    $archive = [IO.Compression.ZipFile]::Open($ZipPath, [IO.Compression.ZipArchiveMode]::Create)
    try {
        foreach ($file in Get-ChildItem -LiteralPath $Content -Recurse -File -Force) {
            $name = $file.FullName.Substring($prefix.Length).Replace('\', '/')
            [void][IO.Compression.ZipFileExtensions]::CreateEntryFromFile(
                $archive, $file.FullName, $name, [IO.Compression.CompressionLevel]::Optimal)
        }
    } finally { $archive.Dispose() }
}

function Invoke-WorkshopCommand([string]$Login, [string[]]$Command) {
    Push-Location (Split-Path -Parent $SteamCmd)
    try {
        $output = & $SteamCmd '+@ShutdownOnFailedCommand' '1' '+@NoPromptForPassword' '1' '+login' $Login @Command '+quit'
        $code = $LASTEXITCODE
        $errors = $output | Where-Object { $_ -match 'ERROR!|FAILED \(' }
        if ($code -ne 0 -or $errors) {
            throw "SteamCMD $($Command[0]) failed (exit $code). $errors"
        }
        return $output -join [Environment]::NewLine
    } finally { Pop-Location }
}

function Get-SteamCmdDownload {
    $login = if ($Account) { $Account } else { 'anonymous' }
    $log = Invoke-WorkshopCommand $login @('+workshop_download_item', $appId, $item, 'validate')
    if ($log -notmatch "Success\. Downloaded item $item to ""([^""]+)""") {
        throw "No download confirmation for $item. Check SteamCMD logs\workshop_log.txt."
    }
    return Get-Item -LiteralPath $Matches[1]
}

function Test-WorkshopContent($download) {
    # ONI only installs legacy ZIP items (`*_legacy.bin`). A directory of
    # unpacked files is a manifest item and must not be published for ONI.
    $archive = $null
    if ($download.PSIsContainer) {
        $archive = Get-ChildItem -LiteralPath $download.FullName -File -Filter '*_legacy.bin' |
            Sort-Object LastWriteTime -Descending | Select-Object -First 1
    } else {
        $archive = $download
    }
    if (!$archive) {
        throw "Workshop item $item is not a Klei legacy ZIP (no *_legacy.bin). ONI only accepts legacy ZIP items."
    }
    Write-Host "Item $item uses the Klei legacy ZIP format."
    $remote = Get-LegacyHashes $archive.FullName
    if (!$remote.Count) { throw "Empty Workshop archive for $item." }
    $different = @($local.Keys + $remote.Keys | Sort-Object -Unique | Where-Object { $local[$_] -ne $remote[$_] })
    if ($different.Count) {
        Write-Host "Different files: $($different -join ', ')"
        return $false
    }
    Write-Host "Verified $item ($Mod): $($local.Count) matching SHA-256 hashes."
    return $true
}

if (!$NoBuild) {
    $buildArgs = @('-Configuration', 'Release', '-Test')
    if ($GameManaged) { $buildArgs += @('-GameManaged', $GameManaged) }
    & "$root\build.cmd" @buildArgs
    if ($LASTEXITCODE) { throw 'Release build or tests failed.' }
}

# Only copy known payload files. Keep the VDF and ZIP outside the upload directory.
$source = Join-Path $root "dist\$Mod"
$work = Join-Path ([IO.Path]::GetTempPath()) ("oni-workshop-" + [guid]::NewGuid().ToString('N'))
$content = Join-Path $work $Mod
foreach ($name in $files) {
    $target = Join-Path $content $name
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination $target
}
$local = Get-FolderHashes $content
$zip = Join-Path $work "$Mod.zip"
New-LegacyZip $content $zip
$vdf = Join-Path $work "$Mod.vdf"
$config = @"
"workshopitem"
{
    "appid" "$appId"
    "publishedfileid" "$item"
    "contentfolder" "$($content.Replace('\','/'))"
}
"@
[IO.File]::WriteAllText($vdf, $config, [Text.UTF8Encoding]::new($false))
Write-Host "Legacy ZIP: $zip"
Write-Host "Update VDF: $vdf"
if ($Action -eq 'Prepare') { return }

if ($Desktop) {
    if ($Account) { throw '-Desktop uses the active Steam client account. Omit -Account.' }
    if (!$GameManaged) {
        $GameManaged = "${env:ProgramFiles(x86)}\Steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed"
    }
    . "$PSScriptRoot\workshop-desktop.ps1"
    Invoke-DesktopWorkshop -Managed $GameManaged -GameId $appId -ItemId $item -Directory $content -Zip $zip -Publish:($Action -eq 'Publish')
    return
}

if ($Action -eq 'Publish') {
    throw 'ONI Workshop items require the legacy ZIP upload through the signed-in desktop Steam client. Rerun with -Desktop.'
}

$SteamCmd = (Get-Item -LiteralPath $SteamCmd).FullName
if (Test-WorkshopContent (Get-SteamCmdDownload)) {
    Write-Host 'Verified current Workshop content.'
    return
}
if ($Action -eq 'Verify') { throw "Public Workshop content differs from $Mod." }
