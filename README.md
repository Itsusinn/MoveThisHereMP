# MoveThisHere

Temporary designations to move exact amounts of solids, liquids, and gases to any spot on the map — a mod for [Oxygen Not Included](https://store.steampowered.com/app/457140/).

This is a fork of DoctorFeelGoodMD's [Move This Here](https://github.com/DoctorFeelGoodMD/OxygenNotIncluded-Mods) with native multiplayer support for [ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126) **0.9.1-alpha** via `ONI_Together_API` 0.8.1. Single player works without ONI Together.

> **Note:** Do not enable this mod alongside the original *Move This Here*. Both add the same building and will conflict. This fork uses its own `staticID` (`MoveThisHereMP`) — disable the original mod before enabling this one.

For general ONI Together fixes, see [OniMutiplayerPatch](OniMutiplayerPatch/README.md). It is packaged separately and can run without MoveThisHere.

## Features

The mod adds one temporary building, the **Hauling Point**, designed for fast, precise relocation rather than permanent storage:

- **Free and instant:** Costs no materials, requires no research, builds immediately, can share a cell with other buildings, and can be placed in mid-air.
- **Vanilla Move To** and Hauling Points share one destination slot. Remove all Hauling Points on a cell before moving an item there. If an item is already on its way, wait for delivery or cancel the move before placing a Hauling Point. Duplicants can still walk to that cell.
- **Solids, liquids, and gases:** Uses a storage-style filter and Storing chores to collect selected materials. Stored items are one-way and are reclaimed by removing the marker.
- **Instant drop on removal:** Clicking **Remove** (or using the deconstruct tool) deletes the marker immediately and drops its contents on that cell.
- **Gram-level capacity:** Adjust maximum capacity down to 1 g (useful for liquid locks). Capacities below 0.1 kg may display as rounded values in ONI's UI, but duplicants still deliver the exact configured amount.
- **User-menu toggles:**
  - **Auto-Bottle** — allow duplicants to draw from liquid and gas hand pumps. When off, both kinds are blocked, including for settings applied by copy settings or a blueprint.
  - **Auto-Drop** — remove the marker and drop its contents when stored mass reaches at least 99% of a positive capacity. The simulation checks once per second.
  - **Auto-Spill** — release liquids and gases directly into the world on removal instead of dropping bottles or canisters.
- **Localization:** Includes English (`en.po`) and Chinese (`zh.po`) translations.

## Multiplayer

When ONI Together is installed, host and clients stay in sync for:

- placement (including cells already occupied by another building),
- removal and Auto-Drop self-destruct,
- capacity slider and all three user-menu toggles (**Auto-Bottle**, **Auto-Drop**, **Auto-Spill**),
- stored contents, fill meter, and an independent material filter for each marker on a shared cell,
- default and custom Hauling Point names. New multiplayer markers use `HaulingPoint #1`, `HaulingPoint #2`, etc. in every language. Single-player names remain localized.

All players must run the same versions of **ONI Together** and **MoveThisHere**. See [Multiplayer design](#multiplayer-design) for architecture details, sync coverage, known limitations, and the [in-game test plan](#in-game-test-plan).

## Install

Copy `dist/MoveThisHere` into:

```
Documents\Klei\OxygenNotIncluded\mods\Local\
```

Then enable **Move This Here (Multiplayer)** in the in-game mod list (and disable the original *Move This Here* if installed). `ONI_Together_API.dll` is bundled inside `dist/MoveThisHere/`, so the mod loads cleanly even when ONI Together is not installed.

## Build and test

Requires the .NET 8 SDK (`global.json` pins `8.0.100` with `rollForward: latestFeature`). `build.cmd` wraps `build.ps1`, prefers `_tools\dotnet\dotnet.exe` when present (otherwise using `dotnet` from `PATH`), and defaults to the game's standard Windows Steam path (`C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded`).

```powershell
# Debug build -> dist/MoveThisHere/ and dist/OniMutiplayerPatch/
build.cmd

# Release build + automated tests
build.cmd -Configuration Release -Test

# Specify a non-default Oxygen Not Included install directory
build.cmd -ONIPath "D:\SteamLibrary\steamapps\common\OxygenNotIncluded"

# Or point directly at a folder containing the game's Managed reference assemblies
build.cmd -GameManaged "C:\path\to\Managed"
```

You can also invoke `dotnet build` directly, or open `MoveThisHere.sln` (two mods and three test programs) in Visual Studio or Rider:

```powershell
dotnet build MoveThisHere.sln `
  /p:ONIPath="C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded"
```

On NixOS, `nix develop` provides the .NET 8 SDK and PowerShell 7 for building, running the tests and invoking `scripts/workshop.ps1`.

The build assembles a ready-to-use mod folder at `dist/MoveThisHere/` containing `MoveThisHere.dll`, `ONI_Together_API.dll`, `mod.yaml`, `mod_info.yaml`, `preview.png`, `anim/`, and `locales/`. Everything except the two DLLs is copied from `MoveThisHere/ModAssets/`, the single source for the mod's non-code files. `ONI_Together_API.dll` is vendored in `MoveThisHere/lib/` so no external NuGet feed is required.

The independent [OniMutiplayerPatch](OniMutiplayerPatch/README.md) project packages its own DLL, two YAML files and a preview in `dist/OniMutiplayerPatch/`. Each mod loads independently from its own folder. On Steam, [MoveThisHereMP](https://steamcommunity.com/sharedfiles/filedetails/?id=3860247527) lists [OniMutiplayerPatch](https://steamcommunity.com/sharedfiles/filedetails/?id=3858840375) as a required item.

Running with `-Test` builds both mods and executes three test suites.

1. **`tests/MoveThisHere.Tests`** — validates the assembled `dist/MoveThisHere/` folder and packet wire compatibility against the packaged DLLs, and checks each `workshop/desc*.txt` file for both mods against Steam's 8000-byte UTF-8 limit.
2. **`tests/MoveThisHere.Multiplayer.Tests`** — runs the multiplayer handlers against simulated game state and message delivery.
3. **`tests/OniMutiplayerPatch.Tests`** — checks the separate package and simulates ONI Together build orders, side screen callbacks and tile updates.

Placement, removal, and live sync across peers require in-game verification; see the [in-game test plan](#in-game-test-plan).

### Release MoveThisHere to Steam Workshop

On Windows, use `just`, 64-bit PowerShell 7 and the desktop Steam client signed in to an account with update permission. Set the version in `MoveThisHere/ModAssets/mod_info.yaml` before releasing. Run these commands from the repository root.

| Command | Action |
|---|---|
| `just test` | Build Release and run the tests offline. |
| `just verify` | Build, test and compare the Workshop download with the staged package by file name and SHA-256. |
| `just release` | Build, test and publish changed files to [MoveThisHereMP](https://steamcommunity.com/sharedfiles/filedetails/?id=3860247527), then download and verify the new revision. Matching files skip the upload. |

The desktop workflow uses Steamworks.NET from the game install. For another library path, run `./scripts/workshop.ps1 -Mod MoveThisHere -Action Publish -Desktop -GameManaged '<game>\OxygenNotIncluded_Data\Managed'` in PowerShell 7. If a submission succeeds but verification times out, run `just verify` again after Steam finishes distributing the update.

The release uploads a Klei legacy ZIP through the signed-in Steam client's `ISteamRemoteStorage` API so the item keeps its `*_legacy.bin` format; ONI rejects manifest items from the newer `ISteamUGC.SetItemContent` flow. The release updates the mod files only. Workshop titles, descriptions, cover images, dependencies and the standalone OniMutiplayerPatch item are managed separately.

### Workshop updates with SteamCMD

`Prepare` is offline and prints the staged legacy ZIP and VDF without contacting Steam. `Verify` downloads the public item with SteamCMD and fails if the file list, SHA-256 hashes or legacy ZIP format differ. Use `-SteamCmd` to specify another executable, `-GameManaged` to override the build references, or `-NoBuild` to reuse `dist/`.

```powershell
.\scripts\workshop.ps1 -Mod MoveThisHere -Action Prepare
.\scripts\workshop.ps1 -Mod MoveThisHere -Action Verify
.\scripts\workshop.ps1 -Mod OniMutiplayerPatch -Action Verify
```

Without `-Account`, downloads use anonymous access. Pass `-Account STEAM_LOGIN` if SteamCMD needs a signed-in account to read the item. `Publish` requires `-Desktop`; SteamCMD's `workshop_build_item` uses the manifest pipeline and cannot preserve legacy ZIP items. Descriptions, cover images, dependencies and tags remain separate.

```powershell
.\scripts\workshop.ps1 -Mod OniMutiplayerPatch -Action Publish -Desktop
```

### Scripted in-game testing

ONI Together and MoveThisHere each ship a file-driven test harness. OniMutiplayerPatch adds no harness. A developer can drive a real host/client pair without clicking the UI.

| Harness | Enabled by | Command file | Result file |
|---|---|---|---|
| ONI Together | `ONI_TOGETHER_TEST_DIR` | `commands.txt` | `results.txt` |
| MoveThisHere | `MOVETHISHERE_TEST_DIR` | `mth_commands.txt` | `mth_results.txt` |

Every command is one line in that instance's command file and gets exactly one result line appended; dumps are JSON files in the same directory. Nothing is polled or created unless the variable was set **before the game process started**, so a normal player is unaffected.

`scripts/launch-two-instances.ps1` starts the pair with the emulated Steam environment, one harness directory per instance, and the auto host/join flow; `scripts/harness.ps1` sends commands and waits for their result:

```powershell
# Host loads the given save and starts a LAN server; the client joins 127.0.0.1:8080.
.\scripts\launch-two-instances.ps1 -SavePath "<colony>.sav"

.\scripts\harness.ps1 -TestRoot "$env:TEMP\mth_test_<stamp>" -Instance host   -Send 'hp status' -Wait
.\scripts\harness.ps1 -TestRoot "$env:TEMP\mth_test_<stamp>" -Instance client -Send 'hp list'   -Wait
```

If the machine blocks unsigned local scripts, prefix both with `powershell -NoProfile -ExecutionPolicy Bypass -File`; when calling that way, put several commands in one string separated by `;`.

Harness commands (results are one line per command, so they can be asserted on):

| Command | Effect |
|---|---|
| `hp status` | role, session, host/client, local id, paused/speed, cycle, marker count |
| `hp list [cell]` | one line per marker: cell, name, capacity, stored mass, three toggles, NetId |
| `hp dump [name]` | JSON snapshot of every marker, including its material and stored items by prefab ID, to `<dir>\mth_<name>.json` |
| `hp build <cell> [drag]` | places a hauling point through `BuildTool.TryBuild`, the path a click takes; `drag` continues the drag that the previous build started, so a repeated event on the same cell is rejected by the tool (as it is for a real drag) |
| `hp vbuild <prefab> <cell> <element> [drag]` | places any building through `BuildTool.TryBuild`; `drag` continues the drag without re-activating the tool, for reproducing drag build packets |
| `hp vcount <prefab> <cell>` | counts blueprints and completed buildings of that prefab on the cell (previews excluded) |
| `hp vname <cell> [new]` | reads or sets the name of a regular building on the Building layer |
| `hp vfilter <cell> [add\|remove <tag>\|clear]` | reads or edits a regular building's material filter |
| `hp panel` | reads the active hauling point slider and numeric input directly from the side screen |
| `hp cap <cell> <name\|-> <kg>` | sets the capacity slider to an exact value |
| `hp toggle <cell> <name\|-> bottle\|drop\|spill <0\|1>` | presses the matching user-menu button |
| `hp rename <cell> <name> <new>` | renames through `UserNameable.SetName` (a client asks the host) |
| `hp remove <cell> <name>` | clicks Remove (a client asks the host; the host drops and broadcasts) |
| `hp fill <cell> <name> <element\|prefab> <kg>` | adds an element resource (or a prefab such as a bottled item) to the marker's storage |
| `hp store <cell> <name> <itemCell>` | moves the first item lying on `itemCell` into the marker through `Storage.Store`, the call a duplicant's delivery ends in (for delivery/drop tests that should not wait for a dupe) |
| `hp select <cell> <name>` | selects the marker, opening its side screen |
| `hp filter <cell> <name> [add\|remove <tag>\|clear]` | reads the sorted accepted material tags, or changes them through `TreeFilterable` and prints the immediate local result. Use internal names such as `SandStone` and `Water`. Read again on both peers after sync. |
| `hp tags <cell> <name>` | prints the marker's forbidden fetch tags (Auto-Bottle off → `LiquidSource,GasSource`) |
| `hp copy <srcCell> <srcName> <dstCell> <dstName>` | runs the copy-settings tool from one marker onto another |

ONI Together's own commands (`build`, `dig`, `deconstruct`, `sandbox`, `speed`, `pause`, `dump`, `census`, `hardsync`, ...) remain available in the same instance directory and cover vanilla placement and world edits. A typical sync assertion is to change something on one peer, then diff `hp dump` on both.

```powershell
$h = '.\scripts\harness.ps1'
& $h -TestRoot $root -Instance host   -Send 'hp build 145751' -Wait
& $h -TestRoot $root -Instance client -Send 'hp list 145751'  -Wait
& $h -TestRoot $root -Instance client -Send 'hp cap 145751 - 1500' -Wait
& $h -TestRoot $root -Instance both   -Send 'hp dump after'   -Wait
$points = { param($side) (Get-Content "$root\$side\mth_after.json" | ConvertFrom-Json).points }
Compare-Object (& $points host) (& $points client) `
  -Property cell, name, capacity, stored, selfDestruct, spill, allowBottle, netId
```

Notes:

- The scripts never move or write saves or `mods.json`; they only start processes. Pass `-KleiRoot <dir>` to send the game's profile there as well (the redirect begins at the main menu, so the real profile is still read during mod loading).
- Use a separate harness directory per instance; each harness tracks its own read offset.
- The mod harness also runs without ONI Together (single player), which scripts the "behaves like the original mod" checks as well as the multiplayer ones.
- Auto-hosting still goes through the game's own save load: if the save was made with a different mod set, the "mods differ" confirmation can appear and pause the simulation until someone clicks it.
- Wait for `hp status` to report `session=True` before driving gameplay commands; before that each instance runs as single player and nothing is synced.
- `hp build` selects the building in the plan screen, then calls `BuildTool.TryBuild`; the marker finishes spawning on the next frame, so wait briefly (or the first `hp list` may show an empty name and no NetId). `hp fill` spawns a real item and stores it; the host then broadcasts the marker's contents, so both peers converge on the same stored mass.
- Game logs timestamp in UTC while harness result lines use local time, so convert before correlating the two.

## Layout

```
MoveThisHere.sln                      two mods and three test programs
justfile                              test, verify and release MoveThisHere to Steam Workshop
MoveThisHere/                         the mod project (C# 9.0, netstandard2.1)
  Multiplayer/                        ONI Together integration (packets, Harmony patches, MP wrapper)
  Dev/                                file-driven test harness (inactive unless MOVETHISHERE_TEST_DIR is set)
  lib/ONI_Together_API.dll            vendored API assembly, shipped with the mod
  ModAssets/                          files shipped with the mod: mod.yaml, mod_info.yaml, preview.png, anim/, locales/
OniMutiplayerPatch/                   standalone ONI Together fixes (C# 9.0, netstandard2.1)
  ModAssets/                          mod.yaml, mod_info.yaml and preview.png for the patch
tests/MoveThisHere.Tests/             package, packet-compatibility and Workshop-text checks
tests/MoveThisHere.Multiplayer.Tests/ simulated multiplayer handler tests
tests/OniMutiplayerPatch.Tests/       patch package and simulated build, panel and world update tests
workshop/                             English and Chinese Steam Workshop descriptions for each mod
scripts/                              in-game harness and Workshop scripts for desktop Steam and SteamCMD
dist/MoveThisHere/                    installable Hauling Point mod (git-ignored)
dist/OniMutiplayerPatch/              installable compatibility patch (git-ignored)
_tools/                               optional local SDK, reference assemblies, and caches (git-ignored)
```

## Multiplayer design

MoveThisHere integrates with [ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126) **0.9.1-alpha** through `ONI_Together_API` (0.8.1). Every multiplayer code path is gated on `MP_Mod_Info.MultiplayerModPresent` / `SessionInfoAPI.InSession` (via `Multiplayer/MP.cs`), and the API degrades to a no-op when ONI Together is absent.

ONI Together 0.9.1-alpha syncs building placement and lifecycle changes through `BuildingLifecycleSyncer`. MoveThisHere therefore keeps only the patches for its own marker rules, settings, filters, names and contents; the old `BuildPacket` sender/receiver workarounds and the client-side `DeconstructCompletePacket` filter were removed.

### Why MoveThisHere needed work

ONI Together synchronises vanilla flows (build tool, deconstruct, side screens). MoveThisHere deliberately bypasses all three:

| What the mod does | Vanilla flow it skips | Result in MP without sync |
|---|---|---|
| `BuildingDef.Instantiate` prefix calls `BuildingDef.Build` directly | `BuildTool` → construction job | Peers only received a half-built ghost or nothing |
| `DeconstructableHaulingPoint.OnDeconstruct` calls `DeleteObject()` | Deconstruct pipeline → `DeconstructCompletePacket` | Building stayed alive on other peers |
| Custom `ISingleSliderControl` + three user-menu toggles | Generic side-screen sync does not cover the toggles (and duplicates the slider) | Settings drifted across peers |

### How sync works

#### 1. Placement

ONI Together 0.9.1-alpha sends a client's placement as a `BuildingLifecycleSyncer.RequestPlaceBuilding` lifecycle command (`CmdPlaceBuilding`) and the host applies it through `BuildingLifecycleApplier.HostPlaceBuilding`; ordinary building state then syncs through the building lifecycle reconciler. `Multiplayer/` no longer patches `BuildPacket` or `TryBuild`.

ONI Together's building lifecycle is keyed by `(world, cell, object layer)`. Hauling points occupy `MovePlacer` and may stack on one cell, so `UpstreamLifecyclePatch` keeps them out of that tracker to prevent a lifecycle removal from deleting the surviving sibling. Live marker spawns are synced by `HaulingPointSpawnPacket` instead:

- The host broadcasts the marker's cell, name and initial settings from `HaulingPoint.OnSpawn`.
- The authoring client marks its local copy as pending and adopts the host marker's name/settings when the packet returns.
- Other clients create the marker from the host snapshot (`BuildingDef.Build` with Vacuum at 293.15 K) and apply the settings.

A hauling point still needs its own placement rules:

- `HaulingPointPlacementPatch.cs` allows a marker on a cell occupied by a building or another marker, rejects solid cells, and rejects a promised vanilla Move To slot.
- `MoveThisHere_Patch.cs` intercepts `BuildingDef.Instantiate` for `HaulingPoint`, builds it directly with Vacuum and 293.15 K, and `Multiplayer/BuildMaterialPatch.cs` keeps host instant/sandbox builds at the same material and temperature even when they call `BuildingDef.Build` directly.
- `BuildingDef_TileOverHaulingPoint_Patch.cs` rejects solid tile placement over a hauling point, which occupies `MovePlacer` rather than the tile layers.

The vanilla **Move To** tool uses `ObjectLayer.MovePlacer` too. Since 2.4.1, `Movable.CanMoveTo` and `Movable.MoveToLocation` check the slot and the live marker index, covering stacked survivors and direct orders from ONI Together. Local placement and incoming marker packets both respect a pending vanilla `CancellableMove`. A vanilla move requires this component on its destination storage.

The automated suite checks placement validation, material normalisation, marker spawn broadcast/adoption, upstream lifecycle exclusion and the remaining handlers with simulated game state. The in-game test plan records the LAN checks; the 0.9.1-alpha lifecycle path still needs an in-game regression pass.

**Optional compatibility patch.** [OniMutiplayerPatch](OniMutiplayerPatch/README.md) only removes stale ONI Together side-screen listeners when a panel changes targets; it installs hooks only for ONI Together 0.9.1-alpha and shows a modal warning when another version is loaded. Its former drag-order and tile-update fixes are obsolete because 0.9.1-alpha already handles those cases. MoveThisHere still handles marker placement, settings and removal.

#### 2. Removal

Because `DeleteObject()` is invisible to ONI Together, removal is host-authoritative:

```text
client clicks Remove ──► HaulingPointDespawnPacket(Request=true) ──► host
host: DropAll + read the cell + DeleteObject + BroadcastDespawn(dropped items)
all clients: adopt the host's dropped items by NetId, then DeleteObject (no local drop)
```

- Only the host calls `Storage.DropAll`, so dropped items spawn once.
- `DropAll` does not call `Pickupable.OnSpawn`, so ONI Together never announces these items. `HaulingPointDespawnPacket` carries new or changed stacks on the cell after the drop (prefab, mass, temperature, NetId). A client adopts the object it already has under that NetId or recreates it, then deletes the marker. This also covers a drop that merged into an existing stack on the cell.
- `Sim1000ms` self-destruct (Auto-Drop) only runs on the host while in a session.
- A removal request for a cell with no hauling points on the host triggers a despawn broadcast to clean up the matching client copy.
- Two markers can share a cell, the `MovePlacer` layer slot and the NetId. ONI Together 0.9.1-alpha no longer broadcasts `DeconstructCompletePacket` from `BuildingComplete.OnCleanUp` for buildings; its lifecycle syncer handles removal by cell + layer, which cannot address stacked markers. `Multiplayer/UpstreamDeconstructPatch.cs` still announces host-side clean-up by cell + name for removals outside the mod's own removal path. Explicit removal marks the point as leaving before Unity destroys it, so its deferred clean-up cannot send a second despawn for a replacement with the same name.

#### 3. Settings

Players can change different settings on the same marker at the same time. For example, a host changing capacity and a client enabling Auto-Spill keep both edits. If two players change the same setting, the last edit the host processes wins.

Each edit captures just the changed value. After 0.2 s without another edit, the marker sends one proposal with the latest value for each edited field. An intervening broadcast can temporarily change the displayed values. Editing another setting then leaves the earlier pending value intact.

Since 2.4.0, `HaulingPointStatePacket` carries a one-byte field mask for capacity, Auto-Drop, Auto-Spill and Auto-Bottle. The host merges the marked fields into its current settings for both local and client proposals. It then broadcasts all four effective values to every client, including the author. This also confirms edits that leave the host's settings unchanged or hit the capacity limit.

ONI Together's generic side-screen sync also sees the capacity slider through `ISingleSliderControl`. The upstream hook is re-installed on every `SetTarget` without removing the previous delegate. A single release sent one packet per previous target (2, then 20 in the observed log). A stale hook could write another building's value to its old target or log `Target is null on SliderPatch->ShouldRoundValue` for a deleted marker.

`Multiplayer/HaulingPointSliderPatch.cs` suppresses that send for hauling points. `HaulingPointStatePacket` is the only network writer for capacity and the toggles. When applying a packet changes the settings, the peer re-selects the marker if its panel is open, even on the author's machine. `MP.Applying` suppresses echoes during both the write and the refresh.

Copy settings proposes all four fields, including values that already match locally. Material filters sync separately. Settings applied by the Blueprints mod stay local (see known limitation 3).

#### 4. Names

In a session, each peer gives a new marker the prefab ID and the first free positive number on that cell, starting at `HaulingPoint #1`. Only exact names reserve a number. A custom name of `HaulingPoint #1` reserves 1, while `搬运点 #1` and `Hauling Point #1` remain separate names. Loading preserves nonempty saved names verbatim. Single player keeps the localized title and its original numbering rule.

Player renames go through the host via `HaulingPointRenamePacket`, addressed by cell and previous name. The host rejects a name already in use on that cell. Settings, contents, renames and removal all require a unique exact match, even for a single marker. Spawning or renaming clears any removal cooldown and storage confirmation inherited from an earlier use of that address.

`HaulingPointIndex` groups markers by cell for the lifetime of each `Game`, including solo play before hosting. The game places saved objects and deserializes their components before `Start` calls `OnSpawn`. Registering at deserialization lets an unnamed marker see a sibling's saved name even if that sibling spawns last. Spawn registers new markers and refreshes existing entries. Numbering and packet lookup read current names only on the target cell. Inactive, destroyed and removing markers are skipped. Cleanup removes the exact instance. A new game gets a separate index even when scene unload skips cleanup.

ONI Together 0.9.1-alpha sends a `UserNameableChangePacket` from the `UserNameable.SetName` postfix. Stacked markers share its NetId. During a marker's `SetName` call, `HaulingPointRenamePatch` filters only that exact packet type with the matching NetId and requested name at `PacketSender.SendToAllOtherPeers(IPacket)`. Ordinary buildings keep their rename sync. If a required hook is unavailable, installation logs a warning and leaves renames to ONI Together.

#### 5. Stored contents

ONI Together's per-item `StorageItemPacket` is not usable for marker contents: it is addressed by the item's NetId and can arrive before that item's spawn packet, so the receiver queues and then drops it (AGENTS.md §7.3). The mod sends `HaulingPointStoragePacket` with the marker's whole contents whenever its storage changes, and answers a `Request = true` packet with the same snapshot. Each item carries the host's NetId, so the client adopts the object it already has under that id — including a stale ground copy left where the item was picked up — instead of spawning a second, differently numbered stack.

The host is the only writer: a client's local contents are replaced by the host's snapshot when the client joins (a ticker asks once per marker) and after any local store, because duplicants run on the host. Applying a snapshot removes the client's items without dropping them in the world and respawns the listed ones, so contents, fill meter and Auto-Drop agree with the host. ONI Together's item packet is skipped for hauling points, which also removes the `queued pending removal` log noise those deliveries used to produce.

#### 6. Material filters

Each marker saves its accepted materials through the game's `TreeFilterable`. Auto-Bottle separately controls which sources duplicants may fetch from. Changing it leaves the accepted materials alone.

In multiplayer, `HaulingPointFilterPatch` watches `UpdateFilters` after the tree finishes spawning. Add, remove, clear and copy operations before the next marker update produce one sorted snapshot if the set changed. Opening the panel or reapplying the same selection sends nothing. Clients propose the whole set by cell and exact name. The host applies proposals in arrival order and broadcasts its effective set to every client, including the author. Concurrent edits to the same filter replace the whole selection. An incoming snapshot flushes any unsent client edit first.

On join, reconnect or rename, clients request each unconfirmed filter on the contents ticker. A query carries a tag count of `-1`. A count of `0` clears the selection. The client retries until it receives a snapshot, independently of stored items.

Every two seconds the client takes a snapshot of registered markers for both kinds of request. It checks for duplicate addresses once per batch and skips ambiguous filter queries. If a send changes the index, subsequent filter queries recheck the target cell. Removed markers drop out of the batch and new markers join the next poll. The developer harness still scans the scene independently for `hp list` and `hp dump`.

ONI Together 0.9.1-alpha addresses `StorageFilterAdd` and `StorageFilterRemove` by the NetId shared by stacked markers. During the corresponding marker call, the mod suppresses only the matching string `BuildingConfigPacket` at `PacketSender.SendToHost` and `SendToAllClients`, checking operation, cell, NetId and tag. Ordinary buildings keep their upstream sync. If installation fails, the mod logs a warning and leaves filtering to ONI Together, which cannot distinguish stacked markers.

#### 7. Packet registration

`MoveThisHere_Patch.OnAllModsLoaded` calls `PacketRegistryAPI.AutoRegisterAll` for this assembly. Packets are plain duck-typed classes with `Serialize` / `Deserialize` / `OnDispatched`; ONI Together wraps them in `ModApiPacket<T>` (its registry cannot rely on interface identity across assemblies).

### State machines

Each state machine has one owner; change it there rather than re-deriving its state elsewhere.

| State machine | States and transitions | Owner |
|---|---|---|
| Session role | `Solo` (no session), `Host`, `Client`, read through `MP.Role` | `Multiplayer/SessionRole.cs`, `Multiplayer/MP.cs` |
| Marker removal | Solo drops and deletes. Host drops, marks the point as removing, schedules deletion and broadcasts the drop. Client requests once per second until the broadcast. Removing markers leave the address pool before deferred destruction. | `DeconstructableHaulingPoint.OnDeconstruct`, `HaulingPointNet.RequestDespawn` / `ApplyDespawn` |
| Marker naming | Spawn with a saved name or assign a free name. Player rename → host checks uniqueness → peers apply confirmation. Each thread tracks the innermost `SetName` through its finalizer. | `HaulingPointNames`, `HaulingPointRenamePatch`, `HaulingPointNet.ApplyRename` |
| Marker index | Deserialization or spawn → registered by cell → removal or cleanup. Scene changes start a fresh index. | `HaulingPoint`, `Multiplayer/HaulingPointIndex.cs` |
| Settings edit | Idle → Pending (latest value per edited field) → flush after 0.2 s of inactivity → host merges and confirms all four fields | `HaulingPointNet.PendingState`, `HaulingPointNet.ApplyState` |
| Settings values | A whole settings set is written only by `HaulingPoint.ApplySettings`, which clamps capacity to the slider range and derives the Auto-Bottle fetch filter | `HaulingPoint.cs` |
| Stored contents | Unconfirmed → Confirmed: a client asks for a marker's contents until the host answers; the host broadcasts again on every store/remove | `Multiplayer/StorageSync.cs`, `HaulingPointNet.ApplyStorage` |
| Material filters | Spawn → ready. First change → pending until flush. Clients poll until confirmed for the current address and session. | `Multiplayer/FilterSync.cs`, `StorageSync.Tick` |
| Generic filter sends | A tag call masks any outer call on that thread. Its finalizer restores the previous scope even on exceptions. | `Multiplayer/HaulingPointFilterPatch.cs` |
| Packet direction | `Request = true`: client → host; `false`: host → all clients | `Multiplayer/HaulingPointPackets.cs` |
| Marker spawn | Host broadcasts name, cell and settings; authoring client adopts its pending copy, observers build the marker. Markers stay out of ONI Together's cell + layer lifecycle tracker. | `HaulingPoint.OnSpawn`, `HaulingPointNet.BroadcastSpawn` / `ApplySpawn`, `Multiplayer/UpstreamLifecyclePatch.cs` |

### Sync coverage

| Feature | Synced by |
|---|---|
| Building placement | ONI Together 0.9.1-alpha's building lifecycle command creates the host marker; MoveThisHere excludes markers from the upstream lifecycle and syncs marker spawns with `HaulingPointSpawnPacket`, plus its `BuildingDef` validation/material normalisation (see [Placement](#1-placement)). |
| Building removal / Auto-Drop | `HaulingPointDespawnPacket` (this mod, addressed by cell + name) |
| Dropped items | `HaulingPointDespawnPacket` carries the host's post-drop cell snapshot (NetId, prefab, mass, temperature); clients adopt those objects or recreate them |
| Capacity slider | `HaulingPointStatePacket` (this mod); ONI Together's generic slider sync is suppressed for hauling points |
| Auto-Bottle / Auto-Drop / Auto-Spill toggles | `HaulingPointStatePacket` (this mod) |
| Stored contents | `HaulingPointStoragePacket` (this mod, host-authoritative, cell + name; broadcast on every store/remove and answered on request) |
| Fill meter | Drawn from the synced contents, so it matches on every peer |
| Storage filter | Host-confirmed `HaulingPointFilterPacket` per cell and name (see [Material filters](#6-material-filters)) |
| Names (`UserNameable`) | Language-independent multiplayer defaults and host-confirmed `HaulingPointRenamePacket` by cell and previous name |

### Known limitations

1. **Names must agree exactly.** Numbering assumes peers see the same live names when placing a marker. Wait for pending renames or removals to sync before reusing a name. A late packet for an identical cell and name cannot distinguish a replacement from its predecessor. Existing mismatches are never translated or guessed. Rejoin from the host's save if names diverge. Resolve duplicate names on a cell in single player before hosting.
2. **Matching mod versions required:** All peers must run the same versions of ONI Together and MoveThisHere, per ONI Together's protocol and mod validation.
3. **Blueprint settings are not synced:** settings applied by the Blueprints mod are set on each peer that runs the blueprint, but not sent over the network, because stacked markers may not have matching names yet. Use copy settings to propose all four values. An individual edit proposes only that field.
4. **Unknown session role:** if ONI Together reports neither host nor client (API drift), the peer is treated as a client and one `[MoveThisHere/MP]` warning is logged. On a host this disables Auto-Drop and removal for that session.
5. **`Lookup failed` log lines are ONI Together's, not this mod's:** in a session ONI Together periodically logs `[Registry] Lookup failed ... NetId ... not found` for network ids that exist on one peer only (entity spawn / net-id reconciliation gaps). Hauling points are not among them: a marker's NetId is deterministic (cell + prefab + object layer), removal unregisters it, and this mod's cell + name despawn packet removes the client copy. Running the same session with this mod disabled reproduces the same ids and rate, so treat the lines as log noise; they do not indicate a marker that went missing on the other peer.
6. **`Target is null on SliderPatch->ShouldRoundValue` log lines are ONI Together's:** its single-slider hook is installed for every building panel and is never removed, so a hook whose marker was deleted logs this line the next time any slider is released. The capacity value is not affected, and hauling points no longer send that generic slider packet at all.
7. **Stored contents are host-authoritative:** a client's contents are replaced by the host's snapshot when it joins and after any local store (duplicants run on the host, so a client cannot author contents). A manual hard sync produces the same result. ONI Together's per-item `StorageItemPacket` is ignored for hauling points; the mod's `HaulingPointStoragePacket` owns them. Verified 2026-12-07 (AGENTS.md §7.3).

### In-game test plan

Stage 7 used MoveThisHere 2.4.0 with ONI Together 0.8.2-alpha. LAN results below cover one Chinese host and one English client unless stated otherwise. Earlier checks apply to the builds tested on their dates. The 0.9.1-alpha migration removes the old BuildPacket and DeconstructCompletePacket workarounds; the migration placement, removal, contents, drop, settings, filter and side-screen paths were regression-tested on 2026-12-25 (see below, AGENTS.md §3.17).

#### ONI Together 0.9.1-alpha migration

- [x] Place markers from both peers and stack up to four on one cell; every sibling appears on both peers. (2026-12-25, Linux two-instance LAN, `hp build`/`hp list` and lifecycle/spawn logs.)
- [x] Remove stacked markers from either peer without removing survivors; rename, capacity, toggles, filters and copy-settings stay in sync. (2026-12-25, `hp remove`, `hp rename`, `hp filter`, `hp toggle`, `hp copy` and dumps.)
- [x] Stored contents broadcast live and client-local fills revert to the host; removing a marker whose dropped stack merges with ground items leaves one matching stack on both peers, and spilled liquid leaves no item. (2026-12-25, `hp fill`, `hp remove`, `items` and `dumpc`.)
- [x] Rebind the real single-slider side screen between stacked markers without accumulating ONI Together callbacks. (2026-12-25, scripted selection and callback inspection.)
- [x] Show the modal warning when an unsupported ONI Together version is loaded. (2026-12-25, isolated profile with 0.8.2-alpha metadata.)

#### Vanilla Move To

- [x] Reject vanilla item moves onto a Hauling Point, including a stacked survivor, and reject a marker over a pending move. Allow each after the other clears. (2026-12-20, scripted clicks and direct orders in solo play with and without ONI Together.)
- [x] Reject both conflicts on host and client and verify normal moves sync both ways. (2026-12-20, 2.4.1 LAN with scripted clicks, direct calls and both peers' destination checks.)
- [x] Update from 2.4.0 through Steam, restart and repeat the crash scenario. (2026-12-20, isolated game profile loaded the Workshop build and rejected the conflicting move.)

#### Stage 7 — placement and names

- [x] Place from either peer, stack on an occupied cell and reject repeated drag events and solid tiles. (2026-12-19, `hp build`, scene scans and LAN dumps.)
- [x] Drag ordinary tiles with repeated events and confirm one blueprint per cell. (2026-12-19, `hp vbuild` and `hp vcount` on both peers.)
- [x] Queue a different material over an existing tile. (2026-12-19, both peers saw the original tile and the replacement blueprint.)
- [ ] Keep the new tile on both peers with ONI Together alone. (2026-12-19, client lost the tile even with MoveThisHere disabled. See AGENTS.md §3.14.)
- [x] Keep the new tile on both peers with [OniMutiplayerPatch](OniMutiplayerPatch/README.md) 1.0.0 on ONI Together 0.8.2-alpha. (2026-12-19, both replacement directions with and without MoveThisHere; the 1.1.0 patch removed this fix because ONI Together 0.9.1-alpha handles it.)
- [x] Mixed languages use the same numbered names. Rename both ways, reject duplicates, remove and rebuild without changing the sibling. (2026-12-19, LAN patch logs, `hp list` and `hp dump`.)
- [x] Preserve localized names, a name equal to the building title and a custom `HaulingPoint #1` on rejoin and reload. Skip reserved numbers on placement. (2026-12-19, LAN save transfer and fresh host.)
- [x] Load stacked markers before hosting and compare independent scene scans with targeted edits, removal, rebuilding and catch-up. (2026-12-19, LAN reload and rejoin.)
- [ ] Load an unnamed sibling alongside numbered markers, then return to the menu and load a different save reusing the address in the same process. Check numbering, contents and filters.

#### Stage 7 — filters and settings

- [x] Independently add, remove and clear material tags after renaming a stacked marker. Keep the sibling and Auto-Bottle source exclusions independent. (2026-12-19, filter hooks, `hp filter` and `hp tags` on both peers.)
- [x] Restore distinct filters on reload and after edits while the client is away. (2026-12-19, LAN rejoin and fresh host.)
- [x] Ordinary storage bin names and material edits still sync in both directions. (2026-12-19, `hp vname` and `hp vfilter`.)
- [ ] Toggle a whole category and inspect the open filter tree on the other peer.
- [x] Edit capacity and each of the three toggles from opposite peers within 0.2 seconds. Reverse direction and check settings, sibling and filters. (2026-12-19, open panels, timed harness results and dumps.)
- [x] Change capacity while the other peer's panel is open. Its slider and input update without manually reopening it. (2026-12-19, `hp panel` in both directions.)
- [x] Concurrent edits to the same capacity converge. (2026-12-07, simultaneous host and client edits within 0.2 seconds.)
- [ ] Change capacity on both peers, then toggle another field after the first broadcast but before the author's pending edit flushes. Verify the last capacity processed by the host and the toggle survive together.
- [x] Copy all four settings and accepted materials. (2026-12-19, client copy tool and both peers' readbacks.)
- [x] Auto-Bottle updates the forbidden liquid and gas source tags. (2026-12-19, `hp tags` including solo copy.)
- [ ] Observe duplicants skipping both liquid and gas hand pumps with Auto-Bottle off, including after copying settings.
- [ ] With Blueprints installed, apply a blueprint and check local settings, source exclusions and actual pump use. See known limitation 3.
- [ ] With a second simultaneous client, verify the first client's placements, independent filters, contents, concurrent settings and open panels on the host, author and observer.

#### Removal, persistence and single player

- [x] Client removes two stacked markers within a second. Both disappear and each item drops once. (2026-12-19, paired ground-item dumps including mass and NetId.)
- [x] Auto-Drop keeps a marker at 98% and removes it on both peers at 99%. (2026-12-19, running simulation and host fills.)
- [x] Auto-Spill off drops a liquid item, on releases it into the world. (2026-12-07, LAN world dumps.)
- [x] Remove a marker holding an item hauled from elsewhere without leaving a ghost at the source. (2026-12-08, LAN item and NetId comparison, AGENTS.md §3.13.)
- [x] Settings, new markers and stored contents survive a save, host restart and client rejoin. Client-local stores revert to the host's contents. (2026-12-19, LAN dumps and readbacks.)
- [x] With ONI Together disabled, verify localized numbering, stacked placement, rename, capacity, toggles, filters, copy, fill and removal with no multiplayer log messages. (2026-12-19, Chinese solo run and English numbering check.)

## License

MIT — original mod © 2021 DoctorFeelGoodMD, see [LICENSE](LICENSE).
