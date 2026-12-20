<#
.SYNOPSIS
    Prepare, verify or update an existing Oxygen Not Included Workshop item.
.DESCRIPTION
    Prepare is offline and prints a VDF path. Verify downloads the public copy.
    Publish skips identical content. Use -Desktop with the signed-in Steam client
    or supply -Account for SteamCMD. No password is read by this script.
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
    [string]$SteamCmd = "$env:LOCALAPPDATA\SteamCMD\steamcmd.exe",
    [string]$GameManaged
)

$ErrorActionPreference = 'Stop'
$root = Split-Path -Parent $PSScriptRoot
$appId = '457140'
$files = @('mod.yaml', 'mod_info.yaml', 'preview.png')
if ($Mod -eq 'MoveThisHere') {
    $item = '3851614451'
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
    if ($download.PSIsContainer) {
        $remote = Get-FolderHashes $download.FullName
        # On migration Steam leaves the previous ZIP alongside the new manifest's files.
        foreach ($name in @($remote.Keys)) {
            if ($name -match '^[0-9]+_legacy\.bin$') {
                Write-Host "Ignoring old Steam cache file $name."
                $remote.Remove($name)
            }
        }
    } else {
        Write-Host "Item $item uses the Klei legacy ZIP format."
        $remote = Get-LegacyHashes $download.FullName
    }
    if (!$remote.Count) { throw "Empty Workshop download for $item." }
    $different = @($local.Keys + $remote.Keys | Sort-Object -Unique | Where-Object { $local[$_] -ne $remote[$_] })
    if ($different.Count) {
        Write-Host "Different files: $($different -join ', ')"
        return $false
    }
    Write-Host "Verified $item ($Mod): $($local.Count) matching SHA-256 hashes."
    return $true
}

$buildArgs = @('-Configuration', 'Release', '-Test')
if ($GameManaged) { $buildArgs += @('-GameManaged', $GameManaged) }
& "$root\build.cmd" @buildArgs
if ($LASTEXITCODE) { throw 'Release build or tests failed.' }

# Only copy known payload files. Keep the VDF outside the upload directory.
$source = Join-Path $root "dist\$Mod"
$work = Join-Path ([IO.Path]::GetTempPath()) ("oni-workshop-" + [guid]::NewGuid().ToString('N'))
$content = Join-Path $work $Mod
foreach ($name in $files) {
    $target = Join-Path $content $name
    New-Item -ItemType Directory -Path (Split-Path -Parent $target) -Force | Out-Null
    Copy-Item -LiteralPath (Join-Path $source $name) -Destination $target
}
$local = Get-FolderHashes $content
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
Write-Host "Update VDF: $vdf"
if ($Action -eq 'Prepare') { return }

if ($Desktop) {
    if ($Account) { throw '-Desktop uses the active Steam client account. Omit -Account.' }
    if (!$GameManaged) {
        $GameManaged = "${env:ProgramFiles(x86)}\Steam\steamapps\common\OxygenNotIncluded\OxygenNotIncluded_Data\Managed"
    }
    . "$PSScriptRoot\workshop-desktop.ps1"
    Invoke-DesktopWorkshop -Managed $GameManaged -GameId $appId -ItemId $item -Directory $content -Publish:($Action -eq 'Publish')
    return
}

$SteamCmd = (Get-Item -LiteralPath $SteamCmd).FullName
if (Test-WorkshopContent (Get-SteamCmdDownload)) {
    if ($Action -eq 'Publish') { Write-Host 'No changes. Skipped upload.' }
    return
}
if ($Action -eq 'Verify') { throw "Public Workshop content differs from $Mod." }
if (!$Account -or $Account -eq 'anonymous') { throw 'Specify a Steam login with update permission using -Account.' }

Write-Host "Submitting $Mod to existing item $item."
# Some SteamCMD versions only print "Success." without an ID. Verify the actual item.
Invoke-WorkshopCommand $Account @('+workshop_build_item', $vdf) | Out-Null
Write-Host "Checking the public copy of $item after submission."
if (!(Test-WorkshopContent (Get-SteamCmdDownload))) {
    throw 'Public copy does not match yet. Retry Verify after propagation, not Publish.'
}
