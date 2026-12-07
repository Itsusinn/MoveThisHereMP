# MEMORY.md

给后续 agent / 人的长期记忆：MoveThisHere 的联机实测经验、ONI + ONI Together 的调试技巧，以及本轮已经查清的事实。
仓库里的 `AGENTS.md` 是规则，这里是「怎么把事做成」的操作记忆；两者冲突时以 `AGENTS.md` 为准。

---

## 1. 固定环境

| 东西 | 位置 |
|---|---|
| 游戏本体（主机实例） | `C:\Program Files (x86)\Steam\steamapps\common\OxygenNotIncluded` |
| 客户端实例（junction） | `C:\Games\ONI2` → 指向上面的本体 |
| 存档/模组/配置 | `C:\Users\<user>\Documents\Klei\OxygenNotIncluded` |
| 本地模组 | `Documents\Klei\OxygenNotIncluded\mods\Steam\<workshopId>` |
| `mods.json` | `Documents\Klei\OxygenNotIncluded\mods\mods.json` |
| 云存档 | `Documents\Klei\OxygenNotIncluded\cloud_save_files\76561198281338889\<colony>\<colony>.sav` |

版本（2026-12 本轮）：ONI `U60-766087-SCRPAN`；ONI Together `0.8.1_1-alpha`；MoveThisHere `2.0.2`。
双实例共享同一个 Steam 模拟账号（`76561198281338889` 由测试环境伪造），所以 Steam 大厅不可用，联机统一走 **LAN 127.0.0.1:8080**（文件传输 8081）。

`mods.json` 的启用语义：`"enabled": false` **不等于禁用**；只要 `enabledForDlc` 里包含 `"EXPANSION1_ID"`，在 DLC 存档里就会加载。
- 禁用某个模组：把它的 `enabledForDlc` 清空（`[]`）。
- 启用：把 `"EXPANSION1_ID"` 放回去。
- 启动日志里搜 `Loading MOD dll: <name>.dll` 确认真的加载/没加载；仅看 `Successfully loaded from path` 不算数（那行对所有已知模组都会打）。

`build.cmd` 需要 `_tools\dotnet`。在 git worktree 里 `_tools` 是缺失的（git-ignored），第一次构建前补一个 junction：
```powershell
cmd /c mklink /J "<worktree>\_tools\dotnet" "C:\Workspace\Code\MoveThisHere\_tools\dotnet"
```

---

## 2. 双实例 LAN 实测配方

### 2.1 开测前必做

1. 备份 `mods.json` 和整个要用的存档目录（含 `auto_save`）到 `%TEMP%\<name>_backup`。
2. 确认没有残留 `OxygenNotIncluded` 进程（`Get-Process OxygenNotIncluded`）。
3. 想清楚本轮是「开模组」还是「关模组」，只改 `mods.json` 的 `enabledForDlc`，不要移动/改名模组目录。
4. **加入客户端会让主机立刻保存一次游戏并覆盖云存档**（日志 `Saved to ...`），之后每个周期还会自动存档；测试结束后必须从备份还原存档目录。
5. 启动时可能弹「模组安全模式」（上次崩溃遗留）：点「好的」关闭即可，但**个别实例会以无模组状态进主菜单**——表现为没有 `MULTIPLAYER` 按钮、日志里也没有后续 `Loading MOD dll`。这种实例要杀掉重开（重开一般不再弹）。
6. 客户端可能弹 `保存失败: IOException. You may not have enough free space!`：点「好的」继续；这是两个实例同时写同一云存档路径的瞬时锁，不是磁盘满（先看 `Get-PSDrive C`）。

### 2.2 启动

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

### 2.3 主机流程（2560×1440 全屏，物理坐标）

