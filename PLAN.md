# PLAN.md

MoveThisHere 的状态板：现在做什么、还剩什么、哪些明确不做。
状态词：`TODO` / `DOING` / `DONE` / `BLOCKED`。完成一项就更新这里，并把结论写回 `README.md` 或 `MEMORY.md`；这里只放状态和链接，不复制证据。

- 行为与测试清单：[README.md](README.md)（*In-game test plan* 是逐项验收表）
- 操作与证据：[MEMORY.md](MEMORY.md)（§3 脚本化实测、§7 已查清的上游行为）
- 最后更新：2026-12-07

## 现在（Now）

1. `P2`：剩下的条目都要真实画面或真实重连——Auto-Bottle 的泵送行为、Auto-Spill 的装瓶 vs 倾泻外观、复制设置/蓝图、主机保存 + 客户端重连持久化、无 ONI Together 的单机回归。重连可以先脚本化（`quit` 后重新 join），其余走 MEMORY §4 手工兜底并截图。
2. 每完成一项就更新 README 的 *In-game test plan*，并把对应行勾掉。

## 已完成（2026-12-07）

- `P2` 脚本化验收五项（同格堆叠、同格同名、实心格、0.2 s 并发改容量、拖一排含同格重复拖拽）→ 全部双端一致，命令序列与数据见 MEMORY §3.8；README *In-game test plan* 已逐项勾选。
- `P1` 同格叠放拆除会误删幸存者 → ONI Together 的 cell + layer 拆除广播在同格时无法定位；改为主机按 cell + name 广播、客户端过滤该上游包（`Multiplayer/UpstreamDeconstructPatch.cs`）。机制、复现与复测见 MEMORY §7.4。
- `P0` 客户端 `Lookup failed` 刷屏 → 归因 ONI Together，非本模组；基线 + A/B 数据见 MEMORY §7.1。
- `P1` `BuildingConfigPacket` 与本模组容量双路径 → 容量改为本模组唯一写入方；机制与双实例结果见 MEMORY §7.2。
- `P3` 双实例启动与驱动脚本 → `scripts/launch-two-instances.ps1`、`scripts/harness.ps1`、模组侧 `Dev/` harness；首次单/双实例实测结果见 MEMORY §3.6。
- `P2` 已验证子集（脚本驱动，`夹层` 存档，主机 + 1 客户端）：加入客户端时 world transfer 带出全部搬运点且 netId 一致；客户端改容量、开 Auto-Bottle → 主机一致；客户端 Remove → 双端消失；主机开 Auto-Drop 并灌满 → 双端同时消失；两端 `hp dump` 的 `.points` 无差异；日志无 `[MoveThisHere/MP]` 警告。

## P2 补完 README 的联机功能项 — `DOING`

前置：双实例已连接、两端 `hp status` 都是 `session=True`、模拟在跑（只 unpause 主机会被客户端重新暂停，见 MEMORY §4.7）。逐项做完就勾选并把结果写进 README 的 *In-game test plan*。
优先用 `scripts/harness.ps1` + `hp` 命令复现：动作类用命令，结果用两端 `hp dump` diff；只有「面板是否刷新、动画、掉落物出现时机」再人工确认。

- [x] 同格堆叠两个搬运点：各自改容量、拆除其中一个，另一个保持设置且双端仍在；（2026-12-07，MEMORY §3.8；顺带修掉同格拆除误删幸存者，见 §7.4）
- [x] 同格同名：第二个改名成相同的名字应被拒绝；（客户端与主机各试一次）
- [x] 0.2 秒内主机与客户端同时改容量 → 双端收敛到同一个值；（两条结果时间戳相距 47 ms）
- [x] 放置到实心格 → 双端都拒绝（主机与客户端各试一次）；（143856，`SandStone`/`solid=true`）
- [x] 拖一排标记（含同格重复拖拽事件）→ 双端数量与材质一致；（`hp build <cell> drag` 复现同一次拖拽，重复事件被 `TryBuild` 拒绝）
- [ ] Auto-Bottle：液体/气体泵场景，关闭后复制人不送瓶装物；
- [ ] Auto-Spill：拆除时装瓶 vs 直接倾泻两种表现，双端一致；
- [ ] 复制设置 / 蓝图应用后的筛选与开关，双端一致；
- [ ] 主机保存 → 客户端重连（或重新加入）后，搬运点的名称、容量、开关、存量都在；
- [ ] 客户端退出再重连，期间主机新增的搬运点能在重连后出现。

**验收**：README 测试计划中所有非「多机」条目都有明确结论。

## 环境清理 — `TODO`

- [x] `mods.json` 对 `EXPANSION1_ID` 启用（2026-12-07 校验，测试后已从备份还原）。
- [x] `C:\Games\ONI2` junction 保留，下次直接复用。
- [x] 本轮 `夹层.sav` 已从备份还原（文件数、大小、LastWriteTime 与备份一致）。
- [ ] `Documents\Klei\OxygenNotIncluded\_mt_backup_20261207_155202` 仍存在；确认无需回滚后删除（本轮已有更新的备份）。

## 不做（明确排除）

- 掉落物在客户端的延迟/丢失：属于 ONI Together 的生成同步时序，按 README 已知限制 #1 记录，不在本模组内修。
- 两个实例共用同一个模拟 Steam 账号导致的 Steam 大厅不可用：测试统一走 LAN，不处理。
- 上游 `Lookup failed` 日志噪音（`P0`）：不改上游、不在本模组内抑制。
