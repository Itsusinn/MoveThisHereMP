# OniMutiplayerPatch

A standalone compatibility mod for ONI Together **0.8.2-alpha**. It adds no buildings, save data or packet types. MoveThisHere is optional.

## Install

Copy the entire `dist/OniMutiplayerPatch` folder to `Documents\Klei\OxygenNotIncluded\mods\Local\`. Enable OniMutiplayerPatch and ONI Together **0.8.2-alpha** on the host and every client, then restart. Use matching versions across peers. The patch installs hooks only for ONI Together 0.8.2-alpha; any other version logs `ONI Together <version> is not supported (requires 0.8.2-alpha); patch inactive` and leaves the game untouched.

## Fixes

- **Drag building.** ONI Together 0.8.2 sends a build order even when the game rejects a repeated drag event. During each `TryBuild`, the patch watches for a non-null result in `PostProcessBuild`. It filters only a matching outgoing `BuildPacket` for an unsuccessful attempt. An independent build on the same cell can still succeed.
- **Reused controls.** Before a single-slider, integer-slider or checkbox panel changes targets in a session, the patch removes previous ONI Together callbacks from its sliders, number fields and toggle. ONI Together binds the new target and keeps its own rounding and identity logic. Other listeners remain in place.
- **Tile replacement.** A client can receive a gas or vacuum update for the gap between two tiles after the replacement has already finished. Applying it destroys the new tile. The patch skips the cell replacement in `WorldUpdatePacket.OnDispatched` while a completed ordinary `Tile` occupies that foundation slot and replaces the simulated element. Blueprints, other building types and the game's own simulation writes are unaffected. Deconstruction still runs normally. Once the tile leaves the grid, world updates apply again.

The first two fixes run on the sender. Tile protection runs on the receiving client. Install the patch before starting a session. A client already missing a tile should rejoin from the host's save. This mod leaves registry `Lookup failed` warnings visible and does not repair missing network identities.

## Layout and diagnostics

| File | Responsibility |
|---|---|
| `ModEntry.cs` | Locate ONI Together's assembly at runtime, verify its informational version and install five hooks independently. |
| `BuildOrders.cs` | Track the innermost build attempt on each thread until the Harmony finalizer restores its parent. |
| `SideScreens.cs` | Identify callbacks by the enclosing ONI Together patch type for each of the three panels. |
| `TileUpdates.cs` | Redirect the world packet's call to `SimMessages.ModifyCell` and check the current foundation at dispatch time. |
| `ModAssets/` | Mod metadata and the 600 × 600 Workshop preview. |
| `../tests/OniMutiplayerPatch.Tests/` | Console tests using the production sources and simulated game types. |

Check both logs for five `[OniMutiplayerPatch] ... installed` lines. Without ONI Together no hooks are installed; any version other than 0.8.2-alpha logs `ONI Together <version> is not supported (requires 0.8.2-alpha); patch inactive`. A missing target or a changed world packet can disable a fix. Check warnings with the same prefix before trusting the result on another version.

## Build and test

From the repository root, with the .NET 8 SDK and ONI installed, run `dotnet build OniMutiplayerPatch/OniMutiplayerPatch.csproj -c Release` to build only this mod. Pass `/p:ONIPath="path to the game"` for a custom install. Run `build.cmd -Configuration Release -Test` to build both mods and run the console suites.

For a Workshop release, use `dist/OniMutiplayerPatch/` as a separate item with its own DLL, two YAML files and `preview.png`. The [English](../workshop/desc_OniMutiplayerPatch_en.txt) and [Chinese](../workshop/desc_OniMutiplayerPatch_zh.txt) descriptions go in the corresponding Workshop fields. Keep the MoveThisHere listing separate.

## In-game test plan

- [x] Repeat a drag event on each of two cells. (2026-12-19, two outgoing orders and one blueprint per cell on both peers.)
- [x] Alternate between buildings and release the slider. (2026-12-19, one upstream listener per control after 20 bindings and one remote write to the current target per release.)
- [ ] Edit an integer slider after switching targets and check both values on both peers. Only simulated controls were available for this case.
- [x] Toggle a checkbox after switching targets. (2026-12-19, two test buildings, one remote write in each direction and the previous target unchanged.)
- [x] Replace an ordinary tile from the client, then switch back from the host. (2026-12-19, both peers retained the finished materials through late vacuum updates.)
- [x] Deconstruct the replacement normally. (2026-12-19, both peers showed an open gas cell after the crew finished.)
- [x] Enable MoveThisHere 2.4.0 alongside the patch. (2026-12-19, LAN drag, both tile replacements, stacked markers, independent filters, remote capacity panel refresh and removal of one sibling.)