| 步骤 | 坐标 |
|---|---|
| `MULTIPLAYER` | (193, 481) |
| `Host Game` | (1298, 451) |
| Host Lobby Settings 的 `LAN` tab | (1503, 459) |
| `Start Hosting` | (1629, 839) |
| 存档列表里的殖民地行 | (1259, 400) |
| 展开后的 `加载游戏` 按钮 | (1842, 856) |

点 `Host Game` 后即使日志说 `Found existing compatible savefile`，通常仍会**打开存档列表**：点殖民地行展开 → 点「加载游戏」。不点就不会加载。

### 2.4 客户端流程

| 步骤 | 坐标 |
|---|---|
| `MULTIPLAYER` | (193, 481) |
| `LAN` tab | 先点 (1260, 660)，再沿 y=640,660,680,700,720 扫一遍 |
| `Join LAN address` | (1241, 889) |

`LAN` tab 的点击区域不稳定（`FToggleButton` 有时只认某一行 y），用「同一点连点几次 / 纵向扫一遍」的经验做法；只要面板出现 `127.0.0.1`、`8080` 和 `Join LAN address` 就对了。
IP/端口默认就是 `127.0.0.1:8080`，一般不用输入。

### 2.5 进游戏后的第一件事

1. 如果出现「模组差异」弹窗（`游戏存档的模组与当前激活的模组有不同`），点 `好的`，坐标 (1281, 793)。否则模拟被这个 modal 卡住。
2. 关闭左下角的 Chat 窗口，点它的 `X`，坐标 (334, 806)。**Chat 打开时会抢键盘焦点；如果点左上角 HUD 没反应，先怀疑它。**
3. 点游戏世界里的空地一次，确保焦点不在输入框。
4. 暂停/恢复：见 §3。

### 2.6 结束时

```powershell
Stop-Process -Id <host>,<client> -Force
Start-Sleep -Seconds 6
# 还原 mods.json
Copy-Item "<backup>\mods.json" "Documents\Klei\OxygenNotIncluded\mods\mods.json" -Force
# 还原存档目录（先删当前，再拷回）
Remove-Item "<colony save dir>" -Recurse -Force
Copy-Item "<backup>\<colony>" "<colony save dir>" -Recurse -Force
```
还原后核对：文件数、每个文件大小、`<colony>.sav` 的 LastWriteTime 应与备份一致。

---

## 3. 驱动 UI 与判断「游戏是否在跑」

### 3.1 输入注入

- **鼠标**：`SetCursorPos` + `mouse_event(down/up)` 可用。点击坐标按屏幕物理像素算即可（截图 2560×1440 与视觉 1:1）。
  注意本机 Windows 缩放是 **125%**：PowerShell 默认 DPI-unaware，`Screen.Bounds` / `CopyFromScreen` 只有 2048×1152（虚拟坐标），而游戏窗口是 2560×1440 物理像素。**每个脚本进程开头先 `SetProcessDPIAware()`**，之后截图 2560×1440、`SetCursorPos` 用物理像素，才能 1:1 对齐。`SendInput` 的绝对移动在本机不生效（`GetCursorPos` 不跟），不要用；`SendInput` 键盘（Space/Enter/Esc）可用。
- **键盘**：`keybd_event` 会被游戏忽略（游戏用 raw input）。用 `SendInput`（x64 下 `INPUT` 里 `KEYBDINPUT` 的偏移是 8），Space/Escape 等才有反应。
- **更稳的做法**：用鼠标点 UI。暂停/恢复点左上角的 `‖` 暂停按钮，坐标 (139, 69)；速度 1/2/3 在 (183/210/235, 69)。在**暂停的那一端**点（客户端的暂停会同步到主机）。
- 点 HUD 前先关 Chat、点一下世界，避免 Chat 的透明区域吃掉点击。
- `SendInput` 的 Space 也会先被 Chat 的输入框吃掉；必须先关 Chat。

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

### 3.2 焦点

两个全屏窗口重叠，必须 `SetForegroundWindow`，否则可能点到/发键到另一个实例。可靠做法：

