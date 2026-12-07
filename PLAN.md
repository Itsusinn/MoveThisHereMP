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

## P0 定位客户端 `Lookup failed` 刷屏 — `DONE`

**现象**：搬运点自毁后，客户端持续输出

```
[WARNING] [ONI_Together] [Registry] Lookup failed (#N): NetId ... not found. Count: 710
```

**证据**（本轮）：15 秒内从 223 条涨到 237 条，约 1 条/秒；集中在 5 个 netId 上反复查询（`-1631548610` 77 次、`1158825635` 62 次、`288401429` 44 次、`1156174501` 34 次，另有少量 `0`）。注册表 Count 已从 712 降到 710，说明对象确实被移除了，但仍有同步源在按旧 netId 轮询。

**结论（2026-12-07，双实例日志 + ONI Together v0.8.1_1 源码）**：不是本模组的 despawn 路径造成的。这些日志是 ONI Together 自己按同步周期查询对端不存在的 netId 产生的，属上游日志噪音。

1. **刷屏的 netId 不是搬运点。** 搬运点的 NetId 是确定值
   `cell ^ Tag("HaulingPoint") ^ ObjectLayer(44)`
   （`NetIdHelper.GetDeterministicBuildingId`；`Hash.SDBMLower` 已按 `char.ToLowerInvariant` 用实际游戏 DLL 的 IL 复算）：
   cell 145751 → `992887045`，cell 145755 → `992887049`。
   两份日志里 `992887045` 一次都没出现；`992887049` 只在主机 11:57:58.626 出现一次——正是收到客户端 `BuildPacket` 后、主机新建筑尚未注册的瞬间。刷屏的 4 个 id 按同一公式反推不出任何合法格子。
2. **删除不会留下悬空 netId。** `DeleteObject()`（`Assembly-CSharp-firstpass` 的 `TracesExtesions`）走
   `UnityEngine.Object.Destroy → KMonoBehaviour.OnDestroy → OnCleanUp`，于是
   `NetworkIdentity.OnCleanUp` 调用 `NetworkIdentityRegistry.Unregister`；注册表 Count 也确实从 712→711→710 干净下降。更关键的是 `TryGet` 只在字典里没有该 id 时打印 `not found`，命中一个已销毁对象是静默删除、不打印。
3. **ONI Together 自己也是直接删。** 客户端拆除广播 `DeconstructCompletePacket.OnDispatched` 对目标同样调用 `go.DeleteObject()`；日志 12:10:42.824 的 `Removing destroyed building at cell 145751 ... on client` 就是它的路径。主机侧 `BuildingComplete.OnCleanUp` 的 prefix 还会自动广播这条拆除包——搬运点的删除即使不经过本模组，也已由 ONI Together 的通用建筑销毁同步覆盖。
4. **时间线对不上。** 本轮持续刷屏的第一条是客户端 12:10:27.658，而本会话第一次搬运点拆除是 12:10:42.824（客户端日志的 `DeconstructCompletePacket`，cell 145751）——刷屏比第一次拆除早 15 秒；更早的 #1~#3 在 11:56:54（重连完成后 2 秒），比第一个搬运点放置（11:57:33）还早约 40 秒。持续最久的 `1158825635` 从重连那一刻就在失败。
5. **与动画同步的活动量同起同落。** 主机 `[AnimSync] sends(activity)` 在 12:10:16 的窗口仍是 0，12:10:47 的窗口变成 47/30s，此后 60~72/30s；客户端刷屏也从 12:10:27 开始加密，同一秒还有 4 条生物（LightBugBaby）的 `BuildingConfigPacket`。`AnimSyncPacket` / `PlayAnimPacket` 对每个 id 都调用 `TryGet`，对端没有该 id 就打印一条——这是实体 NetId 在两端不一致（生物 / 新生成实体）的典型表现。

**基线对照（2026-12-07）**：在 `mods.json` 里只禁用 MoveThisHere（ONI Together 保持启用），同一存档、同一双实例 LAN 流程跑 3 分钟：

