# MEMORY.md

给后续 agent / 人的长期操作记忆：MoveThisHere 的联机实测、脚本化 harness、日志判读、NetId 数学，以及已经复现过的上游行为。
`AGENTS.md` 是规则，这里是「怎么把事做成」；两者冲突时以 `AGENTS.md` 为准。只写已经复现过的东西，被后续测试推翻就直接改。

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

## 1. 环境与版本

| 东西 | 位置 |
|---|---|
| 游戏本体（主机实例） | `C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded` |
| 客户端实例（junction） | `C:\Games\ONI2` → 指向上面的本体 |
| 存档 / 模组 / 配置 | `C:\Users\<user>\Documents\Klei\OxygenNotIncluded` |
| 本地模组 | `Documents\Klei\OxygenNotIncluded\mods\Steam\<workshopId>` |
| `mods.json` | `Documents\Klei\OxygenNotIncluded\mods\mods.json` |
| 云存档 | `Documents\Klei\OxygenNotIncluded\cloud_save_files\76561198281338889\<colony>\<colony>.sav` |

版本（2026-12-08 验证；游戏或上游更新后要重核）：ONI `U60-766087-SCRPAN`；ONI Together `0.8.1_1-alpha`；MoveThisHere `2.2.0`。
双实例共享同一个 Steam 模拟账号（`76561198281338889` 由测试环境伪造），所以 Steam 大厅不可用，联机统一走 **LAN 127.0.0.1:8080**（文件传输 8081）。

junction 不存在时：`cmd /c mklink /J C:\Games\ONI2 "<game>"`；`scripts/launch-two-instances.ps1` 会自动建（`-RecreateJunction` 重建）。

`mods.json` 的启用语义：`"enabled": false` **不等于禁用**；只要 `enabledForDlc` 里包含 `"EXPANSION1_ID"`，在 DLC 存档里就会加载。

- 禁用某个模组：把它的 `enabledForDlc` 清空（`[]`）；启用：把 `"EXPANSION1_ID"` 放回去。
- 只改这一处，不要移动/改名模组目录。
- 启动日志里搜 `Loading MOD dll: <name>.dll` 确认真的加载/没加载；仅看 `Successfully loaded from path` 不算数（那行对所有已知模组都会打）。

`build.cmd` 需要 `_tools\dotnet`。在 git worktree 里 `_tools` 是缺失的（git-ignored），第一次构建前补一个 junction：

```powershell
cmd /c mklink /J "<worktree>\_tools\dotnet" "C:\Workspace\Code\MoveThisHere\_tools\dotnet"
```

---

## 2. 安全边界与收尾（每次实测必做）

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

## 3. 脚本化实测（首选）

2026-12 起优先走这条路径；§4 的手工点击法只在脚本覆盖不到时兜底。完整命令参考在 README 的 *Scripted in-game testing* 一节。

### 3.1 起步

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

#### 3.1.1 一次干净的重跑（换构建 / 换存档 / 上一轮失败后）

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

### 3.2 两套 harness 与环境变量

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

### 3.3 命令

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

### 3.4 怎么断言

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

### 3.5 坑与限制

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
19. 单机回归（无 ONI Together）要手动加载存档：主菜单的 `继续游戏` 会走「游戏模式 → 小行星风格 → 目的地」的新游戏流程；用 `加载游戏 → 殖民地行 → 对应存档的 加载游戏`。开始发命令前先确认日志里有 `[MoveThisHere/Dev] harness ready`，否则装的是旧 DLL（这次踩到过一次）。

### 3.6 首次脚本实测（2026-12-07）

环境：ONI `U60-766087-SCRPAN` + ONI Together 0.8.1（Workshop 3630759126）+ 本轮 `dist` 构建，存档 `夹层`（Cycle 12，4 个已有搬运点）。

- **单实例**：`ONI_TOGETHER_AUTO=host|夹层.sav|127.0.0.1|8080`，约 22 s 出现 `Game Server started!`；`hp status` → `role=Host session=True`。
- **双实例**：同一脚本拉起 junction 客户端，约 22 s `join` 成功；两端各 5 个搬运点、netId 完全一致（cell 141944 → `992891434`）。
- **同步**：客户端 `hp cap`→2500、`hp toggle bottle 1` → 主机一致；客户端 `hp remove` → 两端消失；主机 `hp toggle drop 1` + `hp fill 1500` + 客户端 `unpause` → Auto-Drop 在主机自毁并广播，两端同时消失（点数 5→4）。
- **dump**：两端 `mth_final.json` 的 `.points` 用 `Compare-Object` 比较无差异。
- 两端日志没有 `[MoveThisHere/MP]` 警告、没有异常。

