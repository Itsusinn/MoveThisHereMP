# AGENTS.md

Guidance for AI coding agents working in this repository.

## Project

MoveThisHere is an [Oxygen Not Included](https://store.steampowered.com/app/457140/) mod that adds one building, the Hauling Point: a free, instant marker that duplicants fill with selected materials (solids, liquids, gases), which is then removed to drop the contents on that spot.

This repo is a fork of DoctorFeelGoodMD's original mod. Its main addition is native multiplayer support for [ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126) through `ONI_Together_API` 0.8.1. Read the multiplayer sections of [README.md](README.md) before touching anything under `Multiplayer/`; they explain the design, sync coverage, known limitations and the in-game test plan.

## Docs map

| File | Holds | Update when |
|---|---|---|
| [README.md](README.md) | Behaviour: features, install, build, multiplayer design, sync coverage, limitations, in-game test plan | A player-visible behaviour or sync rule changes |
| [MEMORY.md](MEMORY.md) | Operations: scripted harness, manual fallback, log lines, NetId math, findings already reproduced in game | You learn something durable in a test session |
| [PLAN.md](PLAN.md) | Status board: what is being worked on, what remains, what is out of scope | You start, finish or drop a work item |
| `Oxygen_Not_Included_Together/` | Read-only upstream source at the reference tag | Never |

This file wins over MEMORY.md when they disagree. README.md is the user-facing source of truth for behaviour; MEMORY.md must not grow a second copy of it.

## Layout

```
MoveThisHere.sln                      solution with the mod and both test programs
MoveThisHere/                         the mod project (C#, netstandard2.1, LangVersion 9.0)
  Multiplayer/                        ONI Together integration (packets, Harmony patches, MP wrapper)
  Dev/                                file-driven test harness, dormant unless MOVETHISHERE_TEST_DIR is set
  lib/ONI_Together_API.dll            vendored API assembly, shipped with the mod
  ModAssets/                          every non-code file shipped with the mod: mod.yaml, mod_info.yaml, preview.png, anim/, locales/ (en.po, zh.po)
tests/MoveThisHere.Tests/             net8.0 console app: checks the packaged dist/ folder, packet compatibility and the Workshop text budget
tests/MoveThisHere.Multiplayer.Tests/ net8.0 console app: links production MP sources and runs them against a simulated game (GameFixture.cs)
workshop/                             desc_en.txt / desc_zh.txt, Steam Workshop descriptions (not shipped)
scripts/                              launch-two-instances.ps1 + harness.ps1 (scripted in-game tests)
dist/MoveThisHere/                    build output: this folder is the mod, copy it into the game's mods folder (git-ignored)
_tools/                               local .NET SDK, reference assemblies, caches, scratch tools (git-ignored)
Oxygen_Not_Included_Together/         local checkout of the ONI Together mod + API source, reference only (git-ignored)
MEMORY.md                             long-term memory for agents: environment facts, LAN test recipe, verified findings (not shipped)
```

`MoveThisHere/ModAssets/` is the only place for shipped assets: the csproj (`$(ModSource)`) copies yaml, preview, `anim/` and `locales/` from there into `dist/MoveThisHere/`. This follows the common ONI mod template (also used by ONI Together). Never keep a second copy of an asset or locale anywhere else.

Do not edit anything under `_tools/`, `dist/`, `obj/` or `bin/`; they are generated or local-only. `_tools/.cache/ci-*` folders are stale copies of the repo, not the source of truth.

`Oxygen_Not_Included_Together/` is a local, read-only checkout of ONI Together at tag `v0.8.2`. Its `ONI_Together_API/` source tree is identical to `v0.8.1_1`, and this mod still ships API 0.8.1. Read its source there to check how a synced type, packet or Harmony patch really behaves instead of guessing from the vendored `lib/ONI_Together_API.dll`; it is not part of this solution, is never built or shipped from here, and must not be modified.

## Build and test

Run from the repo root on Windows:

```powershell
build.cmd                                   # Debug build -> dist/MoveThisHere/
build.cmd -Configuration Release -Test      # build + both test programs
build.cmd -ONIPath "D:\SteamLibrary\steamapps\common\OxygenNotIncluded"
build.cmd -GameManaged <dir>                # use a folder of reference assemblies instead of a game install
```

`build.cmd` wraps `build.ps1`, which prefers `_tools\dotnet\dotnet.exe` and falls back to `dotnet` on PATH (`global.json` pins SDK 8.0.100, rollForward latestFeature). The mod references game assemblies (`Assembly-CSharp`, `0Harmony`, Unity, Newtonsoft.Json) from `$(ONIPath)\OxygenNotIncluded_Data\Managed`; the build fails early with "Missing build reference" if they are not found, so pass `-ONIPath` or `-GameManaged`.

`MoveThisHere.Tests` references the built DLLs in `dist/`, so always build the mod first (the `-Test` switch does this; `MoveThisHere.sln` also declares that build order, so `dotnet build MoveThisHere.sln /p:ONIPath=...` works from a clean clone). The test projects are plain console apps that return a non-zero exit code on failure, not xUnit/NUnit.

Definition of done for a change:

1. `build.cmd -Configuration Release -Test` exits 0.
2. README.md is updated when behaviour or sync coverage changed; PLAN.md status is current; MEMORY.md gets anything newly reproduced in game.
3. Any in-game check is named: which README test-plan items you ran and the harness commands used (see below). Placement, removal and live sync cannot be proven by the unit tests.
4. A test that finds a bug is not done until the bug is fixed (with a unit test where the logic is testable) or filed as a PLAN item. Do not tick the README box and leave the defect unfiled.

### Where evidence goes

- **README.md** — the verdict only: a checked test-plan line with the date and one parenthetical on how it was verified. No coordinates, no raw output.
- **MEMORY.md** — the durable detail: a dated `§3.x` entry with environment, the repeatable command sequence, a results table and how the world was restored. Only facts reproduced in game; correct the entry when a later run contradicts it.
- **PLAN.md** — status plus a link (`MEMORY §3.8`); never a second copy of the evidence.
- **Commit message** — what changed and why. Evidence lives in the docs, not in the commit body.

## In-game testing (two instances on one PC)

Default to the scripted path. It needs no window focus, no coordinates and no screenshots, and it records what happened:

```powershell
.\scripts\launch-two-instances.ps1 -SavePath "<colony>.sav"     # host + client, auto load/join
.\scripts\harness.ps1 -TestRoot <root> -Instance both -Send 'hp status' -Wait
```

Script usage, the command tables and a dump-diff example are in README.md, section *Scripted in-game testing*. Operational details (ports, pitfalls, known gaps) are in MEMORY.md §3; the manual fallback for checks that need a real UI is §4. If this machine refuses to run unsigned local scripts, invoke them as `powershell -NoProfile -ExecutionPolicy Bypass -File <script>`; in that form put several commands in one `-Send` string separated by `;`.

Constraints that still bite, whatever path you use:

- The install is a repack with a path-keyed single-instance check, and a bare launch exits with "Steam not initialized". Fake `SteamAppId` / `SteamGameId` / `SteamClientLaunch` (and `SteamPath`), and run the client from a different exe path (`C:\Games\ONI2` junction).
- Both instances share `Documents\Klei\OxygenNotIncluded` (saves, `kplayerprefs.yaml`, `mods.json`). Back up `mods.json` and the colony folder first; joining saves the host's game immediately.
- Each instance needs its own `-logFile`; `Player.log` is shared and overwritten. Log timestamps are UTC, harness result lines are local time.
- Cancel any Mod Updater offer to reinstall MoveThisHere: it overwrites the locally built DLL in `mods/Steam/3851614451`.
- The host runs the simulation, but pause is synced: a paused client re-pauses the host within about two seconds, so unpause the client (or both) to resume.
- Run one launch at a time. A `launch-two-instances.ps1` call still waiting for `Game Server started` starts its client even after you kill the host, and that stray client produces the "instance already running" dialog. Kill the background job as well as the processes, count `Get-Process OxygenNotIncluded` (must be 0) before the next launch, and use a fresh `-TestRoot` per run (the harnesses replay an existing command file from the start).
- Rebuild before a re-test, then check that `dist/MoveThisHere/MoveThisHere.dll` has a new timestamp: an unchanged DLL means you are about to test the previous build. Restore the colony folder from the backup between runs; joining the first client already saved the host once.
- Quoted names do not survive `powershell -File ... -Send 'hp rename 1 "搬运点 #1" X'` (the native argument parser eats the inner quotes). Append the line to `<root>\<instance>\mth_commands.txt` yourself or dot-invoke the script from a Bypass session; MEMORY §3.5.12 has the working recipe.
- `hp build <cell> drag` continues the previous drag, so a repeated event on one cell is rejected by `BuildTool.TryBuild`. A plain `hp build` re-activates the tool, resets the drag cell and legitimately places a second marker.
- After adding or changing a runtime patch, grep the instance log for its `[MoveThisHere/MP] ... installed` line before trusting a test result: a patch that failed to install leaves the old behaviour in place.

## Code rules

- Target stays `netstandard2.1` with C# 9.0. Do not switch to net471/net48: `ONI_Together_API` is netstandard2.1 and a .NET Framework project cannot reference it. Avoid language or BCL features newer than that.
- Single player must behave exactly like the original mod. Gate every multiplayer path on `MP.Present` / `MP.InSession` / `MP.IsHost` (see `Multiplayer/MP.cs`), and never let ONI Together being absent throw or spam the log.
- Code that touches ONI Together types must survive API drift: resolve its internal types by name, wrap calls in try/catch, log a `[MoveThisHere/MP]` warning and fall back rather than crash. Read the real types in `Oxygen_Not_Included_Together/` before relying on a name or signature.
- Multiplayer integration is wired up in `MoveThisHere_Patch.OnAllModsLoaded` (packet auto-registration plus `BuildPacketPatch` with its `BuildTool.TryBuild` and `PacketSender` hooks, `HaulingPointRenamePatch` and `HaulingPointSliderPatch`). New dynamic patches belong there, not in static `[HarmonyPatch]` attributes against ONI Together types.
- Never patch another mod's Harmony patch method: a detour installed on it did not run (confirmed against ONI Together's `BuildingComplete.OnCleanUp` prefix). Patch the vanilla method or the packet's `OnDispatched` instead, and state in the comment which upstream assumption the patch depends on; MEMORY §7.4 is the worked example.
- `DeleteObject()` destroys through Unity's deferred `Destroy`, so `OnCleanUp` runs at the end of the frame. Never guard a removal with a flag scoped around the delete call; mark the object or announce the removal before deleting.
- A runtime patch should log one `[MoveThisHere/MP] ... installed` line on success and a warning naming the missing target on failure. It must fall back to ONI Together's own behaviour, and the log line is what lets an in-game test prove the patch is live.
- Packets are duck-typed classes with `Serialize` / `Deserialize` / `OnDispatched`, registered via `PacketRegistryAPI.AutoRegisterAll`. Changing a packet's fields or order breaks compatibility with peers running another build; keep the packet compatibility test passing and bump `version` in `MoveThisHere/ModAssets/mod_info.yaml` when the wire format changes.
- Removal and settings are host-authoritative. Only the host calls `Storage.DropAll` and runs the `Sim1000ms` self-destruct in a session; clients send requests and apply the host's broadcast. Set `MP.Applying` while applying network values so change handlers do not echo them back.
- Stored contents sync through `HaulingPointStoragePacket` (host-authoritative, cell + name): never rely on ONI Together's per-item `StorageItemPacket` for a marker, and never treat a client-local `Storage.Store` as authored — it is replaced by the host's snapshot. Adding or changing a packet field changes the wire format, so bump `version` in `mod_info.yaml` (this path is worked through in MEMORY §7.3 and §3.9).
- Branch on authority with `MP.Role` (`SessionRole.Solo` / `Host` / `Client`, see `Multiplayer/SessionRole.cs`) instead of re-deriving it from `InSession` / `IsHost`. Write a whole settings set through `HaulingPoint.ApplySettings` so the Auto-Bottle fetch filter stays consistent. The *State machines* table in README.md names every state machine and its owner; update it when you add or change one.
- Hauling points on the same cell are addressed by cell + `UserNameable` name. Preserve that addressing and the duplicate-name rejection.
- `Dev/DevHarness.cs` must stay invisible to players: no component, patch, polling or log line unless `MOVETHISHERE_TEST_DIR` was set before launch. Its commands must call the same game entry points the UI uses, never a shortcut that skips the code under test.
- User-facing strings go in `STRINGS.cs`; add matching entries to `MoveThisHere/ModAssets/locales/en.po` and `zh.po`.
- If you add or rename a file that the multiplayer tests link (`MoveThisHere/Multiplayer/*` or `MoveThisHere/Dev/HarnessCommand.cs`), update the `<Compile Include>` list in `tests/MoveThisHere.Multiplayer.Tests/MoveThisHere.Multiplayer.Tests.csproj`.
- Match the surrounding style: four-space indentation in most files, tabs in the `Multiplayer/` files that already use them; short XML doc comments explaining *why*.