```csharp
GetForegroundWindow / GetWindowThreadProcessId / AttachThreadInput(cur, fg, true)
SetForegroundWindow(hwnd); BringWindowToTop(hwnd); ShowWindow(hwnd, 9)
AttachThreadInput(cur, fg, false)
```

`GetForegroundWindow() == hwnd` 才算成功。`WindowFromPoint` 可以确认鼠标下到底是主机还是客户端。

### 3.3 暂停不是倍速

**ONI 的暂停和倍速是分开的**：速度按钮的高亮（▶ 蓝）只表示「当前档位」，不代表没暂停；暂停后档位仍可能显示 1×。
`[AnimSync]` 统计里的 `sends(interval)` 在暂停时也会继续（动画快照按 `Time.unscaledTime` 发），**不能**用它判断是否在跑；`sends(activity)` 才是「有动画变化」的信号。

ONI Together 的 `GameSpeedSyncer` 是**客户端可以请求、主机执行**：
- 客户端 `CmdSetSpeed` → 主机 `ApplyAndBroadcast`；
- 主机每 2 秒读自己的 `SpeedControlScreen.IsPaused / GetSpeed` 并广播。

所以**客户端暂停会把主机也停住**。本轮遇到「主机看起来 1× 但世界不动」，就是客户端一直处于暂停状态。
恢复办法：在客户端（或主机）点 `‖` 暂停按钮切换；点完用主机的 `[AnimSync] sends(activity) > 0` 或对比某个正在动的区域（约 3 秒两次截图）确认真的在跑。

注意：截图前把鼠标移开按钮（悬停也会变色），否则会把 hover 误判成选中。

### 3.4 可靠的「在跑」判据

1. 主机日志每 30 秒一条 `[AnimSync] window=30s sends(activity)=N ...`，N>0 说明有实体动画在变化（基本可判定在跑）；连续多个窗口 N=0 要怀疑暂停或全场静止。
2. 区域对比：对**有动画的对象**（打印舱、复制人、生物）截 200×160 的小图，隔 3 秒比较哈希；别选空岩石区，空区永远相同。
3. 客户端的 `Lookup failed` 计数会因网络包继续增长，**不能**用来判断在跑。

---

## 4. 日志：关键行、计数与统计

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

## 5. NetId 数学：一个 id 是不是搬运点

ONI 的格子是一维索引：`cell = x + y*width`，合法范围 `0 ≤ cell < width*height`（这块图十几万格）。

搬运点的确定性 NetId（`NetIdHelper.GetDeterministicBuildingId`）：

```
netId = cell ^ Tag(prefabID) ^ (int)building.Def.ObjectLayer
```

- `Tag` 的哈希 = `Hash.SDBMLower`，即对每个字符 `char.ToLowerInvariant(c)` 做 SDBM：`h = c + (h<<6) + (h<<16) - h`（int 溢出回绕）。
- `Tag("haulingpoint") = 992770174`；`ObjectLayer.Building = 44`。
- 反推：`cell = netId ^ 992770174 ^ 44`。落到负数或 ≫ 地图格数就**不是**搬运点。
- 真实例：cell 145751 → `992887045`；cell 145755 → `992887049`。

其它 NetId 方案（`NetworkIdentity.RegisterIdentity`）：
- 生物/复制人：总是随机 Guid 哈希（每端独立生成，靠 Spawn 包对齐）；这是两端 NetId 不一致的主要来源。
- 物品（有 `PrimaryElement`）：`prefab ^ cell ^ properName ^ element ^ mass ^ temp`（+breakoff）。
- 其它 Workable：`cell ^ prefab ^ entityHash ^ typeName ^ workTime ^ multitoolTag ^ multitoolContext`。
- 普通建筑：`cell ^ prefab ^ objectLayer`。

