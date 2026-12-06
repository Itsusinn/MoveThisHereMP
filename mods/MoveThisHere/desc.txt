[h1]Move This Here (Multiplayer)[/h1]

[b]English[/b] | [b]中文见下方[/b]

A multiplayer-aware fork of DoctorFeelGoodMD's [b]Move This Here[/b], with native support for [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126]ONI Together[/url]. Without ONI Together it behaves exactly like the original single-player mod.

[b]Do not enable this together with the original Move This Here.[/b] Both add the same building and will conflict.

[h2]What it does[/h2]
Move This Here is a quality-of-life item relocation utility. It lets you order selected resources in exact quantities - including liquids and gases - moved to a specific spot on the map, bottling from pumps if necessary.

The mod adds a single building, the [b]Hauling Point[/b]:
[list]
[*]Free and instant to build anywhere, no research required. It can share a cell with other buildings and can be placed in mid-air.
[*]Accepts selected materials like a storage bin, but also accepts liquids and gases.
[*]Duplicants bring the selected materials with Storing chores.
[*]Click "Remove" (or drag the deconstruct tool) to instantly remove it and drop the collected resources on the spot.
[*]Auto-Bottle toggle: liquids can be taken from hand pumps.
[*]Adjustable maximum capacity, down to a single gram - ideal for liquid locks.
[*]Auto-Drop toggle: automatically remove it and drop the contents when full, for hands-off relocation.
[*]Auto-Spill toggle: on removal, spill liquids and gases into the world instead of dropping bottles/canisters.
[*]Stored materials cannot be taken back out; remove the Hauling Point to reclaim them. It is meant for relocation, not as a storage locker.
[/list]

[h2]Example uses[/h2]
[list]
[*]Moving exact amounts of liquid for liquid locks, without bottle emptiers or mopping.
[*]Releasing gas canisters where they are needed, e.g. a drecko farm, or chlorine in a slime area.
[*]Sweeping materials to a nearby temporary spot instead of distant storage.
[*]Relocating ice from cold biomes to areas that need cooling.
[*]Delivering feed to ranches in batches.
[*]Dropping materials into pits or magma for melting or disposal.
[/list]

[h2]Multiplayer (ONI Together)[/h2]
When ONI Together is installed, the following stay in sync between host and clients:
[list]
[*]Placement, including cells already occupied by another building.
[*]Removal and Auto-Drop; items are dropped only once, by the host.
[*]Capacity slider and the Auto-Bottle / Auto-Drop / Auto-Spill toggles.
[*]Renaming.
[/list]
All players must run the same versions of ONI Together and this mod.

Known limitations:
[list]
[*]Items dropped on removal rely on ONI Together's spawn sync. If a client does not see them, run a manual hard sync.
[*]Several Hauling Points on the same cell are identified by name. Give them distinct names, and if a rename is still syncing, wait a moment before changing their settings.
[/list]

[h2]Notes[/h2]
[list]
[*]At capacities below 0.1 kg the UI may show a rounded value such as 0 kg, but the exact amount you typed is still delivered. This is a limitation of ONI's UI.
[*]This mod has its own mod ID, separate from the original. If you switch from the original, enable this one in the mod list and disable the original.
[/list]

[h2]Credits[/h2]
Original mod by DoctorFeelGoodMD (MIT License): [url=https://github.com/DoctorFeelGoodMD/OxygenNotIncluded-Mods]github.com/DoctorFeelGoodMD/OxygenNotIncluded-Mods[/url]
Multiplayer fork source code: [url=https://github.com/Itsusinn/MoveThisHereMP]github.com/Itsusinn/MoveThisHereMP[/url]
Please report bugs and suggestions on GitHub or in the comments.

[hr][/hr]

[h1]随心搬运（联机版）[/h1]

这是 DoctorFeelGoodMD 的 [b]Move This Here[/b] 的联机版分支，原生支持 [url=https://steamcommunity.com/sharedfiles/filedetails/?id=3630759126]ONI Together[/url]。未安装 ONI Together 时，行为与原版单机 mod 完全相同。

[b]请勿与原版 Move This Here 同时启用。[/b]两者添加的是同一个建筑，会互相冲突。

[h2]功能介绍[/h2]
这是一个提升游戏体验的物品搬运工具。你可以指定任意资源（包括液体和气体）按精确数量搬运到地图上的指定位置，必要时还能从手压泵装瓶。

本 mod 只添加一个建筑：[b]搬运点[/b]。
[list]
[*]免费、瞬间建成，可以放在任何地方，无需研究。可以与其他建筑共用一个格子，也可以悬空放置。
[*]像储物箱一样接收选定的材料，并且还能接收液体和气体。
[*]复制人会通过“存储”差事把选定材料搬过来。
[*]点击“拆除”按钮（或用拆除工具拖选）即可瞬间拆除搬运点，收集到的资源会掉落在原地。
[*]“自动装瓶”开关：可以从手压泵取用液体。
[*]可设置最大容量，最低可到 1 克，非常适合制作液封。
[*]“自动清空”开关：存满后自动拆除并掉落物品，实现无人值守的搬运。
[*]“自动倾倒”开关：拆除时把液体和气体直接倒入环境，而不是装瓶/装罐掉落。
[*]存入的材料无法再取出，需要拆除搬运点才能取回。它用于搬运，而不是代替储物箱。
[/list]

[h2]使用示例[/h2]
[list]
[*]为液封搬运精确数量的液体，不需要倒瓶器，也不需要拖地。
[*]把气体罐运到需要的地方释放，例如滑鳞蜥农场，或在黏液区释放氯气。
[*]把材料扫到附近的临时位置，而不是远处的储物箱。
[*]把冰从寒冷区域运到需要降温的地方。
[*]分批为牧场运送饲料。
[*]把材料丢进深坑或岩浆，用于熔化或销毁。
[/list]

[h2]联机（ONI Together）[/h2]
安装 ONI Together 后，以下内容会在主机与客户端之间同步：
[list]
[*]放置，包括放在已被其他建筑占用的格子上。
[*]拆除和自动清空；物品只由主机掉落一次。
[*]容量滑块，以及自动装瓶 / 自动清空 / 自动倾倒开关。
[*]重命名。
[/list]
所有玩家必须使用相同版本的 ONI Together 和本 mod。

已知限制：
[list]
[*]拆除时掉落的物品依赖 ONI Together 的生成同步。如果客户端看不到这些物品，请手动执行一次强制同步（hard sync）。
[*]同一格子上的多个搬运点按名称区分。请给它们起不同的名字；如果重命名还在同步中，请稍等片刻再修改设置。
[/list]

[h2]说明[/h2]
[list]
[*]容量低于 0.1 kg 时，界面可能显示为 0 kg 之类的四舍五入值，但实际仍会按你输入的精确数量搬运。这是游戏界面本身的限制。
[*]本 mod 使用独立的 mod ID，与原版不同。从原版切换过来时，请在 mod 列表中启用本 mod 并停用原版。
[/list]

[h2]致谢[/h2]
原版作者 DoctorFeelGoodMD（MIT 许可）：[url=https://github.com/DoctorFeelGoodMD/OxygenNotIncluded-Mods]github.com/DoctorFeelGoodMD/OxygenNotIncluded-Mods[/url]
联机版源代码：[url=https://github.com/Itsusinn/MoveThisHereMP]github.com/Itsusinn/MoveThisHereMP[/url]
欢迎在 GitHub 或评论区反馈问题和建议。
