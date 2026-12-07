# PLAN.md

MoveThisHere 的状态板：现在做什么、还剩什么、哪些明确不做。
状态词：`TODO` / `DOING` / `DONE` / `BLOCKED`。完成一项就更新这里，结论写回 `README.md` 或 `MEMORY.md`；这里只放状态和链接，不复制证据。

- 行为与测试清单：[README.md](README.md)（*In-game test plan* 是逐项验收表）
- 操作与证据：[MEMORY.md](MEMORY.md)（§3 脚本化实测、§7 已查清的上游行为）
- 最后更新：2026-12-07
- 证据该写哪：AGENTS.md *Where evidence goes*

## 现在（Now）

1. `P2` 剩余 5 项里先做能脚本化的：**重连持久化**——客户端 `quit` 后重新 join、主机重载存档，核对名称 / 容量 / 开关 / 存量（MEMORY §3.1.1 的重跑流程可直接复用）。
2. 其余需要画面或新 harness 能力：Auto-Bottle 泵送行为；Auto-Spill 装瓶 vs 倾泻（可用世界 `dump` 判「地面元素质量 vs 瓶装物」，不必只靠肉眼）；复制设置 / 蓝图（上游 `copysettings` 只找 Building 层，搬运点在 `MovePlacer`，要先给 harness 加能选中该层的命令）。
3. 每完成一项就更新 README 的 *In-game test plan*，把对应行勾掉。

## P2 剩余验收项 — `DOING`

前置：双实例已连接、两端 `hp status` 都是 `session=True`、模拟在跑（只 unpause 主机会被客户端重新暂停，见 MEMORY §4.7）。逐项做完就勾选并把结果写进 README 的 *In-game test plan*；写法和证据落点见 AGENTS.md。

- [ ] Auto-Bottle：液体 / 气体泵场景，关闭后复制人不送瓶装物；
- [ ] Auto-Spill：拆除时装瓶 vs 直接倾泻两种表现，双端一致；
- [ ] 复制设置 / 蓝图应用后的筛选与开关，双端一致；
- [ ] 主机保存 → 客户端重连（或重新加入）后，搬运点的名称、容量、开关、存量都在；
- [ ] 客户端退出再重连，期间主机新增的搬运点能在重连后出现。

**验收**：README 测试计划中所有非「多机」条目都有明确结论。

## 已完成

| 项 | 结果 | 证据 |
|---|---|---|
| `P0` `Lookup failed` 刷屏 | 归因 ONI Together，非本模组；不改上游、不抑制 | MEMORY §7.1 |
| `P1` 容量双路径 | 容量改为本模组唯一写入方，上游滑块包对搬运点抑制 | MEMORY §7.2 |
| `P1` 同格拆除误删幸存者 | 客户端过滤上游 cell + layer 广播，主机按 cell + name 补发 | MEMORY §7.4 |
| `P1` 存量不同步 | 新增 host 权威 `HaulingPointStoragePacket`：存储变化广播、请求应答、加入补拉；客机本地存储被主机快照覆盖；`mod_info.yaml` → 2.1.0 | MEMORY §3.9、§7.3 |
| `P2` 脚本化验收五项 | 同格堆叠、同名拒绝、实心格、0.2 s 并发改容量、拖一排（含同格重复拖拽），双端一致 | MEMORY §3.8 |
| `P2` 已验证子集 | world transfer 带出全部点、容量 / 开关同步、Remove、Auto-Drop、dump diff | MEMORY §3.6 |
| `P3` 双实例脚本 | `launch-two-instances.ps1`、`harness.ps1`、模组侧 `Dev/` harness | MEMORY §3.6 |

全部完成于 2026-12-07。

## 环境清理 — `TODO`

- [x] `mods.json` 对 `EXPANSION1_ID` 启用（2026-12-07 校验，测试后已从备份还原）。
- [x] `C:\Games\ONI2` junction 保留，下次直接复用。
- [x] 本轮 `夹层.sav` 已从备份还原（文件数、大小、LastWriteTime 与备份一致）。
- [ ] `Documents\Klei\OxygenNotIncluded\_mt_backup_20261207_155202` 仍存在；确认无需回滚后删除（本轮已有更新的备份）。

## 不做（明确排除）

- 掉落物在客户端的延迟 / 丢失：属于 ONI Together 的生成同步时序，按 README 已知限制 #1 记录，不在本模组内修。
- 两个实例共用同一个模拟 Steam 账号导致的 Steam 大厅不可用：测试统一走 LAN，不处理。
- 上游 `Lookup failed` 日志噪音（`P0`）：不改上游、不在本模组内抑制。