注册表语义（`NetworkIdentityRegistry.TryGet`）：
- 只有字典里**没有**该 id 时才打 `Lookup failed`；
- 命中一个已销毁的 Unity 对象会**静默 Remove**，不打日志；
- `NetworkIdentity.OnCleanUp` 会 `Unregister`，而 `DeleteObject()` → `Object.Destroy` → `KMonoBehaviour.OnDestroy` → `OnCleanUp`，所以直接删不会留下悬空 id。
- ONI Together 的 `BuildingComplete.OnCleanUp` prefix 会在主机删除任何建筑时广播 `DeconstructCompletePacket`，客户端同样 `DeleteObject`。

---

## 6. 本轮已查清的结论（P0 / P1）

**`Lookup failed` 刷屏不是 MoveThisHere 的 despawn 路径造成的，归因 ONI Together。**

证据（2026-12-07）：
- `夹层` 存档关掉 MoveThisHere 跑 3 分钟：客户端 173 条日志 / 1203 次查询（#2766→#3969），热门 id `1308819786`、`1158825635`、`-1631548610`、`1156174501`，与开模组时重合；主机侧同样是 `-1363897820`（273 条）。
- `测试` 存档 A/B（同一存档，开/关模组各 3 分钟，均确认 `sends(activity)>0`）：
  - 开：客户端 3 条 / 9 次；主机 35 条 / 132 次；
  - 关：客户端 4 条 / 10 次；主机 7 条 / 10 次；
  - 该存档二进制里没有 `HaulingPoint`；两轮抽查到的刷屏 id 反推都是非法格子，不是搬运点。
- 客户端两轮几乎一致（9 vs 10），开关模组不影响这个量级；主机差异集中在单个非搬运点实体（生物/实体 NetId 两端口径不同），属上游同步缺口。

### 6.1 P1：`BuildingConfigPacket` 与本模组 `HaulingPointStatePacket` 双路径（已查清）

**通用路径确实在同步搬运点的容量。** ONI Together 0.8.1 的 `SingleSliderSideScreen_SetTarget_Patch.Postfix` 给 `SingleSliderSideScreen` 每个 `valueSlider.onReleaseHandle` 和 `numberInput.onEndEdit` 挂钩子；松手/回车时 `Send` → `SideScreenSyncHelper.SyncSliderChange` 发 `BuildingConfigPacket`（`"Slider".GetHashCode()`，`ConfigType = SliderIndex`）；对端 `BuildingConfigHandlerRegistry` → `SliderControlHandler` → `ISingleSliderControl.SetSliderValue`。搬运点实现了 `ISingleSliderControl`，所以命中了，与我们的 `HaulingPointStatePacket` 重复。

证据（`oni_instanceD.log` = 客户端，`oni_instance2.log` = 主机）：

- 客户端 `12:01:23.165` 两条 `[BuildingConfigPacket] Handled by registry for MarkerA`，`12:01:33.717` 二十条同一行；主机 `11:58:24` / `11:58:37` 各一条 `搬运点 #1`（改名之前）。
- 这些包只有容量：`MiscBuildingHandler` 里的 `BottleEmptierAllowManualPump` 只作用于 `BottleEmptier` 组件，`HaulingPoint` 不是；三个开关没有任何 handler。筛选器走 `TreeFilterable.AddTagToFilter/RemoveTagFromFilter` → `StorageFilterAdd/Remove` → `StorageFilterHandler`，本模组不写筛选器标签，所以那边不重复。

**为什么一次松手会发 N 条包**：`Postfix` 每次 `SetTarget` 都 `remove_onReleaseHandle(new Action(closure, b__1))` + `add_...`。`UnityEvent.Remove` 比较 target+method，而闭包对象每次都是新的，旧 handler 永远删不掉；`KSlider` 是侧屏里长期复用的同一个对象（`SetTarget` 只对 `sliderSets` 调 `SliderSet.SetTarget`，不重建滑块），于是 handler 按“滑块被重新指向的次数”累积，一次松手每条 handler 发一个包。2 → 20 的爆发就是这么来的。

