# Loaded by workshop.ps1 after the release payload has been staged. Uses the
# matching Steamworks.NET and native libraries shipped with the game.
# Publishing uses the legacy RemoteStorage ZIP API so ONI items keep their
# `*_legacy.bin` format. The upload runs in a child process with the uploader
# AppID because SteamAPI fixes its AppID on the first Init in a process.
using namespace System.Runtime.InteropServices

param(
    [ValidateSet('None', 'Upload')]
    [string]$WorkshopDesktopMode = 'None'
)

$uploaderId = 636750
$script:steamLibraryLoaded = $false

function Wait-SteamResult($Call, [type]$ResultType) {
    if (!$Call.m_SteamAPICall) { throw "Steam rejected the request for $ResultType." }
    $failed = $false
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (![Steamworks.SteamUtils]::IsAPICallCompleted($Call, [ref]$failed)) {
        if ($timer.Elapsed.TotalSeconds -ge 120) { throw "Timed out waiting for $ResultType. Verify before retrying." }
        Start-Sleep -Milliseconds 100
    }

    # Read the callback using the layout and ID from the game's managed wrapper.
    $size = [Marshal]::SizeOf([type]$ResultType)
    $buffer = [Marshal]::AllocHGlobal($size)
    try {
        if ($failed -or ![Steamworks.SteamUtils]::GetAPICallResult($Call, $buffer, $size, $ResultType::k_iCallback, [ref]$failed) -or $failed) {
            throw "Steam could not return $ResultType. Verify before retrying."
        }
        return [Marshal]::PtrToStructure($buffer, [type]$ResultType)
    } finally { [Marshal]::FreeHGlobal($buffer) }
}

function Get-SteamNative([string]$Managed) {
    if ($IsWindows) {
        return Join-Path (Split-Path -Parent $Managed) 'Plugins\x86_64\steam_api64.dll'
    }
    if ($IsLinux) {
        $linux = Join-Path (Split-Path -Parent $Managed) 'Plugins/AnyCPU/libsteam_api.so'
        if (Test-Path -LiteralPath $linux) { return $linux }
        return Join-Path (Split-Path -Parent $Managed) 'Plugins/x86_64/libsteam_api.so'
    }
    throw 'Desktop Workshop publishing supports Windows and Linux only.'
}

function Initialize-SteamLibrary([string]$Managed) {
    if ($script:steamLibraryLoaded) { return }
    $Managed = (Get-Item -LiteralPath $Managed).FullName
    $native = Get-SteamNative $Managed
    if (!(Test-Path -LiteralPath $native)) { throw "Missing Steam native library: $native" }
    [void][NativeLibrary]::Load($native)
    [void][Reflection.Assembly]::LoadFrom((Join-Path $Managed 'com.rlabrecque.steamworks.net.dll'))
    $script:steamLibraryLoaded = $true
}

function Open-WorkshopSession([uint32]$App) {
    $env:SteamAppId = $env:SteamGameId = "$App"
    # Linux Steambox APIs prefer steam_appid.txt over an in-process environment update.
    $appDir = Join-Path ([IO.Path]::GetTempPath()) "oni-steam-appid-$PID"
    New-Item -ItemType Directory -Path $appDir -Force | Out-Null
    [IO.File]::WriteAllText((Join-Path $appDir 'steam_appid.txt'), "$App")
    $oldDir = [Environment]::CurrentDirectory
    [Environment]::CurrentDirectory = $appDir
    try {
        if (![Steamworks.SteamAPI]::Init()) { throw "Cannot initialize Steam for AppID $App. Sign in to desktop Steam first." }
    } finally { [Environment]::CurrentDirectory = $oldDir }
    if ([Steamworks.SteamUtils]::GetAppID().m_AppId -ne $App -or ![Steamworks.SteamUser]::BLoggedOn()) {
        [Steamworks.SteamAPI]::Shutdown()
        throw "Expected a signed-in Steam session for AppID $App."
    }
}

