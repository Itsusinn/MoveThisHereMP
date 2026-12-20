# Loaded by workshop.ps1 after the release payload has been staged. Use the
# matching Steamworks.NET and native libraries shipped with the Windows game.
using namespace Steamworks
using namespace System.Runtime.InteropServices

function Wait-SteamResult($Call, [type]$ResultType) {
    if (!$Call.m_SteamAPICall) { throw "Steam rejected the request for $ResultType." }
    $failed = $false
    $timer = [Diagnostics.Stopwatch]::StartNew()
    while (![SteamUtils]::IsAPICallCompleted($Call, [ref]$failed)) {
        if ($timer.Elapsed.TotalSeconds -ge 120) { throw "Timed out waiting for $ResultType. Verify before retrying." }
        Start-Sleep -Milliseconds 100
    }

    # Read the callback using the layout and ID from the game's managed wrapper.
    $size = [Marshal]::SizeOf([type]$ResultType)
    $buffer = [Marshal]::AllocHGlobal($size)
    try {
        if ($failed -or ![SteamUtils]::GetAPICallResult($Call, $buffer, $size, $ResultType::k_iCallback, [ref]$failed) -or $failed) {
            throw "Steam could not return $ResultType. Verify before retrying."
        }
        return [Marshal]::PtrToStructure($buffer, [type]$ResultType)
    } finally { [Marshal]::FreeHGlobal($buffer) }
}

function Open-WorkshopSession([uint32]$App) {
    $env:SteamAppId = $env:SteamGameId = "$App"
    if (![SteamAPI]::Init()) { throw "Cannot initialize Steam for AppID $App. Sign in to desktop Steam first." }
    if ([SteamUtils]::GetAppID().m_AppId -ne $App -or ![SteamUser]::BLoggedOn()) {
        [SteamAPI]::Shutdown()
        throw "Expected a signed-in Steam session for AppID $App."
    }
}

function Get-WorkshopDetails {
    $call = [SteamUGC]::RequestUGCDetails($fileId, 0)
    $details = (Wait-SteamResult $call ([SteamUGCRequestUGCDetailsResult_t])).m_details
    if ($details.m_eResult -ne [EResult]::k_EResultOK -or $details.m_nPublishedFileId.m_PublishedFileId -ne $ItemId -or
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

        # A completed submission can precede the client's new manifest. Only
        # compare an installed, idle download matching the queried revision.
        [uint64]$bytes = 0
        [uint32]$stamp = 0
        [string]$path = ''
        $busy = [EItemState]::k_EItemStateDownloading -bor [EItemState]::k_EItemStateDownloadPending
        $installed = [EItemState]::k_EItemStateInstalled
        $mask = $busy -bor $installed -bor [EItemState]::k_EItemStateNeedsUpdate
        $timer.Restart()
        do {
            if (![SteamUGC]::DownloadItem($fileId, $true)) { throw "Steam rejected the download of $ItemId." }
            do {
                Start-Sleep -Milliseconds 500
                $state = [SteamUGC]::GetItemState($fileId)
            } while (($state -band $busy) -and $timer.Elapsed.TotalSeconds -lt 120)
            if (($state -band $mask) -eq $installed -and
                [SteamUGC]::GetItemInstallInfo($fileId, [ref]$bytes, [ref]$path, 4096, [ref]$stamp) -and
                $stamp -eq $details.m_rtimeUpdated) {
                Write-Host "Downloaded item $ItemId revision $stamp ($bytes bytes)."
                return @{ Download = Get-Item -LiteralPath $path; Revision = $stamp }
            }
            Start-Sleep -Seconds 2
        } while ($timer.Elapsed.TotalSeconds -lt 120)
        throw "Steam did not install the current revision of $ItemId. Retry Verify."
    } finally { [SteamAPI]::Shutdown() }
}

function Invoke-DesktopWorkshop([string]$Managed, [uint32]$GameId, [uint64]$ItemId, [string]$Directory, [switch]$Publish) {
    if ($PSVersionTable.PSVersion.Major -lt 7 -or ![Environment]::Is64BitProcess) {
        throw 'Desktop Steam requires 64-bit PowerShell 7.'
    }
    $Managed = (Get-Item -LiteralPath $Managed).FullName
    $native = Join-Path (Split-Path -Parent $Managed) 'Plugins\x86_64\steam_api64.dll'
    [void][NativeLibrary]::Load($native)
    [void][Reflection.Assembly]::LoadFrom((Join-Path $Managed 'com.rlabrecque.steamworks.net.dll'))
    $fileId = [PublishedFileId_t]::new($ItemId)
    $uploaderId = 636750
    $oldApp, $oldGame = $env:SteamAppId, $env:SteamGameId
    try {
        $current = Get-DesktopDownload
        if (Test-WorkshopContent $current.Download) {
            if ($Publish) { Write-Host 'No changes. Skipped upload.' }
            return
        }
        if (!$Publish) { throw "Workshop item $ItemId differs from the tested build." }

        Open-WorkshopSession $uploaderId
        try {
            if ((Get-WorkshopDetails).m_rtimeUpdated -ne $current.Revision) {
                throw 'The item changed during comparison. Review the new revision before publishing.'
            }
            Write-Host "Submitting content to existing Workshop item $ItemId."
            $update = [SteamUGC]::StartItemUpdate([AppId_t]::new($GameId), $fileId)
            if (!$update.m_UGCUpdateHandle -or $update -eq [UGCUpdateHandle_t]::Invalid -or
                ![SteamUGC]::SetItemContent($update, $Directory)) { throw 'Steam rejected the item update.' }
            $call = [SteamUGC]::SubmitItemUpdate($update, $null)
            $result = Wait-SteamResult $call ([SubmitItemUpdateResult_t])
            Write-Host "SubmitItemUpdate $($result.m_eResult)"
            if ($result.m_bUserNeedsToAcceptWorkshopLegalAgreement) { throw 'Steam requires acceptance of the Workshop agreement.' }
            if ($result.m_eResult -ne [EResult]::k_EResultOK -or $result.m_nPublishedFileId.m_PublishedFileId -ne $ItemId) {
                throw "Steam did not confirm the update to $ItemId. Verify before retrying."
            }
        } finally { [SteamAPI]::Shutdown() }

        $published = Get-DesktopDownload -NewerThan $current.Revision
        if (!(Test-WorkshopContent $published.Download)) {
            throw "Uploaded item $ItemId differs from the tested build. Retry Verify before publishing again."
        }
    } finally {
        $env:SteamAppId, $env:SteamGameId = $oldApp, $oldGame
    }
}