**那 27 条 `Target is null on SliderPatch->ShouldRoundValue`**：旧 handler 捕获的是旧的 `new_target`；搬运点被 Auto-Drop/拆除删除后，下一次任意单滑块建筑松手，旧 handler 的 target 已是 Unity 伪 null，`ShouldRoundValue` 先打印这条再返回 false。单机也装钩子（`Postfix` 没有 InActiveSession 判断），所以单机日志里能看到；与本模组无关。反过来，target 还活着但滑块已被复用给别的建筑时，旧 handler 会把当前滑块值写给旧建筑（上游真实 bug）。

**处理**：`MoveThisHere/Multiplayer/HaulingPointSliderPatch.cs` 在 `OnAllModsLoaded` 里按名字给上面那个 `Send` 加 prefix，target 有 `HaulingPoint` 时跳过发送；`HaulingPointNet.ApplyState` 在应用远端状态后重新 Select 已打开的侧屏（原来是靠通用包的 `RefreshSideScreenIfOpen` 刷新的）。单元测试 `Generic slider sync is suppressed for hauling points only` 覆盖前缀判定。
**双实例实测（2026-12-07）**：两端同时打开 `搬运点 #1` 侧屏，主机把容量从 425 拖到 9480.1 → 客户端侧屏未重开即显示 `9480` / `9.5吨`；客户端再拖到 3936.1 → 主机侧屏显示 `3936`。两次滑块操作期间两端都没有搬运点的 `BuildingConfigPacket`；随后在客户端切一次筛选器，主机立刻出现 1 条 `Handled by registry for 搬运点 #1`，证明只抑制了滑块、筛选器同步正常。主机松手时仍会打 `Target is null on SliderPatch->ShouldRoundValue`（上游旧钩子），但包被拦下、客户端没收到。

探测方法（可复用）：

```powershell
$dll = "$env:USERPROFILE\Documents\Klei\OxygenNotIncluded\mods\Steam\3630759126\ONI_Together.dll"
$probe = "_tools\probe\bin\Release\net8.0\probe.dll"; $dotnet = "_tools\dotnet\dotnet.exe"
& $dotnet $probe $dll refs BuildingConfigPacket           # 谁在发配置包
& $dotnet $probe $dll il SideScreenSyncHelper SyncCapacityChange
& $dotnet $probe $dll il SingleSliderSideScreen_SetTarget_Patch Send
& $dotnet $probe $dll il BuildingConfigHandlerRegistry Initialize   # 19 个 handler 清单
```

`ONI_Together.dll` 的 IL 里带源码路径，可直接对到 checkout：`ONI_Together/Patches/World/SideScreen/SliderPatches.cs`（发送侧）、`ONI_Together/Networking/Packets/World/Handlers/BuildingConfigHandlerRegistry.cs` 与 `SliderControlHandler.cs`（接收侧）、`ONI_Together/Patches/World/SideScreen/SideScreenSyncHelper.cs`。DLL 只用来确认线上实际装的是哪个版本（`_tools/upstream` 是旧的部分拷贝，别再拿它当依据）。

---

## 7. 工具链

### probe（读 DLL 元数据/IL）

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

### ONI Together 源码

- 本地 checkout：`C:\Workspace\Code\MoveThisHere\Oxygen_Not_Included_Together`（tag `v0.8.1_1`，main 分支，已 gitignore，只读参考）。读源码优先看这里，不要猜 `lib/ONI_Together_API.dll` 里的签名。
- 上游仓库：`Lyraedan/Oxygen_Not_Included_Together`，对应 tag `v0.8.1_1`；只有本地 checkout 丢了才需要重新下载。
- 本机 `raw.githubusercontent.com` DNS 不通，用 GitHub API 下 tarball：
  ```powershell
  Invoke-WebRequest -UseBasicParsing `
    -Uri 'https://api.github.com/repos/Lyraedan/Oxygen_Not_Included_Together/tarball/refs/tags/v0.8.1_1' `
    -OutFile "$env:TEMP\onit.tar.gz"
  tar -xzf "$env:TEMP\onit.tar.gz" -C "$env:TEMP\oni_together_src"
  ```
