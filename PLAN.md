# PLAN.md

MoveThisHere 的状态板：现在做什么、还剩什么、哪些明确不做。
状态词：`TODO` / `DOING` / `DONE` / `BLOCKED`。完成一项就更新这里，结论写回 `README.md` 或 `AGENTS.md`；这里只放状态和链接，不复制证据。

- 行为与测试清单：[README.md](README.md)（*In-game test plan* 是逐项验收表）
- 操作与证据：[AGENTS.md](AGENTS.md)（§3 脚本化实测、§7 已查清的上游行为）
- 最后更新：2026-12-25
- 证据该写哪：AGENTS.md *Where evidence goes*

## 现在（Now）

### 方案 A+：精简搬运点并接入 ONI Together 原生同步（2.6.0）

- `DONE` 每格唯一搬运点：同格已有搬运点时 `HaulingPointPlacementPatch` 与运行时索引拒绝放置；读档时同格多个搬运点保留首个 live 入口，其余在 `OnSpawn` 拒绝（不删除已有对象）。
- `DONE` 删除 `HaulingPointRenamePatch`、`HaulingPointFilterPatch`、`FilterSync`、`HaulingPointRenamePacket`、`HaulingPointFilterPacket`、`HaulingPointSpawnPacket`，改名/筛选/容量/复制改走上游 `UserNameableChangePacket` / `TreeFilterable` + `BuildingConfigPacket` / `SingleSlider` / `CopySettingsToolPacket`；删除 `UpstreamPacketSender`，容量/改名/筛选不再有自定义包；`HaulingPointSliderPatch` 精简为只拦截已离开搬运点的旧滑块回调；保留 `OniMutiplayerPatch` 的三屏旧回调清理。
- `DONE` 移除 `UpstreamLifecyclePatch`、`UpstreamDeconstructPatch`，搬运点进入 `BuildingLifecycleSyncer` 的 cell + layer 生命周期。
- `DONE` 保留 `HaulingPointStoragePacket`（存量与掉落 NetId）；`HaulingPointDespawnPacket` 保留最小 host 权威移除请求/广播，按格寻址；`HaulingPointStatePacket` 精简为仅三个开关字段。
- `DONE` 容量改由上游 `ISingleSliderControl` 滑块路径同步，自定义包不再携带容量；复制设置由本模组三个开关字段与复制后本地容量处理。
- `DONE` 单测、文档、Linux/dotnet Release 构建与测试（2026-12-25）；实机双端回归已执行（Linux 原生 ONI + ONI Together 0.9.1-alpha，`AGENTS.md` §3.18）：每格唯一放置/拒绝、改名/筛选/容量/复制设置、开关包、存量与掉落、Auto-Drop/Auto-Spill/Auto-Bottle 均通过；实机暴露并修复 `pendingState` NRE 与 `hp cap` 容量包缺口；README 2.6.0 仍留“旧存档同格堆叠”和单机实机两项未勾。

### 旧任务

- `DONE` 2.5.1 修复同格堆叠生成与掉落合并（AGENTS.md §3.17）。

### 原版移动与搬运点

- `DONE` 2.4.1 修复原版「移动至」与搬运点争用目标格引起的崩溃，已实测单机和双端 LAN（AGENTS.md §3.16）。

### 桌面 Steam 发布

- `DONE` `just release` 构建、测试、发布 MoveThisHere 并回读校验，2.4.1 已发布（AGENTS.md §10.5）。
- `DONE` MoveThisHere 2.5.0 已按 legacy ZIP 流程发布并完成桌面回读与 SteamCMD 校验（AGENTS.md §10.8）。
- `DONE` MoveThisHere 2.5.1 修复同格生成 pending 与掉落合并重复并重新发布，桌面回读与 SteamCMD 校验通过（AGENTS.md §3.17、§10.9）。

### SteamCMD

- `DONE` 两个现有条目支持构建、生成 VDF、下载比对和按需更新。线上校验及相同内容跳过上传已实测（AGENTS.md §10.3）。
- `DONE` 贡献者使用桌面 Steamworks 更新 MoveThisHereMP 并回读，已切换为目录格式（AGENTS.md §10.4）。
- `DONE` 游戏从 Steam 订阅目录重装并加载目录格式的 2.4.1（AGENTS.md §3.16）。
- `TODO` 验证 SteamCMD 登录后的下载与写入。

### OniMutiplayerPatch