- 观赛窗口 `12:46:40–12:49:40`：**173 条日志 / 1203 次查询**（#2766→#3969，约 6.7 次/秒），10 个不同 netId；
- 热门 id 与开模组时完全重合：`1308819786` 74 次、`1158825635` 53 次、`-1631548610` 29 次、`1156174501` 10 次、`288401429` 2 次；整个基线会话共 16 个不同 netId，与开模组会话的交集为 `1156174501`、`1158825635`、`1308819786`、`-1631548610`、`288401429`、`301481648`；
- 开模组会话同等长度的运行窗口 `12:09:12–12:12:12` 为 97 条日志 / 627 次查询（#9→#636），热门 id 同样是 `-1631548610`、`1158825635`、`1156174501`。

**结论**：关掉本模组后刷屏照旧、量级相当甚至更多，P0 明确归因 ONI Together，不是本模组的 despawn 路径。测试后 `mods.json` 与 `夹层` 存档目录已从备份还原。

**测试存档 A/B（2026-12-07，`测试` 存档，同一存档分别开/关本模组，各 3 分钟运行窗口）**：

- 开 MoveThisHere（`13:07:50–13:10:50`，主机 `sends(activity)=10~15/30s`，确认在跑）：客户端 3 条日志 / 9 次查询；主机 35 条 / 132 次，热门 id `-949766068`（28 次）。
- 关 MoveThisHere（`13:16:00–13:19:00`，主机 `sends(activity)=6~19/30s`）：客户端 4 条 / 10 次；主机 7 条 / 10 次，热门 id `1214594328`（6 次）。
- 该存档二进制中不含 `HaulingPoint`，两轮都没有搬运点；两轮所有刷屏 id 用 `id ^ Tag("HaulingPoint") ^ 44` 反推都落到非法格子，不是搬运点。
- 客户端两轮几乎一致（9 vs 10 次）；主机多出的 `-949766068` 不是搬运点，属于同类的实体同步缺口（生物/实体 NetId 两端不一致），与本模组的 despawn 路径无关。

测试后 `mods.json` 与 `测试` 存档目录已从备份还原（2026-12-07 20:54:40 版本）。

**附带记录**：客户端 11 条 `queued pending removal`（`StoreItemPacket` / `GroundItemPickedUpPacket`）与掉落物在客户端未生成有关，是 README 已知限制 #1 的既有问题；前者是一次性入队，和这里按同步周期反复查询不是同一条链路。

---

## P1 核查双重配置同步 — `DONE`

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

**结论（2026-12-07，`ONI_Together.dll` IL + 双实例日志 + 单元测试）**：

1. **通用路径确实覆盖搬运点的容量。** `SingleSliderSideScreen_SetTarget_Patch.Postfix` 给侧屏每个滑块的 `onReleaseHandle` / `numberInput.onEndEdit` 挂了钩子；松手或回车时走 `Send` → `SideScreenSyncHelper.SyncSliderChange`，发出 `BuildingConfigPacket`（`ConfigHash = "Slider"`、`ConfigType = SliderIndex`）；对端 `BuildingConfigHandlerRegistry` → `SliderControlHandler.TryApplyConfig` → `ISingleSliderControl.SetSliderValue`。搬运点实现 `ISingleSliderControl`，所以被这条路径命中。
2. **只覆盖容量，不覆盖三个开关和筛选器。**
   - 三个用户菜单开关没有任何 handler：`MiscBuildingHandler` 的 `BottleEmptierAllowManualPump` 只作用于 `BottleEmptier` 组件，`HaulingPoint` 不是 `BottleEmptier`。
   - 筛选器由 ONI Together 的 `TreeFilterable.AddTagToFilter/RemoveTagFromFilter` → `StorageFilterAdd/Remove` → `StorageFilterHandler` 同步；本模组从不写筛选器标签，因此那是唯一路径，不构成重复。
3. **重复应用存在：同值重复不改变结果，但上游钩子有真实副作用。** 两条路径携带同一个容量值，本模组 `ApplyNetworkState` 对相同值提前返回，所以值本身收敛；问题在次数与污染：
   - 上游每次 `SetTarget` 都 `remove+add` 一个新的闭包委托，`UnityEvent.Remove` 比较闭包对象，旧 handler 永远删不掉 → 一次松手按累积数发 1..N 个包。日志实测：客户端 12:01:23 收到 2 条、12:01:33 收到 20 条，全部是同一个 `MarkerA`。
   - 旧 handler 捕获旧 target：target 被删除（Auto-Drop 自毁、拆除）后，下一次任意滑块松手就会打印 `Target is null on SliderPatch->ShouldRoundValue defaulting to false`——单机那 27 条就是同一机制（原日志已被覆盖，无法逐条复核），与本模组无关；target 还活着但滑块已被复用给别的建筑时，会把当前滑块值写给旧目标，属于真实的值污染。
   - 每条收到的包还会 `RefreshSideScreenIfOpen`（`Select(null)` + `Select(target)`），继续为下一次 `SetTarget` 累加钩子。