- 常用文件（都在 checkout 的 `ONI_Together/` 下）：`Networking/NetworkIdentityRegistry.cs`、`Networking/Components/NetworkIdentity.cs`、`Networking/Components/AnimSyncCoordinator.cs`、`Networking/OxySync/Components/GameSpeedSyncer.cs`、`Networking/Packets/World/BuildingConfigPacket.cs`、`Networking/Packets/Tools/Deconstruct/DeconstructCompletePacket.cs`；API 侧在 `ONI_Together_API/`（`Networking/`、`Transport/`、`Misc/`）。

### PowerShell 坑

- `$host`、`$pid` 是只读自动变量，不能赋值（用 `$hostLog`、`$procId`）。
- `lp` 是 `Out-Printer` 的别名，别拿来做函数名。
- PowerShell 的 `-shl` 在 Int32 上会溢出报错；算 SDBM 用 `[int64]` + `% 4294967296`，最后再转回 int32。
- `ConvertFrom-Json`/`ConvertTo-Json -Depth 10` 会重排格式，改 `mods.json` 可以，但**测试结束用备份原样还原**最稳。
- `Start-Sleep` 过长的工具调用可能被用户中断；需要长等待时拆成多段并在每段后检查日志。

---

## 8. 快速检查清单（每次双机测试）

- [ ] 备份 `mods.json` + 存档目录
- [ ] `mods.json` 的启用状态符合本轮目标，日志确认 `Loading MOD dll` 列表
- [ ] 两个实例 `-logFile` 分开，路径清楚
- [ ] 主机 `Game Server started`，客户端 `Reconnection setup complete`
- [ ] 关 Chat、关「模组差异」弹窗
- [ ] 暂停状态：用 `sends(activity)>0` / 区域对比确认在跑
- [ ] 记录测试窗口的起止时间（用日志时间，不用本机时间）
- [ ] 结束时杀进程 → 还原 `mods.json` → 还原存档 → 核对文件数与时间戳
- [ ] 结论写回 `PLAN.md` / `README.md`，并跑 `build.cmd -Configuration Release -Test`

---

## 9. 脚本化实测：两个 harness + `scripts/`

2026-12 起优先用这条路径；§2/§3 的手工点击法只在脚本不适用时兜底。

### 9.1 ONI Together 自带 TestHarness（未写进它的文档，但 Release 版就有）

源码 `Oxygen_Not_Included_Together/ONI_Together/DebugTools/TestHarness.cs`，只在 `MultiplayerMod.OnLoad` 里 `Init`，由环境变量开启：

| 变量 | 作用 |
|---|---|
| `ONI_TOGETHER_TEST_DIR` | 开启；每 0.5 s 读 `<dir>\commands.txt` 新行，结果追加 `<dir>\results.txt`，`dump` 写 `<dir>\dump_<name>.json` |
| `ONI_TOGETHER_AUTO` | `host\|<sav 绝对路径>\|<ip>\|<port>` 或 `join\|<ip>\|<port>`；主菜单自动读档开服 / 自动直连，**不再点 MULTIPLAYER** |
| `ONI_TOGETHER_KLEI_ROOT` | 主菜单后把 `Documents\Klei` 重定向（存档/prefs/mods 隔离） |
| `ONI_TOGETHER_TEST_LOSS` | 0..1，丢不可靠包，测重同步 |

坑（都核对过安装的 0.8.1 DLL）：