### 3.7 脚本覆盖不到的

脚本能驱动逻辑动作，但下面这些要眼睛或鼠标，走 §4：

- 侧屏是否真的重绘（`hp select` 只保证面板被选中）。
- 放置 / 拆除动画，Auto-Spill 的装瓶 vs 倾泻外观。
- Chat 窗口、`Shift+F1` 网络统计、「模组差异」弹窗。
- 掉落物在客户端出现的**时机**（2.2.0 起由 despawn 快照同步，见 §3.13；动画/视觉仍要看）。

### 3.8 验收补测（2026-12-07 晚）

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

### 3.9 存量同步实测（2026-12-07 晚，修 §7.3 之后）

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

### 3.10 P2 收尾实测（2026-12-07 深夜）

环境同 §3.8。三组会话：`mth_p2_1` / `mth_p2_2` / `mth_p2_3`（重连持久化，第二、三个客户端都是手工按 §4.1 的方式起的）和 `mth_p2_7`（复制设置、Auto-Bottle 过滤器、Auto-Spill；`mth_p2_6` 是同组的旧构建）。

- **重连持久化**：`Persist`（144496，cap 4321、spill 1、bottle 1、SandStone 500）在主机保存 → 双端退出 → 重新加载存档后名称 / 容量 / 开关 / 存量全在；期间新增的 `Added`（146397，cap 777）和 `P2Test`（146400，cap 1000、SandStone 250）也随存档保留，重连的客户端直接看到。
- **一次未复现的异常**：`Added` 的 100 kg Cuprite 在第一次重载后变成 0。随后用同样条件（无客户端时建点 + 填充，客户端加入触发保存）分别测 SandStone 250、SandStone 150、Copper 150，三次都正常保留；原因未查清，后续若再见先查是否被复制人取走。
- **复制设置**：主机 `hp copy 144496 Src 146397 Dst` → Dst 变成 cap 1234 / drop 1 / spill 1 / bottle 1，客户端同步显示相同值（`OnCopySettings` 会 `NotifyNetworkDirty`）。
- **Auto-Bottle**：`hp tags` 在 bottle=1 时 `forbidden=<none>`，bottle=0 时 `forbidden=LiquidSource,GasSource`。这是复制人「送不送瓶装物」依赖的过滤器；复制人实际行为没观察。
- **Auto-Spill**：spill=0 拆点 → 144496 出现 `Water/100` item（双端一致）；spill=1 拆点 → 100 kg 水铺在 144494–144501（双端都有液体、无 item，质量因液体模拟略有差异，外观一致）。
- 收尾：杀进程、还原 colony（22 文件，`夹层.sav` 1463117 @ 22:27:11）与 `mods.json`，本地 DLL 还原成备份版本。

---

### 3.11 单机（无 ONI Together）回归（2026-12-07 深夜）

- 把 `mods.json` 里 `ONI_Together` 的 `enabledForDlc` 清空，MoveThisHere 保持启用；启动日志的 `Loading MOD dll:` 只有 ModUpdateDate / MoveThisHere / ONI_Together_API / ShowRange，`Active Mods (3)`。
- 手动加载存档（路径见 §3.5.19）；`[MoveThisHere/Dev] harness ready` 出现后才发命令。
- `hp status` → `role=Solo session=False host=False client=False localId=0`，`netId=0`（没有 ONI Together）。
- 在存档里依次执行 build / rename / cap / toggle(bottle, spill) / fill / list / tags / copy / remove，全部正常；`hp tags` 在 bottle=0 时仍是 `LiquidSource,GasSource`。
- 日志 0 条 `[MoveThisHere/MP]`、0 个 NullReference / 未处理异常（只有一条自己把 `hp copy` 指到空格子产生的 `ArgumentException`，是 harness 的正常报错）。
- 收尾：杀进程 → 还原 `mods.json`（ONI Together 重新启用）、colony（22 文件，`夹层.sav` 1463117 @ 22:27:11）与本地 DLL。

### 3.12 掉落物的客户端身份（2026-12-08，修复前，当时是 README 已知限制 #1）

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

### 3.13 掉落物 NetId 修复实测（2026-12-08，2.2.0）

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

## 4. 手工兜底（脚本覆盖不到时）

### 4.1 启动（手工）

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

### 4.2 主机流程（2560×1440 全屏，物理坐标）

| 步骤 | 坐标 |
|---|---|
| `MULTIPLAYER` | (193, 481) |
| `Host Game` | (1298, 451) |
| Host Lobby Settings 的 `LAN` tab | (1503, 459) |
| `Start Hosting` | (1629, 839) |
| 存档列表里的殖民地行 | (1259, 400) |
| 展开后的 `加载游戏` 按钮 | (1842, 856) |

