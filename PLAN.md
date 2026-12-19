# PLAN.md

MoveThisHere 的状态板：现在做什么、还剩什么、哪些明确不做。
状态词：`TODO` / `DOING` / `DONE` / `BLOCKED`。完成一项就更新这里，结论写回 `README.md` 或 `MEMORY.md`；这里只放状态和链接，不复制证据。

- 行为与测试清单：[README.md](README.md)（*In-game test plan* 是逐项验收表）
- 操作与证据：[MEMORY.md](MEMORY.md)（§3 脚本化实测、§7 已查清的上游行为）
- 最后更新：2026-12-19
- 证据该写哪：AGENTS.md *Where evidence goes*

## 现在（Now）

### 串行重构

1. `DONE` 按类型拆分 `HaulingPoint.cs`，将 `DeconstructableHaulingPoint` 和 `FilteredStorageHaulingPoint` 移入各自的同名文件。
2. `DONE` 隔离建造收发补丁，模拟回归覆盖拖动去重、普通建造与替换、搬运点同格堆叠和非目标消息放行（README *Placement*）。
3. `DONE` 联机新点统一编号，保留存档原名。设置、存量、改名和拆除按 `cell + name` 精确匹配，隔离上游改名包（README *Names*）。
4. `DONE` 按格和名称独立同步物资筛选，主机确认整组标签，加入和重连补拉。协议升级至 2.3.0（README *Material filters*）。
5. `DONE` 容量和三个开关按字段合并，复制设置提交整组，主机广播生效值。协议升级至 2.4.0（README *Settings*）。
6. `DONE` 按存档实例和格子登记搬运点，读档时提前登记，按格查询和编号，补拉遍历登记快照。模拟回归覆盖重建、重载、三端隔离和规模检查（README *Names*、*Material filters*）。
7. `TODO` 运行双实例回归，核实 README 测试清单和 MEMORY 实测记录。复测中英文同格叠放、改名与重建、旧档重连、普通建筑改名和单机本地化。用 `hp filter` 验证同格筛选、存档重连、普通储物箱及单机行为。复测并发改设置、防抖期间交错编辑、界面刷新和复制设置，另用第二客户端核对广播（README *Stage 7*）。
   用 `hp list`、`hp dump` 独立对照读档后开联机、同格重建和切换存档时的索引行为（README *Stage 7, marker index*）。

### 建造补丁现状

`TODO` 阶段 7 双实例复测建造补丁安装、普通建筑拖动去重和换材替换、搬运点重复拖动与同格叠放、占用格与固体格、Vacuum 及单机行为。见 README *In-game test plan* 和[上游 PR #309](https://github.com/Lyraedan/Oxygen_Not_Included_Together/pull/309)。

## P2 验收项 — `DONE`

前置：双实例已连接、两端 `hp status` 都是 `session=True`、模拟在跑（只 unpause 主机会被客户端重新暂停，见 MEMORY §4.7）。逐项做完就勾选并把结果写进 README 的 *In-game test plan*；写法和证据落点见 AGENTS.md。

- [x] Auto-Bottle：液体 / 气体泵场景，关闭后复制人不送瓶装物；（过滤器层面验证：`hp tags` 从 `<none>` 变为 `LiquidSource,GasSource`；复制人实际投递未观察）
- [x] Auto-Spill：拆除时装瓶 vs 直接倾泻两种表现，双端一致；（spill=0 掉出 `Water/100` item，spill=1 铺成水，双端一致）
- [x] 复制设置 / 蓝图应用后的筛选与开关，双端一致；（复制设置同步；蓝图按已知限制 3 不同步，本机未装 Blueprints）
- [x] 主机保存 → 客户端重连（或重新加入）后，搬运点的名称、容量、开关、存量都在；（`Persist` 全字段保留）
- [x] 客户端退出再重连，期间主机新增的搬运点能在重连后出现；（`Added`/`P2Test` 出现在重连客户端）

**验收**：README 测试计划中所有非「多机」条目都有明确结论。

## 已完成

| 项 | 结果 | 证据 |
|---|---|---|
| `P0` `Lookup failed` 刷屏 | 归因 ONI Together，非本模组；不改上游、不抑制 | MEMORY §7.1 |
| `P1` 容量双路径 | 容量改为本模组唯一写入方，上游滑块包对搬运点抑制 | MEMORY §7.2 |
| `P1` 同格拆除误删幸存者 | 客户端过滤上游 cell + layer 广播，主机按 cell + name 补发 | MEMORY §7.4 |
| `P1` 存量不同步 | 新增 host 权威 `HaulingPointStoragePacket`：存储变化广播、请求应答、加入补拉；客机本地存储被主机快照覆盖；`mod_info.yaml` → 2.1.0 | MEMORY §3.9、§7.3 |
| `P1` 掉落物 NetId / 旧格幽灵 | 存储包带物品 NetId，客机按 NetId 接管旧对象；拆除包带主机掉落后的该格快照，客机按 NetId 接管或重建；`mod_info.yaml` → 2.2.0 | MEMORY §3.12、§3.13 |
| `P2` 剩余验收五项 | 重连持久化与期间新增点、Auto-Spill 装瓶 vs 倾泻、Auto-Bottle 过滤器、复制设置同步；harness 新增 `tags`/`copy`/prefab `fill` | MEMORY §3.10 |
| `P2` 单机回归（无 ONI Together） | 禁用后 `role=Solo`，build/设置/填充/复制/拆除全可用，日志 0 条 `[MoveThisHere/MP]` | MEMORY §3.11 |
| `P2` 脚本化验收五项 | 同格堆叠、同名拒绝、实心格、0.2 s 并发改容量、拖一排（含同格重复拖拽），双端一致 | MEMORY §3.8 |
| `P2` 已验证子集 | world transfer 带出全部点、容量 / 开关同步、Remove、Auto-Drop、dump diff | MEMORY §3.6 |
| `P3` 双实例脚本 | `launch-two-instances.ps1`、`harness.ps1`、模组侧 `Dev/` harness | MEMORY §3.6 |

全部完成于 2026-12-07；掉落物同步补于 2026-12-08。

## 环境清理 — `DONE`

- [x] `mods.json` 对 `EXPANSION1_ID` 启用（2026-12-07 校验，测试后已从备份还原）。
- [x] `C:\Games\ONI2` junction 保留，下次直接复用。
- [x] 本轮 `夹层.sav` 已从备份还原（文件数、大小、LastWriteTime 与备份一致）。
- [x] `Documents\Klei\OxygenNotIncluded\_mt_backup_20261207_155202` 已确认无需回滚并删除（2026-12-07；本轮备份仍在 `%TEMP%\mth_now_backup`）。

## 不做（明确排除）

- 两个实例共用同一个模拟 Steam 账号导致的 Steam 大厅不可用：测试统一走 LAN，不处理。
- 上游 `Lookup failed` 日志噪音（`P0`）：不改上游、不在本模组内抑制。
