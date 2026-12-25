# AGENTS.md

Guidance for AI coding agents working in this repository.

## Project

MoveThisHere is an [Oxygen Not Included](https://store.steampowered.com/app/457140/) mod that adds one building, the Hauling Point: a free, instant marker that duplicants fill with selected materials (solids, liquids, gases), which is then removed to drop the contents on that spot.

This repo is a fork of DoctorFeelGoodMD's original mod. Its main addition is native multiplayer support for [ONI Together](https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126) through `ONI_Together_API` 0.8.1. The current targets are ONI Together 0.9.1-alpha and the vendored API 0.8.1. Read the multiplayer sections of [README.md](README.md) before touching anything under `Multiplayer/`; they explain the design, sync coverage, known limitations and the in-game test plan.

## Docs map

| File | Holds | Update when |
|---|---|---|
| [README.md](README.md) | Behaviour: features, install, build, multiplayer design, sync coverage, limitations, in-game test plan | A player-visible behaviour or sync rule changes |
| `AGENTS.md` §Operational reference | Operations: scripted harness, manual fallback, log lines, NetId math, findings already reproduced in game | You learn something durable in a test session |
| [PLAN.md](PLAN.md) | Status board: what is being worked on, what remains, what is out of scope | You start, finish or drop a work item |
| `Oxygen_Not_Included_Together/` | Read-only upstream source at the reference tag | Never |

README.md is the user-facing source of truth for behaviour; this file is the source of truth for agent rules and operational details, and the operational reference must not grow a second copy of README behaviour.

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
```

`MoveThisHere/ModAssets/` is the only place for shipped assets: the csproj (`$(ModSource)`) copies yaml, preview, `anim/` and `locales/` from there into `dist/MoveThisHere/`. This follows the common ONI mod template (also used by ONI Together). Never keep a second copy of an asset or locale anywhere else.

Do not edit anything under `_tools/`, `dist/`, `obj/` or `bin/`; they are generated or local-only. `_tools/.cache/ci-*` folders are stale copies of the repo, not the source of truth.

`Oxygen_Not_Included_Together/` is a local, read-only checkout of ONI Together fast-forwarded to `origin/0.9.2` (`3d018d8c`, source version `0.9.1-alpha`; the `v0.9.2` tag does not exist upstream and `v0.9.1` points at the same commit). Its `ONI_Together_API/` source tree is still compatible with API 0.8.1, and this mod still ships the vendored API 0.8.1. Read its source there to check how a synced type, packet or Harmony patch really behaves instead of guessing from the vendored `lib/ONI_Together_API.dll`; it is not part of this solution, is never built or shipped from here, and must not be modified except by the user's explicit reference-update request.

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
2. README.md is updated when behaviour or sync coverage changed; PLAN.md status is current; AGENTS.md §Operational reference gets anything newly reproduced in game.
3. Any in-game check is named: which README test-plan items you ran and the harness commands used (see below). Placement, removal and live sync cannot be proven by the unit tests.
4. A test that finds a bug is not done until the bug is fixed (with a unit test where the logic is testable) or filed as a PLAN item. Do not tick the README box and leave the defect unfiled.

### Where evidence goes

- **README.md** — the verdict only: a checked test-plan line with the date and one parenthetical on how it was verified. No coordinates, no raw output.
- **AGENTS.md §Operational reference** — the durable detail: a dated `§3.x` entry with environment, the repeatable command sequence, a results table and how the world was restored. Only facts reproduced in game; correct the entry when a later run contradicts it. Keep this section sanitized (no personal account names/IDs or machine-specific user paths).
- **PLAN.md** — status plus a link (`AGENTS.md §3.8`); never a second copy of the evidence.
- **Commit message** — what changed and why. Evidence lives in the docs, not in the commit body.

## In-game testing (two instances on one PC)

Default to the scripted path. It needs no window focus, no coordinates and no screenshots, and it records what happened:

```powershell
.\scripts\launch-two-instances.ps1 -SavePath "<colony>.sav"     # host + client, auto load/join
.\scripts\harness.ps1 -TestRoot <root> -Instance both -Send 'hp status' -Wait
```

Script usage, the command tables and a dump-diff example are in README.md, section *Scripted in-game testing*. Operational details (ports, pitfalls, known gaps) are in this file §3; the manual fallback for checks that need a real UI is §4. If this machine refuses to run unsigned local scripts, invoke them as `powershell -NoProfile -ExecutionPolicy Bypass -File <script>`; in that form put several commands in one `-Send` string separated by `;`.

Constraints that still bite, whatever path you use:

- The install is a repack with a path-keyed single-instance check, and a bare launch exits with "Steam not initialized". Fake `SteamAppId` / `SteamGameId` / `SteamClientLaunch` (and `SteamPath`), and run the client from a different exe path (`C:\Games\ONI2` junction).
- Both instances share `Documents\Klei\OxygenNotIncluded` (saves, `kplayerprefs.yaml`, `mods.json`). Back up `mods.json` and the colony folder first; joining saves the host's game immediately.
- Each instance needs its own `-logFile`; `Player.log` is shared and overwritten. Log timestamps are UTC, harness result lines are local time.
- Cancel any Mod Updater offer to reinstall MoveThisHere: it overwrites the locally built DLL in `mods/Steam/3851614451`.
- The host runs the simulation, but pause is synced: a paused client re-pauses the host within about two seconds, so unpause the client (or both) to resume.
- Run one launch at a time. A `launch-two-instances.ps1` call still waiting for `Game Server started` starts its client even after you kill the host, and that stray client produces the "instance already running" dialog. Kill the background job as well as the processes, count `Get-Process OxygenNotIncluded` (must be 0) before the next launch, and use a fresh `-TestRoot` per run (the harnesses replay an existing command file from the start).
- Rebuild before a re-test, then check that `dist/MoveThisHere/MoveThisHere.dll` has a new timestamp: an unchanged DLL means you are about to test the previous build. Restore the colony folder from the backup between runs; joining the first client already saved the host once.
- Quoted names do not survive `powershell -File ... -Send 'hp rename 1 "搬运点 #1" X'` (the native argument parser eats the inner quotes). Append the line to `<root>\<instance>\mth_commands.txt` yourself or dot-invoke the script from a Bypass session; §3.5.12 below has the working recipe.
- `hp build <cell> drag` continues the previous drag, so a repeated event on one cell is rejected by `BuildTool.TryBuild`. A plain `hp build` re-activates the tool, resets the drag cell and legitimately places a second marker.
- After adding or changing a runtime patch, grep the instance log for its `[MoveThisHere/MP] ... installed` line before trusting a test result: a patch that failed to install leaves the old behaviour in place.

## Code rules

- Target stays `netstandard2.1` with C# 9.0. Do not switch to net471/net48: `ONI_Together_API` is netstandard2.1 and a .NET Framework project cannot reference it. Avoid language or BCL features newer than that.
- Single player must behave exactly like the original mod. Gate every multiplayer path on `MP.Present` / `MP.InSession` / `MP.IsHost` (see `Multiplayer/MP.cs`), and never let ONI Together being absent throw or spam the log.
- Code that touches ONI Together types must survive API drift: resolve its internal types by name, wrap calls in try/catch, log a `[MoveThisHere/MP]` warning and fall back rather than crash. Read the real types in `Oxygen_Not_Included_Together/` before relying on a name or signature.
- Multiplayer integration is wired up in `MoveThisHere_Patch.OnAllModsLoaded` (packet auto-registration plus `HaulingPointSliderPatch`, `UpstreamStoragePatch` and `StorageSync`). New dynamic patches belong there, not in static `[HarmonyPatch]` attributes against ONI Together types. ONI Together 0.9.1-alpha owns building placement and lifecycle through `BuildingLifecycleSyncer`; since 2.6.0 there is one Hauling Point per cell, so markers stay in that cell + layer lifecycle tracker and renames, filters and capacity use ONI Together's native `UserNameableChangePacket`, `TreeFilterable` / `BuildingConfigPacket` and `ISingleSliderControl` packets. Do not reintroduce the removed `BuildPacket` sender/receiver, `DeconstructCompletePacket` client patches, custom spawn/rename/filter packets or the old lifecycle exclusion.
- `OniMutiplayerPatch` targets only ONI Together 0.9.1-alpha (read from sibling `mod_info.yaml`, fallback assembly informational version) and shows a deferred modal warning dialog from `CompatibilityWarning.cs` when another version is loaded.
- Never patch another mod's Harmony patch method: a detour installed on it did not run (confirmed against ONI Together's `BuildingComplete.OnCleanUp` prefix). Patch the vanilla method or the packet's `OnDispatched` instead, and state in the comment which upstream assumption the patch depends on; §7.4 below is the worked example.
- `DeleteObject()` destroys through Unity's deferred `Destroy`, so `OnCleanUp` runs at the end of the frame. Never guard a removal with a flag scoped around the delete call; mark the object or announce the removal before deleting.
- A runtime patch should log one `[MoveThisHere/MP] ... installed` line on success and a warning naming the missing target on failure. It must fall back to ONI Together's own behaviour, and the log line is what lets an in-game test prove the patch is live.
- Packets are duck-typed classes with `Serialize` / `Deserialize` / `OnDispatched`, registered via `PacketRegistryAPI.AutoRegisterAll`. Changing a packet's fields or order breaks compatibility with peers running another build; keep the packet compatibility test passing and bump `version` in `MoveThisHere/ModAssets/mod_info.yaml` when the wire format changes.
- Removal and settings are host-authoritative. Only the host calls `Storage.DropAll` and runs the `Sim1000ms` self-destruct in a session; clients send requests and apply the host's broadcast. Set `MP.Applying` while applying network values so change handlers do not echo them back.
- Stored contents sync through `HaulingPointStoragePacket` (host-authoritative, addressed by cell since 2.6.0): never rely on ONI Together's per-item `StorageItemPacket` or `StorageSyncer` for a marker, and never treat a client-local `Storage.Store` as authored — it is replaced by the host's snapshot. `HaulingPointStatePacket` since 2.6.0 carries only Auto-Drop / Auto-Spill / Auto-Bottle; capacity is the native slider path and filters/names are upstream packets. Adding or changing a packet field changes the wire format, so bump `version` in `mod_info.yaml` (this path is worked through in §7.3 and §3.9 below).
- Branch on authority with `MP.Role` (`SessionRole.Solo` / `Host` / `Client`, see `Multiplayer/SessionRole.cs`) instead of re-deriving it from `InSession` / `IsHost`. Write a whole settings set through `HaulingPoint.ApplySettings` so the Auto-Bottle fetch filter stays consistent. The *State machines* table in README.md names every state machine and its owner; update it when you add or change one.
- Since 2.6.0 there is one Hauling Point per cell: placement and runtime `HaulingPointIndex` reject a second marker on an occupied cell, and old stacked saves keep the first live entry while duplicates are rejected in `OnSpawn` (objects are not deleted automatically). Do not restore cell + name addressing or custom rename/filter hooks; those are ONI Together's native packets now. `OniMutiplayerPatch` remains a required dependency for clearing stale side-screen callbacks.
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
- AGENTS.md §Operational reference is operational memory: harness usage, manual fallback, exact coordinates, log lines, NetId math and A/B evidence. Add a finding only once it is reproduced, and correct it when a later test contradicts it. A new test session gets its own dated `§3.x` entry (environment, TestRoot, results table, repeatable command sequence, cleanup), or extends the `§7.x` finding it reproduces when it only re-measures an upstream behaviour. Keep it sanitized: no personal account names/IDs or user-specific paths.
- PLAN.md is the status board. It may link to evidence in AGENTS.md §Operational reference but should not duplicate it.
- `workshop/desc_en.txt` and `desc_zh.txt` are the English and Chinese Steam Workshop descriptions (BBCode), split per language so each one fits the upload field on its own; paste them into the uploader as-is. They change only when player-visible features change. Workshop descriptions must not contain external links (for example GitHub or other third-party websites); only plain text and Steam Workshop item links are allowed. Steam caps a description at 8000 UTF-8 *bytes*, not characters (`k_cchPublishedDocumentDescriptionMax`), so the Chinese file costs three bytes per character; `build.cmd -Test` fails when either file outgrows that budget. Over the cap, the Workshop page only reports "there was an error saving your title and description", never a length message.

## Operational reference (sanitized)

> This section preserves durable operational knowledge. The rules above win when they conflict. Keep this section sanitized: no personal account names/IDs or user-specific paths.

| 想做的事 | 看哪节 |
|---|---|
| 跑一次单/双实例实测 | §3 脚本化实测（首选） |
| 换过构建/存档后重跑一次 | §3.1.1 一次干净的重跑 |
| harness 命令、脚本参数、两端 diff | §3（完整参数表在 README 的 *Scripted in-game testing*） |
| 脚本覆盖不到的 UI / 动画 / 弹窗 | §4 手工兜底 |
| 判断游戏在不在跑、查关键日志 | §5 日志 |
| 反推某个 NetId 是不是搬运点 | §6 NetId 数学 |
| 上游为什么这么行为、已有结论 | §7 已查清的上游行为 |
| 同格拆除、客户端误删幸存者 | §7.4 |
| probe、上游源码、PowerShell 坑 | §8 工具链 |
| 开测前 / 收尾的勾选 | §9 检查清单 |

**最快路径**（详细参数见 §3）：

```powershell
# 1) 起 host + client：自动读档开服、自动 LAN 直连
.\scripts\launch-two-instances.ps1 -SavePath "<colony>.sav"
# 2) 确认两端都进了会话（session=True 之前动作都只在单机生效）
.\scripts\harness.ps1 -TestRoot <root> -Instance both -Send 'hp status' -Wait
# 3) 动手，然后两端 dump 对比
.\scripts\harness.ps1 -TestRoot <root> -Instance client -Send 'hp cap <cell> - 1500' -Wait
.\scripts\harness.ps1 -TestRoot <root> -Instance both -Send 'hp dump after' -Wait
```

收尾按 §2 还原 `mods.json`、存档和（如果换过）本地 DLL。

---

### 1. 环境与版本

| 东西 | 位置 |
|---|---|
| 游戏本体（主机实例） | `C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded` |
| 客户端实例（junction） | `C:\Games\ONI2` → 指向上面的本体 |
| 存档 / 模组 / 配置 | `C:\Users\<user>\Documents\Klei\OxygenNotIncluded` |
| 本地模组 | `Documents\Klei\OxygenNotIncluded\mods\Steam\<workshopId>` |
| `mods.json` | `Documents\Klei\OxygenNotIncluded\mods\mods.json` |
| 云存档 | `Documents\Klei\OxygenNotIncluded\cloud_save_files\<steam-id>\<colony>\<colony>.sav` |

版本（2026-12-19 验证，详见 §3.14）：ONI `U60-766861-SCRPAN`，ONI Together `0.8.2-alpha`，本机安装 MoveThisHere `2.2.1`，双端测试临时部署 `2.4.0`。
双实例共享同一个 Steam 模拟账号（`<steam-id>` 由测试环境伪造），所以 Steam 大厅不可用，联机统一走 **LAN 127.0.0.1:8080**（文件传输 8081）。

junction 不存在时：`cmd /c mklink /J C:\Games\ONI2 "<game>"`；`scripts/launch-two-instances.ps1` 会自动建（`-RecreateJunction` 重建）。

`mods.json` 的启用语义：`"enabled": false` **不等于禁用**；只要 `enabledForDlc` 里包含 `"EXPANSION1_ID"`，在 DLC 存档里就会加载。

- 禁用某个模组：把它的 `enabledForDlc` 清空（`[]`）；启用：把 `"EXPANSION1_ID"` 放回去。
- 只改这一处，不要移动/改名模组目录。
- 启动日志里搜 `Loading MOD dll: <name>.dll` 确认真的加载/没加载；仅看 `Successfully loaded from path` 不算数（那行对所有已知模组都会打）。

`build.cmd` 需要 `_tools\dotnet`。在 git worktree 里 `_tools` 是缺失的（git-ignored），第一次构建前补一个 junction：

```powershell
cmd /c mklink /J "<worktree>\_tools\dotnet" "<repo-root>\_tools\dotnet"
```

---

### 2. 安全边界与收尾（每次实测必做）

- **备份**：`mods.json` + 整个要用的 colony 目录（含 `auto_save`）到 `%TEMP%\<name>_backup`。
- **确认没有残留进程**：`Get-Process OxygenNotIncluded`；有就先杀掉。
- **加入客户端会让主机立刻保存一次游戏**（日志 `Saved to ...`），之后每个周期还会自动存档。本轮所有改动都会进这个存档，测试结束后必须从备份还原。
- 两个实例共享 `Documents\Klei\OxygenNotIncluded`：`kplayerprefs.yaml`、分辨率等以**最后退出的实例**为准；`Player.log` 共享且被覆盖，只读各自的 `-logFile`。
- **Mod Updater 提示重装 MoveThisHere 时取消**：它会把 Workshop 版本覆盖到 `mods/Steam/3851614451`，冲掉本地构建的 DLL。换 DLL 前先整目录备份。
- **收尾**（PowerShell）：

    ```powershell
    Get-Process OxygenNotIncluded | Stop-Process -Force
    Start-Sleep -Seconds 6
    Copy-Item "<backup>\mods.json" "<klei>\mods\mods.json" -Force
    Remove-Item "<klei>\cloud_save_files\<account>\<colony>" -Recurse -Force
    Copy-Item "<backup>\<colony>" "<klei>\cloud_save_files\<account>\<colony>" -Recurse -Force
    ```

- 还原后核对：文件数、每个文件大小、`<colony>.sav` 的 LastWriteTime 与备份一致；如果换过本地 DLL，也还原 `mods/Steam/3851614451`。最后跑一遍 `build.cmd -Configuration Release -Test`。
- 可能遇到的弹窗：
  - 「模组安全模式」（上次崩溃遗留）：点「好的」。**个别实例会以无模组状态进主菜单**（没有 `MULTIPLAYER`、日志里也没有后续 `Loading MOD dll`）；这种实例杀掉重开，重开一般不再弹。
  - 客户端 `保存失败: IOException. You may not have enough free space!`：两个实例同时写同一云存档路径的瞬时锁，不是磁盘满（先看 `Get-PSDrive C`）；点「好的」继续。

---

### 3. 脚本化实测（首选）

2026-12 起优先走这条路径；§4 的手工点击法只在脚本覆盖不到时兜底。完整命令参考在 README 的 *Scripted in-game testing* 一节。

#### 3.1 起步

`scripts/launch-two-instances.ps1` 设好假 Steam 环境、每实例一个 harness 目录、junction 和 `ONI_TOGETHER_AUTO`，等主机 `Game Server started!` 后自动拉起客户端，并把 pid / 日志 / 目录写进 `<root>\state.json`：

```powershell
.\scripts\launch-two-instances.ps1 -SavePath <sav> [-TestRoot <dir>] [-Port 8080] [-Loss 0.1] [-KleiRoot <dir>] [-RecreateJunction] [-NoClient]
```

- 日志：`<root>\host.log`、`<root>\client.log`；harness 目录：`<root>\host`、`<root>\client`。
- 脚本只启动进程，不写存档 / `mods.json`；只有 `-KleiRoot` 会把 profile 重定向。
- 就绪判据：host `Game Server started!`；client `Reconnection setup complete` / `All players are ready!`。

`scripts/harness.ps1` 发命令、等结果、看尾部：

```powershell
.\scripts\harness.ps1 -TestRoot <root> -Instance host|client|both -Send 'hp status' [-Wait] [-TimeoutSeconds 30]
.\scripts\harness.ps1 -TestRoot <root> -Instance host -Tail -TailLines 30
```

##### 3.1.1 一次干净的重跑（换构建 / 换存档 / 上一轮失败后）

这套顺序能避开 2026-12-07 实测踩过的两个坑：残留进程撞「实例已运行」、测到的是上一版 DLL。

```powershell
Get-Process OxygenNotIncluded | Stop-Process -Force   # 残留实例会让下一次启动弹「实例已运行」
Start-Sleep -Seconds 6
# 还原 colony（§2 的备份）后再起：加入客户端时主机会立刻保存
$root = "$env:TEMP\mth_run_$(Get-Date -Format HHmmss)"   # 每次新 root，旧命令不会被重放（§3.5.3）
cmd /c build.cmd -Configuration Release                  # 只有改过代码才需要
(Get-Item dist\MoveThisHere\MoveThisHere.dll).LastWriteTime   # 时间戳没变 = 还是上一版（§3.5.15）
powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\launch-two-instances.ps1 -SavePath <sav> -TestRoot $root
```

`launch-two-instances.ps1` 在等 `Game Server started` 时，被杀的如果只是游戏本身，脚本会在超时后照旧拉起客户端——第二次启动就撞「实例已运行」。杀游戏的同一轮里把那个后台作业也停掉（`job_kill` / `Stop-Job`），启动前用 `@(Get-Process OxygenNotIncluded).Count` 确认是 0。

就绪后再按 §3.3 发 `hp status`；两端 `session=True` 之前所有动作都只在单机生效。

#### 3.2 两套 harness 与环境变量

| harness | 变量 | 命令文件 | 结果文件 |
|---|---|---|---|
| ONI Together | `ONI_TOGETHER_TEST_DIR` | `commands.txt` | `results.txt`（UTC 时间戳） |
| MoveThisHere | `MOVETHISHERE_TEST_DIR` | `mth_commands.txt` | `mth_results.txt`（本地时间） |

| 变量 | 作用 |
|---|---|
| `ONI_TOGETHER_AUTO` | `host\|<sav 绝对路径>\|<ip>\|<port>` 或 `join\|<ip>\|<port>`；主菜单自动读档开服 / 直连，不再点 MULTIPLAYER |
| `ONI_TOGETHER_KLEI_ROOT` | 主菜单后把 `Documents\Klei` 重定向（存档 / prefs / mods 隔离） |
| `ONI_TOGETHER_TEST_LOSS` | 0..1，丢不可靠包，测重同步 |

两个 harness 都在 `Update` 里每 0.5 s 轮询、按行执行，一行输入对应一行结果。变量必须在**进程启动前**设置（都是静态只读字段）。

两边刻意用**不同的命令 / 结果文件**：共用一套会变成两个 reader 各自维护 offset、两个 writer 抢同一个 `results.txt`。上游 `TestHarness` 是 `internal static`，没有扩展点，所以模组专属命令只能自己实现。Release 版可用的调试面只有这套 TestHarness、`Shift+F1` 网络统计和游戏根目录的 `ONI_Together_Log.txt`；`DevToolMultiplayer` 与 `[UnitTest]` 发现逻辑是 `#if DEBUG`，Workshop 版没有，`DevMenu.Update` 第一行就 `return`。

#### 3.3 命令

MoveThisHere（`hp` / `mth` 前缀可省；`<name|->` 的 `-` 表示「该格唯一那个」，有歧义会报错）：

```
status | list [cell] | dump [name] | build <cell> [drag]
cap <cell> <name|-> <kg>
toggle <cell> <name|-> bottle|drop|spill <0|1>
rename <cell> <name> <new>
remove <cell> <name>
fill <cell> <name> <element|prefab> <kg>
store <cell> <name> <itemCell>
select <cell> <name>
tags <cell> <name>
copy <srcCell> <srcName> <dstCell> <dstName>
log <text> | help
```

ONI Together 常用：`build PREFAB CELL ELEMENT`、`deconstruct CELL`、`dig / cancel / sweep`、`sandbox on|brush|spawn|destroy`、`speed 0-3`、`pause / unpause`、`status`、`census NAME`、`dump NAME X0 Y0 X1 Y1`、`dumpc NAME CELL R`、`items CELL`、`dupes NAME`、`hardsync`、`quit`。

#### 3.4 怎么断言

- `hp status`：`role / session / host / client / localId / game / paused / speed / cycle / time / points`。**`session=True` 之前所有动作都只在单机生效**。
- `hp list [cell]`：每格 `cell / name / cap / stored / drop / spill / bottle / netId`；两端应逐字段一致，netId 对搬运点是确定值（§6）。
- `hp dump <name>`：`meta`（role / cycle / localId，两端必然不同）+ `points`。只 diff `.points`：

```powershell
$a = (Get-Content "$root\host\mth_after.json" | ConvertFrom-Json).points
$b = (Get-Content "$root\client\mth_after.json" | ConvertFrom-Json).points
Compare-Object $a $b -Property cell,name,capacity,stored,selfDestruct,spill,allowBottle,netId
```

- 世界层面用上游 `dump NAME x0 y0 x1 y1`（元素 / 质量 / 各层对象 / 物品）再 diff；`census` 看两端 NetId 总数与 prefab 分布。
- 判「在跑」：`hp status` 的 `cycle/time` 是否前进（或上游 `status` 的 `paused/speed`），**不要**用 `Lookup failed` 计数（§5）。

#### 3.5 坑与限制

1. `ONI_TOGETHER_AUTO` 注释写 `host:<save>`，**实际分隔符是 `|`**；不传端口时默认 **8090**，不是我们的 8080。
2. `ONI_TOGETHER_KLEI_ROOT` 在**主菜单**才生效：启动阶段读的仍是真实 profile 的 `mods.json`；测试 profile 要预先播种。
3. **新进程会从头重放已有命令文件**（`_consumed` 从 0 开始）。重启前换一个新的 TestRoot，或清空命令文件。
4. 本机会话会拦仓库里的未签名脚本（报 `未对文件进行数字签名`）：用 `powershell -NoProfile -ExecutionPolicy Bypass -File <script>`；这种调用下多命令写成一个 `-Send "a; b"` 字符串（`-File` 会把数组用逗号拼成一个参数）。
5. 普通 `hp build` 先 `PlanScreen.CopyBuildingOrder` 再 `Activate` + `TryBuild`；少了前者 `TryBuild` 会在建好对象后抛异常（`drag` 复用已激活的工具，见 13）。返回时对象还没 `OnSpawn`（name/netId 为空、cap=Infinity），等约 0.5 s 再 `list`。`TryBuild`、`buildingOrientation`、`lastDragCell` 都是 private，必须用 `AccessTools.Method` + `Traverse`：本模组编译时用的是**未 publicize** 的游戏程序集，ONI Together 能直接调是因为它用 publicized 引用。
6. `hp fill` 用 `Element.substance.SpawnResource(...)` + `Storage.Store(...)`（复制人交货路径）。存量现在由主机按快照广播（§7.3、§3.9）：在客户机 fill 只会被主机的快照覆盖，测试时以主机为准。
7. 只 unpause 主机会在约 2 s 内被处于暂停的客户端重新暂停；要跑模拟就 unpause 客户端（§4.7）。
8. **日志时间戳是 UTC**，`mth_results.txt` 是本地时间（UTC+8）：`22:42:45` 对应日志 `14:42:45`。
9. 加入客户端时主机会立刻保存（见 §2「加入客户端会让主机立刻保存」），本轮改动会写进存档，别忘还原。
10. `NetworkIdentity.NetId` 是 public **field** 不是 property；harness 用反射读，没装 ONI Together 时为 0。
11. `System.DateTime.Now` 要写全名：ONI 程序集里有同名全局类型把 `System.DateTime` 遮住。
12. `powershell -File harness.ps1 -Send 'hp rename 144496 "搬运点 #1" StackA'` 会失败：内层双引号在原生参数解析时被吃掉，PowerShell 报 `positional parameter cannot be found`。带名字的命令改成自己写文件：`[System.IO.File]::AppendAllText("$root\client\mth_commands.txt", $line + [Environment]::NewLine, (New-Object System.Text.UTF8Encoding($false)))`，再按行数轮询 `mth_results.txt`；在同一 pwsh 里 dot-invoke 脚本也可以。
13. `hp build <cell> drag` 才是「同一次拖拽的下一个事件」：普通 `hp build` 会 `Activate` 工具并把 `lastDragCell` 清成 -1，连续两次就是两次独立点击、会叠出第二个搬运点。`drag` 不重新 Activate，`TryBuild` 自己按 `cell == lastDragCell` 拒绝同格重复事件。
14. **「实例已运行」弹窗**通常不是单实例检查的锅，而是上一次 `launch-two-instances.ps1` 作业还活着：它等到 180 s 超时后会再拉起一个客户端（pid 见它的输出）。启动前先 `@(Get-Process OxygenNotIncluded).Count`，应为 0；`<root>\state.json` 只记录脚本自己拉起的那一对，对不上就是有残留。
15. `build.cmd` 在没有源码变化时是秒级空构建，`dist\MoveThisHere\MoveThisHere.dll` 的时间戳不会变。换代码后重测前先看时间戳或哈希，否则测的是上一版（2026-12-07 为此浪费过一轮）。
16. `sandbox destroy <cell>` 删不掉搬运点：它作用在 Building 层，搬运点在 `MovePlacer`（44）。目前没有 harness 入口能让主机走「非模组删除路径」，`hp remove` 走的是 `DeconstructableHaulingPoint.OnDeconstruct`。
17. `Storage.DropAll(spill, spill)` 的实际语义（`Storage.DropAll` 的 IL 里 `vent_gas`/`dump_liquid` 两个 bool）：spill=0 时液体/气体只是从 storage 里拿出来落到地上（`hp dump` 里是 `Water/100` 这样的 item），spill=1 时走 `Dumpable.Dump` 直接进世界网格。游戏里没有 `BottledWater` 这个 prefab（Assembly-CSharp 里搜不到该字符串），所以「瓶装」就是元素 item 本身；`hp fill` 现在也能用 `Assets.GetPrefab` 路径生成这类 item。
18. `hp copy` 调用 `CopySettingsTool.OnDragTool/OnDragComplete` 必须用反射（它们是 protected，本模组用的是未 publicize 的程序集）；`SetSourceObject` 是 public。复制设置会走 `OnCopySettings → ApplySettings + NotifyNetworkDirty`，所以是跨端同步的（和蓝图不同）。
19. 单机回归（无 ONI Together）可在备份偏好后用 `AutoResumeSaveFile` 自动读入副本（§3.14），结束后还原偏好。手动加载走 `加载游戏 → 殖民地行 → 对应存档的 加载游戏`。先确认日志中有 `[MoveThisHere/Dev] harness ready`，再等 `hp status` 显示 game=True。

#### 3.6 首次脚本实测（2026-12-07）

环境：ONI `U60-766087-SCRPAN` + ONI Together 0.8.1（Workshop 3630759126）+ 本轮 `dist` 构建，存档 `夹层`（Cycle 12，4 个已有搬运点）。

- **单实例**：`ONI_TOGETHER_AUTO=host|夹层.sav|127.0.0.1|8080`，约 22 s 出现 `Game Server started!`；`hp status` → `role=Host session=True`。
- **双实例**：同一脚本拉起 junction 客户端，约 22 s `join` 成功；两端各 5 个搬运点、netId 完全一致（cell 141944 → `992891434`）。
- **同步**：客户端 `hp cap`→2500、`hp toggle bottle 1` → 主机一致；客户端 `hp remove` → 两端消失；主机 `hp toggle drop 1` + `hp fill 1500` + 客户端 `unpause` → Auto-Drop 在主机自毁并广播，两端同时消失（点数 5→4）。
- **dump**：两端 `mth_final.json` 的 `.points` 用 `Compare-Object` 比较无差异。
- 两端日志没有 `[MoveThisHere/MP]` 警告、没有异常。

#### 3.7 脚本覆盖不到的

脚本能驱动逻辑动作，但下面这些要眼睛或鼠标，走 §4：

- 侧屏是否真的重绘（`hp select` 只保证面板被选中）。
- 放置 / 拆除动画，Auto-Spill 的装瓶 vs 倾泻外观。
- Chat 窗口、`Shift+F1` 网络统计、「模组差异」弹窗。
- 掉落物在客户端出现的**时机**（2.2.0 起由 despawn 快照同步，见 §3.13；动画/视觉仍要看）。

#### 3.8 验收补测（2026-12-07 晚）

环境：ONI `U60-766087-SCRPAN` + ONI Together 0.8.1 + 本轮 `dist` 构建，存档 `夹层`（Cycle 12，4 个搬运点），主机 + 1 客户端，LAN 8080。TestRoot `%TEMP%\mth_now_8`（同格/容量/同名/实心/0.2 s/占位格/Auto-Drop）和 `mth_now_9`（拖一排、单点拆除复测）。两次都是新 root，避免 §3.5.3 的命令重放。

结果（全部脚本断言，细节见 README *In-game test plan* 的勾选行）：

| 项 | 动作 | 结果 |
|---|---|---|
| 同格堆叠 | 主机在 144496 连放两个，改名 `StackA`/`StackB`，客户端设 A=1234、主机设 B=5678 | 两端逐字段一致；拆除 A 后 B 带 5678 留在两端（修复后，见 §7.4） |
| 同格同名 | 客户端把 `StackC` 改名为 `StackB`；主机同样尝试 | 两次 `rename => requested="StackB" now="StackC"`，两端名字不变 |
| 实心格 | 143856（`SandStone`，`solid=true`）主机、客户端各建一次 | 两端都是 `nothing placed (invalid location?)`，两端无搬运点 |
| 0.2 s 并发 | 同一瞬时给两端追加 `hp cap 144496 StackB 9100/8100` | 两条结果时间戳相距 47 ms；两端最终都是 8100 |
| 拖一排 | 客户端 `hp build 146397`，然后 146398/146399/146400/146401 用 `drag`，146398 上重复一次 `drag` | 5 个点、逐格一致、重复事件 `nothing placed`；两端 `points=9` |
| 占位格 | 主机建在 144488（该格有 `Ladder`） | 两端都出现搬运点，`dump` 里 Ladder 仍在（Building 层） |
| Auto-Drop | 客户端 `toggle drop 1`，主机 `fill 9000`（上限 8100） | 两端同时消失，`points` 11→10 |
| 单点拆除 | 客户端拆 146399、主机拆 146400 | 两端各自消失，`points` 剩 7，两端一致 |

最终 `hp dump final` 的 `.points` 用 `Compare-Object -Property cell,name,capacity,stored,selfDestruct,spill,allowBottle,netId` 比较：无差异；两端日志无 `[MoveThisHere/MP]` 警告和异常。

可重复命令序列（带名字的参数要绕开 `-File` 的引号解析，见 §3.5.12）：

```powershell
# 起点：两端 session=True、已 unpause（先 client 后 host，否则主机被重新暂停）
hp build 144496 ; hp build 144496                     # 同格叠两个
hp rename 144496 "搬运点 #1" StackA ; hp rename 144496 "搬运点 #2" StackB
# 客户端 hp cap 144496 StackA 1234；主机 hp cap 144496 StackB 5678
# 客户端 hp rename 144496 StackC StackB                # 同名，应被拒绝
# 客户端 hp remove 144496 StackA                       # 只删 A
hp build 146397                                       # 新一轮拖拽的第一格
hp build 146398 drag ; hp build 146398 drag           # 同格重复事件：第二次被 TryBuild 拒绝
hp build 146399 drag ; hp build 146400 drag ; hp build 146401 drag
hp build 143856                                       # 实心格：两端各试一次
# 0.2 s 并发：同一瞬间给 host/client 的 mth_commands.txt 各追加一条 hp cap
hp dump final                                         # 两端 diff .points
```

收尾：杀进程 → 还原 colony（22 个文件、`夹层.sav` 1463117 字节 @ 22:27:11）与 `mods.json`（与本轮备份一致），本地 DLL 也还原成测试前那版（21:32 构建）。

#### 3.9 存量同步实测（2026-12-07 晚，修 §7.3 之后）

环境同 §3.8；TestRoot `%TEMP%\mth_now_12`，新包 `HaulingPointStoragePacket`，`mod_info.yaml` 2.1.0。

| 场景 | 结果 |
|---|---|
| 主机 `hp build 144496` + `hp fill ... SandStone 500` | 客户端 1 s 内 `stored=500`、`items=[SandStone/500]` |
| 客户端再 `hp fill ... Copper 300` | 客户端瞬时 800，2 s 后回到 500（主机快照覆盖），主机始终 500 |
| 客户端 `quit`，手动起第二个客户端加入 | 未发生任何 store，`hp list` 直接 500：ticker 请求 + 主机应答补到存量；加入时主机 `Saved to ...`（15:38:31） |
| 主机再填 SandStone 100 + Water 50 | 两端 `stored=150`，`items` 都是 `SandStone/100`、`Water/50` |
| 客户端已确认存量后再由主机 fill 700 | 主机 fill 结果 23:41:59.077，客户端 23:41:59.227 已是 `stored=800`：`Storage.Store` 的 postfix 立即广播，不依赖 ticker |
| 客户端拆掉带 500 kg 的点 | 两端消失；主机该格出现掉落的 `SandStone/500`；客户端 0 条 `StoreItemPacket ... queued pending removal`，无 `[MoveThisHere/MP]` 警告 |

收尾：杀进程 → 还原 colony（22 个文件，`夹层.sav` 1463117 字节 @ 22:27:11）与 `mods.json`，本地 DLL 还原成备份版本。

---

#### 3.10 P2 收尾实测（2026-12-07 深夜）

环境同 §3.8。三组会话：`mth_p2_1` / `mth_p2_2` / `mth_p2_3`（重连持久化，第二、三个客户端都是手工按 §4.1 的方式起的）和 `mth_p2_7`（复制设置、Auto-Bottle 过滤器、Auto-Spill；`mth_p2_6` 是同组的旧构建）。

- **重连持久化**：`Persist`（144496，cap 4321、spill 1、bottle 1、SandStone 500）在主机保存 → 双端退出 → 重新加载存档后名称 / 容量 / 开关 / 存量全在；期间新增的 `Added`（146397，cap 777）和 `P2Test`（146400，cap 1000、SandStone 250）也随存档保留，重连的客户端直接看到。
- **一次未复现的异常**：`Added` 的 100 kg Cuprite 在第一次重载后变成 0。随后用同样条件（无客户端时建点 + 填充，客户端加入触发保存）分别测 SandStone 250、SandStone 150、Copper 150，三次都正常保留；原因未查清，后续若再见先查是否被复制人取走。
- **复制设置**：主机 `hp copy 144496 Src 146397 Dst` → Dst 变成 cap 1234 / drop 1 / spill 1 / bottle 1，客户端同步显示相同值（`OnCopySettings` 会 `NotifyNetworkDirty`）。
- **Auto-Bottle**：`hp tags` 在 bottle=1 时 `forbidden=<none>`，bottle=0 时 `forbidden=LiquidSource,GasSource`。这是复制人「送不送瓶装物」依赖的过滤器；复制人实际行为没观察。
- **Auto-Spill**：spill=0 拆点 → 144496 出现 `Water/100` item（双端一致）；spill=1 拆点 → 100 kg 水铺在 144494–144501（双端都有液体、无 item，质量因液体模拟略有差异，外观一致）。
- 收尾：杀进程、还原 colony（22 文件，`夹层.sav` 1463117 @ 22:27:11）与 `mods.json`，本地 DLL 还原成备份版本。

---

#### 3.11 单机（无 ONI Together）回归（2026-12-07 深夜）

- 把 `mods.json` 里 `ONI_Together` 的 `enabledForDlc` 清空，MoveThisHere 保持启用；启动日志的 `Loading MOD dll:` 只有 ModUpdateDate / MoveThisHere / ONI_Together_API / ShowRange，`Active Mods (3)`。
- 手动加载存档（路径见 §3.5.19）；`[MoveThisHere/Dev] harness ready` 出现后才发命令。
- `hp status` → `role=Solo session=False host=False client=False localId=0`，`netId=0`（没有 ONI Together）。
- 在存档里依次执行 build / rename / cap / toggle(bottle, spill) / fill / list / tags / copy / remove，全部正常；`hp tags` 在 bottle=0 时仍是 `LiquidSource,GasSource`。
- 日志 0 条 `[MoveThisHere/MP]`、0 个 NullReference / 未处理异常（只有一条自己把 `hp copy` 指到空格子产生的 `ArgumentException`，是 harness 的正常报错）。
- 收尾：杀进程 → 还原 `mods.json`（ONI Together 重新启用）、colony（22 文件，`夹层.sav` 1463117 @ 22:27:11）与本地 DLL。

#### 3.12 掉落物的客户端身份（2026-12-08，修复前，当时是 README 已知限制 #1）

环境同 §3.8；TestRoot `%TEMP%\mth_drop_4`，主机 + 1 客户端，干净存档（`夹层.sav` 1463117 @ 22:27:11）。新增 `hp store` 命令（`Dev/DevHarness.cs`，直接调 `Storage.Store`，即复制人交货的终点），这样不用等筛选器/复制人就能测“地面物品搬进搬运点”。

| 动作 | 主机 `items` | 客户端 `items` |
|---|---|---|
| 起点：144496 地面 Cuprite 172.483 | 144496 = 2026525029 | 同 |
| `hp store 144495 - 144496` | 144496 空；144495 stored=172.483 | 144496 仍 = 2026525029（幽灵）；144495 stored=172.483 |
| `hp remove 144495 -` | 144495 = 2026755597 | 144495 = 2026755597 |
| `hp store 144490 - 144495` | 144495 空；144490 stored=861.441 | 144495 仍 = 2026755597（幽灵）；144490 stored=861.441 |
| `hp remove 144490 -` | 144490 = **2026755597** | 144490 = **2142679000**；144495 幽灵 = 2026755597 |
| 主机 `hardsync` | — | 144490 = 2026755597；144495 空 |

结论：

- `Storage.DropAll` 只是把存储里的对象放回世界，不触发 `Pickupable.OnSpawn`；ONI Together 的 `SpawnPrefabPacket` 只从 OnSpawn / `SpawnUtils` 发，所以主机从不广播“掉落”。
- 客户端看到的是 `HaulingPointStoragePacket` 在目标格本地重建的副本，NetId 由 `NetIdHelper.GetDeterministicEntityId`（prefab + cell + mass + temp）算出；主机物品保留它在原格注册时的 NetId。两者只在主机物品的 NetId 也恰好按目标格算出时相同（物品直接在点上生成，或在点上合并）。
- 客户端在原格的地面副本因为 `UpstreamStoragePatch` 跳过搬运点的 `StorageItemPacket` 而不会被清掉，所以存储期间就出现重影，拆除后继续留在原格。
- 首次 `remove 144495` 两端一致：物品在 144495 与原有的 Cuprite 合并成 861.441，NetId 也变成该格的 2026755597；`remove 144490` 才暴露出原格在 144495 的分叉。
- `hardsync` 后用主机存档重建客户端，NetId 与幽灵都恢复正确；修复前 desc 的临时处理办法（hard sync）有效。

可重复命令（干净存档，两端 session=True）：

```powershell
hp build 144495
hp store 144495 - 144496      # 主机；客户端 144496 出现幽灵
hp remove 144495 -
hp build 144490
hp store 144490 - 144495
hp remove 144490 -            # 主机 144490=2026755597，客户端 144490=2142679000 + 144495 幽灵
# 主机 hardsync 后两端一致
```

**已修（2026-12-08，2.2.0）**：见 §3.13。`HaulingPointStoragePacket` 带每个物品的 NetId，`HaulingPointDespawnPacket` 带主机掉落后的该格快照；客户端按 NetId 接管旧对象，不再残留幽灵。

收尾：杀进程 → 还原 colony（22 文件，`夹层.sav` 1463117 @ 22:27:11）与 `mods.json`；本地 DLL 是新构建（含 `hp store`），保留。

#### 3.13 掉落物 NetId 修复实测（2026-12-08，2.2.0）

环境同 §3.8；TestRoot `%TEMP%\mth_drop_5`（整格快照版）和 `%TEMP%\mth_drop_6`（最终 diff 版），修复后构建（`mod_info.yaml` 2.2.0），主机 + 1 客户端，干净存档（`夹层.sav` 1463117 @ 22:27:11）。

| 动作 | 主机 | 客户端 |
|---|---|---|
| 起点：144496 地面 Cuprite 172.483 | 2026525029 | 同 |
| `hp store 144495 - 144496` | 144496 空；stored=172.483 | **144496 空**（修复前是幽灵）；stored=172.483 |
| `hp remove 144495 -` | 144495 Cuprite 2026755597 | 144495 Cuprite 2026755597；144496 空 |
| `hp build 144490` + `hp store 144490 - 144495` | 144495 空；stored=861.441 | **144495 空**；stored=861.441 |
| `hp remove 144490 -` | 144490 Cuprite 2026755597 | 144490 Cuprite 2026755597；144495 空 |
| 144496 建点，`fill Water 100`，spill=0，remove | 144496 Water -1622788892 | 同 |
| 144489 建点，`fill Water 100`，spill=1，remove | 该格没有新增 Water item（原有 Cuprite/Dirt/Carbon 两端一致） | 同 |

结论：

- `HaulingPointStoragePacket` 现在带每个物品的 host NetId；客户端 `StorageContents.Replace` 先按 NetId `Find` 已有对象（包括物品原格的地面副本），有就 `Storage.Remove` + `Storage.Store` 接管，没有才 spawn 并 `NetworkIdentity.OverrideNetId`。旧副本不再残留。
- `HaulingPointDespawnPacket` 现在带主机 `DropAll` 之后该格的实际 pickupable 快照（NetId / prefab / mass / temp）；客户端 `ItemDropSync` 先按 NetId 接管（从 storage 取出、`OnStore(null)` 放回世界），没有就按快照重建并 override NetId，然后删点。spill=1 时快照里没有已被 Dump 的液体，客户端只删本地副本，不会二次倾倒。
- 最终版把“掉落后该格的全部物品”改成 `DropAll` 前后的 diff（新 NetId，或同 NetId 但质量变化），避免把同格无关的既有物品重发一遍；`mth_drop_6` 复测 144496→144495→144490 两段仍然两端同 NetId（2026755597），旧格无幽灵，日志无警告。
- 主机这次在 144495 与已有 Cuprite 合并成 861.441，NetId 2026755597；快照是“掉落后的真实状态”，所以客户端跟的是合并后的对象，不再停留在旧背包 NetId。
- 日志无 `item NetId sync disabled`、无 `apply dropped items failed`、无 `[MoveThisHere/MP]` 警告；`NetworkIdentitySync.TryCreate` 正常解析到 `NetworkIdentity`（上游改类型/字段/方法时会打一条 `LogError`，仍回退旧行为，不崩游戏）。
- 单测覆盖：despawn 包的 drops 字节、storage item 的 NetId 字节、客户端按 NetId 接管地面旧对象、despawn 先应用 drops 再删点；`build.cmd -Configuration Release -Test` 全过。

收尾：杀进程 → 还原 colony（22 文件，`夹层.sav` 1463117 @ 22:27:11）与 `mods.json`；2.2.0 构建保留在 `dist` 和本地 mods 目录。

---

#### 3.14 阶段 7 双语 LAN、重载与单机（2026-12-19，2.4.0）

环境：Windows，ONI U60-766861-SCRPAN，ONI Together 0.8.2-alpha，API 0.8.1，夹层 781 周期（17:39:35 的手动档）。本机中文主机 + 英文客机，LAN 127.0.0.1:8080。客户端语言用启动前临时偏好 `SelectedLanguageCode: en` 回落英文，`items` 双端同一 NetId 显示「花岗岩」和 Granite。日志 UTC，`mth_results.txt` 为 UTC+8。

根目录 `%TEMP%\mth7_1219_1857`。各组各用一个 TestRoot，组内每次入服都用空命令目录、独立日志及 KleiRoot。先对照部署文件 SHA-256，再查每端 `Loading MOD dll`、五个包注册和七行 `[MoveThisHere/MP]`（建造发送、接收、改名、TreeFilterable、滑块、拆除、存量），等主机开服、客户端 ready，`hp status` 为 Host/Client、session=True 才发联机命令。以 `hp list` 和 `hp dump` 独立场景扫描对照网络写入。`lan` 的旧 dump 把本地化显示名写入物品 prefab，对比时取 link ID。后续构建改读 PrefabID，并记录搬运点材质。

| TestRoot / 操作 | 观察 |
|---|---|
| `lan`（787c3cb，DLL 2D75DA81…）客户端 `hp vbuild Tile 146399 SandStone`，同格追加 drag，再连续两次 `hp vbuild Tile 146400 SandStone drag` | 两端 `hp vcount Tile <cell>` 每格 1。换材见下。 |
| 客机 `hp build 144496`，再依次以 drag 建 144496、144497、144497，主机单击 144496，两端尝试 144488 | 餐桌格分别 2、1 个，固体格 0 个。堆叠点同 NetId 992889890，名称 HaulingPoint #1、#2。 |
| 客改 #1 为 A、主改 #2 为 B，客再改 A 为 B | 拒绝重名。客 `hp filter 144496 A add SandStone`、主 `hp filter 144496 B add Water` 后两端分别只有砂岩、水。主改 A 为 AA 后，客 remove SandStone、add Granite、clear，AA 空，B 仍 Water。 |
| 先 `hp select 144496 A`，对两份命令文件同时追加 `hp cap 144496 A <kg>` 和 `hp toggle 144496 A <field> 1` | 主 1234 / 客 spill、客 2345 / 主 drop、主 3456 / 客 bottle，实际间隔 50、83、88 ms。两端每轮都保留两项，B 仍 5678 kg、29 kg 水。`merged` 5 点一致。客 `hp copy 144496 A 144497 -` 得 3456、三开、SandStone、无禁取标签。 |
| 主 4100、客 4900 后紧接 spill 0 | 最终 4900、spill 0，容量命令相距 247 ms，不能证明广播插在两次客机操作之间。 |
| 主机在 144492 连建两点，分别 `hp fill` SandStone 17、Granite 23，客机一批 `hp remove 144492 "HaulingPoint #1"`、`hp remove 144492 "HaulingPoint #2"` | 请求相隔 133 ms。两端清空，`dumpc fast 144492 0` 各一份 17/23 kg，NetId -389220293/-789083007 相同。 |
| 144493 设 100 kg、drop 1，主机填 98 kg Granite，两端 speed 1、unpause，确认时间前进再补 1 kg | 98 kg 留存，99 kg 双端消失。暂停时 `dumpc auto 144493 5` 客机两格还显示 23/99 kg 花岗岩，主机已无。再运行约 5 秒后 `items 144492`、`items 144493` 均为空，未确定搬运过程。 |
| 客移除 AA，669 ms 后重建，主机将新 #1 改回 AA | 新 #1 初始 20000 kg、空仓，B 仍 5678/29 kg、Water。新 AA 设 2468 kg、SandStone、存 15 kg，`prerejoin` 7 点一致。 |
| 144497 连建兄弟并改名为「搬运点」「搬运点 #1」，断开客机，主机给 AA 加 Granite、B 改 6111 kg，新增 144498，将 144497 的 #1 改 Temp 再改回 HaulingPoint #1 | 仅停首个客户端，等新进程从 `lan/rejoin` 加入，`back` 8 点一致，AA 为 Granite,SandStone，B 为 Water。客在 144497 新建得 #2，改 AA 容量、B 筛选，主机命中正确对象。客户端进程关闭后服务端玩家超时较晚，离线期间的依据是进程已退出。 |
| `reload`（DLL 454A3EC7…）从第二次加入保存的副本重开主机，再接新客户端 | `fresh`、`loaded` 保留八点、上述名称和过滤，`loaded` 完整 points 两端一致。144499 新建后重复 drag，`vanilla` 九点均 Vacuum，逐项一致。运行模拟 AA 存量变为 4043.145 kg。客 `hp fill 144496 B Water 91` 本地 29→120，随后回到主机的 29，`restored` 两端一致。 |
| 普通箱主 `hp vname 138128 BinH`、`hp vfilter 138128 remove SandStone`，客改 BinC、add SandStone | 先后双端读回 BinH 无砂岩、BinC 有砂岩。 |
| `solo`（DLL DD11845E…）只清空 ONI Together 的 enabledForDlc，临时 kplayerprefs.yaml 的 strings 下加 `AutoResumeSaveFile: <TestRoot>\solo.sav` 指向副本，`launch-two-instances.ps1 -TestRoot <TestRoot> -NoClient` | 3 个模组，未加载 ONI_Together.dll，Solo、session=False，0 行 MP。144496 建、drag、再建，得搬运点 #1、#2。#1 改 Src，加 SandStone、1357 kg、bottle 1→0、drop/spill 1、填砂岩 3 kg，复制到 144497，筛选和四字段一致，禁取标签由空变 LiquidSource,GasSource。清空并拆 Src 后 #2 留存。 |
| `final`（DD11845E…）重新载入八点副本，双端 `hp select 144496 AA`，改一侧容量后另一侧 `hp panel` | 初始滑块和输入框均 2468。主机设 4555 客机两值均 4555，客机设 3666 主机均 3666。窗口工具报 executable has no ProductName，读取打开的 SingleSliderSideScreen 控件。早期 `reload` 读到的 currentValue=0 无效，SliderSet.UpdateLabel 写的是 field.text。只按远端核对刷新，`hp cap` 调模型 setter，发起端未拖动控件可留旧值。 |
| 主机同一批 `hp remove 144496 AA;hp build 144496`，客机将新 #1 改回 AA 并设 876 kg、Salt | 新点初始空仓空筛选，B 保留 Water 和 29/6111 kg。将 144498 三开关全部打开，客机 `hp copy 144496 AA 144498 -` 后双端 876 kg、三关、Salt、禁取 LiquidSource,GasSource。`start`、`rebuilt`、`copy` 均八点逐项一致。 |
| `solo_en`（DD11845E…）同样禁用 ONI Together，改用英文 | 144496 建、drag、再建得 Hauling Point #1、#2，原档 125397 仍为「搬运点 #1」，存量 20000 kg。 |

**换材完工对照（独立补丁见 §3.15）**：取夹层副本 144488 的砂岩砖。客机 `hp vbuild Tile 144488 Granite`，两端 `dumpc repl 144488 0`，可见原砖加一个 Granite ReplacementTile，`hp vcount Tile 144488` 为 2。两端 speed 1、unpause 等复制人完工。客机日志先报 `DeconstructCompletePacket` 移除层 1，再报 `BuildCompletePacket` Finalized。此时 `lan/*/dump_used.json` 主机 Granite、客机无砖。重连客机 count 恢复 1。`reload` 从 Granite 换回 SandStone，完工约 15 秒后仍主 1 客 0（`dump_done.json`、vcount）。

`upstream` 对照仅将 MoveThisHere 的 enabledForDlc 清空，双端均未加载 MoveThisHere.dll。用原档新副本（读档会提示找不到 HaulingPoint prefab），上游 `status` 为两人已入服，客机用上游 `build Tile 144488 Granite`。同样先有替换蓝图，11:08:22 UTC 客机记录移除和完工，11:08:27 和 11:08:33 的 `dumpc done/late 144488 0` 仍主机 Granite、客机 Oxygen 且 solid=false。该现象不依赖本模组的建造过滤。未改上游，也未拦截普通建筑的完工或拆除包。

**重跑**：使用 §2 备份，再将手动档复制到独立的 `<KleiRoot>\OxygenNotIncluded\cloud_save_files\<account>\夹层\夹层.sav`。按 §3.1 指定 `-SavePath` 副本、`-KleiRoot` 和新 `-TestRoot`，本轮加 `-NoClient`，手动等主机开服再切换临时语言。沿用脚本的 Steam 环境，另设两套 harness 变量为新客机目录、`ONI_TOGETHER_AUTO=join|127.0.0.1|8080`，由 ONI2 启动客机并指定独立 -logFile 和 KleiRoot。重连先核对 PID、命令行日志路径再停掉该客机，换新的目录和日志。`stacked.sav`（8F19FDC6…）为重连写出的八点存档，可单独复制到新 profile 复测重载。

**边界与收尾**：双端时游戏进程各占约 9–10 GB 提交内存，系统仅余约 3.4 GB 可用提交空间，未开第三实例。未造无名点存档，未在同一进程回菜单换档，未核对整类筛选树和实际手压泵投递，未安装 Blueprints。实机组未见 Exception 或 [ERROR]，上游仍有 Lookup failed 等警告。每次只按启动记录及 -logFile 核对并结束本轮进程，最后确认无游戏残留。原夹层 24 个文件全程使用副本，收尾时原始文件未变。恢复 2.2.1、mods.json、kplayerprefs.yaml，并核对 unlocks.json。备份在根目录下 `backup`，`before.txt`、`backup.txt`、`restored.txt` 的 38 条相对路径、大小、UTC 修改时间和 SHA-256 完全相同（清单 SHA-256 69EC9415…，原档 ADE7B8B3…，原 DLL E128C2B0…）。

#### 3.15 OniMutiplayerPatch 独立与联用 LAN（2026-12-19）

环境同 §3.14，中文双端，夹层 781 周期手动档副本，ONI Together 0.8.2-alpha，127.0.0.1:8080。对照在 `%TEMP%\omp_bakekujira_1219\one`，主工作区 TestRoot 为 `%TEMP%\omp_main_1219\soloPatch` 和 `combined`。两组新补丁 DLL 的 SHA-256 前缀均为 278134B8。日志和上游 results 为 UTC。以下时间取客机日志。

| 组别与操作 | 结果 |
|---|---|
| `one`，未装 TileUpdates，禁用 MoveThisHere，客机 `build Tile 144488 Granite`，双端 `dumpc repl 144488 0;speed 1;unpause` | 客机 11:13:35.838 新砖已是 Granite，11:13:36.701 变为 CarbonDioxide，`SimCellOccupier.OnSolidElementChanged` 触发销毁。两端 `dumpc done 144488 0` 主机 Granite，客机 Oxygen、无砖。 |
| `soloPatch`，禁用 MoveThisHere。客机 `ompslider;ompslider check`，再 `ompslider edit 47` | Generator 27478 与 LogicGateBUFFER 59240 交替 SetTarget，每轮 20 次。每个 onReleaseHandle 和 onEndEdit 各 1 条上游委托，第三轮另有原生 SliderSet。释放三次，主机只记录三条 BUFFER 的 Handled by registry，主机 `ompslider` 读回 47（原 50）。 |
| 客机 `ompdrag 146399 146399 146400 146400;build Tile 144488 Granite`，双端 `dumpc drag 146399 1;dumpc repl 144488 0;speed 1;unpause` | 四次拖建 sends=2，双端各两格各一张蓝图。换材格原砖 SandStone 加 Granite 蓝图。11:21:08.151 新砖 Granite，08.995 客机记录 `[Probe] world Vacuum over TileComplete replace=True`。双端 `pause;dumpc gLate 144488 0` 仍为 200 kg Granite、solid=true。 |
| 主机 `build Tile 144488 SandStone`，双端 `dumpc reverse 144488 0;speed 2;unpause` | 双端反向蓝图一致。11:21:19.604 新砖 SandStone，19.607 同样收到 Vacuum。双端 `pause;dumpc reverseLate 144488 0` 为 200 kg SandStone。两次换材后两端 Tile 的 NetId 均为 1228224775。 |
| 客机 `deconstruct 144488`，双端 `dumpc decon 144488 0;unpause`，等拆除后 `dumpc removed 144488 0;pause` | 主机收到拆除标记（工具同时标记背景墙）。客机 11:21:29.043 清理砖，30.289 记录 `world Vacuum over null`。两端均无砖，Oxygen、solid=false。 |
| `combined`，临时部署 2.4.0（14462D41…），重复上面的拖建。客机 `hp build 144496;hp build 144496 drag`，主机再 `hp build 144496` | 仍发送两条普通砖订单，双端 `hp vcount Tile` 两格各 1。搬运点第二次拖动被拒，主机单击成功。两端 `hp list 144496` 仅 HaulingPoint #1 和 #2。 |
| 双端 `hp select 144496 "HaulingPoint #1"`，客机以同一地址 `hp cap` 1234、`hp filter` add Granite，主机再设 3456 | 对端 `hp panel` 滑块和输入框先后均为 1234、3456。双端 `hp dump stacked` 四点完全一致。#1 只接受 Granite，#2 为 20000 kg、空筛选。客机 `hp remove 144496 "HaulingPoint #1"` 后只余 #2。 |
| 客机 `ompslider edit 47`，删除 #1 后再 `ompslider;ompslider edit 49`。主机 `ompslider read open;ompslider read first` | BUFFER 先后读回 47、49，Generator 仍 50。主机每次 release 只收到一个 BUFFER 写入，未见旧目标为空的报错。 |
| 客机 `hp vbuild Tile 144488 Granite`，双端 `dumpc before 144488 0;speed 2;unpause`，完工后主机 `hp vbuild Tile 144488 SandStone` | `granite`、`rev`、`rev3` 分别为完工花岗岩、替换蓝图、完工砂岩。11:24:43.135、11:25:01.377 两次 Vacuum 均命中完工砖。每次完工后两端 `hp vcount Tile 144488` 均为 1。 |
| 主机 `deconstruct 144488`，双端 `dumpc cut 144488 0;unpause` | 首次暂停时仍有拆除标记，继续运行。11:25:43.156 客机清理砖，45.381 Vacuum 命中空格。双端 `pause;dumpc final 144488 0` 均为 Oxygen、solid=false，vcount 均为 0。 |
| 主机分别用 `buildraw CreatureDeliveryPoint <cell> Cuprite` 在 147669、147670 准备复选框目标。完工后双端 `ompbox;ompbox first read`，客机 `ompbox edit`，主机再切回。每次双端 `ompbox read;ompbox first read` | 两个目标初始均关，147670 开→关，147669 保持关。每轮 20 次重绑后 onValueChanged 只有一个上游委托，两个方向各 1 条 Handled by registry。普通 `build` 在这两格均由 PlanScreen.CopyBuildingOrder 抛 KeyNotFoundException，该建筑不在菜单字典。buildraw 仅供布置场景，未计入建造验证。 |

**重跑**：按 §3.14 备份并复制手动档，禁用 Mod Updater。先仅启用 ONI Together、OniMutiplayerPatch 和本地观测工具，第二轮再启用新版 MoveThisHere。运行 `scripts/launch-two-instances.ps1 -NoClient -SavePath <副本> -KleiRoot <TestRoot>\Klei -TestRoot <TestRoot>`。等开服后按 §3.14 从 ONI2 启动客机，KleiRoot 用同组的 KleiClient。核对两端五条补丁安装日志、实际加载的 DLL 和 `status`（两人、InGame）。用 `scripts/harness.ps1 -TestRoot <TestRoot> -Instance client -Send '...' -Wait` 等发上述命令，两次换材之间等复制人完工，分别看两端的 FoundationTile、ReplacementTile、el 和 solid。

`omp*` 是本机临时 OmpTestProbe 扩展的上游命令，未随补丁发布。源码及项目在 `%TEMP%\omp_main_1219\Probe.cs` 和同目录的 csproj，每组保留对应的 OmpTestProbe 文件夹。拖建计数取 PacketSender 最低优先级前缀，面板用真实 SetTarget 和控件回调，world 行在 ApplyCell 入口记录入参。探针 `ompint` 没有找到整数滑块目标，游戏 Assembly-CSharp 中也未找到 IIntSliderControl 的具体实现。两组均仍有上游 Lookup failed。

**返料边界**：独立组客机 11:21:29.152 已生成砂岩 -368245472，约 8 秒后单格 removed 仅主机看到 200 kg，未采集邻格，不能据此判定丢失。联用组 final 两端同格均有 200 kg、NetId -368434256。上述拆除验收只判定砖与该格是否恢复。

**收尾**：每组开始前确认零游戏进程，备份至各组 backup。按 PID 和日志路径停止本轮双端，移出两个临时 Local 模组，还原 Steam 3851614451 的 2.2.1、mods.json、kplayerprefs.yaml、unlocks.json。两组 backup.txt、current.txt 共四份清单哈希均为 D628E2D8…，各 38 个文件的相对路径、大小、UTC 修改时间和 SHA-256 一致，含原夹层全部 24 个文件。结束时零游戏进程。

---

#### 3.16 原版「移动至」与搬运点共格（2026-12-20）

Windows，ONI U60-766861-SCRPAN，夹层 Cycle 803 自动档副本（23:00:10，SHA-256 A321284F…）。原始日志 15:01:59 UTC 报 `Movable.MarkForMove +0x58`。原日志没有记录移动目的格，复测选取崩溃前曾放置搬运点的两个格子。

TestRoot 在 `%TEMP%\mth_move_1220_2302` 下。备份原档及配置，复制游戏目录，临时副本的 `Util.GetKleiRootPath` 分别指向独立的 Klei 和 KleiClient。用 `-batchmode`、独立 `-logFile` 和 `MOVETHISHERE_TEST_DIR=<组>\<端>` 启动。单机用临时偏好的 AutoResumeSaveFile 加载副本，LAN 沿用 §3.1 的两端启动变量，地址 127.0.0.1:38090。探针与游戏副本的路径重定向均不随模组发布。

**重跑**　`scripts/harness.ps1 -TestRoot <组> -Instance host -Send 'hp status;hp build 125411;hp build 125412' -Wait`，等下一帧后再操作。临时模组源码在 TestRoot 上级的 `probe/Probe.cs`，向对应端 `move.txt` 逐行追加下表中的探针命令，读 `probe.txt`。`click` 选附近可移动物品，调用 `MoveToLocationTool.Activate`，仅在 `OnLeftClickDown` 期间指定鼠标格并捕获异常。`direct` 直接调用 `Movable.MoveToLocation`，检查跳过工具的调用路径。2.4.1 各端均记录 `CanMoveTo patches=MoveThisHereMP` 和 `MoveToLocation patches=MoveThisHereMP`。

| 组与命令 | 结果 |
|---|---|
| `before`，工坊 2.4.0，不加载 ONI Together。`inspect 125411`、`click 125412` | 目标有 Storage，无 CancellableMove。LubricationStick 获准移动后复用了搬运点的 Storage，抛出相同的 `MarkForMove +0x58`，marked=True。反向 `click 125413` 后 `hp build 125413` 覆盖了原版 MovePickupablePlacer。 |
| `after`，2.4.1 单机。`together` 另加载 ONI Together 0.8.2-alpha、OniMutiplayerPatch 1.0.0，保持 Solo。两组 `click 125412`、`direct 125412` | 均为 can=False、marked=False、proxy=none。相邻格连续两次 `click 125413` 可以共用原版目标。`hp build 125413` 被拒，原目标保留。`cancel 125413` 后可放搬运点。 |
| 两组再次 `hp build 125412`，依次 `hp remove 125412 "搬运点 #2"`、`hp remove 125412 "搬运点 #1"`，每步后 `click 125412` | 叠放时拒绝。删 #2 后层槽为空，#1 仍在，继续拒绝。删 #1 后恢复可移动，生成原版目标。 |
| `lan`，双方 `hp status`、`status` 确认两人在线。客机 `hp build 125412`，双端 `hp list 125412`、`click 125412`、`direct 125412`。客机 `click 125413`，双端 `hp build 125413`。客机 `hp remove 125412 "HaulingPoint #1"` 后主机 `click 125412` | 双端均拒绝冲突移动。客机普通移动同步至主机，双端均保留原版目标并拒绝建点。拆点后主机普通移动也同步至客机。暂停下检查命令及目标，未等待复制人送达。 |
| `subscribed` 和 `reloaded`，发布后用独立 profile 中 Steam 2.4.0 缓存启动到主菜单，重启读档，重复首组操作 | 首次登记 status=3 和 Steam reinstall_path。重启记录 `Latent reinstall` 并从 3851614451 加载 2.4.1，DLL D4636548… 与实测 Release 一致。冲突格拒绝，邻格成功。 |

**收尾**　LAN 加入只保存到副本。按 PID、路径和日志停止测试实例，清除临时游戏和 profile。原夹层目录、模组、mods.json、偏好、unlocks 及原 firstpass DLL 共 40 个文件，路径、时间、SHA-256 清单前后一致（F9D5C241…），未回写真实存档。

---

#### 3.17 Linux 原生双实例 ONI Together 0.9.1-alpha 回归（2026-12-25）

Linux (NixOS 26.11)，原生 ONI U60-766861-SCRPAN，ONI Together 0.9.1-alpha，MoveThisHere 2.5.1 源码构建（修复前先复现 2.5.0 问题），OniMutiplayerPatch 1.1.0。两个隔离的 `HOME` profile，用 `steam-run` 启动，`-batchmode -logFile <root>/<peer>.log`；主机和客机各自用 `ONI_TOGETHER_AUTO=host|<副本>|127.0.0.1|38101` / `join|127.0.0.1|38101`、`ONI_TOGETHER_KLEI_ROOT` 指向该 profile 自身，独立 `ONI_TOGETHER_TEST_DIR` / `MOVETHISHERE_TEST_DIR` 给 `scripts/harness.ps1`。第二个进程需要复制 `OxygenNotIncluded` 可执行文件到单独目录并软链接其余游戏文件，避开 Unity `unity.lock`；临时探针模组只用于读侧屏回调、存储 NetId 与 `OnSpawn/OnCleanUp` 事件，不随模组发布。

**测试环境注意**：ONI 从 Steam Workshop 缓存解包 Steam 条目后，ONI Together 的 Steam 条目会在读档/启动后期出现 `enabledForDlc` 丢失 `EXPANSION1_ID`，导致 `SteamModListSynced` 认为版本不匹配。为不修改上游，本机测试 profile 把 ONI Together 放到 `mods/Local/ONI_Together`（Local 条目 active），保留 Steam 条目为 disabled；MoveThisHere 与 OniMutiplayerPatch 仍按已发布 Steam 条目加载。原真实 Linux profile 与存档未改，原 `夹层.sav` SHA-256 `D4DF6880…` 保持。

| 场景 | 观察 |
|---|---|
| 双端启动 | 两端日志均有 MoveThisHere 6 条 `[MoveThisHere/MP] ... installed`（含 lifecycle exclusion）、OniMutiplayerPatch 3 条 `... installed`、两端 `hp status` 为 Host/Client 且 `session=True`。 |
| 同格堆叠与生成 | 主机在 144496 连建 3 点，客机再建第 4 点；双端 `hp list 144496` 均为 4 个点（`HaulingPoint #1..4`）。探针 `HP.OnSpawn ... pending=False`（主机广播创建的副本）；客机自己建造的副本先 `pending=True`，收到 spawn 包后确认。修复前客机只看到旧点被改名/覆盖。 |
| 同格拆除 | 客机 `hp remove 144496 "HaulingPoint #2"`，主机 `hp remove 144496 "HaulingPoint #3"`；每步双端均只剩应存活的 `#1/#4`，幸存点属性与名称不变，探针只记录被删点的 `OnCleanUp`。 |
| 改名、筛选、设置、复制 | 主机/客机分别改名 `MarkerA`/`MarkerB`，双向重名尝试均被拒绝；主机 `hp cap ... 1234`、客机 `toggle spill 1` / `bottle 1`、客机 `hp filter ... add SandStone`、客机 `hp copy MarkerA MarkerB` 后双端 `hp list`、`hp filter`、`hp tags` 与 `hp dump` 一致（`mth_copy.json` points 逐字段相同）。 |
| 存量与客户端覆盖 | 主机 `hp fill MarkerA SandStone 500` + `Water 100` 后双端 stored=600，items 一致；客机本地 `hp fill ... Copper 300` 瞬时 900，3 s 后被主机快照覆回 600，主机保持 600。 |
| 拆除掉落与合并 | `MarkerA` spill=0 拆除后双端 144496 均为 `Water` 100 NetId `337847794` + `SandStone` 500 NetId `703923188`。随后在同格已有 500 SandStone 上拆除存有 150 SandStone 的 `MarkerB`：主机/客机均为单个 SandStone 650 NetId `703923188`。修复前掉落包含瞬时未合并的 `SandStone/150/NetId 689505268`，客机留下重复 150。 |
| Auto-Spill=1 拆除 | 144497 建点、存 Water 100、客机 `toggle spill 1`、主机拆除；双端 `hp list` 均无点、`items 144497` 均无物品，无遗留本地存储副本。 |
| Auto-Drop | 2.5.0 构建中 144496 设 cap 100 / stored 150 / drop=1，双方 unpause 后两端均自毁；该轮暴露上述合并重复，最终构建用正常拆除复核了同一掉落后合并路径。 |
| 侧屏单滑块 | 主机/客机依次 `hp select 144498 "HaulingPoint #1"`、`#2`，再选回 `#1`；探针 `screens` 显示 `SingleSliderSideScreen` target 正确切换，`onReleaseHandle` 中 ONI Together 上游委托始终 1 条（`...SingleSliderSideScreen_SetTarget_Patch...b__1x1`）加 1 条原生 `SliderSet::<SetupSlider>b__8_0x1`，没有累积；`hp panel` 的 slider/input 与选中点一致。 |
| 不适配版本弹窗 | 独立 profile 把 `mods/Local/ONI_Together/mod_info.yaml` 改为 `0.8.2-alpha`，单实例进主菜单；日志 `[OniMutiplayerPatch] ONI Together 0.8.2-alpha is not supported (requires 0.9.1-alpha); patch inactive`，探针读到活动 `ConfirmDialogScreen`：`title=OniMutiplayerPatch`、`text=ONI Together 0.8.2-alpha is not supported (requires 0.9.1-alpha). OniMutiplayerPatch is inactive.`。 |

**发现并修复（MoveThisHere 2.5.1）**：`ApplySpawn` 创建副本后 `OnSpawn` 延迟执行、`MP.Applying` 已复位，副本被误标 `PendingHostSpawn`，下一次同格生成会将它当成待确认副本改名复用；新增 `NetworkSpawnConfirmed` / `ShouldWaitForHostSpawn` 并加单测。拆除掉落时 `Storage.DropAll` 的瞬时未合并栈与客机存储副本会留下重复堆叠；主机等连续两帧捕获一致后再发 despawn diff，客机删点前 `StorageContents.Discard` 清掉残留副本，并加单测。全量测试 `MoveThisHere.Tests`、`MoveThisHere.Multiplayer.Tests`、`OniMutiplayerPatch.Tests` 通过。

**收尾**：停止全部测试进程，删除隔离 HOME、副本、临时游戏目录与临时探针；原 Linux profile 和原存档保持 `D4DF6880…`，无游戏残留进程。

---

#### 3.18 方案 A+：每格唯一搬运点与 ONI Together 原生同步（2026-12-25，2.6.0）

环境：Linux (NixOS 26.11)，原生 ONI U60-766861-SCRPAN，ONI Together 0.9.1-alpha（Steam Workshop 缓存解包验证 `mod_info.yaml: 0.9.1-alpha`），OniMutiplayerPatch 1.1.0，MoveThisHere 2.6.0 源码构建。两个隔离 `HOME`，用 `steam-run` 启动，`-batchmode -logFile <root>/<peer>.log`；主机 `ONI_TOGETHER_AUTO=host|<副本>|127.0.0.1|38101`、客机 `join|127.0.0.1|38101`，各自 `ONI_TOGETHER_KLEI_ROOT` 指向隔离 profile，独立 `ONI_TOGETHER_TEST_DIR` / `MOVETHISHERE_TEST_DIR`。客户端复制 `OxygenNotIncluded` 可执行文件到单独目录，其余文件软链接并跳过 `unity.lock`，避开 Unity 单实例锁。`steam-run` 的 bwrap 会把 `/tmp` 盖成 tmpfs，测试根必须放在 `/home/<user>/...` 下。NixOS 上 `libmonobdwgc-2.0.so` 缺 `libz.so.1`（`ldd` 报 not found），启动前 `LD_LIBRARY_PATH=/nix/store/*-zlib-1.4/lib` 才能过 Mono 加载。profile 的 `mods/Local` 目录名必须与 `mods.json` 的 `staticID` 一致（`MoveThisHereMP`），否则日志只打 `File source does not appear to be valid, skipping`。测试命令：

```bash
nix develop --command bash -c '
  dotnet build MoveThisHere/MoveThisHere.csproj -c Release /p:GameManaged=$PWD/_tools/oni-ci-refs &&
  dotnet build OniMutiplayerPatch/OniMutiplayerPatch.csproj -c Release /p:GameManaged=$PWD/_tools/oni-ci-refs &&
  dotnet run --project tests/MoveThisHere.Tests/MoveThisHere.Tests.csproj -c Release -- $PWD/dist/MoveThisHere &&
  dotnet run --project tests/MoveThisHere.Multiplayer.Tests/MoveThisHere.Multiplayer.Tests.csproj -c Release &&
  dotnet run --project tests/OniMutiplayerPatch.Tests/OniMutiplayerPatch.Tests.csproj -c Release -- $PWD/dist/OniMutiplayerPatch
'
```

构建与单测：`MoveThisHere.Tests` 12 项通过；`MoveThisHere.Multiplayer.Tests` 29 项通过；`OniMutiplayerPatch.Tests` 全部通过。`dist/MoveThisHere/mod_info.yaml` 版本 `2.6.0`。

实测（主机 + 1 客户端，读 `夹层` 存档副本，`hp` 命令经 `scripts/harness.ps1`）：

| 场景 | 观察 |
|---|---|
| 启动 | 两端日志均有 `Loading MOD dll: MoveThisHere.dll`、`OniMutiplayerPatch.dll`、`ONI_Together.dll`、`ONI_Together_API.dll`；两条 `[MoveThisHere/MP] ... installed`（stale slider releases、stored contents）；`hp status` 为 Host/Client、`session=True`。 |
| 每格唯一 | 主机 `hp build 144496` 成功；主机与客机再 `hp build 144496` 均为 `nothing placed (invalid location?)`，两端 `hp list 144496` 仅 1 个 `HaulingPoint #1`，NetId `992889890` 一致。143856 实心格拒绝；144497 空客机建点成功并在主机出现（NetId `992889891`）。 |
| 读档后重复 | 读回本轮保存的 `夹层.sav`，两端 `hp list` 均只保留 84136（`搬运点 #1`）与 144496（`HaulingPoint #1`、cap 1234）；主机再 `hp build 144496` 被拒。 |
| 改名 | 主机改 `MarkerA`、客机改 `MarkerC`，两端 `hp list 144496` 均为 `MarkerC`（原生 `UserNameableChangePacket`）。 |
| 筛选/开关 | 客机 `hp filter 144496 MarkerC add SandStone` 后两端一致；主机 `toggle spill 1`、客机 `toggle bottle 1` 后两端 spill=1、bottle=1。 |
| 容量 | 主机 `hp cap 144496 MarkerC 1234` 后两端 cap=1234；客机 `hp cap ... 5678` 后两端 5678；主机再 4321 后两端 4321。`hp slider` 读到侧屏滑块与模型一致。 |
| 复制设置 | 主机 `hp copy 144496 "Hauling Point #1" 144497 "HaulingPoint #1"` 后两端 144497 的 cap=4321、spill=1 一致。 |
| 存量/掉落 | 主机 `hp fill` 后两端 stored 一致；客机本地 `hp fill` 后 4 s 内被主机快照覆回（500）；`hp remove` 后两端均无点、同格掉落 `Sandstone` 同 NetId（703923188、684131317、684131313）。 |
| Auto-Drop | 144497 设 cap 100、stored 100、drop=1，双端 unpause 后两端同时自毁，掉落 `Sandstone` NetId `684131317` 一致。 |
| Auto-Spill | 144498 存 Water 100、spill=1，主机拆除后两端均无点无 tile item（液体进网格）。 |
| Auto-Bottle | `bottle 0` 时两端 `hp tags` 为 `forbidden=LiquidSource,GasSource`；`bottle 1` 时为空。 |

**发现并修复（2.6.0 实机）**：
1. 主机加载后 `HaulingPoint.Update()` 每帧抛 `NullReferenceException`（`pendingState` 未初始化）。修复：`HaulingPoint.pendingState` 改为 `readonly ... = new HaulingPointNet.PendingState()`；重测 0 条 NRE。
2. 旧 `hp cap` 只调 `SetSliderValue`，绕过了上游原生容量包，客机容量不更新（主机 1234 / 客机 20000）。修复：`Dev/DevHarness.cs` 的 `cap` 同时执行本地 `SetSliderValue` 并通过反射调用 `ONI_Together.Patches.World.SideScreen.SideScreenSyncHelper.SyncSliderChange(point, value, 0)`（与 `SingleSliderSideScreen` 释放回调同一发送入口），再刷新已打开侧屏；新增 `hp slider <cell> <name>` 读侧屏滑块/输入值/模型值供断言。重测主机↔客机容量双向一致。实机容量测试须这样走，不要只调 `SetSliderValue`。
3. `KSlider.OnPointerUp` 需要真实 pointer event，不能作为脚本入口；反射 `SingleSliderSideScreen_SetTarget_Patch.Send` 在主机端不会本地应用容量包（`PacketSender.SendToAllClients` 只发给其他客户端）。脚本要走 `SetSliderValue` + `SyncSliderChange` 两件事。

**收尾**：停止全部测试进程（`pgrep -f OxygenNotIncluded` 为 0），删除临时 `<root>` 与客户端副本；原真实 Linux profile 与 `夹层.sav`（SHA-256 `D4DF6880…`）未改，无残留进程。

### 4. 手工兜底（脚本覆盖不到时）

#### 4.1 启动（手工）

```powershell
$env:SteamAppId='457140'; $env:SteamGameId='457140'; $env:SteamClientLaunch='1'
$env:SteamPath='C:\Program Files (x86)\Steam'
# 主机：正常路径
Start-Process "<game>\OxygenNotIncluded.exe" -WorkingDirectory "<game>" `
  -ArgumentList '-logFile', "$env:TEMP\testA\host.log"
# 客户端：junction 路径（换一个 exe 路径绕过 repack 的单实例检查）
Start-Process "C:\Games\ONI2\OxygenNotIncluded.exe" -WorkingDirectory "C:\Games\ONI2" `
  -ArgumentList '-logFile', "$env:TEMP\testA\client.log"
```

两个实例各自 `-logFile`；`Player.log` 是共享且会被覆盖的，不要读它。
到主菜单大约 18–22 秒；主机加载存档到 `GAME` 约 20–25 秒；客户端加入+加载约 15–20 秒。

#### 4.2 主机流程（2560×1440 全屏，物理坐标）

| 步骤 | 坐标 |
|---|---|
| `MULTIPLAYER` | (193, 481) |
| `Host Game` | (1298, 451) |
| Host Lobby Settings 的 `LAN` tab | (1503, 459) |
| `Start Hosting` | (1629, 839) |
| 存档列表里的殖民地行 | (1259, 400) |
| 展开后的 `加载游戏` 按钮 | (1842, 856) |

点 `Host Game` 后即使日志说 `Found existing compatible savefile`，通常仍会**打开存档列表**：点殖民地行展开 → 点「加载游戏」。不点就不会加载。

#### 4.3 客户端流程

| 步骤 | 坐标 |
|---|---|
| `MULTIPLAYER` | (193, 481) |
| `LAN` tab | 先点 (1260, 660)，再沿 y=640,660,680,700,720 扫一遍 |
| `Join LAN address` | (1241, 889) |

`LAN` tab 的点击区域不稳定（`FToggleButton` 有时只认某一行 y），用「同一点连点几次 / 纵向扫一遍」的经验做法；只要面板出现 `127.0.0.1`、`8080` 和 `Join LAN address` 就对了。IP/端口默认就是 `127.0.0.1:8080`，一般不用输入。

#### 4.4 进游戏先处理

1. 如果出现「模组差异」弹窗（`游戏存档的模组与当前激活的模组有不同`），点 `好的`，坐标 (1281, 793)。否则模拟被这个 modal 卡住。
2. 关闭左下角的 Chat 窗口，点它的 `X`，坐标 (334, 806)。**Chat 打开时会抢键盘焦点；如果点左上角 HUD 没反应，先怀疑它。**
3. 点游戏世界里的空地一次，确保焦点不在输入框。
4. 暂停 / 恢复见 §4.7。

#### 4.5 输入注入

- **鼠标**：`SetCursorPos` + `mouse_event(down/up)` 可用。点击坐标按屏幕物理像素算即可（截图 2560×1440 与视觉 1:1）。
  注意本机 Windows 缩放是 **125%**：PowerShell 默认 DPI-unaware，`Screen.Bounds` / `CopyFromScreen` 只有 2048×1152（虚拟坐标），而游戏窗口是 2560×1440 物理像素。**每个脚本进程开头先 `SetProcessDPIAware()`**，之后截图 2560×1440、`SetCursorPos` 用物理像素，才能 1:1 对齐。`SendInput` 的绝对移动在本机不生效（`GetCursorPos` 不跟），不要用；`SendInput` 键盘（Space/Enter/Esc）可用。
- **键盘**：`keybd_event` 会被游戏忽略（游戏用 raw input）。用 `SendInput`（x64 下 `INPUT` 里 `KEYBDINPUT` 的偏移是 8），Space/Escape 等才有反应。
- **更稳的做法**：用鼠标点 UI。暂停/恢复点左上角的 `‖` 暂停按钮，坐标 (139, 69)；速度 1/2/3 在 (183/210/235, 69)。在**暂停的那一端**点（客户端的暂停会同步到主机）。
- 点 HUD 前先关 Chat、点一下世界，避免 Chat 的透明区域吃掉点击；`SendInput` 的 Space 也会先被 Chat 的输入框吃掉。

`SendInput` 片段（PowerShell）：

```powershell
Add-Type @"
using System; using System.Runtime.InteropServices;
public class KSend {
  [StructLayout(LayoutKind.Sequential)] public struct KEYBDINPUT { public ushort wVk; public ushort wScan; public uint dwFlags; public uint time; public IntPtr dwExtraInfo; }
  [StructLayout(LayoutKind.Explicit)] public struct INPUT { [FieldOffset(0)] public uint type; [FieldOffset(8)] public KEYBDINPUT ki; }
  [DllImport("user32.dll")] public static extern uint SendInput(uint n, INPUT[] inputs, int size);
}
"@
$i = New-Object KSend+INPUT; $i.type = 1; $i.ki.wVk = 0x20; $i.ki.wScan = 0x39; $i.ki.dwFlags = 0
[KSend]::SendInput(1, @($i), [Runtime.InteropServices.Marshal]::SizeOf($i)) | Out-Null
$i.ki.dwFlags = 2
[KSend]::SendInput(1, @($i), [Runtime.InteropServices.Marshal]::SizeOf($i)) | Out-Null
```

#### 4.6 焦点

两个全屏窗口重叠，必须 `SetForegroundWindow`，否则可能点到 / 发键到另一个实例。可靠做法：

```csharp
GetForegroundWindow / GetWindowThreadProcessId / AttachThreadInput(cur, fg, true)
SetForegroundWindow(hwnd); BringWindowToTop(hwnd); ShowWindow(hwnd, 9)
AttachThreadInput(cur, fg, false)
```

`GetForegroundWindow() == hwnd` 才算成功。`WindowFromPoint` 可以确认鼠标下到底是主机还是客户端。

#### 4.7 暂停不是倍速，以及「在跑」判据

**ONI 的暂停和倍速是分开的**：速度按钮的高亮（▶ 蓝）只表示「当前档位」，不代表没暂停；暂停后档位仍可能显示 1×。
`[AnimSync]` 统计里的 `sends(interval)` 在暂停时也会继续（动画快照按 `Time.unscaledTime` 发），**不能**用它判断是否在跑；`sends(activity)` 才是「有动画变化」的信号。

ONI Together 的 `GameSpeedSyncer` 是**客户端可以请求、主机执行**：

- 客户端 `CmdSetSpeed` → 主机 `ApplyAndBroadcast`；
- 主机每 2 秒读自己的 `SpeedControlScreen.IsPaused / GetSpeed` 并广播。

所以**客户端暂停会把主机也停住**（脚本实测里主机单独 `unpause` 约 2 s 内会被暂停的客户端重新停住）。「主机看起来 1× 但世界不动」通常就是客户端一直处于暂停。
恢复办法：在客户端（或主机）点 `‖` 暂停按钮切换，或用 harness 给客户端发 `unpause`；点完用主机的 `sends(activity) > 0` 或对比某个正在动的区域确认真的在跑。

可靠的「在跑」判据：

1. `hp status` 的 `cycle/time` 在前进；上游 `status` 的 `paused=False` 且 `time` 增长。
2. 主机日志每 30 秒一条 `[AnimSync] window=30s sends(activity)=N ...`，N>0 说明有实体动画在变化；连续多个窗口 N=0 要怀疑暂停或全场静止。
3. 区域对比：对**有动画的对象**（打印舱、复制人、生物）截 200×160 的小图，隔 3 秒比较哈希；别选空岩石区，空区永远相同。
4. 客户端的 `Lookup failed` 计数会因网络包继续增长，**不能**用来判断在跑。

注意：截图前把鼠标移开按钮（悬停也会变色），否则会把 hover 误判成选中。

---

### 5. 日志

日志时间戳是 **UTC**；harness 结果行是本地时间（+8）。

主机日志：

- `-- GAME --`、`Game Server started!`、`Identity registry rebuilt from the loaded world: N objects`
- `Remote client connected: 2`、`Queued transfer '<save>'`
- `[AnimSync] ... tracked=N`：动画同步跟踪数，可看实体数变化
- `[Registry] Lookup failed (#N): NetId X not found. Count: M`

客户端日志：

- `Loading save file` → `Loaded [...]` → `Reconnection setup complete`（没有这条，客户端还没进游戏）
- `All players are ready! Closing overlay`
- `[GroundItemPickedUpPacket] / [StoreItemPacket] ... queued pending removal`：一次性事件，多为掉落物生成时序
- `[AnimResyncRequest] netIds=... retryInterval=...`：客户端请求动画重同步

游戏根目录的 `ONI_Together_Log.txt` 是 ONI Together 启动时的 `[Trace] Checkpoint N` 记录，用来判断它是否在 `OnLoad` 早期就崩了（缺依赖、Harmony 失败等）。

`Lookup failed` 的打印是**节流**的：前 3 次、每 500 次、以及距上次打印 >1 秒时才打一行；所以「日志行数」远小于真实失败次数，**真实次数看 `#N` 的差值**。

统计脚本（PowerShell）：

```powershell
$lines = Get-Content $log
$sel = foreach ($l in $lines) {
  if ($l -match '^\[(\d\d:\d\d:\d\d)\.\d+\].*Lookup failed \(#(\d+)\).*NetId (-?\d+)') {
    if ($matches[1] -ge '13:16:00' -and $matches[1] -lt '13:19:00') {
      [pscustomobject]@{ t=$matches[1]; n=[int]$matches[2]; id=$matches[3] }
    }
  }
}
"lines=$($sel.Count) delta=$($sel[-1].n - $sel[0].n)"
$sel | Group-Object id | Sort-Object Count -Descending | Select-Object -First 8 Name,Count
```

---

### 6. NetId 数学：一个 id 是不是搬运点

ONI 的格子是一维索引：`cell = x + y*width`，合法范围 `0 ≤ cell < width*height`（这块图十几万格）。

搬运点的确定性 NetId（`NetIdHelper.GetDeterministicBuildingId`）：

```
netId = cell ^ Tag(prefabID) ^ (int)building.Def.ObjectLayer
```

- `Tag` 的哈希 = `Hash.SDBMLower`，即对每个字符 `char.ToLowerInvariant(c)` 做 SDBM：`h = c + (h<<6) + (h<<16) - h`（int 溢出回绕）。
- `Tag("haulingpoint") = 992770174`；搬运点放在 `ObjectLayer.MovePlacer`，枚举值是 **44**（`ObjectLayer.Building` 是 1，别混）。
- 反推：`cell = netId ^ 992770174 ^ 44`。落到负数或 ≫ 地图格数就**不是**搬运点；如果以后改了建筑所在层，公式里的 layer 也要换。
- 真实例：cell 145751 → `992887045`；cell 145755 → `992887049`；cell 141944 → `992891434`。

其它 NetId 方案（`NetworkIdentity.RegisterIdentity`）：

- 生物/复制人：总是随机 Guid 哈希（每端独立生成，靠 Spawn 包对齐）；这是两端 NetId 不一致的主要来源。
- 物品（有 `PrimaryElement`）：`prefab ^ cell ^ properName ^ element ^ mass ^ temp`（+breakoff）。
- 其它 Workable：`cell ^ prefab ^ entityHash ^ typeName ^ workTime ^ multitoolTag ^ multitoolContext`。
- 普通建筑：`cell ^ prefab ^ objectLayer`。

注册表语义（`NetworkIdentityRegistry.TryGet`）：

- 只有字典里**没有**该 id 时才打 `Lookup failed`；
- 命中一个已销毁的 Unity 对象会**静默 Remove**，不打日志；
- `NetworkIdentity.OnCleanUp` 会 `Unregister`，而 `DeleteObject()` → `Object.Destroy` → `KMonoBehaviour.OnDestroy` → `OnCleanUp`，所以直接删不会留下悬空 id；
- ONI Together 的 `BuildingComplete.OnCleanUp` prefix 会在主机删除任何建筑时广播 `DeconstructCompletePacket`，客户端同样 `DeleteObject`。

---

### 7. 已查清的上游行为与结论

#### 7.1 `Lookup failed` 刷屏是上游噪音（P0）

**结论**：不是本模组的 despawn 路径造成的。ONI Together 按同步周期查询对端不存在的 netId，属上游日志噪音。

证据（2026-12-07）：

- 刷屏的 netId 不是搬运点：按 §6 公式反推都是非法格；搬运点的 id（如 `992887045`）在刷屏里一次没出现。
- 删除不会留下悬空 id：注册表 Count 干净下降，`TryGet` 只在缺失时打印。
- 时间线对不上：持续刷屏早于本会话第一次搬运点拆除约 15 秒，也早于第一个搬运点放置。
- 量与动画同步同起同落：`sends(activity)` 从 0 升到 47/30s 后刷屏同时加密；`AnimSyncPacket` 对每个 id 调 `TryGet`。
- 基线（只禁用 MoveThisHere，ONI Together 保持启用，同一 `夹层` 存档跑 3 分钟）：客户端 **173 条日志 / 1203 次查询**（#2766→#3969），热门 id 与开模组时完全重合（`1308819786`、`1158825635`、`-1631548610`、`1156174501`）。
- `测试` 存档 A/B（同一存档开/关模组各 3 分钟，均确认 `sends(activity)>0`）：开 → 客户端 3 条/9 次、主机 35 条/132 次（热门 `-949766068` 28 次）；关 → 客户端 4 条/10 次、主机 7 条/10 次（热门 `1214594328` 6 次）；该存档二进制里没有 `HaulingPoint`，两轮抽查的刷屏 id 反推都是非法格。
- 原始窗口（备查）：首次观测 15 秒内 223→237 条（约 1 条/秒），5 个 id 反复（`-1631548610` 77 次、`1158825635` 62 次、`288401429` 44 次、`1156174501` 34 次，少量 `0`），注册表 Count 712→710；开模组窗口 `12:09:12–12:12:12` 97 条 / 627 次（#9→#636）；基线窗口 `12:46:40–12:49:40` 10 个不同 netId、约 6.7 次/秒，与开模组会话的交集是 `1156174501`、`1158825635`、`1308819786`、`-1631548610`、`288401429`、`301481648`。
- 测试后 `mods.json` 与 `测试` 存档目录已从备份还原（2026-12-07 20:54:40 版本）。

**处理**：不改，按 README 已知限制记录。

#### 7.2 `BuildingConfigPacket` 与本模组容量双路径（P1）

**结论**：ONI Together 的通用侧屏同步确实也写搬运点容量，与本模组 `HaulingPointStatePacket` 重复；本模组改为容量唯一写入方。

机制：

- `SingleSliderSideScreen_SetTarget_Patch.Postfix` 给每个滑块的 `onReleaseHandle` / `numberInput.onEndEdit` 挂钩子；松手走 `Send` → `SideScreenSyncHelper.SyncSliderChange` 发 `BuildingConfigPacket`；对端 `BuildingConfigHandlerRegistry` → `SliderControlHandler` → `ISingleSliderControl.SetSliderValue`。搬运点实现了 `ISingleSliderControl`，所以命中。
- 只覆盖容量：三个用户菜单开关没有任何 handler（`MiscBuildingHandler.BottleEmptierAllowManualPump` 只作用于 `BottleEmptier`）；筛选器走 `TreeFilterable` → `StorageFilterAdd/Remove` → `StorageFilterHandler`，本模组不写筛选器标签，不重复。
- 一次松手发 N 条：`Postfix` 每次 `SetTarget` 都 remove+add 一个新闭包委托，`UnityEvent.Remove` 比较 target+method，旧 handler 永远删不掉；`KSlider` 长期复用 → 按「滑块被重新指向的次数」累积。实测一次松手 2 条、之后 20 条。
- 27 条 `Target is null on SliderPatch->ShouldRoundValue` 是旧 handler 捕获旧 target：搬运点被删除后任意滑块松手就打印；单机也装钩子，与本模组无关。target 还活着但滑块被复用给别的建筑时，旧 handler 会把值写给旧建筑（上游真实 bug）。
- 日志细节：`[BuildingConfigHandlerRegistry] Initialized with 19 handlers, 85 hash mappings`；包是 `ConfigHash = "Slider"`、`ConfigType = SliderIndex`；客户端 `12:01:23.165` 收到 2 条、`12:01:33.717` 收到 20 条 `Handled by registry for MarkerA`，主机 `11:58:24` / `11:58:37` 各 1 条。
- 每条收到的包还会 `RefreshSideScreenIfOpen`（`Select(null)` + `Select(target)`），继续给下一次 `SetTarget` 累加钩子；27 条 target null 在「每次打开/改容量面板」出现 5–6 条，另一次会话没复现。

处理：`MoveThisHere/Multiplayer/HaulingPointSliderPatch.cs` 给上游那个 `Send` 加 prefix，target 有 `HaulingPoint` 时跳过发送；`HaulingPointNet.ApplyState` 应用远端状态后重新 Select 已打开的侧屏。单元测试 `Generic slider sync is suppressed for hauling points only` 覆盖判定。

双实例实测：主机 425→9480.1 kg，客户端侧屏未重开即显示 `9480` / `9.5吨`；客户端拖到 3936.1，主机显示 `3936`。两次滑块期间两端都没有搬运点的 `BuildingConfigPacket`（主机 `Handled by registry` 计数为 0），客户端切一次筛选器仍产生 1 条 `Handled by registry`，说明只抑制了滑块。日志仍有上游旧钩子的 `Target is null ...`，但包被拦下；无 `[MoveThisHere/MP] side screen refresh failed` 警告。

探测方法：

```powershell
$dll = "$env:USERPROFILE\Documents\Klei\OxygenNotIncluded\mods\Steam\3630759126\ONI_Together.dll"
$probe = "_tools\probe\bin\Release\net8.0\probe.dll"; $dotnet = "_tools\dotnet\dotnet.exe"
& $dotnet $probe $dll refs BuildingConfigPacket           # 谁在发配置包
& $dotnet $probe $dll il SideScreenSyncHelper SyncCapacityChange
& $dotnet $probe $dll il SingleSliderSideScreen_SetTarget_Patch Send
& $dotnet $probe $dll il BuildingConfigHandlerRegistry Initialize   # 19 个 handler 清单
```

`ONI_Together.dll` 的 IL 里带源码路径，可直接对到 checkout：`ONI_Together/Patches/World/SideScreen/SliderPatches.cs`（发送侧）、`Networking/Packets/World/Handlers/BuildingConfigHandlerRegistry.cs` 与 `SliderControlHandler.cs`（接收侧）、`Patches/World/SideScreen/SideScreenSyncHelper.cs`。DLL 只用来确认线上装的是哪个版本（`_tools/upstream` 是旧的部分拷贝，别再拿它当依据）。

#### 7.3 掉落物与 storage 时序（存量已改为主机广播）

- 修复前：主机 `hp fill`（`Storage.Store`）后，客户端日志出现 `[StoreItemPacket] Pickupable NetId ... not yet registered; queued pending removal`，客户端 `stored` 仍为 0：上游把 storage 包发在 spawn 包之前。
- 掉落物在客户端的生成也有同类时序问题（当时的 README 已知限制 #1，2.2.0 已修，见 §3.13）；本轮客户端出现过 11 条 `queued pending removal`（`StoreItemPacket` / `GroundItemPickedUpPacket`），与掉落物未生成有关；它是一次性入队，与 §7.1 的周期查询不是同一条链路。

2026-12-07 23:28–23:29 定向验证（`mth_now_11`，主机 + 1 客户端，cell 144496 新建搬运点）：

- 主机 `hp fill 144496 "搬运点 #1" SandStone 500` → 主机 `stored=500`、`items=[SandStone/500]`；客户端在 +0.2 / +1 / +2 / +6 / +10 s 全是 `stored=0`、`items=[]`。客户端日志在填充同一秒打 `[StoreItemPacket] Pickupable NetId -356583385 not yet registered; queued pending removal`，之后再没有存量的补发。
- 反方向：客户端 `hp fill ... Copper 300` → 客户端 `stored=300`、主机仍是 500；主机从没收到这 300。
- 主机 `hardsync` 后：客户端变成 `stored=500`、`items=[SandStone/500]`，客户端本地那 300 Copper 消失——硬同步把主机存量复制过来，方向是主机 → 客户端。

**结论**：存量（stored contents）在会话里**不跨端**，两端各存各的；只有手动 hard sync 能修，且以主机为准。`StorageItemPacket` 不是可靠的存量同步机制。

**修复（2026-12-07）**：新增本模组的 `HaulingPointStoragePacket`（cell + name + 物品列表，host 权威，`version` 升到 2.1.0）：

- 主机在 `Storage.Store` / `Storage.Remove` 的 postfix 里对搬运点 storage 发全量快照；
- 客户端收到后清空本地 storage（不落地）并按快照重建物品；
- 客户端的 `StorageSync` ticker 每 2 s 对「未确认」的搬运点发一次 `Request=true`，主机应答，所以晚加入的客户端也能补到存量；
- 客户端本地 store（只有 harness 能做到）会触发一次请求，随后被主机快照覆盖；
- 客户端跳过搬运点的上游 `StorageItemPacket`（`UpstreamStoragePatch`），既避免重复加物品，也不再产生 `queued pending removal` 噪音。

双实例复测（`mth_now_12`，细节见 §3.9）：主机 fill 500 后客户端 1 s 内就是 500；客户端 fill 300 被主机覆盖回 500；第二个客户端重新加入后直接显示 500；SandStone 100 + Water 50 双物品两端一致；拆除后主机在该格掉落 SandStone 500。

#### 7.4 拆除广播：同格两个搬运点会误删幸存者（已修）

**结论**：ONI Together 的拆除广播按「格子 + 层」寻址，同格叠放的两个搬运点共用 `MovePlacer`（44）槽和 NetId，所以主机删掉其中一个时客户端会把**槽里那个**删掉（通常是后建的幸存者），与模组按「格子 + 名字」发的 `HaulingPointDespawnPacket` 叠加后两个都没了。

复现（2026-12-07，修复前）：主机 144496 叠两个（`StackA`/`StackB`），客户端 `hp remove 144496 StackA` → 主机只剩 `StackB`，客户端 `hp list 144496` 变成 `no hauling point`；客户端日志 `[DeconstructCompletePacket] Removing destroyed building at cell 144496 on objectlayer 44 on client.`（拆除后约 0.09 s）。单点时该广播与模组包指向同一个对象，所以没暴露。

机制：`BuildingComplete.OnCleanUp` 的 ONI Together prefix（`Patches/World/Buildings/BuildingComplete_Patches.cs`）发 `DeconstructCompletePacket{Cell, ObjectLayer}`；接收端 `OnDispatched` 直接取 `Grid.Objects[Cell, ObjectLayer]` 然后 `DeleteObject()`，不知道同格还有第二个。

踩过的两个坑：

1. 在 `HostDeconstructAndBroadcast` 里用「删除前设标志、删除后复位」没用：`DeleteObject()` → Unity 的 `Destroy` 延迟到帧末，`OnCleanUp` 运行时标志已经复位。
2. 给 ONI Together 那个 `Prefix` 方法本身打补丁也没用：它作为 Harmony patch 方法被调用，detour 不生效（加了日志一次都没打）。要打的是原版 `BuildingComplete.OnCleanUp`（`protected`，只能用 `AccessTools.Method(type, "OnCleanUp")` 字符串重载）。

**处理**（`MoveThisHere/Multiplayer/UpstreamDeconstructPatch.cs`，在 `OnAllModsLoaded` 里安装）：

- 主机：给原版 `BuildingComplete.OnCleanUp` 加 prefix，凡是搬运点就按「格子 + 名字」发一次 despawn；`Game.IsQuitting()` / 不在会话时跳过。设计上覆盖所有 `OnCleanUp` 路径，实测确认的是 Remove 按钮和 Auto-Drop；`sandbox destroy` 打不到 `MovePlacer` 层（§3.5.16），所以「非模组删除路径」仍未实测。
- 客户端：给 `DeconstructCompletePacket.OnDispatched` 加 prefix，`ObjectLayer == MovePlacer` 且该槽里是 `HaulingPoint` 时跳过上游包；非搬运点或别的层照旧走上游。
- `HaulingPointDespawnPacket` 仍由 `HostDeconstructAndBroadcast` 发一次，与主机 prefix 的那次重复，客户端第二次找不到目标直接返回，无副作用。

修复后复测：客户端拆 `StackA` → 两端都只剩 `StackB`（5678 kg），客户端不再出现 `DeconstructCompletePacket` 的 apply 日志；主机拆 `StackC`、单点拆除两端各一次也都正常。

---

### 8. 工具链

#### 8.1 probe（读 DLL 元数据 / IL）

```powershell
$dotnet = '<repo-root>\_tools\dotnet\dotnet.exe'
$probe  = '<repo-root>\_tools\probe\bin\Release\net8.0\probe.dll'
& $dotnet $probe <dll> dump <TypeName> [field...]
& $dotnet $probe <dll> il   <TypeName> <MethodName>
& $dotnet $probe <dll> refs <TypeName>   # 哪些方法引用了这个类型
```

- 看游戏方法的 IL 要用**安装目录**的 `OxygenNotIncluded_Data\Managed\Assembly-CSharp.dll`（有方法体）；`_tools\oni-ci-refs` 是引用程序集，`il` 会显示 `(no body)`。
- `Hash.SDBMLower` 在 `Assembly-CSharp-firstpass.dll`，不是 `Assembly-CSharp.dll`。
- ONI Together 的 IL 里带源码路径字符串，可用来定位类型/文件。
- 字符串常量在 #US 堆里是 UTF-16；按字节搜要试奇偶两种对齐，否则会漏。

#### 8.2 ONI Together 源码

- 本地只读参考源码位于 `<repo-root>\Oxygen_Not_Included_Together`，已由 Git 忽略。2026-12-25 从 `v0.8.2`（`e9ed391b`）快进到 `origin/0.9.2`（`3d018d8c`；源码 `ONI_Together.csproj` 版本仍为 `0.9.1-alpha`，无 `v0.9.2` 标签，`v0.9.1` 指向同一提交）。`ONI_Together_API/` 与 0.8.1 兼容，随模组分发的 API 仍为 0.8.1。
- 需要恢复本地副本时，从 `Lyraedan/Oxygen_Not_Included_Together` 获取 `0.9.2` 分支（或 `v0.9.1` 标签）。
- 本机 `raw.githubusercontent.com` DNS 不通，用 GitHub API 下 tarball：

  ```powershell
  Invoke-WebRequest -UseBasicParsing `
    -Uri 'https://api.github.com/repos/Lyraedan/Oxygen_Not_Included_Together/tarball/refs/heads/0.9.2' `
    -OutFile "$env:TEMP\onit.tar.gz"
  tar -xzf "$env:TEMP\onit.tar.gz" -C "$env:TEMP\oni_together_src"
  ```

- 常用文件（都在 checkout 的 `ONI_Together/` 下）：`DebugTools/TestHarness.cs`、`Networking/NetworkIdentityRegistry.cs`、`Networking/Components/NetworkIdentity.cs`、`Networking/Components/AnimSyncCoordinator.cs`、`Networking/OxySync/Components/GameSpeedSyncer.cs`、`Networking/Packets/World/BuildingConfigPacket.cs`、`Networking/Packets/Tools/Deconstruct/DeconstructCompletePacket.cs`、`Patches/World/StoragePatches.cs`；API 侧在 `ONI_Together_API/`（`Networking/`、`Transport/`、`Misc/`）。

#### 8.3 PowerShell 坑

- `$host`、`$pid` 是只读自动变量，不能赋值（用 `$hostLog`、`$procId`、`$hostProcess`）。
- `lp` 是 `Out-Printer` 的别名，别拿来做函数名。
- PowerShell 的 `-shl` 在 Int32 上会溢出报错；算 SDBM 用 `[int64]` + `% 4294967296`，最后再转回 int32。
- `ConvertFrom-Json` / `ConvertTo-Json -Depth 10` 会重排格式，改 `mods.json` 可以，但**测试结束用备份原样还原**最稳。
- `Start-Sleep` 过长的工具调用可能被用户中断；需要长等待时拆成多段并在每段后检查日志。
- 单行结果文件必须 `@()` 包住：`$lines = @(Get-Content ...)`，否则 PowerShell 会把字符串按字符索引。
- `powershell -File script.ps1 -Send a,b` 会把数组用逗号拼成一个参数；多命令用 `-Send "a; b"`。
- 读/写这些中文文档或 harness 结果一律带 `-Encoding utf8`：本机控制台代码页会把 UTF-8 当 GBK 解码，甚至把某个换行字节吃掉，`Get-Content` 的行数都对不上。

---

### 9. 每次实测的检查清单

- [ ] 备份 `mods.json` + colony 目录；确认无残留 `OxygenNotIncluded` 进程**和**没跑完的 launch 作业（§3.5.14）
- [ ] 这次是新 TestRoot；换过代码则确认 `dist\MoveThisHere\MoveThisHere.dll` 时间戳已变（§3.5.15）
- [ ] `mods.json` 的启用状态符合本轮目标；启动日志确认 `Loading MOD dll` 列表
- [ ] `launch-two-instances.ps1`；`host.log` / `client.log` 路径清楚
- [ ] host `Game Server started!`；client `Reconnection setup complete`
- [ ] `hp status` 两端 `session=True`（否则动作都只在单机生效）
- [ ] 动作后用两端 `hp dump` diff；只有 UI/动画项才截图
- [ ] 记录测试窗口：日志 UTC，harness 结果本地时间
- [ ] 杀进程 → 还原 `mods.json` / colony 目录 / 本地 DLL → 核对文件数与时间戳
- [ ] 结论写回 `README.md`（勾选行带日期 + 验证方式）、`AGENTS.md` Operational reference（§3.x）和 `PLAN.md`（只放状态/链接）；跑 `build.cmd -Configuration Release -Test`

---

### 10. 发布到 Workshop（上传前检查）

#### 10.1 MoveThisHere

1. 核对 `MoveThisHere/ModAssets/mod_info.yaml` 的 `version` 和 `mod.yaml` 的 `description`。2.3.0 新增筛选包，2.4.0 在设置包中加入字段掩码，联机各端必须使用同一版本。
2. `build.cmd -Configuration Release -Test` 退出码 0：它会检查包内容、Workshop 文本不超过 8000 字节、把 `ModAssets` 复制进 `dist/MoveThisHere/`。
3. 上传目录是本次构建的 `dist/MoveThisHere/`。构建脚本不会刷新 `dist/` 下已有的旧版 ZIP。
4. 从 `workshop/desc_en.txt` 和 `workshop/desc_zh.txt` 分别复制 BBCode 到对应语言的上传栏。以本次测试结果核对两种语言各自的 UTF-8 字节数。
   - 用 Steamworks 更新工坊文案时，按 `english` 和 `schinese` 分别调用 `SetItemUpdateLanguage`，同一次更新中提交该语言的标题和描述。2026-12-19 单独提交简中描述后，回读发现简中标题为空。连同原名「随心搬运（联机版）」重新提交后已恢复。提交前备份各语言原文，提交后用 `SetLanguage` 和 `SetReturnLongDescription` 分别回读。
5. 当前已发布条目是 `3860247527`（legacy ZIP；旧条目 `3851614451` 已因 §10.6 的格式事故改为迁移提示）。工坊必需物品包括 ONI Together 和 OniMutiplayerPatch。提醒用户不要与原版 Move This Here 同时启用。
6. 上传前再确认包里没有第三个 DLL、`preview.png` 仍是 600×600；测试项 `Mod package` 会替你把第一点查一遍。

#### 10.2 OniMutiplayerPatch

1. 更新独立条目 `3858840375`，简中标题为「缺氧联机修复补丁」，英文标题及模组 ID 保留 `OniMutiplayerPatch` 原拼写。该补丁面向 ONI Together（`3630759126`），可脱离 MoveThisHere 使用。
2. 核对 `OniMutiplayerPatch/ModAssets/mod_info.yaml` 版本，运行 `build.cmd -Configuration Release -Test`。上传目录为 `dist/OniMutiplayerPatch/`，仅含同名 DLL、两个 YAML 和 600×600 的 `preview.png`。如需 ZIP，单独打包并保留顶层模组目录。
3. 分别粘贴 `workshop/desc_OniMutiplayerPatch_en.txt` 和 `workshop/desc_OniMutiplayerPatch_zh.txt` 到对应语言栏。实测范围见 §3.15。

#### 10.3 SteamCMD 核验（2026-12-19）

- 本机 `%LOCALAPPDATA%\SteamCMD\steamcmd.exe`。在根目录执行 `.\scripts\workshop.ps1 -Mod MoveThisHere -Action Verify`，再将模组名换成 `OniMutiplayerPatch`。脚本用游戏 AppID `457140` 匿名下载，Klei 上传器的 AppID 为 `636750`。
- 两个条目均下载为 `*_legacy.bin`，按 ZIP 逐项读取。MoveThisHere 2.4.0 的 11 个文件、OniMutiplayerPatch 1.0.0 的 4 个文件与本机 Release 的 SHA-256 全部相同。两次 `-Action Publish` 均输出 `No changes. Skipped upload.`。
- 使用不存在的内容目录试验 `workshop_build_item`，未登录返回 `Not logged on`，匿名登录返回 `Access Denied`，退出码均为 9。SteamCMD 登录后写入未测。MoveThisHereMP 格式已变更，后续核验见 §10.4。

#### 10.4 贡献者更新 MoveThisHereMP（2026-12-19）

- 工坊条目 `3851614451` 的贡献者账号使用已登录的桌面 Steam。通过本机临时工具调用 Steamworks，确认账号与条目所有者不同，且上传器 `636750` 和游戏 `457140` 均有许可。提交前备份原 ZIP，核对 2.4.0 的 11 个文件。
- 在上传器的 AppID 下调用 `ISteamUGC.StartItemUpdate(457140, 3851614451)`、`SetItemContent`（本次构建目录）和 `SubmitItemUpdate`，仅提交内容。返回 `k_EResultOK (1)`。Steam 日志确认新清单 `7358598609281367712`。原条目仍公开，ONI Together 和 OniMutiplayerPatch 仍是必需物品。
- 新清单是目录格式。SteamCMD 匿名下载报 `Missing decryption key`。桌面 Steam 在游戏 AppID 下调用 `ISteamUGC.DownloadItem` 成功，状态从 7 变成 5。订阅目录的 11 个文件共 529051 字节，SHA-256 与 Release 逐项一致。旧 `*_legacy.bin` 仍在本机缓存中，与更新前备份一致，未删除。未启动游戏。

#### 10.5 just release 发布 MoveThisHere 2.4.1（2026-12-20）

- Windows，just 1.47.1、64 位 PowerShell 7、已登录桌面 Steam。发布前 `just verify` 检出 2.4.0 与 Release 的差异仅为 mod_info.yaml、MoveThisHere.dll、MoveThisHere.pdb，退出 1。
- `just release` 运行 101 项检查，通过游戏自带 Steamworks.NET 在 457140 下下载、636750 下更新原条目 3851614451 的内容，再回到 457140 校验。Steam 返回 `k_EResultOK`，条目公开，新清单 `5858752221782674048`，revision 1797779814。仅发布内容，未提交工坊文案或独立补丁。
- 发布内回读及独立 `just verify` 均退出 0，11 个文件共 530351 字节，SHA-256 逐项一致。Steam 目录与游戏缓存的生效时差见 §3.16。

#### 10.6 工坊格式事故与迁移（2026-12-21）

- 旧条目 `3851614451` 通过 `ISteamUGC.SetItemContent`（当时的 `scripts/workshop-desktop.ps1` / `just release`）上传后变成目录 manifest 格式。普通 Steam 账号下载报 `No workshop depot defined, skipping non-legacy item`；SteamCMD 匿名下载报 `Missing decryption key`，只有条目所有者/上传账号的桌面会话当时能读到内容。迁移后旧 `ISteamRemoteStorage.UpdatePublishedFile*` 返回 `k_EResultAccessDenied`，工坊页面“还原到此版本”也失败，无法把它改回 legacy ZIP。
- 2026-12-21 用旧 `ISteamRemoteStorage.PublishWorkshopFile`（会话 AppID `636750`、消费者 AppID `457140`）新建 legacy ZIP 条目 `3860247527`，所有者与上传账号为同一账号。SteamCMD 匿名下载得到 `*_legacy.bin`（384396 字节），11 个文件 SHA-256 与 Release 一致；设置预览图、7 个标签和两个必需物品（ONI Together `3630759126`、OniMutiplayerPatch `3858840375`）。
- 旧条目 `3851614451` 的简介需要提示用户取消订阅并迁移到新条目；简介中不要加入 GitHub 等站外链接。
- **发布规则：** 缺氧工坊只接受 legacy ZIP（`ugchandle`、`manifest -1`）。不要用 `ISteamUGC.SetItemContent` 或当前 `just release` 路径发布 MoveThisHere；下一次发布前必须把发布脚本改为旧 RemoteStorage 的 `FileWrite` + `FileShare` + `PublishWorkshopFile` / `UpdatePublishedFileFile` 的 ZIP 流程，并用 SteamCMD 匿名下载确认得到 `*_legacy.bin`。`workshop_build_item` 也走 manifest 管线，不能用来恢复 legacy。
- 旧 API 更新文案（`UpdatePublishedFileDescription`）必须与 `FileShare` 后的 `UpdatePublishedFileFile` 一起提交；仅改文案会得到 `Upload File Not Found` / `AccessDenied`。若旧云端文件名 `FileShare` 返回 `FileNotFound`，换一个新的云端文件名可拿到新的 handle，但账号级编辑被拒时最终 commit 仍可能返回 `AccessDenied`，此时改用网页手动更新。
- 2026-12-25 已按上述规则改写发布脚本并用于 OniMutiplayerPatch 1.0.1，见 §10.7。

#### 10.7 OniMutiplayerPatch 1.0.1 门控与 legacy ZIP 发布（2026-12-25）

- 版本门控：`ModEntry` 只在程序集 `AssemblyInformationalVersionAttribute` 去掉 `+` 后的构建元数据后等于 `0.8.2-alpha` 时安装五个钩子；缺失或版本不符时不安装。`mod_info.yaml` 升到 `1.0.1`。
- 发布脚本：`scripts/workshop.ps1` 暂存发布文件并生成扁平 ZIP；`scripts/workshop-desktop.ps1` 在子进程以 AppID `636750` 调用 `ISteamRemoteStorage.FileWrite` + `FileShare` + `CreatePublishedFileUpdateRequest` + `UpdatePublishedFileFile` + `CommitPublishedFileUpdate` 更新内容，父进程以 `457140` 下载校验；`-Action Publish` 不带 `-Desktop` 会拒绝。MoveThisHere 条目改为 `3860247527`。Verify 要求下载为 `*_legacy.bin`。
- 实测环境：Linux + 已登录且拥有条目的桌面 Steam，链接游戏 Linux 版 `Plugins/AnyCPU/libsteam_api.so` 与 `com.rlabrecque.steamworks.net.dll`。执行 `pwsh scripts/workshop.ps1 -Mod OniMutiplayerPatch -Action Publish -Desktop -NoBuild -GameManaged '<game>/OxygenNotIncluded_Data/Managed'`：`CommitPublishedFileUpdate k_EResultOK`，新 revision `1798132258`，文件 83175 字节，云端文件名 `oni_3858840375_452e3b2b7f73.zip`，桌面下载得到 `*_legacy.bin`，4 个文件 SHA-256 与 `dist/OniMutiplayerPatch` 完全一致。工坊标题、标签、描述长度与预览 handle 均未变。
- SteamCMD 匿名 `-Action Verify` 也按 `*_legacy.bin` 校验通过（4 个文件全部匹配）。未更新工坊文案、标签、依赖或预览。
- `flake.nix`/`flake.lock` 提供 `dotnet-sdk_8` 和 `powershell`，`nix develop` 可运行构建、三项测试和 `scripts/workshop.ps1`。

#### 10.8 MoveThisHere 2.5.0 与 OniMutiplayerPatch 1.1.0 legacy ZIP 发布（2026-12-25）

- 环境：Linux、PowerShell 7.6.9（Nix）、.NET SDK 8.0.428，已登录条目所有者的桌面 Steam。运行 `pwsh scripts/workshop.ps1 -Mod <mod> -Action Publish -Desktop -NoBuild -GameManaged '<game>/OxygenNotIncluded_Data/Managed'`。
- `MoveThisHere` `3860247527` 2.5.0：revision `1797838330` → `1798136172`，ZIP `382066` 字节，云端文件名 `oni_3860247527_ee9a879d35c3.zip`，`CommitPublishedFileUpdate k_EResultOK`，桌面回读 11 个文件 SHA-256 与 `dist/MoveThisHere` 一致。
- `OniMutiplayerPatch` `3858840375` 1.1.0：revision `1798132258` → `1798136181`，ZIP `81173` 字节，云端文件名 `oni_3858840375_0db35b8ebf4e.zip`，`CommitPublishedFileUpdate k_EResultOK`，桌面回读 4 个文件 SHA-256 与 `dist/OniMutiplayerPatch` 一致。
- SteamCMD 匿名 `-Action Verify` 两个条目均识别为 `*_legacy.bin` 并逐项 SHA-256 通过。仅提交内容，未通过 API 更新工坊文案、标签、依赖或预览。

#### 10.9 MoveThisHere 2.5.1 修复同格生成与掉落合并（2026-12-25）

- 修复同格堆叠副本延迟 `OnSpawn` 误标 pending，以及主机拆除掉落与已有地面堆叠合并时客机遗留重复物品（见 §3.17）；`mod_info.yaml` 升至 `2.5.1`，三项测试通过。
- 发布：`MoveThisHere` `3860247527` revision `1798136172` → `1798140004`，ZIP `383087` 字节，云端文件名 `oni_3860247527_c7a53bdee390.zip`，`CommitPublishedFileUpdate k_EResultOK`，桌面回读 11 个文件 SHA-256 与 `dist/MoveThisHere` 一致。
- SteamCMD 匿名 `-Action Verify` 对 MoveThisHere（11 个文件）与未改动的 OniMutiplayerPatch 1.1.0（4 个文件）均通过 `*_legacy.bin` 校验。仅提交内容，未更新工坊文案、标签、依赖或预览。


#### 10.10 MoveThisHere 2.6.0 legacy ZIP 与中英文工坊文案发布（2026-12-25）

- 内容：Linux、PowerShell 7.6.9（Nix）、.NET SDK 8.0.428，已登录条目所有者的桌面 Steam。运行 `pwsh scripts/workshop.ps1 -Mod MoveThisHere -Action Publish -Desktop -NoBuild -GameManaged '<game>/OxygenNotIncluded_Data/Managed'`：`MoveThisHere` `3860247527` revision `1798140004` → `1798165438`，ZIP `374872` 字节，云端文件名 `oni_3860247527_b419af959317.zip`，`CommitPublishedFileUpdate k_EResultOK`，桌面回读 11 个文件 SHA-256 与 `dist/MoveThisHere` 一致（差异文件为 `mod_info.yaml`、`MoveThisHere.dll`、`MoveThisHere.pdb`）。
- 文案：`workshop/desc_en.txt` 与 `workshop/desc_zh.txt` 更新为 2.6.0 每格唯一搬运点与 ONI Together 原生同步说明（4859 / 4895 字节）；备份原英文/简中描述与 metadata 后，用 Steamworks `SetItemUpdateLanguage` + `SetItemTitle` + `SetItemDescription` 分别提交，两次均 `k_EResultOK`；`SetLanguage` + `SetReturnLongDescription` 回读 `descExact=True`、`titleOk=True`。工坊标签、依赖、预览与 OniMutiplayerPatch 条目未改。