点 `Host Game` 后即使日志说 `Found existing compatible savefile`，通常仍会**打开存档列表**：点殖民地行展开 → 点「加载游戏」。不点就不会加载。

### 4.3 客户端流程

| 步骤 | 坐标 |
|---|---|
| `MULTIPLAYER` | (193, 481) |
| `LAN` tab | 先点 (1260, 660)，再沿 y=640,660,680,700,720 扫一遍 |
| `Join LAN address` | (1241, 889) |

`LAN` tab 的点击区域不稳定（`FToggleButton` 有时只认某一行 y），用「同一点连点几次 / 纵向扫一遍」的经验做法；只要面板出现 `127.0.0.1`、`8080` 和 `Join LAN address` 就对了。IP/端口默认就是 `127.0.0.1:8080`，一般不用输入。

### 4.4 进游戏先处理

1. 如果出现「模组差异」弹窗（`游戏存档的模组与当前激活的模组有不同`），点 `好的`，坐标 (1281, 793)。否则模拟被这个 modal 卡住。
2. 关闭左下角的 Chat 窗口，点它的 `X`，坐标 (334, 806)。**Chat 打开时会抢键盘焦点；如果点左上角 HUD 没反应，先怀疑它。**
3. 点游戏世界里的空地一次，确保焦点不在输入框。
4. 暂停 / 恢复见 §4.7。

### 4.5 输入注入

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

### 4.6 焦点

两个全屏窗口重叠，必须 `SetForegroundWindow`，否则可能点到 / 发键到另一个实例。可靠做法：

```csharp
GetForegroundWindow / GetWindowThreadProcessId / AttachThreadInput(cur, fg, true)
SetForegroundWindow(hwnd); BringWindowToTop(hwnd); ShowWindow(hwnd, 9)
AttachThreadInput(cur, fg, false)
```

`GetForegroundWindow() == hwnd` 才算成功。`WindowFromPoint` 可以确认鼠标下到底是主机还是客户端。

### 4.7 暂停不是倍速，以及「在跑」判据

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

## 5. 日志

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

## 6. NetId 数学：一个 id 是不是搬运点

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

## 7. 已查清的上游行为与结论

### 7.1 `Lookup failed` 刷屏是上游噪音（P0）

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

### 7.2 `BuildingConfigPacket` 与本模组容量双路径（P1）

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

### 7.3 掉落物与 storage 时序（存量已改为主机广播）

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

### 7.4 拆除广播：同格两个搬运点会误删幸存者（已修）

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

## 8. 工具链

### 8.1 probe（读 DLL 元数据 / IL）

```powershell
$dotnet = 'C:\Workspace\Code\MoveThisHere\_tools\dotnet\dotnet.exe'
$probe  = 'C:\Workspace\Code\MoveThisHere\_tools\probe\bin\Release\net8.0\probe.dll'
& $dotnet $probe <dll> dump <TypeName> [field...]
& $dotnet $probe <dll> il   <TypeName> <MethodName>
& $dotnet $probe <dll> refs <TypeName>   # 哪些方法引用了这个类型
```

- 看游戏方法的 IL 要用**安装目录**的 `OxygenNotIncluded_Data\Managed\Assembly-CSharp.dll`（有方法体）；`_tools\oni-ci-refs` 是引用程序集，`il` 会显示 `(no body)`。
- `Hash.SDBMLower` 在 `Assembly-CSharp-firstpass.dll`，不是 `Assembly-CSharp.dll`。
- ONI Together 的 IL 里带源码路径字符串，可用来定位类型/文件。
- 字符串常量在 #US 堆里是 UTF-16；按字节搜要试奇偶两种对齐，否则会漏。

### 8.2 ONI Together 源码

- 本地 checkout：`C:\Workspace\Code\MoveThisHere\Oxygen_Not_Included_Together`（tag `v0.8.1_1`，已 gitignore，只读参考）。读源码优先看这里，不要猜 `lib/ONI_Together_API.dll` 里的签名。
- 上游仓库：`Lyraedan/Oxygen_Not_Included_Together`，对应 tag `v0.8.1_1`；只有本地 checkout 丢了才需要重新下载。
- 本机 `raw.githubusercontent.com` DNS 不通，用 GitHub API 下 tarball：

  ```powershell
  Invoke-WebRequest -UseBasicParsing `
    -Uri 'https://api.github.com/repos/Lyraedan/Oxygen_Not_Included_Together/tarball/refs/tags/v0.8.1_1' `
    -OutFile "$env:TEMP\onit.tar.gz"
  tar -xzf "$env:TEMP\onit.tar.gz" -C "$env:TEMP\oni_together_src"
  ```