function Get-WorkshopDetails {
    $call = [Steamworks.SteamUGC]::RequestUGCDetails($fileId, 0)
    $details = (Wait-SteamResult $call ([Steamworks.SteamUGCRequestUGCDetailsResult_t])).m_details
    if ($details.m_eResult -ne [Steamworks.EResult]::k_EResultOK -or $details.m_nPublishedFileId.m_PublishedFileId -ne $ItemId -or
        $details.m_nConsumerAppID.m_AppId -ne $GameId -or $details.m_nCreatorAppID.m_AppId -ne $uploaderId) {
        throw "Could not confirm ONI Workshop item $ItemId ($($details.m_eResult))."
    }
    return $details
}

function Get-DesktopDownload([uint32]$NewerThan = 0) {
    Open-WorkshopSession $GameId
    try {
        $timer = [Diagnostics.Stopwatch]::StartNew()
        do {
            $details = Get-WorkshopDetails
            if ($details.m_rtimeUpdated -gt $NewerThan) { break }
            if ($timer.Elapsed.TotalSeconds -ge 90) { throw "Workshop still reports the old revision. Retry Verify." }
            Start-Sleep -Seconds 2
        } while ($true)

        # A completed submission can precede the client's new revision. Only
        # compare an installed, idle download matching the queried revision.
        [uint64]$bytes = 0
        [uint32]$stamp = 0
        [string]$path = ''
        $busy = [Steamworks.EItemState]::k_EItemStateDownloading -bor [Steamworks.EItemState]::k_EItemStateDownloadPending
        $installed = [Steamworks.EItemState]::k_EItemStateInstalled
        $mask = $busy -bor $installed -bor [Steamworks.EItemState]::k_EItemStateNeedsUpdate
        $timer.Restart()
        do {
            if (![Steamworks.SteamUGC]::DownloadItem($fileId, $true)) { throw "Steam rejected the download of $ItemId." }
            do {
                Start-Sleep -Milliseconds 500
                $state = [Steamworks.SteamUGC]::GetItemState($fileId)
            } while (($state -band $busy) -and $timer.Elapsed.TotalSeconds -lt 120)
            if (($state -band $mask) -eq $installed -and
                [Steamworks.SteamUGC]::GetItemInstallInfo($fileId, [ref]$bytes, [ref]$path, 4096, [ref]$stamp) -and
                $stamp -eq $details.m_rtimeUpdated) {
                Write-Host "Downloaded item $ItemId revision $stamp ($bytes bytes)."
                return @{ Download = Get-Item -LiteralPath $path; Revision = $stamp }
            }
            Start-Sleep -Seconds 2
        } while ($timer.Elapsed.TotalSeconds -lt 120)
        throw "Steam did not install the current revision of $ItemId. Retry Verify."
    } finally { [Steamworks.SteamAPI]::Shutdown() }
}

function Publish-LegacyZip([string]$Managed, [uint32]$GameId, [uint64]$ItemId, [string]$ZipPath, [uint32]$ExpectedRevision) {
    Initialize-SteamLibrary $Managed
    $zip = Get-Item -LiteralPath $ZipPath
    $bytes = [IO.File]::ReadAllBytes($zip.FullName)
    $hash = (Get-FileHash -LiteralPath $zip.FullName -Algorithm SHA256).Hash
    $cloudName = "oni_${ItemId}_$($hash.Substring(0, 12).ToLowerInvariant()).zip"
    $fileId = [Steamworks.PublishedFileId_t]::new($ItemId)

    Open-WorkshopSession $uploaderId
    try {
        $before = Get-WorkshopDetails
        if ($before.m_rtimeUpdated -ne $ExpectedRevision) {
            throw 'The item changed during comparison. Review the new revision before publishing.'
        }

        Write-Host "Uploading legacy ZIP $cloudName ($($bytes.Length) bytes)."
        if (![Steamworks.SteamRemoteStorage]::FileWrite($cloudName, $bytes, $bytes.Length)) {
            throw "Steam rejected FileWrite for $cloudName."
        }
        $share = Wait-SteamResult ([Steamworks.SteamRemoteStorage]::FileShare($cloudName)) ([Steamworks.RemoteStorageFileShareResult_t])
        if ($share.m_eResult -ne [Steamworks.EResult]::k_EResultOK -or !$share.m_hFile.m_UGCHandle) {
            throw "FileShare failed for $cloudName ($($share.m_eResult))."
        }

        $update = [Steamworks.SteamRemoteStorage]::CreatePublishedFileUpdateRequest($fileId)
        if (!$update.m_PublishedFileUpdateHandle) { throw 'Steam rejected the published file update request.' }
        if (![Steamworks.SteamRemoteStorage]::UpdatePublishedFileFile($update, $cloudName)) {
            throw 'Steam rejected UpdatePublishedFileFile.'
        }
        $result = Wait-SteamResult ([Steamworks.SteamRemoteStorage]::CommitPublishedFileUpdate($update)) ([Steamworks.RemoteStorageUpdatePublishedFileResult_t])
        Write-Host "CommitPublishedFileUpdate $($result.m_eResult)"
        if ($result.m_bUserNeedsToAcceptWorkshopLegalAgreement) { throw 'Steam requires acceptance of the Workshop agreement.' }
        if ($result.m_eResult -ne [Steamworks.EResult]::k_EResultOK -or $result.m_nPublishedFileId.m_PublishedFileId -ne $ItemId) {
            throw "Steam did not confirm the update to $ItemId. Verify before retrying."
        }
    } finally { [Steamworks.SteamAPI]::Shutdown() }
}