- `DONE` 独立打包，修复拖建无效发包、侧屏旧回调累积、普通 Tile 换材完工后客机缺砖。验证独立运行及与 MoveThisHere 2.4.0 联用（[测试清单](OniMutiplayerPatch/README.md)、AGENTS.md §3.15）。
- `DONE` 仅在 ONI Together 0.8.2-alpha 时安装补丁钩子；其他版本或缺失时记录 inactive 并保持无钩子（`tests/OniMutiplayerPatch.Tests`）。
- `DONE` 1.0.0 已独立发布，MoveThisHereMP 的工坊必需物品已包含该补丁（AGENTS.md §10.2）。
- `DONE` 1.0.1 已按 legacy ZIP 流程发布并通过 SteamCMD 匿名校验（AGENTS.md §10.7）。
- `DONE` 补丁工坊简中名改为「缺氧联机修复补丁」，随心搬运的中英文简介已注明联机依赖并链接到补丁。
- `DONE` 迁移到 ONI Together 0.9.1-alpha：目标版本门控改读 `mod_info.yaml`（回退程序集版本），删除已被上游生命周期/世界更新修复的 `BuildOrders`、`TileUpdates`，版本升至 1.1.0（`tests/OniMutiplayerPatch.Tests`）。
- `DONE` 检测到不适配的 ONI Together 版本时记录 inactive 并延迟到前端就绪后弹出模态警告窗（`CompatibilityWarning.cs`）；实机确认弹窗内容（AGENTS.md §3.17）。
- `DONE` 1.1.0 已按 legacy ZIP 流程发布并完成桌面回读与 SteamCMD 校验（AGENTS.md §10.8）。
- `DONE` 单滑块侧屏在 ONI Together 0.9.1-alpha 实机重绑通过，ONI Together 回调不累积（AGENTS.md §3.17）。
- `TODO` 整数滑块与复选框侧屏在 ONI Together 0.9.1-alpha 实机重绑。
- `TODO` 有可用的整数滑块目标后补做实机重绑和改值。目前仅模拟覆盖（AGENTS.md §3.15）。
- `TODO` 复查普通砖拆除后返料的落点与时序，比较连续多格快照和同一 NetId（AGENTS.md §3.15）。

### 串行重构

1. `DONE` 按类型拆分 `HaulingPoint.cs`，将 `DeconstructableHaulingPoint` 和 `FilteredStorageHaulingPoint` 移入各自的同名文件。
2. `DONE` 隔离建造收发补丁，模拟回归覆盖拖动去重、普通建造与替换、搬运点同格堆叠和非目标消息放行（README *Placement*）。
3. `DONE` 联机新点统一编号，保留存档原名。设置、存量、改名和拆除按 `cell + name` 精确匹配，隔离上游改名包（README *Names*）。
4. `DONE` 按格和名称独立同步物资筛选，主机确认整组标签，加入和重连补拉。协议升级至 2.3.0（README *Material filters*）。
5. `DONE` 容量和三个开关按字段合并，复制设置提交整组，主机广播生效值。协议升级至 2.4.0（README *Settings*）。
6. `DONE` 按存档实例和格子登记搬运点，读档时提前登记，按格查询和编号，补拉遍历登记快照。模拟回归覆盖重建、重载、三端隔离和规模检查（README *Names*、*Material filters*）。
7. `DONE` 双语双实例、重连、读档与单机回归，核实验收清单（README *Stage 7*、AGENTS.md §3.14）。未覆盖的场景单列如下。

- `TODO` 第二客户端同时在场的广播、筛选树整类选择与面板刷新，精确控制首次广播与待发送编辑之间的交错。
- `TODO` 无名点与编号点混合读档，同进程回主菜单后切换到复用同一地址的另一存档。

### 建造补丁现状