- 常用文件（都在 checkout 的 `ONI_Together/` 下）：`DebugTools/TestHarness.cs`、`Networking/NetworkIdentityRegistry.cs`、`Networking/Components/NetworkIdentity.cs`、`Networking/Components/AnimSyncCoordinator.cs`、`Networking/OxySync/Components/GameSpeedSyncer.cs`、`Networking/Packets/World/BuildingConfigPacket.cs`、`Networking/Packets/Tools/Deconstruct/DeconstructCompletePacket.cs`、`Patches/World/StoragePatches.cs`；API 侧在 `ONI_Together_API/`（`Networking/`、`Transport/`、`Misc/`）。

### 8.3 PowerShell 坑

- `$host`、`$pid` 是只读自动变量，不能赋值（用 `$hostLog`、`$procId`、`$hostProcess`）。
- `lp` 是 `Out-Printer` 的别名，别拿来做函数名。
- PowerShell 的 `-shl` 在 Int32 上会溢出报错；算 SDBM 用 `[int64]` + `% 4294967296`，最后再转回 int32。
- `ConvertFrom-Json` / `ConvertTo-Json -Depth 10` 会重排格式，改 `mods.json` 可以，但**测试结束用备份原样还原**最稳。
- `Start-Sleep` 过长的工具调用可能被用户中断；需要长等待时拆成多段并在每段后检查日志。
- 单行结果文件必须 `@()` 包住：`$lines = @(Get-Content ...)`，否则 PowerShell 会把字符串按字符索引。
- `powershell -File script.ps1 -Send a,b` 会把数组用逗号拼成一个参数；多命令用 `-Send "a; b"`。
- 读/写这些中文文档或 harness 结果一律带 `-Encoding utf8`：本机控制台代码页会把 UTF-8 当 GBK 解码，甚至把某个换行字节吃掉，`Get-Content` 的行数都对不上。

---

## 9. 每次实测的检查清单

- [ ] 备份 `mods.json` + colony 目录；确认无残留 `OxygenNotIncluded` 进程**和**没跑完的 launch 作业（§3.5.14）
- [ ] 这次是新 TestRoot；换过代码则确认 `dist\MoveThisHere\MoveThisHere.dll` 时间戳已变（§3.5.15）
- [ ] `mods.json` 的启用状态符合本轮目标；启动日志确认 `Loading MOD dll` 列表
- [ ] `launch-two-instances.ps1`；`host.log` / `client.log` 路径清楚
- [ ] host `Game Server started!`；client `Reconnection setup complete`
- [ ] `hp status` 两端 `session=True`（否则动作都只在单机生效）
- [ ] 动作后用两端 `hp dump` diff；只有 UI/动画项才截图
- [ ] 记录测试窗口：日志 UTC，harness 结果本地时间
- [ ] 杀进程 → 还原 `mods.json` / colony 目录 / 本地 DLL → 核对文件数与时间戳
- [ ] 结论写回 `README.md`（勾选行带日期 + 验证方式）、`MEMORY.md`（§3.x）和 `PLAN.md`（只放状态/链接）；跑 `build.cmd -Configuration Release -Test`

---

## 10. 发布到 Workshop（上传前检查）

1. `MoveThisHere/ModAssets/mod_info.yaml` 的 `version` 与本次内容一致（2.2.0 起 storage/despawn 包带 NetId，仍是新 wire 格式）；`mod.yaml` 的 `description` 也更新到最新卖点。
2. `build.cmd -Configuration Release -Test` 退出码 0：它会检查包内容、Workshop 文本不超过 8000 字节、把 `ModAssets` 复制进 `dist/MoveThisHere/`。
3. 上传用的 mod 文件夹就是 `dist/MoveThisHere/`（11 个文件：两个 DLL、`mod.yaml`、`mod_info.yaml`、`preview.png`、`anim/` 3 个、`locales/` 2 个）；同内容打包在 `dist/MoveThisHere-2.2.0.zip`（约 360 KB，zip 里 13 个条目是含目录）。
4. 描述直接从 `workshop/desc_en.txt` / `desc_zh.txt` 粘贴到上传器（BBCode，各自独立）；2.2.0 时英文 4046 字节、中文 4030 字节，都远低于 8000 字节上限。
5. 更新的是已发布条目 `3851614451`（标题 *Move This Here (Multiplayer)*）；提醒用户不要与原版 Move This Here 同时启用。
6. 上传前再确认包里没有第三个 DLL、`preview.png` 仍是 600×600；测试项 `Mod package` 会替你把第一点查一遍。