function Invoke-DesktopWorkshop([string]$Managed, [uint32]$GameId, [uint64]$ItemId, [string]$Directory, [string]$Zip, [switch]$Publish) {
    if ($PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {
        throw 'Desktop Steam requires 64-bit PowerShell 7.'
    }
    $Managed = (Get-Item -LiteralPath $Managed).FullName
    Initialize-SteamLibrary $Managed
    $fileId = [Steamworks.PublishedFileId_t]::new($ItemId)
    if ($Publish) {
        $current = Get-DesktopDownload
        if (Test-WorkshopContent $current.Download) {
            Write-Host 'No changes. Skipped upload.'
            return
        }

        $pwsh = [Environment]::ProcessPath
        $script = Join-Path $PSScriptRoot 'workshop-desktop.ps1'
        $oldApp = $env:SteamAppId
        $oldGame = $env:SteamGameId
        $env:ONI_WORKSHOP_MANAGED = $Managed
        $env:ONI_WORKSHOP_GAME_ID = "$GameId"
        $env:ONI_WORKSHOP_ITEM_ID = "$ItemId"
        $env:ONI_WORKSHOP_ZIP = $Zip
        $env:ONI_WORKSHOP_EXPECTED_REVISION = "$($current.Revision)"
        try {
            $env:SteamAppId = "$uploaderId"
            $env:SteamGameId = "$uploaderId"
            & $pwsh -NoLogo -NoProfile -NonInteractive -File $script -WorkshopDesktopMode Upload
            if ($LASTEXITCODE -ne 0) { throw "Legacy ZIP upload failed with exit code $LASTEXITCODE." }
        } finally {
            $env:SteamAppId = $oldApp
            $env:SteamGameId = $oldGame
        }

        $published = Get-DesktopDownload -NewerThan $current.Revision
        if (!(Test-WorkshopContent $published.Download)) {
            throw "Uploaded item $ItemId differs from the tested build. Retry Verify before publishing again."
        }
        return
    }

    $current = Get-DesktopDownload
    if (!(Test-WorkshopContent $current.Download)) {
        throw "Workshop item $ItemId differs from the tested build."
    }
}

function Invoke-LegacyUploadFromEnvironment {
    Publish-LegacyZip `
        -Managed $env:ONI_WORKSHOP_MANAGED `
        -GameId ([uint32]$env:ONI_WORKSHOP_GAME_ID) `
        -ItemId ([uint64]$env:ONI_WORKSHOP_ITEM_ID) `
        -ZipPath $env:ONI_WORKSHOP_ZIP `
        -ExpectedRevision ([uint32]$env:ONI_WORKSHOP_EXPECTED_REVISION)
}

if ($WorkshopDesktopMode -eq 'Upload') {
    try { Invoke-LegacyUploadFromEnvironment; exit 0 }
    catch { Write-Error $_; exit 1 }
}
