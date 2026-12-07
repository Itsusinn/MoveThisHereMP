# AGENTS.md

Guidance for AI coding agents working in this repository.

## Project

MoveThisHere is an [Oxygen Not Included](https://store.steampowered.com/app/457140/) mod that adds one building, the Hauling Point: a free, instant marker that duplicants fill with selected materials (solids, liquids, gases), which is then removed to drop the contents on that spot.

This repo is a fork of DoctorFeelGoodMD's original mod. Its main addition is native multiplayer support for [ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126) through `ONI_Together_API` 0.8.1. Read the multiplayer sections of [README.md](README.md) before touching anything under `Multiplayer/`; they explain the design, sync coverage, known limitations and the in-game test plan.

[MEMORY.md](MEMORY.md) is the project's long-term memory: the two-instance LAN test recipe, UI coordinate and input-injection tricks, log lines worth watching, NetId math and findings already verified in game. It is operational know-how, not rules; read it before a long debugging session or an in-game test, update it when you learn something durable, and treat these instructions as authoritative when the two disagree.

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

`Oxygen_Not_Included_Together/` is a local, read-only checkout of the ONI Together mod and its API (tag `v0.8.1_1`, the version this mod ships against). Read its source there to check how a synced type, packet or Harmony patch really behaves instead of guessing from the vendored `lib/ONI_Together_API.dll`; it is not part of this solution, is never built or shipped from here, and must not be modified.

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

After any change, run `build.cmd -Configuration Release -Test` and make sure it exits 0. Placement, removal and live sync can only be fully verified in game; if a change affects them, say which items of the in-game test plan in README.md need manual checking.

## In-game testing (two instances on one PC)

The local install is a repack with a path-keyed single-instance check, and a bare `OxygenNotIncluded.exe` launch exits with "Steam not initialized". To run a host plus a client for LAN testing:

1. Fake Steam's launch environment and start the host from the normal install:

   ```powershell
   $env:SteamAppId='457140'; $env:SteamGameId='457140'; $env:SteamClientLaunch='1'
   Start-Process "<game>\OxygenNotIncluded.exe" -WorkingDirectory "<game>" `
     -ArgumentList '-logFile', "$env:TEMP\oni_host.log"
   ```

2. Start the client through a junction so its executable path differs:
   `cmd /c mklink /J C:\Games\ONI2 "<game>"`, then launch `C:\Games\ONI2\OxygenNotIncluded.exe` the same way with its own `-logFile`.

3. Host: MULTIPLAYER -> Host Game -> LAN -> Start Hosting (LiteNetLib on 8080, TCP file transfer on 8081).
   Client: MULTIPLAYER -> LAN -> `127.0.0.1:8080` -> Join LAN address. Both instances share one emulated Steam account, so Steam lobbies do not work between them; LAN does.

Prefer the scripted path when a check does not need real mouse input: `scripts/launch-two-instances.ps1` starts both instances with the harness variables and the auto host/join flow, and `scripts/harness.ps1` sends commands and reads results (`hp list`, `hp cap`, `hp remove`, `hp dump`, plus ONI Together's `build`/`dig`/`sandbox`/`dump`). See the README section *Scripted in-game testing* and MEMORY.md §9. If the machine refuses to run unsigned local scripts, invoke them as `powershell -NoProfile -ExecutionPolicy Bypass -File <script>`.

Pitfalls learned the hard way:

- Only the host's pause state matters. A paused host freezes duplicants even while the client looks active; press Space in the host to resume.
- Both instances share `Documents\Klei\OxygenNotIncluded` (saves, `kplayerprefs.yaml`, `mods.json`); the last one to exit wins the resolution settings.
- Both windows are fullscreen and overlap. `SetForegroundWindow` only works while attached to the foreground thread (`AttachThreadInput`); screenshots and clicks use 2560x1440 physical pixels.
- `Player.log` is shared and overwritten per launch; read the per-instance `-logFile` paths instead.
- If Mod Updater offers to reinstall MoveThisHere from the Workshop, cancel: it overwrites the locally built DLL in `mods/Steam/3851614451`.
- The copy under test lives in `mods/Steam/3851614451`; back it up (and `mods.json`) before overwriting.

Open issues and the follow-up test plan are tracked in [PLAN.md](PLAN.md).

## Code rules

- Target stays `netstandard2.1` with C# 9.0. Do not switch to net471/net48: `ONI_Together_API` is netstandard2.1 and a .NET Framework project cannot reference it. Avoid language or BCL features newer than that.
- Single player must behave exactly like the original mod. Gate every multiplayer path on `MP.Present` / `MP.InSession` / `MP.IsHost` (see `Multiplayer/MP.cs`), and never let ONI Together being absent throw or spam the log.
- Code that touches ONI Together types must survive API drift: resolve its internal types by name, wrap calls in try/catch, log a `[MoveThisHere/MP]` warning and fall back rather than crash. Read the real types in `Oxygen_Not_Included_Together/` before relying on a name or signature.
- Multiplayer integration is wired up in `MoveThisHere_Patch.OnAllModsLoaded` (packet auto-registration plus `BuildPacketPatch`, the BuildTool postfix, `HaulingPointRenamePatch` and `HaulingPointSliderPatch`). New dynamic patches belong there, not in static `[HarmonyPatch]` attributes against ONI Together types.
- Packets are duck-typed classes with `Serialize` / `Deserialize` / `OnDispatched`, registered via `PacketRegistryAPI.AutoRegisterAll`. Changing a packet's fields or order breaks compatibility with peers running another build; keep the packet compatibility test passing and bump `version` in `MoveThisHere/ModAssets/mod_info.yaml` when the wire format changes.
- Removal and settings are host-authoritative. Only the host calls `Storage.DropAll` and runs the `Sim1000ms` self-destruct in a session; clients send requests and apply the host's broadcast. Set `MP.Applying` while applying network values so change handlers do not echo them back.
- Branch on authority with `MP.Role` (`SessionRole.Solo` / `Host` / `Client`, see `Multiplayer/SessionRole.cs`) instead of re-deriving it from `InSession` / `IsHost`. Write a whole settings set through `HaulingPoint.ApplySettings` so the Auto-Bottle fetch filter stays consistent. The *State machines* table in README.md names every state machine and its owner; update it when you add or change one.
- Hauling points on the same cell are addressed by cell + `UserNameable` name. Preserve that addressing and the duplicate-name rejection.
- If you add or rename a file under `MoveThisHere/Multiplayer/` that the multiplayer tests should cover, update the linked `<Compile Include>` list in `tests/MoveThisHere.Multiplayer.Tests/MoveThisHere.Multiplayer.Tests.csproj`.
- User-facing strings go in `STRINGS.cs`; add matching entries to `MoveThisHere/ModAssets/locales/en.po` and `zh.po`.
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

Keep [README.md](README.md) (build, test, install, multiplayer design, sync coverage, limitations, test plan) in step with behaviour changes. Keep [MEMORY.md](MEMORY.md) for what README.md should not carry: exact in-game coordinates, PowerShell input-injection snippets, log-counting scripts and A/B test evidence. Add a finding there once it has been reproduced, correct it when a later test contradicts it, and leave the rules in this file alone when recording facts. `workshop/desc_en.txt` and `desc_zh.txt` are the English and Chinese Steam Workshop descriptions (BBCode), split per language so each one fits the upload field on its own; paste them into the uploader as-is. They should only change when player-visible features change.
Steam caps a Workshop description at 8000 UTF-8 *bytes*, not characters (`k_cchPublishedDocumentDescriptionMax`), so the Chinese file costs three bytes per character; `build.cmd -Test` fails when either file outgrows that budget. Over the cap, the Workshop page only reports "there was an error saving your title and description", never a length message.