## Commit messages

Every commit made with AI assistance must disclose it with an `Assisted-by` trailer at the end of the commit message, after the sign-off line if there is one:

```
Assisted-by: AGENT_NAME:MODEL_VERSION [TOOL1] [TOOL2]
```

- `AGENT_NAME` — the AI tool or framework used (e.g. `DeepSeek Harness`, `Claude`, `Copilot`).
- `MODEL_VERSION` — the model version **without** provider prefix: `deepseek-v4-flash`, not `deepseek/deepseek-v4-flash`.
- `[TOOL1] [TOOL2]` — optional specialised analysis tools that significantly contributed (e.g. `coccinelle`, `sparse`, `clang-tidy`). Do not list everyday tools such as git, gcc, make or text editors.

Multiple tags are allowed when different AI tools were used for different parts of the contribution:

```
Assisted-by: DeepSeek Harness:deepseek-v4-flash
Assisted-by: Claude:claude-3-opus coccinelle
```

Place the trailer last, after any other trailers such as `Co-Authored-By` (this repo has no sign-off lines):

```
fix: sync stacked removal

Co-Authored-By: Claude Opus 5.5 <noreply@anthropic.com>
Assisted-by: DeepSeek Harness:deepseek-v4-flash
```

Scope: code changes, configuration files, build scripts and substantially AI-generated documentation. Exempt: minor typo fixes, pure formatting changes, and changes made entirely without AI assistance.

## Docs

- README.md is the user-facing document: features, install, build, multiplayer design, sync coverage, limitations, in-game test plan. Keep it in step with behaviour; do not put test coordinates or one-off evidence there.
- MEMORY.md is operational memory: harness usage, manual fallback, exact coordinates, log lines, NetId math and A/B evidence. Add a finding only once it is reproduced, and correct it when a later test contradicts it. A new test session gets its own dated `§3.x` entry (environment, TestRoot, results table, repeatable command sequence, cleanup), or extends the `§7.x` finding it reproduces when it only re-measures an upstream behaviour.
- PLAN.md is the status board. It may link to evidence in MEMORY.md but should not duplicate it.
- `workshop/desc_en.txt` and `desc_zh.txt` are the English and Chinese Steam Workshop descriptions (BBCode), split per language so each one fits the upload field on its own; paste them into the uploader as-is. They change only when player-visible features change. Steam caps a description at 8000 UTF-8 *bytes*, not characters (`k_cchPublishedDocumentDescriptionMax`), so the Chinese file costs three bytes per character; `build.cmd -Test` fails when either file outgrows that budget. Over the cap, the Workshop page only reports "there was an error saving your title and description", never a length message.