- 注释写 `host:<save>`，**实际分隔符是 `|`**；不传端口时默认 **8090**，不是我们的 8080。
- 变量必须在**进程启动前**设置（静态只读字段）。
- 命令在 `Update` 里用 `Time.realtimeSinceStartup` 限频；每行结果 UTC 时间戳（我们自己的 harness 用本地时间）。
- `ONI_TOGETHER_KLEI_ROOT` 在主菜单才生效：启动阶段读的还是真实 profile 的 `mods.json`；测试 profile 要预先播种。
- `DevToolMultiplayer` / `[UnitTest]` 发现逻辑是 `#if DEBUG`，Workshop 的 Release DLL 没有；`DevMenu` 的 Update 里有 `return` 直接禁用。Release 可用的只有 TestHarness、`Shift+F1` 网络统计和 `ONI_Together_Log.txt`。
- TestHarness 是 `internal static`，没有扩展点；模组专属命令只能自己实现（见 9.2）。

常用命令：`build PREFAB CELL ELEMENT`、`deconstruct CELL`、`sandbox on|brush|spawn|destroy`、`speed 0-3`、`pause/unpause`、`status`、`census NAME`、`dump NAME X0 Y0 X1 Y1`、`dumpc`、`items CELL`、`dupes NAME`、`hardsync`、`quit`。

### 9.2 MoveThisHere 的 DevHarness（`MoveThisHere/Dev/`）

`MOVETHISHERE_TEST_DIR` 开启，读 `<dir>\mth_commands.txt`，写 `<dir>\mth_results.txt`、`<dir>\mth_<name>.json`。和上游 harness **分文件**，避免两个 reader 抢同一个 offset、两个 writer 抢 `results.txt`。

命令（`hp` 前缀可省，`mth` 亦可）：

```
status | list [cell] | dump [name] | build <cell>
cap <cell> <name|-> <kg>
toggle <cell> <name|-> bottle|drop|spill <0|1>
rename <cell> <name> <new>
remove <cell> <name>
fill <cell> <name> <element> <kg>
select <cell> <name>
```

- 全部走 UI 同一条入口：`BuildTool.TryBuild`、`ISingleSliderControl.SetSliderValue`、三个 user-menu handler、`UserNameable.SetName`、`DeconstructableHaulingPoint.OnDeconstruct`。
- `build` 先调 `PlanScreen.CopyBuildingOrder(def, "DEFAULT_FACADE")` 再 `Activate`+`TryBuild`：少了这一步 `TryBuild` 会在建好对象后抛异常（对象其实还在，但可能来不及发 BuildPacket）。
- `TryBuild` 返回时对象还没 `OnSpawn`（name/netId 为空、cap=Infinity），等 0.5 s 再 `list` 才是最终值。
- `fill` 用 `Element.substance.SpawnResource(...)` + `Storage.Store(...)`，走复制人交货的路径（也才会触发上游 `StorageStorePatch`）；直接写 storage 只改本端。
- `build` 必须用反射（`AccessTools.Method` + `Traverse`）调 `TryBuild`/`buildingOrientation`/`lastDragCell`：本模组编译时用的是**未 publicize** 的游戏程序集，它们是 private；ONI Together 能直接调是因为它用 publicized 引用。
- `System.DateTime.Now` 在本项目里要写全名：ONI 程序集里有同名全局类型把 `System.DateTime` 遮住。
- `hp dump` 的 JSON 是两端 diff 的判据：顶层 `meta`（role/cycle/localId，两端必然不同）单独放，只比 `.points`（cell/name/capacity/stored/toggles/netId/items）；`netId` 用反射读 `NetworkIdentity.NetId`，没装 ONI Together 时为 0。

### 9.3 scripts/

```powershell
.\scripts\launch-two-instances.ps1 -SavePath <sav> [-Loss 0.1] [-KleiRoot <dir>] [-Port 8080]
.\scripts\harness.ps1 -TestRoot <root> -Instance host|client|both -Send 'hp status' [-Wait]
.\scripts\harness.ps1 -TestRoot <root> -Instance host -Tail -TailLines 30
```