4. **处理：容量以本模组为唯一写入方。** `Multiplayer/HaulingPointSliderPatch.cs` 在 `OnAllModsLoaded` 里按名字给 `SingleSliderSideScreen_SetTarget_Patch.Send` 加 prefix，target 有 `HaulingPoint` 时返回 false（其它建筑保持上游行为）；`HaulingPointNet.ApplyState` 在应用远端状态后对已选中的搬运点重新 Select 一次，保证打开的侧屏照旧刷新。

**验收**：README 的 *Sync coverage* 表已逐字段写清归属；新增单元测试 `Generic slider sync is suppressed for hauling points only`；`build.cmd -Configuration Release -Test` 通过。

**双实例实测（2026-12-07，LAN 127.0.0.1:8080，`测试` 存档）**：

- 两端各打开同一个 `搬运点 #1` 的侧屏（初始 425 千克、存储 425/425）。
- 主机拖滑块 → 主机 9480.1 千克；客户端侧屏未重开即显示 `9480` / `库存容量: 9.5吨`，滑块位置同步。
- 客户端拖滑块 → 客户端 3936.1 千克；主机侧屏未重开即显示 `3936` / `库存容量: 3936千克`，两端一致。
- 两次滑块操作期间两端都没有出现搬运点的 `BuildingConfigPacket`（主机 `Handled by registry` 计数为 0，客户端最后一条搬运点记录停留在测试前的筛选器操作）；客户端切换一次筛选器仍产生 1 条 `Handled by registry for 搬运点 #1`，说明只抑制了滑块、筛选器同步未受影响。
- 主机日志在滑块松手时出现 `Target is null on SliderPatch->ShouldRoundValue`（13:52:12），是上游旧钩子的日志；对应包已被我们的 prefix 拦下，客户端没有收到。
- 无 `[MoveThisHere/MP] side screen refresh failed` 警告。

---

## P2 补完 README 的联机功能项 — `TODO`

前置：双实例已连接、**主机未暂停**（空格恢复）、复制人处于工作时间。逐项做完就勾选并把结果写进 README 的 *In-game test plan*。

本轮已加入脚本化驱动（`scripts/harness.ps1`、`hp` 命令），下列条目先尝试用命令 + 两端 `hp dump` diff 复现；只有「面板是否刷新、动画、掉落物出现时机」这类必须看画面的项再人工确认。

**本轮脚本实测（2026-12-07，`夹层` 存档，主机+1 客户端）**：

- 已验证：加入客户端后 world transfer 带出全部 5 个搬运点且 netId 一致；客户端改容量、开 Auto-Bottle → 主机一致；客户端 Remove → 双端消失；主机开 Auto-Drop 并灌满 → 双端同时消失；两端 `hp dump` 的 `.points` 无差异；日志无 `[MoveThisHere/MP]` 警告。
- 未覆盖（仍需手测或下次脚本）：同格堆叠、同格同名拒绝、0.2 s 内双端同时改容量、拖一排、实心格拒绝、Auto-Spill 装瓶/倾泻、复制设置/蓝图、断线重连后的持久化。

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

## P3 把双实例启动方式固化进仓库 — `DONE`

现在配方只写在 `AGENTS.md` 和临时目录的脚本里（`%TEMP%\launch_oni_pair.ps1`，可能被清理）。

- [x] `scripts/launch-two-instances.ps1`（参数化游戏路径、测试目录、存档、端口、丢包、KLEI_ROOT、junction）；
- [x] `scripts/harness.ps1` 发命令 / 等结果 / 看尾部；
- [x] README 的 *Scripted in-game testing* 一节指向两者并列出 `hp` 命令表；
- [x] 脚本不写入任何存档或模组目录，只启动进程。

**验收**：新机器按 README 一条命令能起两个实例并进入 LAN 大厅。**待实测**：脚本第一次真跑（本机执行策略会拦仓库内的未签名脚本，需 `powershell -ExecutionPolicy Bypass -File`）。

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
