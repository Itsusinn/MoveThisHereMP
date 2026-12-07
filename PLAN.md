# PLAN.md

MoveThisHere 在「单机双实例 LAN 联机」实测之后，还需要做的工作与验证清单。
状态词：`TODO` / `DOING` / `DONE` / `BLOCKED`。改完一项就更新这里的状态，并把结论同步到 `README.md`。

## 背景：本轮已经确认的事实

联机环境：同一台机器两个实例（主机走正常安装路径，客户端走 `C:\Games\ONI2` junction），LAN `127.0.0.1:8080`。
启动方法、日志路径和注意事项见 `AGENTS.md` 的 *In-game testing* 一节。

已实测通过：

- 主机放置搬运点 → 客户端看到成品标记；
- 客户端放置 → 主机收到 `BuildPacket` 并生成；
- 客户端改容量 1234 → 主机侧显示 `0/1234千克`；
- 主机改容量 5 + 全部标准 → 客户端面板显示 `库存容量: 5千克`；
- 客户端点拆除 → 主机侧标记消失；
- 主机改名 `MarkerA` → 客户端 tooltip 显示 `MARKERA`；
- 主机 Auto-Drop 装满自毁 → 双端标记消失。

本轮未验证：见 P2 清单。

---

## P0 定位客户端 `Lookup failed` 刷屏 — `TODO`

**现象**：搬运点自毁后，客户端持续输出

```
[WARNING] [ONI_Together] [Registry] Lookup failed (#N): NetId ... not found. Count: 710
```

**证据**（本轮）：15 秒内从 223 条涨到 237 条，约 1 条/秒；集中在 5 个 netId 上反复查询（`-1631548610` 77 次、`1158825635` 62 次、`288401429` 44 次、`1156174501` 34 次，另有少量 `0`）。注册表 Count 已从 712 降到 710，说明对象确实被移除了，但仍有同步源在按旧 netId 轮询。

**目标**：回答一个问题——这串日志是不是本模组的 despawn 路径造成的？

**做法**：

1. 关闭 MoveThisHere（`mods.json` 或模组菜单），重启双实例，同存档开一局 LAN，观察 3 分钟，统计 `Lookup failed` 条数与 netId 分布。
2. 基线也刷 → 归因 ONI Together，写入 README「已知限制」并考虑上游 issue。
3. 只有开模组才刷 → 检查
   `MoveThisHere/Multiplayer/HaulingPointNet.ApplyDespawn` 与
   `DeconstructableHaulingPoint.RemoteDelete()`：
   客户端直接 `gameObject.DeleteObject()`，绕过了 ONI Together 的销毁同步，可能在它的注册表里留下悬空 netId。评估在删除后清理注册表（API 若支持）或改走它的销毁通道。
4. 顺手记录：`[GroundItemPickedUpPacket] Pickupable NetId ... not yet registered; queued pending removal` 与掉落在客户端的时序关系。

**验收**：能明确回答「是否由本模组引起」，并给出修复方案或上游结论；结论写进 README。

---

## P1 核查双重配置同步 — `TODO`

**现象**：客户端日志里出现

```
[ONI_Together] [BuildingConfigHandlerRegistry] Initialized with 19 handlers, 85 hash mappings
[ONI_Together] [BuildingConfigPacket] Handled by registry for 搬运点 #1 / MarkerA
```

说明 ONI Together 的通用建筑配置同步也在处理搬运点，而本模组另有 `HaulingPointStatePacket` 在同步同一批设置。

**目标**：确定字段归属，排除“两个同步路径互相覆盖/重复应用”。

**做法**：

1. 用 `_tools/probe` 反查 `ONI_Together.dll` 的 `BuildingConfigHandlerRegistry` / 相关 handler，确认它同步了搬运点的哪些字段（容量？筛选？开关？）。
2. 双实例上只改一个设置，观察两端日志与应用顺序；确认是否出现同一值被应用两次、或客户端回写被主机覆盖。
3. 复查本轮单机时出现的 27 条 `Target is null on SliderPatch->ShouldRoundValue defaulting to false`（每次打开/改容量面板 5–6 条，另一次会话未复现），判断是否与这条通用路径有关。
4. 若确认重复：在本模组侧去掉与 ONI Together 重叠的字段同步，或明确“以本模组为准”并抑制回声。

**验收**：README 的 *Sync coverage* 表能准确写清每个字段由谁同步；若存在冲突，代码或文档二选一给出结论。

---

## P2 补完 README 的联机功能项 — `TODO`

前置：双实例已连接、**主机未暂停**（空格恢复）、复制人处于工作时间。逐项做完就勾选并把结果写进 README 的 *In-game test plan*。

- [ ] 同格堆叠两个搬运点：各自改容量、拆除其中一个，另一个保持设置且双端仍在；
- [ ] 同格同名：第二个改名成相同的名字应被拒绝；
- [ ] 0.2 秒内主机与客户端同时改容量 → 双端收敛到同一个值；
- [ ] 放置到实心格 → 双端都拒绝（主机与客户端各试一次）；
- [ ] 拖一排标记（含同格重复拖拽事件）→ 双端数量与材质一致；
- [ ] Auto-Bottle：液体/气体泵场景，关闭后复制人不送瓶装物；
- [ ] Auto-Spill：拆除时装瓶 vs 直接倾泻两种表现，双端一致；
- [ ] 复制设置 / 蓝图应用后的筛选与开关，双端一致；
- [ ] 主机保存 → 客户端重连（或重新加入）后，搬运点的名称、容量、开关、存量都在；
- [ ] 客户端退出再重连，期间主机新增的搬运点能在重连后出现。

**验收**：README 测试计划中所有非「多机」条目都有明确结论。

---

## P3 把双实例启动方式固化进仓库 — `TODO`

现在配方只写在 `AGENTS.md` 和临时目录的脚本里（`%TEMP%\launch_oni_pair.ps1`，可能被清理）。

- [ ] 把脚本整理成 `scripts/launch-two-instances.ps1`（参数化游戏路径、日志目录、是否重建 junction）；
- [ ] README 增加一小节“本机联机测试”指向该脚本；
- [ ] 脚本不写入任何存档或模组目录，只启动进程。

**验收**：新机器按 README 一条命令能起两个实例并进入 LAN 大厅。

---

## 收尾与环境清理 — `TODO`

- [ ] 确认 `mods.json` 中 MoveThisHere 的启用状态符合预期（本轮为「对 EXPANSION1_ID 启用」）；
- [ ] 处置备份目录 `Documents\Klei\OxygenNotIncluded\_mt_backup_20261207_155202`（确认无需回滚后删除）；
- [ ] 决定是否保留 `C:\Games\ONI2` junction（保留则下次可直接复用）；
- [ ] 确认测试期间没有把改动写进用户存档（本轮 `夹层.sav` 未被覆盖，临时自动存档已删除）。

---

## 不做（明确排除）

- 掉落物在客户端的延迟/丢失：属于 ONI Together 的生成同步时序，按 README 已知限制 #1 记录，不在本模组内修。
- 两个实例共用同一个模拟 Steam 账号导致的 Steam 大厅不可用：测试统一走 LAN，不处理。