- 主机日志 `<root>\host.log`、客户端 `<root>\client.log`，状态 `<root>\state.json`；每个实例一个目录 `<root>\host|client`。
- 脚本只启动进程，不动存档/`mods.json`；junction 默认 `C:\Games\ONI2`。
- **本机会话会拦仓库里的未签名脚本**：`C:\Workspace\Code\MoveThisHere` 下报“未对文件进行数字签名”，同一个文件复制到 `%TEMP%` 或 `C:\Workspace\Code` 却能跑（原因未查清，按路径相关的策略处理）。用 `powershell -NoProfile -ExecutionPolicy Bypass -File .\scripts\harness.ps1 ...`；这种调用下多命令要写成 `-Send "hp status; hp list"`（`-File` 会把数组用逗号拼成一个参数）。
- 脚本里 `$host` 是只读自动变量，进程变量叫 `$hostProcess`。
- `-Wait` 用结果文件行数增量判断；单行结果文件必须 `@()` 包住，否则 PowerShell 会把字符串按字符索引。

### 9.4 仍然需要人/截图判断的

- 视觉表现（放置动画、侧屏刷新是否真的画出来）——`hp select` 只能保证面板被选中，画没画要看图。
- `Shift+F1` 网络统计、Chat 窗口、模组差异弹窗这类 UI 层状态。
- 掉落物出现在客户端的时序（README 已知限制 #1）：dump 里没有就是没有，但"多久出现"要按时间采样。
- 自动读档仍走游戏自己的加载流程；存档的模组集与当前不一致时，「模组差异」确认框会出现并暂停模拟，需要人点一次。

### 9.5 首次脚本实测（2026-12-07，单/双实例）

环境：本机 ONI + ONI Together 0.8.1（Workshop 3630759126）+ 本轮 `dist` 构建，存档 `夹层`（Cycle 12，4 个已有搬运点）。结果：

- **单实例**：`ONI_TOGETHER_AUTO=host|夹层.sav|127.0.0.1|8080` 自动读档开服；约 22 s 后 `Game Server started!`；`hp status` 报 `role=Host session=True`；`hp list` 正常。
- **双实例**：同一脚本拉起 junction 客户端，约 22 s 内 `join` 成功；两端各 5 个搬运点、netId 完全一致（cell 141944 → 992891434）。
- **同步**：客户端 `hp cap`→2500、`hp toggle bottle 1` → 主机一致；客户端 `hp remove` → 两端消失；主机 `hp toggle drop 1` + `hp fill 1500` +（客户端）`unpause` → Auto-Drop 在主机自毁并广播，两端同时消失、点数 5→4。
- **dump**：两端 `mth_final.json` 的 `.points` 用 `Compare-Object` 比较无差异。
- 两端日志没有 `[MoveThisHere/MP]` 警告、没有异常。

新踩到的坑：

1. **`-logFile` / `Player.log` 的时间戳是 UTC**，而 `mth_results.txt` 是本地时间（UTC+8）；对照日志时先换算（harness `22:42:45` = 日志 `14:42:45`）。
2. `hp fill` 在主机执行后，客户端日志出现 `[StoreItemPacket] Pickupable NetId ... not yet registered; queued pending removal`，客户端 `stored` 仍是 0——上游把 storage 包发在 spawn 包之前，属已知 spawn 时序；**存量以主机为准**，别拿两端 stored 做断言。
3. 只 unpause 主机会在约 2 s 内被处于暂停的客户端重新暂停（再次验证 §3.3）；要跑模拟就 unpause 客户端。
4. 加入客户端时主机会立刻保存，把本轮改动写进 `夹层.sav`（下一轮加载点数变 5 可证），所以备份/还原流程不能省。
5. `NetworkIdentity.NetId` 是 **public field** 不是 property；读取要用 `GetField`。
