# OniMutiplayerPatch

A standalone compatibility mod for ONI Together **0.9.1-alpha**. It adds no buildings, save data or packet types. MoveThisHere is optional.

## Install

Copy the entire `dist/OniMutiplayerPatch` folder to `Documents\Klei\OxygenNotIncluded\mods\Local\`. Enable OniMutiplayerPatch and ONI Together **0.9.1-alpha** on the host and every client, then restart. Use matching versions across peers. The patch installs hooks only for ONI Together 0.9.1-alpha; any other version leaves the game untouched and shows a modal warning dialog while logging `ONI Together <version> is not supported (requires 0.9.1-alpha); patch inactive`.

## Fixes

- **Reused controls.** Before a single-slider, integer-slider or checkbox panel changes targets in a session, the patch removes previous ONI Together callbacks from its sliders, number fields and toggle. ONI Together binds the new target and keeps its own rounding and identity logic. Other listeners remain in place.

ONI Together 0.9.1-alpha already handles the older drag-order filtering and post-replacement tile protection, so those workarounds were removed. Install the patch before starting a session. This mod leaves registry `Lookup failed` warnings visible and does not repair missing network identities.

## Layout and diagnostics

| File | Responsibility |
|---|---|
| `ModEntry.cs` | Locate ONI Together's assembly at runtime, verify its version and install the three side-screen hooks independently. |
| `CompatibilityWarning.cs` | Show a deferred modal warning when ONI Together is an unsupported version. |
| `SideScreens.cs` | Identify callbacks by the enclosing ONI Together patch type for each of the three panels. |
| `ModAssets/` | Mod metadata and the 600 × 600 Workshop preview. |
| `../tests/OniMutiplayerPatch.Tests/` | Console tests using the production sources and simulated game types. |

Check both logs for three `[OniMutiplayerPatch] ... installed` lines. Without ONI Together no hooks are installed; any version other than 0.9.1-alpha logs `ONI Together <version> is not supported (requires 0.9.1-alpha); patch inactive` and shows a modal warning dialog once the frontend is ready. A missing target can disable a fix. Check warnings with the same prefix before trusting the result on another version.

## Build and test

From the repository root, with the .NET 8 SDK and ONI installed, run `dotnet build OniMutiplayerPatch/OniMutiplayerPatch.csproj -c Release` to build only this mod. Pass `/p:ONIPath="path to the game"` for a custom install. Run `build.cmd -Configuration Release -Test` to build both mods and run the console suites.

For a Workshop release, use `dist/OniMutiplayerPatch/` as a separate item with its own DLL, two YAML files and `preview.png`. The [English](../workshop/desc_OniMutiplayerPatch_en.txt) and [Chinese](../workshop/desc_OniMutiplayerPatch_zh.txt) descriptions go in the corresponding Workshop fields. Keep the MoveThisHere listing separate.

## In-game test plan

- [x] Alternate Hauling Point targets and verify the single-slider side screen keeps one ONI Together callback per control without stale targets. (2026-12-25, Linux LAN with callback inspection; AGENTS.md §3.17.)
- [ ] Alternate buildings and release the slider or toggle the checkbox with ONI Together 0.9.1-alpha for integer-slider and checkbox panels. (No in-game integer-slider target has been found; simulated coverage only.)
- [x] Show the modal warning dialog with the detected and required versions when ONI Together is not 0.9.1-alpha. (2026-12-25, isolated profile with 0.8.2-alpha metadata.)
- [x] Enable MoveThisHere alongside the patch and verify stacked markers, filters, settings and panels on 0.9.1-alpha. (2026-12-25, Linux LAN; AGENTS.md §3.17.)