- `DONE` 迁移到 ONI Together 0.9.1-alpha：上游已修复拖建重复发包和普通砖换材后世界更新破坏新砖，删除 `OniMutiplayerPatch/BuildOrders.cs`、`TileUpdates.cs` 和 `MoveThisHere/Multiplayer/BuildToolPatch.cs`、`BuildPacketPatch.cs`、`BuildPacketFields.cs`、`UpstreamBuildDedup.cs`，并去掉 `UpstreamDeconstructPatch` 的客户端过滤；`MoveThisHere` 版本升至 2.5.0。
- `DONE` 适配 ONI Together 0.9.1-alpha 建筑生命周期：`UpstreamLifecyclePatch` 把搬运点排除出按 cell + layer 跟踪的 `BuildingLifecycleSyncer`，新增 `HaulingPointSpawnPacket` 同步主机的搬运点生成（作者客户端接管本地待确认副本，其他客户端按主机快照创建）。
- `DONE` 2.5.1 修复同格堆叠生成：延迟 `OnSpawn` 的观察者副本保持 host-confirmed；新增 `ShouldWaitForHostSpawn` 与单测。
- `DONE` 2.5.1 修复拆除掉落合并重复：主机等掉落堆叠稳定后发送 diff，客机删点前丢弃遗留本地存储副本；单测与实机合并验证（AGENTS.md §3.17）。
- `DONE` 在 ONI Together 0.9.1-alpha 实机复测搬运点放置、拆除、内容、掉落、设置、筛选与侧屏（AGENTS.md §3.17）。

## P2 验收项

- [x] Auto-Bottle 取用来源标签、复制设置、Auto-Spill、保存重载和重连（AGENTS.md §3.10、§3.14）。
- [ ] 实际观察关闭 Auto-Bottle 后复制人跳过液体和气体手压泵，覆盖直接设置和复制设置。
- [ ] 安装 Blueprints 后验证蓝图应用时本地开关和取用来源，联机同步仍按 README 已知限制 3 处理。

## 已完成

| 项 | 结果 | 证据 |
|---|---|---|
| `P0` `Lookup failed` 刷屏 | 归因 ONI Together，非本模组；不改上游、不抑制 | AGENTS.md §7.1 |
| `P1` 容量双路径 | 容量改为本模组唯一写入方，上游滑块包对搬运点抑制 | AGENTS.md §7.2 |
| `P1` 同格拆除误删幸存者 | 客户端过滤上游 cell + layer 广播，主机按 cell + name 补发 | AGENTS.md §7.4 |
| `P1` 存量不同步 | 新增 host 权威 `HaulingPointStoragePacket`：存储变化广播、请求应答、加入补拉；客机本地存储被主机快照覆盖；`mod_info.yaml` → 2.1.0 | AGENTS.md §3.9、§7.3 |
| `P1` 掉落物 NetId / 旧格幽灵 | 存储包带物品 NetId，客机按 NetId 接管旧对象；拆除包带主机掉落后的该格快照，客机按 NetId 接管或重建；`mod_info.yaml` → 2.2.0 | AGENTS.md §3.12、§3.13 |
| `P2` 剩余验收五项 | 重连持久化与期间新增点、Auto-Spill 装瓶 vs 倾泻、Auto-Bottle 过滤器、复制设置同步；harness 新增 `tags`/`copy`/prefab `fill` | AGENTS.md §3.10 |
| `P2` 单机回归（无 ONI Together） | 禁用后 `role=Solo`，build/设置/填充/复制/拆除全可用，日志 0 条 `[MoveThisHere/MP]` | AGENTS.md §3.11 |
| `P2` 脚本化验收五项 | 同格堆叠、同名拒绝、实心格、0.2 s 并发改容量、拖一排（含同格重复拖拽），双端一致 | AGENTS.md §3.8 |
| `P2` 已验证子集 | world transfer 带出全部点、容量 / 开关同步、Remove、Auto-Drop、dump diff | AGENTS.md §3.6 |
| `P3` 双实例脚本 | `launch-two-instances.ps1`、`harness.ps1`、模组侧 `Dev/` harness | AGENTS.md §3.6 |

全部完成于 2026-12-07；掉落物同步补于 2026-12-08。

## 环境清理（2026-12-07）— `DONE`

- [x] `mods.json` 对 `EXPANSION1_ID` 启用（2026-12-07 校验，测试后已从备份还原）。
- [x] `C:\Games\ONI2` junction 保留，下次直接复用。
- [x] 本轮 `夹层.sav` 已从备份还原（文件数、大小、LastWriteTime 与备份一致）。
- [x] `Documents\Klei\OxygenNotIncluded\_mt_backup_20261207_155202` 已确认无需回滚并删除（2026-12-07；本轮备份仍在 `%TEMP%\mth_now_backup`）。

## 不做（明确排除）

- 两个实例共用同一个模拟 Steam 账号导致的 Steam 大厅不可用：测试统一走 LAN，不处理。
- 上游 `Lookup failed` 日志噪音（`P0`）：不改上游、不在本模组内抑制。
