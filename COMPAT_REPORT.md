# SectionedTooltips v1.10.3 开发前质量与兼容性审计报告

## 1. 执行摘要

**2026-12-13，Windows，静态审计。** 目标是为下一轮修复提供可复查的证据。正式基线为 **1.10.2，71a6b0e**。结论只覆盖读到的源码、安装副本、历史材料和下文列出的输入条件。

|项目|结果|
|---|---|
|源码|47 个 src/*.cs，2 个测试 C#，合计 49 个、14,811 行。另读双语 CSV、清单、说明、脚本及历史语料|
|Harmony|10 个声明补丁类，落在 10 个不同游戏方法上，12 个类与目标组合，14 个回调定义，展开后 18 个回调挂点。动态 Helper 94 个、188 个挂点。合计 **104 个不同目标，206 个计划挂点**。未以运行时注册成功计数|
|原有|31 个 Workshop 目录，对应 31 项已订阅且已安装。另有本地 CounterPick 1.2.0。共 32 个第三方对象|
|主动调查|48 个库外候选进入详情复核，30 个达到本轮交集及热度或具体反馈标准，18 个未选。**新增订阅 30，下载完成 30，待下载 0**。期末 61 项，均有清单和程序集|
|分析口径|62 个第三方项目查清单和程序集，重点深查 47 个（指定 16 个原有项目、CounterPick 和 30 个新增项目）。深查指核到相关方法、事件或注册与显示路径，不含运行验证。重点二进制缺件 0。公开页面材料缺口见 §13|
|分级|🔴 P0 **0**　🟡 P1 **13**　⚪ P2 **10**。其中两项 P1 分别对应两个第三方的局部信息丢失，未发现足以认定严重冲突的证据|
|执行边界|未启动游戏、未编译、未执行项目脚本或第三方代码、未更改加载顺序。D 为独立等价输入推算，未执行原 C#。没有性能实测|

**最重要的五项发现**

1. Owned Count Tooltip 在本项目建模之后追加持有数。原版 builder 有这一行，Ticket 没有这条数据通路（P1-010）。
2. Power Source Tooltip 的每晚充电速度落入被整节排除的 Container（P1-011）。两项都应先分别与本项目配对做对照。
3. 容器去重会误删带物品名的独立提示，容量和水质亦未完整进入缓存键（P1-004、005）。
4. 价格主数字和备注沿用两套切割方式。跨颜色切片可重复数字，括号后的非键值提示会消失（P1-001）。
5. 抽屉闪烁有 1.10.2 反馈，但实际下载的 Lag Fixes 已改变该路径。优先隔离原生复用、旧反馈和 LateGameTurbo，勿先按作者名禁用（P2-004）。

先保全原始数据，再处理缓存、预览与停用清理。双重接管、屏边和性能问题先按 §12 取证。§14 只列计划。

## 2. 项目架构及调查范围

- 游戏目录 `E:\SteamLibrary\steamapps\common\Probably Stolen`。仓库位于其下 `Modding\SectionedTooltips`，启动工作目录为 `Mods\SectionedTooltips`。后者清单为 1.10.1。本地 main 是 b4111d3，落后 origin/main 四个提交，不能用当前工作区行号定位。
- 用主仓库只读 Git 对象逐文件提取 `71a6b0e`。origin/main 和 release-1.10.2 分别指向 71a6b0e 与 dde7fd8，树均为 `a44f05abdb36b7b43cf9dc44fcc32b67c38f1a0d`。链接工作树的 git -C 报错，未依赖其文件。复核命令为 `git --no-optional-locks show 71a6b0e:src/TicketHeader.cs`，下文未注明目录的 C# 均相对该树 src，行号从 1 开始。对照 96827fc、bfbf489 到发布提交的改动范围，未比较游戏新旧版本。
- 读取当前 `Probably Stolen_Data\Managed\Assembly-CSharp.dll` 与第三方 DLL，用已有 Mono.Cecil 解析 PE、声明特性、方法体和动态注册字符串，不加载第三方 DLL 执行。IL 偏移均为十六进制，第三方位置按 §3 的路径、类、方法复查。仅有文案的候选不据此判断补丁。
- A 源码静态实证，B 程序集或双方源码交叉，C 历史真实日志，D 等价纯逻辑例，E 待运行推演，F 用户反馈，G 缺材料。P1 中的条件反例证明该输入下实现有缺陷，不说明原版每个物品都会产生该输入。

### 2.1 谁拥有数据和显示

1. ModLoader.LoadModDll 构建 `mod.<ID>`，PatchAll 在 IL_0134，OnEnable 在 0167。ModEntry.cs 15–65 定义配置、初始化切片字段，ready 与 active 同时成立才接入。首次 Basic 调用 EnsureHelpers。StopRunningMod 在 001d 调 OnDisable、0071 调 UnpatchAll。声明与延迟 Helper 共用 mod.amres.sectioned_tooltips。正常停用会递增 Version、重置 Toggle、撤回桥接、Hide。Init 未显式防重复，OnEnable 有 active 门，不能仅据静态字段推断正常重启必然重复挂钩。
2. ItemTooltipHandler.OnEventUpdate 通过射线找监听器，0023 调 HasTooltip，00a8 调 BuildOrReuseTooltip，00ae 调四参 ShowTooltip，失去目标走 HideTooltip。原生复用同 listener、advanced、时间窗内的 heldTooltip。按键、鼠标释放和滚轮可打断。构建耗时达到 1 ms 时，IL_00b8–0100 设有效期 min(耗秒×20, 0.25 s)，这是代码阈值，非本轮测量。
3. GetTooltip 与 Advanced 均在 0001 调 Basic，可在 003c 通过 tooltipRichTextFunc 换 builder，0049 调 ModSourceHelper.CreateTooltip，0050 Build。Basic 前置压 Frame，Helper 标记最外层区间，AddProgressBar 标记条，Basic Finalizer 处理外层并归还。Capture.cs 76–159 的 stack 与 pool 是静态的，按主线程 LIFO 设计。普通嵌套深度不为 1 不排版。抽屉用 ItemDrawerTooltip.cs 21–78 保留直接子项 Frame，要求父子、builder 和最终 RichText 引用相符，Source 前置重新排版，外层 Finalizer 释放。
4. Layout.cs 33–158 先读签名，再命中或提取 Seg、AssignKeys、SplitLines、Compat.Normalize、名称和描述、过滤、内容面板、分组。LayoutRows.cs 21–101 产出 Block 与 Row。Classic 用 LayoutClassic.Render 然后 Swap，Ticket 保留原 builder，另按 Parts、Plan、Grid、Packing 画卡。只有外层 Note 把数据和最后返回的 RichText 关联。
5. Overlay.cs 67–105、321–398 先按引用匹配，副本允许 0–2 帧内 QuickEquals。未匹配时撤显示。Classic 向原 TMP 叠图标和条并挂侧栏。Ticket.cs 71–160 用兄弟画布，记录原窗 CanvasGroup.alpha 并置零，仅当仍为零时恢复。显示异常会 Hide，Classic 已改写的 builder 没有完整回滚副本。Fuse.cs 16–42 对每个键连续失败 3 次后本会话停用，Ok 清次数而不清 open。禁用再启用不重置已熔断键。Ticket 还记住失败的 result/item，连续失败不等于同一张卡重复三帧。
6. Expand.cs 65–125 从 HasTooltip 轮询，每帧一次。Toggle 是跨物品的开关，按住模式直接读当前键。翻页状态另属 ContentsInfo，离开超过一帧或换物品清理。只换预览页，不写 tabs.selected。输入与缓存的交界见 §9。

### 2.2 售价与数据边界

|原始路径|1.10.2 如何处理|边界判定|
|---|---|---|
|Basic IL_02ad、02c4 两次 GetValue 和 02e3 GetCurrentValue|02ec 为零跳过这一价格段。两值不等先 unit_barter 再 total_barter，相等走 est_value 与 GetBaseValue，038d 后非零买价走 bought_at|按现成文本，不重算。交易角色、鉴定和物主变更只在源重建后可见。无价格就不补猜价，零、隐藏、未知、不可售均先比对原始 builder|
|LocTemplates.cs 17–22、52–63、93–128 和 TicketHeader.cs 39–97|按当前语言模板及明确别名选 Value 内首个合法数值对，估值、单价、总价和买价都可能入选。标签随行保留，不保证大字永远是整堆总价|例：单价 10 在总价 30 前会放大 10，总价可被默认折叠。买价单独出现可作主行，须保留原标签。产品选择待核，不能据此判错价|
|折扣与支付标记 Helper、非本人、赃物和违禁|AssignKeys 的间隙和 Helper 序号决定分节。SplitNotOwned 按原版模板拆纸色，OrdStolen/Contraband 走旗标。Value 非键值行回 Title，避免随明细隐藏|SamePrice 只消去同值标价的特定相邻或同行情况。每格值识别后有独立位置，ShowPriceDetails 关时可隐藏。大负数、货币前缀和分隔符见 P1-001、P2-006|
|第三方估价|ModHook Early/Late、Basic 后置和 Source 后置所处时间点不同|鉴定信息可归 Appraisal 或 Mods。不得用它改写成交值。真实附加行缺失见 P1-010、011|

## 3. Steam Workshop 调查及新增订阅记录

[Probably Stolen 工坊](https://steamcommunity.com/app/4348910/workshop/) · [一周](https://steamcommunity.com/workshop/browse/?appid=4348910&browsesort=trend&days=7) · [一月](https://steamcommunity.com/workshop/browse/?appid=4348910&browsesort=trend&days=30) · [订阅](https://steamcommunity.com/workshop/browse/?appid=4348910&browsesort=totaluniquesubscribers) · [高分](https://steamcommunity.com/workshop/browse/?appid=4348910&browsesort=toprated) · [UI](https://steamcommunity.com/workshop/browse/?appid=4348910&requiredtags%5B%5D=UI) · [Quality of Life](https://steamcommunity.com/workshop/browse/?appid=4348910&requiredtags%5B%5D=Quality+of+Life) · [Inventory](https://steamcommunity.com/workshop/browse/?appid=4348910&requiredtags%5B%5D=Inventory)。

首轮榜单、分类和 46 组搜索返回的普通物品按 ID 去重 581 项。以每组首屏最多 30 项为样本，另做相关度、同名与评论反查。周榜用于近期热度代理，没有历史快照可算增长率。检索词包括 Tooltip、Tooltips、Item Details、Item Info、Item Description、Hover、Overlay、Item UI、Font、Font Size、Text Size、Scale、Inventory、Storage、Container、Appraisal、Price、Durability、Liquid、Water、QoL、UI Optimization、Performance、物品详情、物品信息、悬停、提示框、估价、鉴定、字体、字号、字体大小优化、自动缩放、容器、仓库、水质、液体、显示优化、性能优化、Cabinet Contents、AdvancedUI、Immersive Item、Spot On、Vanilla UI Redraw、Item Quick Info、compatibility，另查 Lag Fixes、Drawer、Item Drawer、LateGameTurbo 和缩放同名。候选详情来自 Steam [公开详情服务](https://api.steampowered.com/ISteamRemoteStorage/GetPublishedFileDetails/v1/) 的 POST 返回，配合工坊条目与作者页署名。部分网页 GET 限流，未将其视为下架。表中热度为调查时公开 subscriptions 快照，榜位只补记首轮各榜前三名的返回顺序，可能随时间变化。署名与清单作者可以不同。

筛选重心是直接接管 S、直接追加或测量 A。约 250 订阅以上优先，少量更低订阅的项目因直接追加、能验证保真路径入选。B 只取能明确改变悬停、翻页、缓存或已有反馈直接点名者。C 不订阅。仅选 4348910 的公开普通免费条目，未订合集。同名 Better Item Tooltips 已分清 Amres（[本项目](https://steamcommunity.com/sharedfiles/filedetails/?id=3830180473)）和 Nevermore（contraband_hatch）。[Tooltip Auto Scale 搜索](https://steamcommunity.com/workshop/browse/?appid=4348910&searchtext=Tooltip+Auto+Scale&browsesort=textsearch) 多排序只复核到 3839077271，未能确认第二个作者或 ID，不能断言不存在。

用现有 Steam 客户端及随游戏提供的 Valve Steamworks [ISteamUGC](https://partner.steamgames.com/doc/api/ISteamUGC) 核对当前订阅，逐个 SubscribeItem，待 Steam 正常落盘后重新查询。初始 31 项状态均有订阅与安装位，3829206666 为 13（另有待更新），最终 61 项均为 5。核对 `E:\SteamLibrary\steamapps\workshop\appworkshop_4348910.acf` 的 WorkshopItemsInstalled 共 61 个 ID，目录逐项相符。**订阅和下载不证明游戏内已启用**。所有新增订阅保留。

表中路径以 `E:\SteamLibrary\steamapps\workshop\content\4348910\` 为根，逐行拼接 `ID\manifest.xml` 和 `ID\所列文件名`。读取 XML 直接子项，不限制根名。Pen 三项还有版本子目录，根 DLL 和 Version1.0.1 对应文件 SHA-256 各自相同，分析按根 DLL。Smart Inventory Arrange 初扫 3.17.83，Steam 正常更新后为 3.17.84，以末次为准。

### 3.1 原有 31 项

|Mod 名称|Workshop ID|作者|热度证据|功能交集|原有订阅|新增订阅|下载状态|实际版本|调查状态|
|---|---|---|---|---|---|---|---|---|---|
|[Item Details / 物品详情](https://steamcommunity.com/sharedfiles/filedetails/?id=3828868413)|3828868413|千川白浪|350981 订阅 |A 智能分节、徽标与内容|是|否|完成 ItemDetails.dll|0.9.7|深查|
|[自由初始特性 / Free Starting Perks](https://steamcommunity.com/sharedfiles/filedetails/?id=3828870935)|3828870935|sEwErManas|118639 订阅 |C 开局特性|是|否|完成 FreeStartingPerks.dll|0.1.4|初筛|
|[更好的水商操作体验 \| Better Water Trading](https://steamcommunity.com/sharedfiles/filedetails/?id=3828878417)|3828878417|chiqingsan|119022 订阅 |A 水质与成分|是|否|完成 AquaSense.dll|1.13.2|深查|
|[深空串门：可能是联机的 \| Probably Multiplayer](https://steamcommunity.com/sharedfiles/filedetails/?id=3828909239)|3828909239|Lemocuber|123700 订阅 |B 联机同步|是|否|完成 ProbablyMultiplayer-2.9.1.dll|2.9.1|深查|
|[更方便的拖动物品 / Easier Item Dragging and Swapping](https://steamcommunity.com/sharedfiles/filedetails/?id=3828914511)|3828914511|So Yang|10225 订阅 |B 拖放换位|是|否|完成 EasierItemDragging.dll|1.0.17|深查|
|[鉴定助手（Appraisal Assistant）](https://steamcommunity.com/sharedfiles/filedetails/?id=3828921912)|3828921912|我有玉米症|499849 订阅 订3|A 鉴定|是|否|完成 AppraisalAssistant.dll|1.1.2|深查|
|[更好的交易显示 EnhancedTradeDisplay](https://steamcommunity.com/sharedfiles/filedetails/?id=3828924760)|3828924760|止戈白水|36296 订阅 |B 交易 UI|是|否|完成 EnhancedTradeDisplay.dll|v1.0|深查|
|[Pen’s Self-Learning Machine](https://steamcommunity.com/sharedfiles/filedetails/?id=3828925546)|3828925546|Pen|118631 订阅 |A 学习机|是|否|完成 Pen_mod_SelfLearning.dll|1.1.5|初筛|
|[Stock Reroll](https://steamcommunity.com/sharedfiles/filedetails/?id=3828934641)|3828934641|Nico|8013 订阅 |B 刷货|是|否|完成 StockReroll.dll|1.0.9|初筛|
|[客户需求高亮 Client Demand Highlight](https://steamcommunity.com/sharedfiles/filedetails/?id=3828938065)|3828938065|hollow|623895 订阅 订2 评3|B 需求高亮|是|否|完成 ClientDemandHighlight.dll|1.3.16|深查|
|[小窝特性扩展 / XIAOWO-TradePerks](https://steamcommunity.com/sharedfiles/filedetails/?id=3828949943)|3828949943|遗忘的小窝|78740 订阅 |A 特性行|是|否|完成 XIAOWOTradePerks.dll|2.0.30|初筛|
|[自动换电池 / AutoBatterySwap](https://steamcommunity.com/sharedfiles/filedetails/?id=3828963396)|3828963396|爱玩原神迷你世界|65203 订阅 |B 换电|是|否|完成 AutoBatterySwap.dll|1.0.21|初筛|
|[［物品生成器］ Item Spawner](https://steamcommunity.com/sharedfiles/filedetails/?id=3829012791)|3829012791|祈祷nia|47371 订阅 |B 生成器|是|否|完成 ItemSpawner.Core.dll、ItemSpawner.dll|2.26.1|初筛|
|[事件显示在卷帘门 Shutter Events](https://steamcommunity.com/sharedfiles/filedetails/?id=3829019153)|3829019153|是普普通通学生|481552 订阅 |C 卷帘门|是|否|完成 ShutterEvents.dll|1.3.4|初筛|
|[Exchange Preview](https://steamcommunity.com/sharedfiles/filedetails/?id=3829028450)|3829028450|dbfox|7809 订阅 |A 交换预览|是|否|完成 ProbablyStolenExchangePreview.dll|2.7.1|深查|
|[声望增加显示(Reputation Pop)](https://steamcommunity.com/sharedfiles/filedetails/?id=3829053332)|3829053332|是普普通通学生|517605 订阅 |C 声望|是|否|完成 ReputationPop.dll|1.1.0|初筛|
|[Bai She's All Original Characters Feminized / 白蛇的全角色娘化 1.2.8](https://steamcommunity.com/sharedfiles/filedetails/?id=3829060860)|3829060860|甜甜女孩也有咸咸的地方|36985 订阅 |C 角色立绘|是|否|完成 Bai She's All Original Characters Feminized 2.9.18.dll|2.9.18|初筛|
|[Smart Inventory Arrange — Tidy, Grouped Sorting \| 智能仓库排列](https://steamcommunity.com/sharedfiles/filedetails/?id=3829206666)|3829206666|PtitLardon|685492 订阅 订1 评2|B 仓库整理|是|否|完成 SmartInventoryArrange.Mono.dll|3.17.84|深查|
|[幸运特性增强 / Lucky Perk Plus](https://steamcommunity.com/sharedfiles/filedetails/?id=3829223778)|3829223778|sEwErManas|79125 订阅 |B 幸运特性|是|否|完成 LuckyPerkPlus.dll|0.1.9|初筛|
|[议价面板移动到左侧 / Bargain Panel On The Left](https://steamcommunity.com/sharedfiles/filedetails/?id=3829267478)|3829267478|Smash|162590 订阅 |B 议价位置|是|否|完成 BargainPanelLeft.dll|1.1.0|初筛|
|[鉴定单自动丢弃 Appraisal Slip to Trash](https://steamcommunity.com/sharedfiles/filedetails/?id=3829353625)|3829353625|是普普通通学生|281955 订阅 |B 丢鉴定单|是|否|完成 AppraisalTrash.dll|1.0.0|初筛|
|[Purchase Stay Counter](https://steamcommunity.com/sharedfiles/filedetails/?id=3829360413)|3829360413|长者夸我跑得快|232866 订阅 |B 购买留台|是|否|完成 PurchaseStayCounter.dll|1.0.1|初筛|
|[Pen's Pipette](https://steamcommunity.com/sharedfiles/filedetails/?id=3829409725)|3829409725|Pen|108000 订阅 |A 移液|是|否|完成 Pen_mod_pipette.dll|1.2.3|深查|
|[【小窝】夜间集装箱拍卖 / Night Container Auction](https://steamcommunity.com/sharedfiles/filedetails/?id=3829429358)|3829429358|遗忘的小窝|47938 订阅 |B 夜拍|是|否|完成 XIAOWONightAuction.dll|2.1.13|初筛|
|[MOD冲突改键管理器 (多吉) / Mod Hotkey Rebind Manager](https://steamcommunity.com/sharedfiles/filedetails/?id=3829508405)|3829508405|多吉Duo_Ji|3195 订阅 |B 改键|是|否|完成 DuojiHotkeyManager.dll|1.2.3|深查|
|[【小窝】加急清证 / Express Evidence Cleanup](https://steamcommunity.com/sharedfiles/filedetails/?id=3829803003)|3829803003|遗忘的小窝|6663 订阅 |C 清证|是|否|完成 XIAOWOExpressEvidence.dll|1.0.0|初筛|
|[Pen's QoL Tweaks](https://steamcommunity.com/sharedfiles/filedetails/?id=3829957165)|3829957165|Pen|224481 订阅 评1|A 便利功能|是|否|完成 Pen_mod_QoL_Tweaks.dll|1.2.3|深查|
|[万能撤销撤回](https://steamcommunity.com/sharedfiles/filedetails/?id=3830238483)|3830238483|花飞雨|1217 订阅 |B 撤销|是|否|完成 UniversalUndo.dll|1.3.0|深查|
|[化学成分显示](https://steamcommunity.com/sharedfiles/filedetails/?id=3830613479)|3830613479|Crazy|264 订阅 |A 化学成分|是|否|完成 ChemicalAnalysis.dll|1.0|深查|
|[深空当铺 · 更好的性能优化 \| Better Performance](https://steamcommunity.com/sharedfiles/filedetails/?id=3831227725)|3831227725|chiqingsan|39946 订阅 |S 性能与悬停|是|否|完成 BetterPerformance.dll|1.3.31|深查|
|[更好的液体扫描仪｜Better Liquid Scanner](https://steamcommunity.com/sharedfiles/filedetails/?id=3831472187)|3831472187|rikuvunua|295559 订阅 |A 液体扫描|是|否|完成 BetterLiquidScanner.dll|1.2.3|深查|

### 3.2 新增 30 项，均下载完成

|Mod 名称|Workshop ID|作者|热度证据|功能交集|原有订阅|新增订阅|下载状态|实际版本|调查状态|
|---|---|---|---|---|---|---|---|---|---|
|[Better Item Tooltips](https://steamcommunity.com/sharedfiles/filedetails/?id=3831053264)|3831053264|Nevermore|998 订阅 |S 同名重排|否|是|完成 ContrabandHatch.dll|2.5.2|深查|
|[Tooltip Auto Scale](https://steamcommunity.com/sharedfiles/filedetails/?id=3839077271)|3839077271|皮皮山上的咕咕⑨|860 订阅 |S 自动缩放|否|是|完成 TooltipAutoScale.dll|1.0.1|深查|
|[Tooltip Delay](https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286)|3849176286|dbfox|567 订阅 |S 延迟|否|是|完成 ProbablyStolenTooltipDelay.dll|1.0.2|深查|
|[Item Quick Info](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383)|3836004383|dbfox|264 订阅 |A 快览|否|是|完成 ProbablyStolenItemQuickInfo.dll|1.8.1|深查|
|[Cabinet Contents](https://steamcommunity.com/sharedfiles/filedetails/?id=3832650275)|3832650275|Nevermore|730 订阅 |A 柜内物品|否|是|完成 CabinetContents.dll|1.0.1|深查|
|[Visible Item Durability](https://steamcommunity.com/sharedfiles/filedetails/?id=3831464547)|3831464547|Masaicker|253151 订阅 |A 耐久|否|是|完成 ItemDurabilityBars.dll|0.2.19|深查|
|[AdvancedUI](https://steamcommunity.com/sharedfiles/filedetails/?id=3833989753)|3833989753|Tinyblack|5748 订阅 |S 完整替换|否|是|完成 AdvancedUI.Prototype.dll|0.1.2-hotfix.5|深查|
|[Immersive Item ＆ UI](https://steamcommunity.com/sharedfiles/filedetails/?id=3845689275)|3845689275|果核._.gh|6687 订阅 |B 悬停动效|否|是|完成 ImmersiveItemUI.dll|1.3.1|深查|
|[Spot On - Appraisals, Labels, Counterfeits & Augs](https://steamcommunity.com/sharedfiles/filedetails/?id=3830080573)|3830080573|dragonfly|1781 订阅 |A 估价与真假|否|是|完成 SpotOn.dll|1.1.1|深查|
|[Storage & Window QoL](https://steamcommunity.com/sharedfiles/filedetails/?id=3839557113)|3839557113|Endless Theory|13955 订阅 |B 储藏窗口|否|是|完成 StorageSideBySide.dll|0.6.9|深查|
|[字体大小调节（Font Scale Mod）](https://steamcommunity.com/sharedfiles/filedetails/?id=3829333826)|3829333826|Katura_moe|14022 订阅 |A 字体|否|是|完成 FontScaleMod.dll|1.2.0|深查|
|[字体大小微调 Font Size Tweak](https://steamcommunity.com/sharedfiles/filedetails/?id=3829308470)|3829308470|sdjybn|3554 订阅 |A 字体|否|是|完成 FontSizeTweak.dll|1.1.2|深查|
|[字体大小优化 \| Readable Fonts](https://steamcommunity.com/sharedfiles/filedetails/?id=3832924001)|3832924001|AlToCLeF|2929 订阅 |A 字体优化|否|是|完成 ReadableFonts.dll|0.2.1|深查|
|[进阶养鱼提示 \| Advanced Fish Tooltips](https://steamcommunity.com/sharedfiles/filedetails/?id=3831649009)|3831649009|Creamsoda|4825 订阅 |A 养殖提示|否|是|完成 FishkeepingAssistant.dll|1.0.19|深查|
|[Power Source Tooltip & Overnight Warnings / 电源信息与过夜警告](https://steamcommunity.com/sharedfiles/filedetails/?id=3832021757)|3832021757|Our_Benefactors|400 订阅 |A 电源追加|否|是|完成 PowerSourceTooltip.dll|1.5.3|深查|
|[箱子悬停优化 · 激进版 \| Chest Hover Optimization (Aggressive Edition)](https://steamcommunity.com/sharedfiles/filedetails/?id=3847764407)|3847764407|Professor Putricide|378 订阅 |S 悬停估价|否|是|完成 AgriHoverValueCache.dll|1.0.3|深查|
|[水质直显 \| Water Quality Tooltip](https://steamcommunity.com/sharedfiles/filedetails/?id=3835745186)|3835745186|君莫哭|256 订阅 |A 水质|否|是|完成 WaterQualityTooltip.dll|1.2.3|深查|
|[储物柜/容器悬停预览 ContainerPeek](https://steamcommunity.com/sharedfiles/filedetails/?id=3829330795)|3829330795|David_XI|132 订阅 |S 容器预览|否|是|完成 ContainerPeek.dll|1.0.1|深查|
|[物品持有数量提示// Owned Count Tooltip](https://steamcommunity.com/sharedfiles/filedetails/?id=3834562425)|3834562425|Zxk|142 订阅 |A 持有数|否|是|完成 OwnedCountTooltip.dll|1.1.0|深查|
|[Evaporator Tooltip Helper / 蒸发器信息提示](https://steamcommunity.com/sharedfiles/filedetails/?id=3833999306)|3833999306|Our_Benefactors|150 订阅 |A 蒸发量|否|是|完成 EvaporatorTooltipHelper.dll|1.0.1|深查|
|[浮窗位置优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3834796164)|3834796164|WarmneoN|6465 订阅 |S 浮窗位置|否|是|完成 StableTooltipSide.dll|1.0.0|深查|
|[性能核心 / Performance Core](https://steamcommunity.com/sharedfiles/filedetails/?id=3842892439)|3842892439|EMPTY|1125 订阅 |S 性能核心|否|是|完成 PsPerfCore.dll|0.5.3|深查|
|[Client Insight](https://steamcommunity.com/sharedfiles/filedetails/?id=3829670132)|3829670132|McModder|287 订阅 |A 检视信息|否|是|完成 PSAug.dll|2.3.1|深查|
|[净水器净水预报 Purifier Tomorrow](https://steamcommunity.com/sharedfiles/filedetails/?id=3833455936)|3833455936|君莫哭|823 订阅 |A 净化预报|否|是|完成 PurifierTomorrow.dll|1.0.0|深查|
|[Quick Water Haggling & Filtration Forecast (AquaSense Add-on)](https://steamcommunity.com/sharedfiles/filedetails/?id=3829915087)|3829915087|金宝金宝金|487 订阅 |A 水商扩展|否|是|完成 WaterQuickBargain.dll|0.2.2|深查|
|[Charge Preview](https://steamcommunity.com/sharedfiles/filedetails/?id=3829888779)|3829888779|RunFaster|493 订阅 |A 充电预测|否|是|完成 ProbablyStolen.ChargePreview.dll|0.2.1|深查|
|[Better Rat Display](https://steamcommunity.com/sharedfiles/filedetails/?id=3835385518)|3835385518|gluttonsama|12065 订阅 |A 小鼠显示|否|是|完成 RatLens.dll|1.6.14|深查|
|[Lag Fixes](https://steamcommunity.com/sharedfiles/filedetails/?id=3833260259)|3833260259|McModder|344 订阅 |B 闪烁线索|否|是|完成 LagFixes.dll|1.1.0|深查|
|[Item Drawer](https://steamcommunity.com/sharedfiles/filedetails/?id=3849397295)|3849397295|Catoverflow|273 订阅 |S 抽屉|否|是|完成 ItemDrawer.dll|0.9.10|深查|
|[LateGameTurbo](https://steamcommunity.com/sharedfiles/filedetails/?id=3848183361)|3848183361|AING2479|836 订阅 |S 悬停缓存|否|是|完成 LateGameTurbo.dll|1.9.0|深查|

### 3.3 复核后未订阅的 18 项

|Mod 名称|Workshop ID|作者|热度证据|功能交集|原有订阅|新增订阅|下载状态|实际版本|调查状态|
|---|---|---|---|---|---|---|---|---|---|
|[原版UI重绘 / Vanilla UI Redraw](https://steamcommunity.com/sharedfiles/filedetails/?id=3851638597)|3851638597|果核._.gh|343 订阅 UI1|B 机器和储藏窗口皮肤，未证实改物品浮窗|否|否|未请求|未取包|详情筛选|
|[MoyuWang's Mod Compatibility & Synergy Patch](https://steamcommunity.com/sharedfiles/filedetails/?id=3851104026)|3851104026|摸鱼王|4754 订阅 周2 QoL1|B 周榜前列，说明集中在其他扩展联动|否|否|未请求|未取包|详情筛选|
|[Pa's Optimizer: Dynamic Compatibility & Extension Pack](https://steamcommunity.com/sharedfiles/filedetails/?id=3853670764)|3853670764|Prototype-alpha|3963 订阅 周3|B 周榜前列，未证实直接改本项目目标|否|否|未请求|未取包|详情筛选|
|[提示框动效兼容层 / Tooltip FX Compat](https://steamcommunity.com/sharedfiles/filedetails/?id=3840110208)|3840110208|レケ|20 订阅 |A 动效和配色，20 订阅|否|否|未请求|未取包|详情筛选|
|[荧光莓鉴定角标 / Wine Berry Quality Badges](https://steamcommunity.com/sharedfiles/filedetails/?id=3830557056)|3830557056|Kamakoto|64673 订阅 |B 荧光莓角标，独立存储品质|否|否|未请求|未取包|详情筛选|
|[后期性能优化 \| Late Game Performance](https://steamcommunity.com/sharedfiles/filedetails/?id=3834616064)|3834616064|AlToCLeF|2591 订阅 |B 描述明确不再重做悬停|否|否|未请求|未取包|详情筛选|
|[储物区性能优化/STORAGE PERFORMANCE](https://steamcommunity.com/sharedfiles/filedetails/?id=3842412419)|3842412419|Kriswu|2253 订阅 |B 开窗与切页预热，未见直接提示接管|否|否|未请求|未取包|详情筛选|
|[Store QoL - Water Scanner Compatibility](https://steamcommunity.com/sharedfiles/filedetails/?id=3834715039)|3834715039|Hadron Vanguard|1863 订阅 |B 扫描仪识别位置，非成分行协议|否|否|未请求|未取包|详情筛选|
|[鉴定规则 Appraisal Rules](https://steamcommunity.com/sharedfiles/filedetails/?id=3831174434)|3831174434|YUKI|12950 订阅 |B 鉴定服务与指南卡|否|否|未请求|未取包|详情筛选|
|[Chinese Font Fix](https://steamcommunity.com/sharedfiles/filedetails/?id=3829501862)|3829501862|Nico|1351 订阅 |B 菜单模组名和说明缺字|否|否|未请求|未取包|详情筛选|
|[鉴定价值显示 Appraisal Value Display](https://steamcommunity.com/sharedfiles/filedetails/?id=3850673192)|3850673192|Vivi|160 订阅 |B 只改鉴定服务标题|否|否|未请求|未取包|详情筛选|
|[估价缓存优化 / Appraisal Cache Optimization](https://steamcommunity.com/sharedfiles/filedetails/?id=3843892181)|3843892181|观布子传奇侦探黑桐谷歌|213 订阅 |B 估值缓存，已选同类悬停样本|否|否|未请求|未取包|详情筛选|
|[荧光莓悬停显示品质](https://steamcommunity.com/sharedfiles/filedetails/?id=3838419518)|3838419518|shenTou|103 订阅 |A 小众单品品质|否|否|未请求|未取包|详情筛选|
|[情报纸条·内容直显 / Slip Tooltip](https://steamcommunity.com/sharedfiles/filedetails/?id=3834182243)|3834182243|湖滩鲨鱼|85 订阅 |A 单类情报纸条|否|否|未请求|未取包|详情筛选|
|[Hover Peek 悬停快览](https://steamcommunity.com/sharedfiles/filedetails/?id=3831409745)|3831409745|RuliC|32 订阅 |A 独立预览，32 订阅|否|否|未请求|未取包|详情筛选|
|[Cromzst’s Tooltip Optimization](https://steamcommunity.com/sharedfiles/filedetails/?id=3842854107)|3842854107|Cromzst|4 订阅 |S 仅 4 订阅，调整估价口径|否|否|未请求|未取包|详情筛选|
|[机器信息滚动 / Tooltip Scroll](https://steamcommunity.com/sharedfiles/filedetails/?id=3844678379)|3844678379|估计无视|2 订阅 |S 仅 2 订阅，机器滚动|否|否|未请求|未取包|详情筛选|
|[Drawer](https://steamcommunity.com/sharedfiles/filedetails/?id=3846274224)|3846274224|BA|20 订阅 |B 窗口自动收边，非 Item Drawer|否|否|未请求|未取包|详情筛选|

### 3.4 异常状态

已订未完成 0，成功下载而无清单或 DLL 0，已确认下架 0。未入选的项目不算下载失败。未找到第二个可核实的同名缩放项目。AquaSense Add-on 所需的 AquaSense 已订阅且已安装，启用状态未证实。其他依赖和分支选择仍以游戏加载日志为准。

## 4. 第三方 Mod 兼容性矩阵

Basic、Get、Adv、Has 分别指 GameItemElement 的四个 Tooltip 方法，Show/Hide 指 OverlayHandler，Source 指 ModSourceHelper.CreateTooltip，Open 指 ModConfigWindow.Open，Bar 指 AddProgressBar，H 指 §8 所列动态 Helper，Early/Late 指 ModInternal 转发的 ModHook 事件。每一行的 B 证据均对应 §3 同 ID 文件。初筛仅判断直接交集，“已确认兼容的具体功能”仅指数据契约或识别条件吻合。

|Mod|版本|共同目标|数据交集|UI 交集|补丁顺序风险|当前结论|证据|建议|
|---|---|---|---|---|---|---|---|---|
|[Item Details / 物品详情](https://steamcommunity.com/sharedfiles/filedetails/?id=3828868413)|0.9.7|Basic、Has、Get/Adv、Show/Hide、Bar、Open、H|结构化条目、净水预测|徽标与格子|高，水龙头后置写回|已确认兼容的具体功能|B TooltipSections.Read、SectionedLayout.Read，协议形状一致|P2-002 双顺序|
|[自由初始特性 / Free Starting Perks](https://steamcommunity.com/sharedfiles/filedetails/?id=3828870935)|0.1.4|无|开局点数|NewGamePerkTooltip|低|无相关功能交集|B NewGamePerksUI.CanStart|无需专项|
|[更好的水商操作体验 \| Better Water Trading](https://steamcommunity.com/sharedfiles/filedetails/?id=3828878417)|1.13.2|Basic、H 水容器及水景|比例、RGB|TMP 成分条|中，标记行顺序|已确认兼容的具体功能|B CompositionApi.Register、Hooks.AddCompositionRow 对得上|P2-003|
|[深空串门：可能是联机的 \| Probably Multiplayer](https://steamcommunity.com/sharedfiles/filedetails/?id=3828909239)|2.9.1|无已证直补|对象状态和交易|对话与商店事件|间接|需要实机验证|B PlayerStore.TryCallNextClient、DismissCurrentClient 等，未见重写物品文本|主客机分别移动容器|
|[更方便的拖动物品 / Easier Item Dragging and Swapping](https://steamcommunity.com/sharedfiles/filedetails/?id=3828914511)|1.0.17|无|拖放改变父项|拖放目标|间接|静态检查未发现明确冲突|B 自带 SwapCore.cs 1692–1742，OnEventPress、StartDrag、EndDrag、Target、Try|P2-007|
|[鉴定助手（Appraisal Assistant）](https://steamcommunity.com/sharedfiles/filedetails/?id=3828921912)|1.1.2|Late 事件|补充鉴定、荧光莓|同一文本|中，追加与折叠|静态检查未发现明确冲突|B HostDriver.Initialize/Shutdown 对称，OnTooltip 调用 AddLine|P2-006|
|[更好的交易显示 EnhancedTradeDisplay](https://steamcommunity.com/sharedfiles/filedetails/?id=3828924760)|v1.0|TooltipManager.Update，非物品 Show|议价、成交|BargainButton 悬停|间接|静态检查未发现明确冲突|B NegociationUIManager.BuildItemRow、Buy/SellItemFromTable|并排核对交易前后原始行|
|[Pen’s Self-Learning Machine](https://steamcommunity.com/sharedfiles/filedetails/?id=3828925546)|1.1.5|Early、Late 事件|机器行|同一文本|中|需要实机验证|B PenSelfLearning.PenMod.OnEnable/OnDisable|查两阶段是否重复|
|[Stock Reroll](https://steamcommunity.com/sharedfiles/filedetails/?id=3828934641)|1.0.9|Open|刷新库存|设置|低|静态检查未发现明确冲突|B StockReroll 的 Open 补丁|核对按 ID 隔离|
|[客户需求高亮 Client Demand Highlight](https://steamcommunity.com/sharedfiles/filedetails/?id=3828938065)|1.3.16|GameItemElement.Validate，非 RichTextElement|需求物品|物品描边|低|静态检查未发现明确冲突|B Core.PatchAll 针对 Validate、UpdateRectTransform 和旋转|观察高亮与图标|
|[小窝特性扩展 / XIAOWO-TradePerks](https://steamcommunity.com/sharedfiles/filedetails/?id=3828949943)|2.0.30|Late、Open|交易特性|设置和附加行|中|需要实机验证|B NativeRuntime.Enable/Disable|核对价格因素|
|[自动换电池 / AutoBatterySwap](https://steamcommunity.com/sharedfiles/filedetails/?id=3828963396)|1.0.21|无已证直补|电池替换|间接|间接|需要实机验证|B AutoBatterySwap.dll，未见共同声明|替换后验容量|
|[［物品生成器］ Item Spawner](https://steamcommunity.com/sharedfiles/filedetails/?id=3829012791)|2.26.1|调用 Get 系列|卡片查物品|自建卡片|嵌套|需要实机验证|B ItemResolver.ReadItem、ItemCardView.LiveTooltip|查 LastItem 被替换|
|[事件显示在卷帘门 Shutter Events](https://steamcommunity.com/sharedfiles/filedetails/?id=3829019153)|1.3.4|无|事件展示|门面|低|无相关功能交集|B ShutterEvents.dll|无需专项|
|[Exchange Preview](https://steamcommunity.com/sharedfiles/filedetails/?id=3829028450)|2.7.1|Basic 后置|交换提示|原 builder|中|静态检查未发现明确冲突|B TooltipPatch.Postfix → TrashTooltip.OnTooltip|比对两种样式的尾行|
|[声望增加显示(Reputation Pop)](https://steamcommunity.com/sharedfiles/filedetails/?id=3829053332)|1.1.0|无|交易声望|独立浮字|低|无相关功能交集|B StoreReputation.OnItemTraded|无需专项|
|[Bai She's All Original Characters Feminized / 白蛇的全角色娘化 1.2.8](https://steamcommunity.com/sharedfiles/filedetails/?id=3829060860)|2.9.18|无|图集|立绘|低|无相关功能交集|B SpriteDict.GetSprite 等|标题版本按清单纠正|
|[Smart Inventory Arrange — Tidy, Grouped Sorting \| 智能仓库排列](https://steamcommunity.com/sharedfiles/filedetails/?id=3829206666)|3.17.84|InventorySortHelper、RichTextGenerator|位置与列表|拖放预览|中|需要实机验证|B Sort/Undo、FacilityDropPreview，涉及提示显示调用|P2-007|
|[幸运特性增强 / Lucky Perk Plus](https://steamcommunity.com/sharedfiles/filedetails/?id=3829223778)|0.1.9|Open|幸运值|设置|低|静态检查未发现明确冲突|B HealthData.GetLuck、Open|只查窗口|
|[议价面板移动到左侧 / Bargain Panel On The Left](https://steamcommunity.com/sharedfiles/filedetails/?id=3829267478)|1.1.0|无|议价|BargainUIManager|低|静态检查未发现明确冲突|B DockToTablet|查边角|
|[鉴定单自动丢弃 Appraisal Slip to Trash](https://steamcommunity.com/sharedfiles/filedetails/?id=3829353625)|1.0.0|无|鉴定后移除|间接|低|静态检查未发现明确冲突|B GiveAppraisalFee|查移除后悬停|
|[Purchase Stay Counter](https://steamcommunity.com/sharedfiles/filedetails/?id=3829360413)|1.0.1|无|所有者、父项|柜台|间接|需要实机验证|B BuyItem、OnItemBought|核对纸色|
|[Pen's Pipette](https://steamcommunity.com/sharedfiles/filedetails/?id=3829409725)|1.2.3|Late 事件|剂量|附加行|中|静态检查未发现明确冲突|B PenPipetteMod.OnCreateTooltipLate|微量和空瓶|
|[【小窝】夜间集装箱拍卖 / Night Container Auction](https://steamcommunity.com/sharedfiles/filedetails/?id=3829429358)|2.1.13|GameItemElement.Validate|箱子|选取、打开|间接|需要实机验证|B OpenContentAction、ValidateSelect|锁箱测试|
|[MOD冲突改键管理器 (多吉) / Mod Hotkey Rebind Manager](https://steamcommunity.com/sharedfiles/filedetails/?id=3829508405)|1.2.3|Input.GetKey/Down/Up|键码|输入|高，读取经过补丁|需要实机验证|B DuojiHotkeyManager.dll 三个 Input 入口|P2-005|
|[【小窝】加急清证 / Express Evidence Cleanup](https://steamcommunity.com/sharedfiles/filedetails/?id=3829803003)|1.0.0|无|人脉操作|独立界面|低|无相关功能交集|B WildNetworkUI.Open|无需专项|
|[Pen's QoL Tweaks](https://steamcommunity.com/sharedfiles/filedetails/?id=3829957165)|1.2.3|Late 事件|标签与附加行|同一文本|中|需要实机验证|B PenLabelerAssistMod.OnEnable/OnDisable|标签去重|
|[万能撤销撤回](https://steamcommunity.com/sharedfiles/filedetails/?id=3830238483)|1.3.0|无已证直补|还原位置|独立反馈|间接|需要实机验证|B DragLifecycle.ReleaseWithoutPlacement、NativeUi.ShowUndoFeedback|撤销后比对数量|
|[化学成分显示](https://steamcommunity.com/sharedfiles/filedetails/?id=3830613479)|1.0|Late 事件|成分分析|同一文本|中|需要实机验证|B ChemicalAnalysisMod.AppendAnalysis|P2-003|
|[深空当铺 · 更好的性能优化 \| Better Performance](https://steamcommunity.com/sharedfiles/filedetails/?id=3831227725)|1.3.31|Show、Show2、上游 Update|可选缓存|预览压制|高|可能依赖加载顺序|B Core.InstallPatches、HoverPeek.BlockTooltipPrefix、FaultTrace.TooltipReads|P2-001/004|
|[更好的液体扫描仪｜Better Liquid Scanner](https://steamcommunity.com/sharedfiles/filedetails/?id=3831472187)|1.2.3|扫描仪 RefreshUI|成分与扫描状态|独立仪器|低|静态检查未发现明确冲突|B ChemScannerUIManager、WaterScannerUIManager，ScannerStartup.Update 有 PatchAll|P2-003|
|[Better Item Tooltips](https://steamcommunity.com/sharedfiles/filedetails/?id=3831053264)|2.5.2|Get/Adv、Show/Hide、Bar、H|捕获文档|同窗接管|高，返回 false|需要实机验证|B ContrabandHatch.ShowStructuredItemTooltip.Prefix、TooltipViews.Show|P2-001|
|[Tooltip Auto Scale](https://steamcommunity.com/sharedfiles/filedetails/?id=3839077271)|1.0.1|Get/Adv、Show、Build|宽度参数|同窗边界|高，后置调比例|需要实机验证|B OverlayShowTooltipFullPatch、ApplyScaleAndBounds|P2-008|
|[Tooltip Delay](https://steamcommunity.com/sharedfiles/filedetails/?id=3849176286)|1.0.2|ItemTooltipHandler.OnEventUpdate|计时与射线|延后显示|高，上游跳帧|可能依赖加载顺序|B ItemTooltipPatch.Prefix 800|P2-004|
|[Item Quick Info](https://steamcommunity.com/sharedfiles/filedetails/?id=3836004383)|1.8.1|InputActionHandler.UpdatePress|默认 Tab|画面标注|同键|需要实机验证|B Settings.Load、UpdatePress，详情说明按住 Tab|P2-005|
|[Cabinet Contents](https://steamcommunity.com/sharedfiles/filedetails/?id=3832650275)|1.0.1|ToggleBackground/FakeBackground|同柜内容|世界图层|间接|静态检查未发现明确冲突|B GameItemElement.Destroy 等|看图标来源与数量|
|[Visible Item Durability](https://steamcommunity.com/sharedfiles/filedetails/?id=3831464547)|0.2.19|ValidateSelect、Open|电量、耐久|物品表面|间接|静态检查未发现明确冲突|B GameSlotInventory.Validate、GameItemElement.Destroy|同物核数|
|[AdvancedUI](https://steamcommunity.com/sharedfiles/filedetails/?id=3833989753)|0.1.2-hotfix.5|Basic、Get 系列、Show/Hide|捕获与独立返回|NativePanel|高，另建面板|可能依赖加载顺序|B Capture.Install/UseStandaloneTooltip/ShowPanel|P2-001|
|[Immersive Item ＆ UI](https://steamcommunity.com/sharedfiles/filedetails/?id=3845689275)|1.3.1|拖动、排序、Open|物品变换|图标缩放|间接|需要实机验证|B ModElement、InventorySortHelper、GameItemElement.RotCW|拖放后核对锚点|
|[Spot On - Appraisals, Labels, Counterfeits & Augs](https://steamcommunity.com/sharedfiles/filedetails/?id=3830080573)|1.1.1|Late 事件|真值与鉴定|附加行|中，混淆标价|需要实机验证|B SpotOn.ModEntry.OnCreateTooltip|P2-006|
|[Storage & Window QoL](https://steamcommunity.com/sharedfiles/filedetails/?id=3839557113)|0.6.9|OnEventUpdate、Open、MachineryTabs|页签和鼠标|多窗口|中|需要实机验证|B PageChips、ScaleHandles、RefreshTabs|P2-005/007|
|[字体大小调节（Font Scale Mod）](https://steamcommunity.com/sharedfiles/filedetails/?id=3829333826)|1.2.0|ApplyTMP|字号|TMP 全局|中|需要实机验证|B FontScaleMod.ApplyTMP IL_00b0 改字号|P2-008|
|[字体大小微调 Font Size Tweak](https://steamcommunity.com/sharedfiles/filedetails/?id=3829308470)|1.1.2|TMP_Text.set_fontSize/Min/Max|字体测量|全局|高|需要实机验证|B TextMeshProUGUI.OnEnable、CustomUIManager.Update|P2-008|
|[字体大小优化 \| Readable Fonts](https://steamcommunity.com/sharedfiles/filedetails/?id=3832924001)|0.2.1|Get/Adv、Show、Validate、H 水容器|测量与缓存|原生层|中|已确认兼容的具体功能|B 控制器名匹配，KeepItemDetailsNative、RegularValidated|P2-008|
|[进阶养鱼提示 \| Advanced Fish Tooltips](https://steamcommunity.com/sharedfiles/filedetails/?id=3831649009)|1.0.19|H 水产、RAS、Open|鱼、生态|补写行与角标|中|需要实机验证|B FishTooltip、CleanupTooltip 前置|P2-006|
|[Power Source Tooltip & Overnight Warnings / 电源信息与过夜警告](https://steamcommunity.com/sharedfiles/filedetails/?id=3832021757)|1.5.3|H 机器与容器|充电速度|容器文字|高，进入被跳过的节|已确认存在局部冲突|B ChargeRateTooltipPatch.Prefix → AddChargeRate|P1-011|
|[箱子悬停优化 · 激进版 \| Chest Hover Optimization (Aggressive Edition)](https://steamcommunity.com/sharedfiles/filedetails/?id=3847764407)|1.0.3|Basic、价值缓存|箱内估价|同一价格|高，缓存不同步|需要实机验证|B ModEntry.OnEnable 注册 BeginTooltip/EndTooltip|P2-007|
|[水质直显 \| Water Quality Tooltip](https://steamcommunity.com/sharedfiles/filedetails/?id=3835745186)|1.2.3|H 水容器、净水器|预报和扫描|三列|高，改写 IL|可能依赖加载顺序|B ContainerTooltipPatch 前后置及 Transpiler|P2-003|
|[储物柜/容器悬停预览 ContainerPeek](https://steamcommunity.com/sharedfiles/filedetails/?id=3829330795)|1.0.1|Basic、Show、Open|嵌套清单|可压制原窗|高|可能依赖加载顺序|B AppendContainerContents、GhostPreviewManager.SuppressTooltip|P2-001/007|
|[物品持有数量提示// Owned Count Tooltip](https://steamcommunity.com/sharedfiles/filedetails/?id=3834562425)|1.1.0|Source 后置|库存统计|尾行|确定晚于建模|已确认存在局部冲突|B TooltipPatch.Postfix IL_008a|P1-010|
|[Evaporator Tooltip Helper / 蒸发器信息提示](https://steamcommunity.com/sharedfiles/filedetails/?id=3833999306)|1.0.1|H 机器|每夜产量|同节|低|静态检查未发现明确冲突|B EvaporationTooltipPatch.Postfix|加模块后比较|
|[浮窗位置优化](https://steamcommunity.com/sharedfiles/filedetails/?id=3834796164)|1.0.0|PixelWindow.Show|坐标|四象限|中|需要实机验证|B StableTooltipSide.dll 参数 Vector2×2、bool|P2-008|
|[性能核心 / Performance Core](https://steamcommunity.com/sharedfiles/filedetails/?id=3842892439)|0.5.3|BuildOrReuseTooltip、Show 等|节流|显示时机|高，多策略|可能依赖加载顺序|B TooltipThrottle.Install、TryC、InstallSelective|P2-004|
|[Client Insight](https://steamcommunity.com/sharedfiles/filedetails/?id=3829670132)|2.3.1|Early 事件|可选真伪|同文本|中|需要实机验证|B PSAugMod.OnEnable/Disable|P2-006|
|[净水器净水预报 Purifier Tomorrow](https://steamcommunity.com/sharedfiles/filedetails/?id=3833455936)|1.0.0|H 净水器|明日纯度|追加行|中|需要实机验证|B PurifierTooltipPatch.Postfix|P2-003|
|[Quick Water Haggling & Filtration Forecast (AquaSense Add-on)](https://steamcommunity.com/sharedfiles/filedetails/?id=3829915087)|0.2.2|H 水容器、标签|过滤预测|多条预测|中|需要实机验证|B TooltipPatch.Postfix、WaterForecastPatch.Prefix，依赖 AquaSense 已有|P2-003|
|[Charge Preview](https://steamcommunity.com/sharedfiles/filedetails/?id=3829888779)|0.2.1|Late 事件|电量|附加行|中|静态检查未发现明确冲突|B ChargePreviewMod 订撤事件|对照电源模组|
|[Better Rat Display](https://steamcommunity.com/sharedfiles/filedetails/?id=3835385518)|1.6.14|H 养殖、Show/Hide、Open|基因|附加面板|高，可选安装|需要实机验证|B TooltipModule.Initialize、ItemDetailsCompat.OwnsLayout|P2-006|
|[Lag Fixes](https://steamcommunity.com/sharedfiles/filedetails/?id=3833260259)|1.1.0|Get/Adv|当前路径计时|无已证旧缓存|中|静态检查未发现明确冲突|B PerfTooltip.TargetMethods、Prefix/Postfix|P2-004|
|[Item Drawer](https://steamcommunity.com/sharedfiles/filedetails/?id=3849397295)|0.9.10|Basic、Late、Open|内部物品、总价|替代 builder|高，内外两次|需要实机验证|B TooltipPatch、Tip.For、Tip.Lines|P2-004|
|[LateGameTurbo](https://steamcommunity.com/sharedfiles/filedetails/?id=3848183361)|1.9.0|Basic、Get/Adv、Show/Hide|文本与估价|快速移动|高，跳过原方法|可能依赖加载顺序|B TooltipValueCache.Install、OverlayTooltipFastMove.Install|P2-004|
|CounterPick · 顾客备货单|1.2.0|ItemMouseDragHandler 等输入|选择和排除物品|TooltipManager 独立提示|间接|静态检查未发现明确冲突|B CounterPick.dll SideButton.OnPointerExit、Exclude.Tick/Exit|查拖动、排除与悬停|

本地安装位置为 `Mods\CounterPick\manifest.xml` 与 `CounterPick.dll`，ID amres.counter_pick。辅助比对 `Modding\CounterPick\src\Chrome.cs` 803–808、`Exclude.cs` 184、205。未假定开发目录和安装二进制完全等价。

## 5. 🔴 P0 硬性阻塞

没有达到 P0 证据标准的发现。没有运行游戏，不能据此排除崩溃、严重遮挡或加载失败。

## 6. 🟡 P1 隐性冲突

下面的“实际行为”指按指定条件能够由实现证明的结果。未将合成输入当作玩家已经遇到的场景。编号独立计根因，P1-010 与 011 发生在不同阶段。

### P1-001 主价数字跨切片重复，右括号后可能丢提示

- **问题类别**　数据与价格，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　Ticket
- **Mod 源码文件**　`src/TicketHeader.cs`
- **具体行号**　TicketHeader:73–93、342–345、442–501、524–554
- **涉及的类及方法**　Ticket.Parts.From、LeadingNumber、SplitPrice、PairFromPlain
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　主价数字跨切片重复，右括号后可能丢提示
- **根本原因**　主价和备注不共享数字消费位置，非键值尾部没有落点
- **完整触发路径**　MakeRow → From → BigPrice 读合并纯文本，SplitPrice 只切首段，右括号之后进 tail
- **最小复现条件**　Value 中给“售价：”后两个不同色 Seg “12”和“34”，另测单段“100（折扣）不可转售”
- **预期行为**　大字 1234 一次，第二例仍见不可转售
- **实际行为或可证明的结果**　第一例大字 1234 而 note 还有 34。第二例 tail 无冒号，extra 为 null，后缀被丢弃
- **影响范围**　Ticket，第三方着色数字、附注
- **是否存在降级机制**　不匹配价格标签时保留普通行，Classic 无此拆解
- **建议修复方向**　用可见字符到 Seg 的映射只切一次，无法拆成完整键值的尾部原样回填
- **修复可能影响的其他模块**　同值标价、每格价、折扣
- **回归验证方案**　增加上述两例以及 -12、0、1,234、带颜色与空格的多段，比较可见字符多重集

### P1-002 小数逗号被当成千分位，分数条会画满

- **问题类别**　数据与价格，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　TextRules
- **Mod 源码文件**　`src/TextRules.cs`、`src/LayoutRows.cs`
- **具体行号**　TextRules:41–47、102–110、180–204、LayoutRows:405–425
- **涉及的类及方法**　TextRules.ParseNumber、Number、Layout.AddFractionBar
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　小数逗号被当成千分位，分数条会画满
- **根本原因**　两个解析器无条件移除逗号
- **完整触发路径**　Group → MakeRow → AddFractionBar → ReadFraction → ParseNumber → Clamp
- **最小复现条件**　非价格数值行“剩余：1,5/10”，来源约定逗号为小数点，打开两项进度条
- **预期行为**　比例 0.15，不能判定时只保留文字
- **实际行为或可证明的结果**　读成 15/10，限制至 1，文字仍为 1,5/10
- **影响范围**　两种风格中由文本生成的条，不改变游戏数值
- **是否存在降级机制**　关闭分数条可绕开
- **建议修复方向**　按来源与 locale 判定，歧义时跳过生成条，两个入口共享规则
- **修复可能影响的其他模块**　耐久去重、升级、基因
- **回归验证方案**　小数逗号和点、千分位、0 分母、负数、带单位对照，无明确地域时不得猜测

### P1-003 同节出现三次以上时后续内容倒序

- **问题类别**　信息捕获和分组，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　Layout
- **Mod 源码文件**　`src/LayoutRows.cs`
- **具体行号**　LayoutRows:98–101、140–155
- **涉及的类及方法**　Layout.MergeSplitSections
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　同节出现三次以上时后续内容倒序
- **根本原因**　从尾向前合并，每次把后块追加至首块尾部
- **完整触发路径**　Group 连续建块 → 先并 C 再并 B
- **最小复现条件**　五行的 Key 为 Mods、Power、Mods、Liquid、Mods，对应三条附加行 A/B/C
- **预期行为**　节内保持 A、B、C
- **实际行为或可证明的结果**　结果 A、C、B。标题与描述例外
- **影响范围**　两种风格，多次追加的有序信息
- **是否存在降级机制**　只有两段时顺序正确，历史 635 项语料未见直接覆盖该三段条件
- **建议修复方向**　从前向后按首见位置稳定合并，保留行对象
- **修复可能影响的其他模块**　后续耐久去重、标题、条与读数的相邻关系
- **回归验证方案**　同节 1/2/3/4 段及相邻标题，断言序列和数量

### P1-004 内容去重误删含物品名的独立信息

- **问题类别**　容器与液体，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　Layout
- **Mod 源码文件**　`src/Layout.cs`、`src/TextRules.cs`
- **具体行号**　Layout:90–99、219–267、TextRules:381–402
- **涉及的类及方法**　Layout.DropContentLists、Names、Captioned
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　内容去重误删含物品名的独立信息
- **根本原因**　短冒号标题只需命中一个名称，量条分支甚至只看前缀
- **完整触发路径**　Collect 有内容 → CaptionList 为真 → Names 需要 1 → RemoveAt
- **最小复现条件**　容器含“电池”，同一提示另有 Info 行“警告：电池过热”
- **预期行为**　保留告警，仅删除已被等价呈现的清单
- **实际行为或可证明的结果**　告警被删除，图标或装箱单无法补回“过热”
- **影响范围**　Ticket、Classic，独立信息、配方和警告
- **是否存在降级机制**　关 ContentsPanel 避开此去重
- **建议修复方向**　限定已知清单来源，校验完整名称、数量和剩余文字，未知行保留
- **修复可能影响的其他模块**　Item Details、ContainerPeek、同名物品
- **回归验证方案**　告警、列表、多组、仅前缀相同、带额外数量差异的行分别断言

### P1-005 子项展示数据变了，内容签名仍然相同

- **问题类别**　缓存及生命周期，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　ContentsInfo
- **Mod 源码文件**　`src/Contents.cs`、`src/Layout.cs`
- **具体行号**　Contents:229–279、303–356、433–478、517–568、Layout:43–64
- **涉及的类及方法**　ContentsInfo.SignatureNow、Level、PowerGauge、LiquidGauge、Layout.Apply
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　子项展示数据变了，内容签名仍然相同
- **根本原因**　指纹读引用哈希、件数及部分当前量，没覆盖上限、名称、分组标签、水质和颜色
- **完整触发路径**　签名重算 → Level 仍 50 → Layout 命中旧 Result → 不再 Collect
- **最小复现条件**　同对象同父文本，机器电池 50/100 调为 50/200，或液体等量换成分。等 0.35 秒以上
- **预期行为**　可见量条变为 25% 或新水质
- **实际行为或可证明的结果**　其他键不变时继续显示 50/100 和 50%。超过节流期仍相同
- **影响范围**　两个样式的内容数据，尤以 Ticket 量条明显
- **是否存在降级机制**　父文本、设置或对象变化可能打破命中
- **建议修复方向**　按快照记录实际渲染依赖或数据版本，保留即时锁检查，避免每帧全读
- **修复可能影响的其他模块**　大仓库开销、页签、Item Details 的 DrawsContents
- **回归验证方案**　固定父 slices 和当前量，仅改每一遗漏项，跨节流窗口复查新数据和锁状态

### P1-006 小余量换算升后会显示为零

- **问题类别**　容器与液体，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　ContentsInfo
- **Mod 源码文件**　`src/Contents.cs`、`src/TicketGrid.cs`
- **具体行号**　Contents:534–557、TicketGrid:1150–1174
- **涉及的类及方法**　ContentsInfo.LiquidGauge、Volume、Ticket.GaugeRow
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　小余量换算升后会显示为零
- **根本原因**　按最大容量选升，固定最多两位小数
- **完整触发路径**　GetCurrentCapacityML → liters 为真 → Volume → Gauge.Amount
- **最小复现条件**　机器液体槽 1 ml / 1000 ml，有效量条
- **预期行为**　显示 1 ml 或 0.001 L
- **实际行为或可证明的结果**　Amount 为 0 / 1 L，Ratio 仍是 0.001，非空可同时有水质说明
- **影响范围**　显示机器分组量条的 Ticket
- **是否存在降级机制**　小于 1000 ml 上限走 ml
- **建议修复方向**　保留毫升级有效精度，必要时切回 ml，当前量和上限同单位
- **修复可能影响的其他模块**　量条宽度、长数字
- **回归验证方案**　0、1、4、5、10、999、1000 ml，最大值 999/1000 分界，正量不得写零

### P1-007 旧卡复用没有重新计算屏幕可用空间

- **问题类别**　Ticket 和 Classic，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　Ticket
- **Mod 源码文件**　`src/Ticket.cs`、`src/TicketBuild.cs`
- **具体行号**　Ticket:96–125、201–204、227–286、352–371、TicketBuild:384–422
- **涉及的类及方法**　Ticket.Show、Reuse、Position、BuildCard
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　旧卡复用没有重新计算屏幕可用空间
- **根本原因**　fit 仅构建时计算，当前卡和八张缓存卡均未比较 room、roomW 或字体环境
- **完整触发路径**　current 或 Reuse 命中 → 跳过 Build → 只夹坐标
- **最小复现条件**　同一父画布、同物同结果同展开状态，卡与侧单实宽 900，父可用宽从 1280 变 700
- **预期行为**　重新适配到 700 以内
- **实际行为或可证明的结果**　旧宽 900 不变，平移合计超出 200 个单位，按当前左缘钳位会从右边溢出。仅指给定几何条件
- **影响范围**　窗口缩小、外部缩放、字体度量变化
- **是否存在降级机制**　父节点重建、布局内容变更可能触发重建
- **建议修复方向**　给 current 和 Reuse 同时加入有效宽高、缩放、字体度量版本，在稳定后重排
- **修复可能影响的其他模块**　装箱单换边、分栏、缓存抖动
- **回归验证方案**　同卡先大后小再放大，冷建与复用边界一致，复测回到旧物品

### P1-008 单色键值的内联图标在估价单中消失

- **问题类别**　Ticket 和 Classic，条件性缺陷
- **证据类型**　A/D
- **可信度**　高，限定于下述路径
- **所属模块**　TextUnits
- **Mod 源码文件**　`src/TextUnits.cs`、`src/LayoutRows.cs`、`src/TicketGrid.cs`
- **具体行号**　TextUnits:127–150、175–195、LayoutRows:367–381、TicketGrid:101–129、331–392、563–567
- **涉及的类及方法**　TextUnits.Plain、Ticket.ValueRich、GridPair
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　单色键值的内联图标在估价单中消失
- **根本原因**　单色快捷路径从纯文本重新生成，sprite 标签被剥掉
- **完整触发路径**　MakeRow 保留源 value → GridPair → PairValue → ValueRich 取 Plain
- **最小复现条件**　普通 Info 单色对`奖励：<sprite index=0> 5`，无条、非升级
- **预期行为**　保留 sprite 与 5
- **实际行为或可证明的结果**　输出只含数字和墨色标签，sprite 不再传给 TMP
- **影响范围**　Ticket 单色数值，非所有纯图标行
- **是否存在降级机制**　多色走 ValueInks，Classic 仍有原 Seg
- **建议修复方向**　有可见 TMP 图元时沿用原段，分离度量用纯文本和渲染用内容
- **修复可能影响的其他模块**　换行、富文本平衡、颜色设置
- **回归验证方案**　同值单色、多色、纯文字与 sprite 对照，检查最终 TMP 输入

### P1-009 价格明细预览被已保存的关闭状态拦截

- **问题类别**　设置与交互，条件性缺陷
- **证据类型**　A
- **可信度**　高，限定于下述路径
- **所属模块**　SettingsPanel
- **Mod 源码文件**　`src/SettingsPanel.cs`、`src/TicketSample.cs`、`src/TicketHeader.cs`
- **具体行号**　SettingsPanel:319–337、361–375、TicketSample:145–159、211–240、TicketHeader:267–281、331–334
- **涉及的类及方法**　SettingsPanel.Read、Ticket.Sample、Price、ShowPriceRow
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　价格明细预览被已保存的关闭状态拦截
- **根本原因**　样本先按草稿添加行，再被全局 Settings.ShowPriceDetails 二次筛掉
- **完整触发路径**　Read 得到 Prices=true → Sample 加两行 → Price 再读全局 false
- **最小复现条件**　当前保存值 false，设置窗草稿切成 true，尚未应用
- **预期行为**　草稿预览显示标价、进价
- **实际行为或可证明的结果**　有主价的两条样例 Pair 均被过滤。仅限草稿和保存值分离窗口
- **影响范围**　估价单示例，不影响已应用的实物数值
- **是否存在降级机制**　应用并重新打开后值一致
- **建议修复方向**　预览使用显式上下文选项，正式路径保留现有开关
- **修复可能影响的其他模块**　预览排版、每格价格
- **回归验证方案**　false→true 与 true→false 交叉，取消、应用、重开，确认真实窗口保存时机

### P1-010 Owned Count 的持有数晚于 Ticket 采样

- **问题类别**　第三方 Mod 兼容性，局部冲突
- **证据类型**　A/B
- **可信度**　高，限定于下述路径
- **所属模块**　TooltipBasicPatch
- **Mod 源码文件**　`src/Patches.cs`、`src/ItemDrawerTooltip.cs`、`src/TicketBody.cs`、`src/Overlay.cs`
- **具体行号**　Patches:83–116、154–162、188–199、ItemDrawerTooltip:62–72、TicketBody:319–330、Overlay:341–362
- **涉及的类及方法**　TooltipBasicPatch.Arrange、DrawerTooltipBuilderPatch.Prefix、Ticket.ModSource
- **关联第三方 Mod 及版本**　物品持有数量提示 / Owned Count Tooltip 1.1.0
- **第三方证据位置**　3834562425，OwnedCountTooltip.dll，TooltipPatch.Postfix IL_000e GetCount，002a/004a 选文案，008a AddLine
- **实际问题**　Owned Count 的持有数晚于 Ticket 采样
- **根本原因**　原版 Source 后置写入发生在最后一次采样之后
- **完整触发路径**　Basic 完成 Layout → 原版 Get/Adv IL_0049 调 Source → 对方后置 AddLine → 0050 Build → Note 仍取早先结果 → Fade
- **最小复现条件**　普通物品，Ticket 成功接管，持有数后置成功写入，显示附加信息
- **预期行为**　数量在估价单中恰好一次
- **实际行为或可证明的结果**　原窗有数量，Ticket 只另查物品模组名，没有从最终文本补此行。抽屉也在 Source 前置已采样
- **影响范围**　持有数这一条，非库存计算
- **是否存在降级机制**　Classic 保持后置追加，未接管时见原窗
- **建议修复方向**　在最终返回前核对可归属的追加范围，不能安全对账就保留原窗，不要再算一遍库存
- **修复可能影响的其他模块**　抽屉、第三方替换 builder、重复来源名
- **回归验证方案**　普通物和机器、数量零和非零、Get/Adv、两种样式分别比对追加次数

### P1-011 Power Source 的充电速度随容器节被跳过

- **问题类别**　第三方 Mod 兼容性，局部冲突
- **证据类型**　A/B
- **可信度**　高，限定于下述路径
- **所属模块**　Helpers
- **Mod 源码文件**　`src/Helpers.cs`、`src/Layout.cs`、`src/TicketBuild.cs`
- **具体行号**　Helpers:48–51、144、176–192、Layout:322–341、TicketBuild:314–341、546–549
- **涉及的类及方法**　Helpers.Prefix/Postfix → Capture.Exit 路径、Ticket.OnSlip
- **关联第三方 Mod 及版本**　Power Source Tooltip & Overnight Warnings 1.5.3
- **第三方证据位置**　3832021757，PowerSourceTooltip.dll，ChargeRateTooltipPatch.Prefix IL_0002，ModEntry.AddChargeRate IL_000f/0020 判断 ID，0041–006d 格式化并 AddLine
- **实际问题**　Power Source 的充电速度随容器节被跳过
- **根本原因**　把容器 Helper 的整个范围当作冗余操作提示
- **完整触发路径**　本方 First 记录起点 → 对方普通 Prefix 补行 → 本方 Last 记终点 → Container → OnSlip=false
- **最小复现条件**　仅两模组，powerblock 或 recharger，对方 Enabled，独立起行
- **预期行为**　每晚充电速度保留一次
- **实际行为或可证明的结果**　该行归 Container 后不进入卡片，内容图标与电量不能替代速度。关闭内容面板也不改变 OnSlip
- **影响范围**　上述两类物品的 Ticket
- **是否存在降级机制**　Classic 遍历 Container，原生显示可见
- **建议修复方向**　仅豁免已确认的原版操作提示，保留同节未知行，避免按作者强行排序
- **修复可能影响的其他模块**　原版双击提示、抽屉、折叠
- **回归验证方案**　两种设备、供电升级前后、ContentsPanel 双状态，速度次数为 1

### P1-012 诊断 Canvas 监听未随模组停用撤回

- **问题类别**　性能与稳定性，健壮性缺陷
- **证据类型**　A
- **可信度**　高，限定于下述路径
- **所属模块**　Stats
- **Mod 源码文件**　`src/Stats.cs`、`src/TicketLog.cs`、`src/ModEntry.cs`
- **具体行号**　Stats:22–41、56–99、TicketLog:37–59、ModEntry:56–66
- **涉及的类及方法**　Stats.Hook、Frame、Ticket.StartProbe、CanvasDone
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　诊断 Canvas 监听未随模组停用撤回
- **根本原因**　匿名预回调和命名回调只订阅，无对应解除，统计入口不检查 Active
- **完整触发路径**　Hook 与 StartProbe 各订一对 → 禁用只清桥接和 UI → Canvas 继续触发
- **最小复现条件**　开 Debug，悬停成功建卡一次，再 OnDisable，画布仍渲染
- **预期行为**　停用后无本模组诊断回调
- **实际行为或可证明的结果**　预回调仍取时间，Stats 在 Debug=true 时仍统计，可能写慢帧日志
- **影响范围**　曾开诊断的会话。守卫避免同一静态实例逐次倍增
- **是否存在降级机制**　关 Debug 让 Frame 早退，但预回调仍在
- **建议修复方向**　改为可撤回的命名委托，停用时对称解绑并重置守卫与窗口计数
- **修复可能影响的其他模块**　重启后的统计完整性
- **回归验证方案**　启用、关诊断、停用、再启用各触发画布，计数应为单份或零

### P1-013 关闭设置后仍可能写共享模块文案

- **问题类别**　Harmony 补丁，健壮性缺陷
- **证据类型**　A
- **可信度**　高，限定于下述路径
- **所属模块**　TooltipBasicPatch
- **Mod 源码文件**　`src/Patches.cs`、`src/Relocalize.cs`、`src/ModEntry.cs`
- **具体行号**　Patches:28–50、92–94、Relocalize:9–53、ModEntry:56–65
- **涉及的类及方法**　TooltipBasicPatch.Prefix、Relocalize.Check
- **关联第三方 Mod 及版本**　无特定依赖
- **第三方证据位置**　不适用
- **实际问题**　关闭设置后仍可能写共享模块文案
- **根本原因**　只检查加载器 Active，配置开关到 Arrange 才判断，本地化直接写共享对象
- **完整触发路径**　Prefix → Check → moduleEffects 查到记录 → 写 displayName、description → Arrange 才早退
- **最小复现条件**　模组仍加载，Enabled=false，首个不同悬停对象，locale 未检查且某效果已有不同名称
- **预期行为**　关闭排版时不改其他消费者读到的文案
- **实际行为或可证明的结果**　在满足条件时共享字段已被替换，未保存原值，效果参数来自固定数组
- **影响范围**　仅文案，未见改动属性计算。其他模组自定义描述有被覆盖可能
- **是否存在降级机制**　无不同名称或缺翻译时跳过
- **建议修复方向**　先判断开关，优先在本模组副本本地化，不要无条件写回全局或覆盖别人新值
- **修复可能影响的其他模块**　语言切换、效果名称和数字
- **回归验证方案**　预置自定义名称及描述，关闭后首次悬停、切语言与重启，断言共享对象不变

## 7. ⚪ P2 实机待验

均为后续测试设计，日志建议中若无现成字段，可用调试器观察。没有在本轮埋点。

### P2-001 双重接管与跳过原 Show

- **证据类型**　A/B/E
- **相关源码及行号**　Patches.cs 137–168、213–225，Overlay.cs 321–365，Ticket.cs 136–159
- **相关第三方 Mod**　Nevermore、AdvancedUI、ContainerPeek、Better Performance
- **已确认的事实**　本方 Show 后置不查 __runOriginal。Nevermore 的 Prefix 在命中文档后自行 Show 并返回 false，AdvancedUI 有独立返回和面板
- **尚未确认的部分**　实际激活分支、谁最后可见
- **风险依据**　后置仍可命中 pendingText，竞争原窗可见性
- **潜在影响**　重叠、空窗或他方结果被遮
- **测试所需物品和场景**　普通物品和带量条机器，连续移动鼠标
- **需要启用的 Mod**　本项目加 Nevermore、AdvancedUI、ContainerPeek、Better Performance，先单独后组合
- **需要调整的设置**　Ticket/Classic，各方图形接管开关
- **逐步复现操作**　先逐个双开，再调换加载顺序，触发预览和退出，最后指向非物品
- **正常结果**　一次一个可读提示，离开即恢复
- **异常判定标准**　双窗、参与者都隐藏或错误残留两帧以上
- **建议观察的日志**　tooltip graphics failed、对方 Report、窗口 alpha 和帧号
- **确认后建议修复方向**　识别明确接管信号后让位，不能一律跳过缓存型 Prefix

### P2-002 水龙头绕过按键显示及徽标闪动

- **证据类型**　A/B/E
- **相关源码及行号**　Patches.cs 231–242，ItemDetailsBridge.cs 70–116，Ticket.cs 249–284、296–335
- **相关第三方 Mod**　Item Details 0.9.7
- **已确认的事实**　AfterHasTooltip 可把 false 改 true，要求 Faucet、LiquidGate 且 TapPurity>0。双方都有后置
- **尚未确认的部分**　运行先后、原方法初值、锚点是否及时
- **风险依据**　本方只对 true 轮询并隐藏，后写者可改回
- **潜在影响**　ShowOnKey 失效或 Toggle 读不到键，徽标错位
- **测试所需物品和场景**　已知纯度水龙头、普通箱
- **需要启用的 Mod**　本项目加 Item Details 0.9.7，先单独后组合
- **需要调整的设置**　ShowOnKey 开，Hold/Toggle 分开，徽标开
- **逐步复现操作**　双顺序，不按键→按→松→换箱→移开
- **正常结果**　水龙头和箱遵守同一可见性规则，徽标跟随
- **异常判定标准**　未按显示、不能唤出、只剩徽标
- **建议观察的日志**　FaucetInfo.HasTooltip、桥接注册、锚点父级
- **确认后建议修复方向**　两方确认可见性策略后再定序，不覆盖其他来源的 false

### P2-003 混合液体条与重复预测

- **证据类型**　A/B/E
- **相关源码及行号**　AquaSense.cs 26–91，ItemDetailsSections.cs 46–77、301–379，Layout.cs 94–96、270–289
- **相关第三方 Mod**　AquaSense、Item Details、Chemical Analysis、Better Liquid Scanner、水质直显及预报扩展
- **已确认的事实**　marker 顺序逐个消费五元组，行少或多没有身份验证，Classic 抽首条，第三方也可改水容器 IL
- **尚未确认的部分**　对方是否改变顺序、扫描后是否产生同文本新数据
- **风险依据**　结构化数据晚于 hash，非有限值没有与 Capture.BarEnd 同等的显式 NaN 分支
- **潜在影响**　成分错配、重复、预测或条异常
- **测试所需物品和场景**　未扫描与已扫描混合瓶、空瓶、净水器
- **需要启用的 Mod**　本项目加 AquaSense、Item Details、Chemical Analysis、Better Liquid Scanner、水质直显及预报扩展，先单独后组合
- **需要调整的设置**　图形条开关、ShowModInfo 开关，Ticket 和 Classic
- **逐步复现操作**　先双开，再分别加入扫描、化学、预测模组，等量换水并重扫
- **正常结果**　名称、量、百分比和条逐项同源，无扫描时遵循来源
- **异常判定标准**　名称互换、旧色、双写、无标记仍改写
- **建议观察的日志**　读 AquaSense 成分失败、区块字段、扫描前后截图
- **确认后建议修复方向**　核对身份与数量，不确定时保留原文，过滤非法比例

### P2-004 抽屉与悬停复用闪烁

- **证据类型**　B/E/F
- **相关源码及行号**　ItemDrawerTooltip.cs 21–78，Patches.cs 154–199，Overlay.cs 67–105、330–349
- **相关第三方 Mod**　Item Drawer、Lag Fixes、LateGameTurbo、Performance Core、Tooltip Delay
- **已确认的事实**　F 有 1.10.2 配抽屉 0.9.7 的反馈。现版 0.9.10 调子项 Basic，Lag Fixes 1.1.0 的 PerfTooltip 是计时，另有原生持有与第三方短路
- **尚未确认的部分**　现行组合能否复现，旧版 Lag Fixes 未取得
- **风险依据**　跳过原方法时 NoteOriginal 不记 Text，替代路径可能失去同一请求
- **潜在影响**　卡片与原窗交替、总价或料斗行丢失
- **测试所需物品和场景**　已入库存放堆叠物的抽屉与相邻普通物
- **需要启用的 Mod**　本项目加 Item Drawer、Lag Fixes、LateGameTurbo、Performance Core、Tooltip Delay，先单独后组合
- **需要调整的设置**　静止、轻移、Shift、两种样式，延迟默认
- **逐步复现操作**　只开抽屉后逐个加入三个优化器，最后测 Delay+Core，每次停留 5 秒并来回切 20 次
- **正常结果**　稳定同一窗口，子物图标和抽屉总价都在
- **异常判定标准**　周期性交替、旧物卡或延迟后不出现
- **建议观察的日志**　帧号、Get/Show 次数、RichText 身份、heldUntil，无异常不能排除
- **确认后建议修复方向**　缓存所有者与原始结果配对，不直接屏蔽现版 Lag Fixes

### P2-005 Tab、切换模式与失焦

- **证据类型**　A/B/E
- **相关源码及行号**　Expand.cs 51–125，Contents.cs 368–430，TicketPacking.cs 65–82
- **相关第三方 Mod**　Item Quick Info、改键管理器、Storage & Window QoL
- **已确认的事实**　默认 Tab 重叠。Poll 一帧只处理首次目标，相同绑定时禁翻页。无显式焦点和设置窗判断
- **尚未确认的部分**　输入是否被上游吃掉、空页后是否能继续
- **风险依据**　页状态在 Hover，更改按键与模式的重置不相同
- **潜在影响**　同键双动作、空页无页码、切物错页
- **测试所需物品和场景**　三页储藏区，第二页空，旁放另一只箱
- **需要启用的 Mod**　本项目加 Item Quick Info、改键管理器、Storage & Window QoL，先单独后组合
- **需要调整的设置**　Shift/Tab、同键、自定义、Toggle、暂停
- **逐步复现操作**　开关设置、切出切回，连按 Tab、切箱后返回并缩减页数
- **正常结果**　每次最多翻一页，实窗页签不变，同键不翻，Toggle 遵从设定
- **异常判定标准**　未按翻页、跨物错页、切回后无法恢复
- **建议观察的日志**　按键帧、当前页与预览页、键位映射
- **确认后建议修复方向**　用目标与帧联合去重，保留用户选定的 Toggle 语义

### P2-006 交易、真假与多来源标签

- **证据类型**　B/E/F
- **相关源码及行号**　LocTemplates.cs 93–128，TicketHeader.cs 39–126、224–335，LayoutRows.cs 159–190
- **相关第三方 Mod**　Item Details、Appraisal Assistant、Spot On、Client Insight、Better Rat Display
- **已确认的事实**　首个价格标签获主位，Condition 去重主要看分数，Item Details 按纯文本映射，同文首次命中优先
- **尚未确认的部分**　特定物品是否产生异义同值或同文，堆叠总价预期优先级
- **风险依据**　纯文本同名、语种与不同属性共享分数
- **潜在影响**　真值混同售价、实际标签或基因信息缺失
- **测试所需物品和场景**　已购堆叠、未鉴定物、滤器、同名不同品质、小鼠
- **需要启用的 Mod**　本项目加 Item Details、Appraisal Assistant、Spot On、Client Insight、Better Rat Display，先单独后组合
- **需要调整的设置**　开真实属性、切折叠、价格明细与语言
- **逐步复现操作**　逐个加来源，对照原始行，鉴定、交易、换角色、展开再收起
- **正常结果**　价格标签与数值成对保留，真实与伪装有区分
- **异常判定标准**　额度被换、非价格入主位、两种不同属性少一行
- **建议观察的日志**　helper ranges、原始 builder、区块 ID、最终文字
- **确认后建议修复方向**　以来源和语义限定去重，优先保留未知信息

### P2-007 整理、撤销与容器可见性

- **证据类型**　A/B/E
- **相关源码及行号**　Contents.cs 78–195、232–345、433–484，TicketPacking.cs 42–82，TicketBody.cs 171–230
- **相关第三方 Mod**　Smart Inventory Arrange、Better Performance、Chest Hover Optimization、CounterPick、ContainerPeek、万能撤销
- **已确认的事实**　短期复用检查旧清单可见性，按 id 与显示名合并，非递归，已锁父容器立即判零
- **尚未确认的部分**　对象替换和锁切换时实际重建帧，其他来源有无主动透视
- **风险依据**　换入同名物、撤销和性能补丁各有时间窗
- **潜在影响**　短暂陈旧、品质合并或锁箱泄露，后者潜在影响高
- **测试所需物品和场景**　空箱、同名不同品质、嵌套锁箱和满仓
- **需要启用的 Mod**　本项目加 Smart Inventory Arrange、Better Performance、Chest Hover Optimization、CounterPick、ContainerPeek、万能撤销，先单独后组合
- **需要调整的设置**　装箱单、格子、Classic，他方透视先关闭
- **逐步复现操作**　悬停时移动、整理、撤销、上锁、解锁，立即及 0.35 秒后复查，离开再进
- **正常结果**　不得从隐藏槽新增显示，件数与范围可解释
- **异常判定标准**　锁后仍显示本模组采集内容，稳定后仍错物
- **建议观察的日志**　contents fingerprint、条目引用及锁状态
- **确认后建议修复方向**　依来源分开显隐，保留安全降级，不遍历打开锁箱

### P2-008 字体、四角与不可拆段

- **证据类型**　A/B/E
- **相关源码及行号**　TicketBuild.cs 384–422、452–532、634–660，Panels.cs 166–195、466–503，Overlay.cs 137–164
- **相关第三方 Mod**　Readable Fonts、Font Scale、Font Size Tweak、Tooltip Auto Scale、浮窗位置优化
- **已确认的事实**　高度先分栏，最后只按宽度缩放。Classic 位置只夹坐标，字体探测有冷却
- **尚未确认的部分**　真实 TMP 宽度、字体替换、Canvas 与 DPI、Validate 是否重置锚点
- **风险依据**　不可拆块过高、主价不折行、Classic 对坐标做加法
- **潜在影响**　边缘截断、行层漂移或反复缩放
- **测试所需物品和场景**　长名长价、长描述、徽标、6 档内容
- **需要启用的 Mod**　本项目加 Readable Fonts、Font Scale、Font Size Tweak、Tooltip Auto Scale、浮窗位置优化，先单独后组合
- **需要调整的设置**　§9 全尺寸与缩放，先单字体再叠自动缩放
- **逐步复现操作**　各角停留，多次 Validate，缩窗后回同一件，比较冷建
- **正常结果**　所有关键数字可读，层不漂移
- **异常判定标准**　超边、字被遮、同物越看越偏
- **建议观察的日志**　[quad]、overlay、矩形与屏幕坐标
- **确认后建议修复方向**　按实测限制高宽，必要时拆块或回退，同时避免二次缩放

### P2-009 窄设置窗及样例高度

- **证据类型**　A/B/E
- **相关源码及行号**　SettingsPanel.cs 193–255、342–451，SettingsStyle.cs 157–169，TicketSample.cs 119–249
- **相关第三方 Mod**　字体模组、同时补 Open 的模组
- **已确认的事实**　横排加宽约 13 个字号，Stack 直接使用剩余高度，标签单行省略
- **尚未确认的部分**　是否可达到负空间，原生窗口有没有约束
- **风险依据**　有侧栏的条件检查组件而不测最终可用宽度
- **潜在影响**　预览不可读、滚动或保存按钮被遮
- **测试所需物品和场景**　窄低窗口、英文长标签
- **需要启用的 Mod**　本项目加字体模组、同时补 Open 的模组，先单独后组合
- **需要调整的设置**　150% 单据、220% 价格、大字号
- **逐步复现操作**　开窗拖滑条，滚到底，切模式和语言，取消、保存并重开
- **正常结果**　控件可操作，最新草稿可辨认
- **异常判定标准**　负字号、预览停止、控件不可达
- **建议观察的日志**　settings panel preview stopped、settings preview
- **确认后建议修复方向**　可用区域不足时退回列表布局，设正值下限

### P2-010 长会话与失败恢复

- **证据类型**　A/B/E
- **相关源码及行号**　Icons.cs 31–39、95–116、231–267，ModEntry.cs 32–65，Helpers.cs 152–192，Fuse.cs 21–43
- **相关第三方 Mod**　动态换图、性能模组与任意会抛异常的 Helper
- **已确认的事实**　图标副本无容量淘汰，失败 null 也缓存，注册前就标完成，Helper 仅正常后置退出
- **尚未确认的部分**　长会话是否累积、第三方内部捕获异常后是否继续写同一 builder
- **风险依据**　外层异常会 Pop，但局部吞错会漏一次 Exit，连续三次熔断本会话有效
- **潜在影响**　失去分组、长期占用、重新启用仍走原窗
- **测试所需物品和场景**　多套图标、读档，独立可控异常夹具留待下一轮
- **需要启用的 Mod**　本项目加动态换图、性能模组与任意会抛异常的 Helper，先单独后组合
- **需要调整的设置**　Debug 开和关各做一组
- **逐步复现操作**　遍历物品后读档、禁用启用，隔离模拟 Helper 部分失败、抛出后被调用方捕获与完整外抛
- **正常结果**　无重复挂点，外抛保留原异常，回退可读，计数趋稳
- **异常判定标准**　后续行全归错节、原窗不可恢复或资源持续增
- **建议观察的日志**　patched n/94、could not patch、连续失败、Unity Profiler
- **确认后建议修复方向**　按证据补对称退出、局部重试和自有纹理释放

## 8. Harmony 补丁交叉对照表

### 8.1 原方法、签名和顺序

A/B。P、O、F、T 分别为 Prefix、Postfix、Finalizer、Transpiler。800 为 First，0 为 Last，未声明一般按 Normal 400。动态行中没有常量的优先级记为未知。优先级只在同一目标、相应补丁阶段内有效，还要考虑显式依赖、同优先级注册先后和条件安装。未取运行时 GetPatchInfo。本方没有 T 或显式 Before/After，所读共同目标中没有确认针对本方 ID 的排序依赖。下表风险栏没有写“已确认”的行均未证实冲突。

- Patches.cs 18–118、137–186、231–243 对应 GameItemElement 的 `RichTextBuilder GetTooltipBasic()`、`RichText GetTooltip()`、`RichText GetTooltipAdvanced()`、`bool HasTooltip()`。Get 与 Adv 都由两组 TargetMethods 展开。
- 120–135 的 Bar 为 `RichTextBuilder RichTextBuilder.AddProgressBar(float,int,RenderHandler.ColorPalette,RenderHandler.ColorPalette,char[],string,bool,bool)`。188–211 的 Source 为 `void ModSourceHelper.CreateTooltip(RichTextBuilder,GameItem)`，Validate 为 `void RichTextElement.Validate()`。
- 213–229、246–267 的 Show 仅为 `void OverlayHandler.ShowTooltip(Vector2,Vector2,RichText,int)`。三参转调和另外的 ShowTooltip2 不能当作三个本方补丁。另有 `void OverlayHandler.HideTooltip()` 和 `CustomUIWindow ModConfigWindow.Open(LoadedMod)`。

|原版方法|本 Mod 补丁|第三方 Mod|对方补丁|优先级|实际交互|结论|问题编号|
|---|---|---|---|---|---|---|---|
|Basic|P800 F0|Item Details|TooltipPipeline.BasicPrefix/BasicFinalizer，HotPathPerf 计时|动态|AddLine 等切片记录与本方外层结束相交。观察异常时是否仍有完整分节|有对接，未证冲突|P2-002/006|
|Basic|P800 F0|AquaSense、Exchange Preview、ContainerPeek|O，分别补成分、垃圾估值、内容行|默认或动态|一般先于本方 F。追加在捕获范围外可落入间隙，容器有去重|看原行及分组|P1-004，P2-003/007|
|Basic|P800 F0|AdvancedUI、Item Drawer|SkipHiddenPrice 等，TooltipPatch.Prefix 和 Late 事件|动态|前者改变采样来源，后者用子项 builder，不能假定原方法跑过|未证冲突|P2-001/004|
|Basic|P800 F0|Chest Hover Optimization、LateGameTurbo|BeginTooltip/EndTooltip，TooltipPrefix/F|动态|估值缓存和原始文本缓存均可减少重新构建|有时序依赖|P2-004/007|
|Get、Adv|P800 O800 O0 F|Nevermore、Tooltip Auto Scale|前者 P/O/F，后者 P/F|声明默认|各有构建上下文，原方法被跳过仍可能拿到有效 RichText|需比返回对象|P2-001/008|
|Get、Adv|同上|Item Details、Readable Fonts、Lag Fixes|TooltipLineWrap 进入退出，字体 O，PerfTooltip.TargetMethods 计时 P/O|计时 800/0|Get 另有 HotPathPerf。换行和缓存处理可能改最终结果，计时本身不证明替换|未证冲突|P2-004/008|
|Get、Adv|同上|AdvancedUI、LateGameTurbo|Capture.Install → UseStandaloneTooltip/ObserveReturn，TooltipValueCache.Install|前者 Begin 800，其余动态|独立结果或缓存可短路。后者 GetTooltipBasicPrefix 名称易误导，需区分返回 RichText 的 Get 和返回 builder 的 Basic|需比最终文档|P2-001/004|
|Has|O ref bool|Item Details|FaucetInfo.AfterHasTooltip O|运行顺序未知|一个可置 false，另一个在有效水龙头上可置 true|可能依赖顺序|P2-002|
|Bar|P/O|Nevermore、Item Details|ChBeginGauge/ChEndGauge，ProgressBarStyle 安装|默认或动态|对同 builder 记录范围和样式，未见本方重写返回值|未证冲突|P2-003/006|
|Validate|O|Readable Fonts|RegularValidated O|声明默认|验证后调整字体与本方按字符找覆盖区的时刻不一定一致|测位置|P2-008|
|Show|O800|Nevermore、AdvancedUI|ShowStructuredItemTooltip.Prefix，ShowPanel 等|后者有 800|前者 IL_002e 调 Views.Show，0033 返回 false。本方仍可能在 O 中画另一张卡|有接管竞争，未证双窗|P2-001|
|Show|O800|ContainerPeek、更好的性能优化|GhostPreviewManager.SuppressTooltip，HoverPeek.BlockTooltipPrefix|后者 800|预览时压制原窗，本方后置没有直接查 __runOriginal|需测预览分支|P2-001|
|Show|O800|Item Details、Better Rat Display|ContentsGrid、TypeBadge、计时，TraitBandsShowPatch O|动态|锚点与徽标需和主卡同步。鼠类还有 Build O|未证冲突|P2-002/006|
|Show|O800|Tooltip Auto Scale、Readable Fonts|OverlayShowTooltipFullPatch P，字体 P|声明默认|改宽度、字体和窗界可能发生在建卡之前或之后|需测重复缩放|P1-007，P2-008|
|Show、Hide|O800、O|Performance Core、LateGameTurbo|TooltipThrottle.Install/TryC/InstallSelective，OverlayTooltipFastMove.Install|按策略安装|前者还探测 BuildOrReuseTooltip，后者可跳过原显示。命中与实际安装分开判|未证冲突|P2-004|
|Hide|O|Item Details、Nevermore、AdvancedUI、Better Rat Display|ContentsGrid/TypeBadge，Hide 前置，NativePanel.Hide，TraitBandsHidePatch O|默认或动态|各自释放独立面板。本方只恢复持有的透明度|检查撤回|P2-001/002|
|Source|P0|Owned Count Tooltip|TooltipPatch.Postfix O|默认|Source 之后的行不在模型里|已确认局部丢行|P1-010|
|Open|O|StockReroll、LuckyPerkPlus、ContainerPeek、Visible Item Durability、Advanced Fish Tooltips、Immersive Item ＆ UI|O|默认|本方检查 Manifest.ID，其他项目自身窗口不会触发本方装饰|未证冲突|P2-009|
|Open|O|XIAOWO-TradePerks、Better Rat Display、Storage & Window QoL、Item Details、Item Drawer|依次 P、P/O、P/O、ConfigSectionRefresh、抽屉安装器|默认或动态|共用窗口生命周期，需确认各方 ID 和父级过滤|未证冲突|P2-009|
|PixelWindow.Show(Vector2,Vector2,bool)|无直接补丁|浮窗位置优化、Tooltip Auto Scale、Storage & Window QoL、Immersive|O，P/O/F，O，P/O|缩放 O 0 After mod.stable_tooltip_side，Storage O 200|间接改变本方读取的原窗几何。此排序约束不作用于 OverlayHandler|需实机|P2-008|
|ItemTooltipHandler.OnEventUpdate|无直接补丁|Tooltip Delay、更好的性能优化、Storage & Window QoL|ItemTooltipPatch.Prefix，FaultTrace 条件 T，窗口交互|Delay 800|延迟或改变上游调用。TooltipReads 查找监听器调用，而当前方法走 BuildOrReuseTooltip，不能从探测代码断言已成功替换|上游风险|P2-004/005|

**状态与结果。** Basic 的 __state 从 false 开始，压栈成功才置 true。F 只在原调用没有异常时 Arrange，finally 对留存抽屉 Detach，否则 Pop，返回原 __exception。自身排版异常交给 Fuse。Bar 起点失败为 −1。Get/Adv 的请求初值 null，O800 只在 __runOriginal 时认领抽屉原始返回，O0 用最终结果 Note，F End。故短路返回不会自动等同于原始抽屉，普通返回仍有用。Basic 若被他方跳过但提供有效 builder，仍可能处理未标记文本。Classic 改 builder 内容，后续持有同一实例的消费者看见改写。Has 是明确改写结果的入口。未找到本方与另一方都返回 false 的两个 Prefix，亦未发现本方两个 Postfix 同时替换 RichText。两个不同对象快速切换应核对 pending、LastItem、frame，而非仅以显示名识别。

**所有者。** 加载器对声明补丁用 `mod.` 拼接下列清单 ID。自建 Harmony 实例需另计。ItemDetails.PatchScope.Shared 用 `item_details`，AquaSense 用 `chiqingsan.water-scan-tooltip`，设置 BuildEntry 用 `chiqingsan.water-scan-settings`，AdvancedUI 主捕获用 `tinyblack.advancedui.prototype.capture`，另有 .tooltip-state 等子实例。Item Drawer 用 `item_drawer.patches`，性能优化用 `chiqingsan.BetterPerformance`，LateGameTurbo 用 `local.LateGameTurbo`。Performance Core 的 Entry.Init 拼接 mod. 与运行时 ID。未见与本项目同名的明确证据。卸载 mod.ID 不保证替其他自建实例卸载，不能跨 ID 全局撤补丁。

|工坊 ID|清单 ID|工坊 ID|清单 ID|
|---|---|---|---|
|3828868413|item_details|3831053264|contraband_hatch|
|3828870935|free_starting_perks|3839077271|cirno9.tooltip_auto_scale|
|3828878417|chiqingsan.AquaSense|3849176286|dbfoxtw.tooltip-delay|
|3828909239|lemocuber_probablymultiplayer|3836004383|dbfoxtw.item-quick-info|
|3828914511|lenchiiii.easier-item-dragging|3832650275|nevermore.cabinet-contents|
|3828921912|kale.appraisal_assistant|3831464547|item_durability_bars|
|3828924760|enhanced_trade_display|3833989753|tinyblack.advancedui.prototype|
|3828925546|Pen_mod_selflearning|3845689275|immersive_item_ui|
|3828934641|nicokobo.stock-reroll|3830080573|spoton|
|3828938065|hollow.clientdemandhighlight|3839557113|mytools.storage_side_by_side|
|3828949943|xiaowo_trade_perks|3829333826|fontscale.player|
|3828963396|local.autobattery|3829308470|sdjybn.fontsize|
|3829012791|item_spawner|3832924001|local.readable-fonts|
|3829019153|shutter_events|3831649009|local.fishkeeping-assistant|
|3829028450|dbfoxtw.exchange-preview|3832021757|power_source_tooltip|
|3829053332|reputation_pop|3847764407|agri_hover_value_cache|
|3829060860|baishe_all_characters_feminized|3835745186|self_mod.water_quality_tooltip|
|3829206666|smart_inventory_arrange|3829330795|ContainerPeek|
|3829223778|lucky_perk_plus|3834562425|owned.count.tooltip|
|3829267478|bargain_panel_left|3833999306|evaporator_tooltip_helper|
|3829353625|appraisal_trash|3834796164|stable_tooltip_side|
|3829360413|purchase_stay_counter|3842892439|psperf.core|
|3829409725|Pen_mod_pipette|3829670132|PSAug|
|3829429358|xiaowo_night_auction|3833455936|self_mod.purifier_tomorrow|
|3829508405|duoji_hotkey_rebind|3829915087|local.water_quick_bargain|
|3829803003|xiaowo_express_evidence|3829888779|probablystolen_charge_preview|
|3829957165|Pen_mod_QoL_Tweaks|3835385518|rat_lens|
|3830238483|universal_undo|3833260259|LagFixes|
|3830613479|chemical_analysis|3849397295|item_drawer|
|3831227725|chiqingsan.BetterPerformance|3848183361|local.LateGameTurbo|
|3831472187|better_liquid_scanner|CounterPick|amres.counter_pick|

### 8.2 动态 Helper 全量核对

本方 Helpers.cs 39–51、152–193 对下列每个方法按 `(RichTextBuilder, GameItem)` 找重载，统一 P800/O0，没有 F。表中 IL 为本机 GameItemElement.GetTooltipBasic 的直接调用偏移。94/94 找到了调用点，这不能证明每次构建都经过所有分支。空白交集记为“—”，表示未识别到专门补丁，无法排除通配扫描。AdvancedUI 的 TooltipProviders 会枚举提供者，Capture.SourceBegin/End 与 MarkFieldSites T 覆盖的具体集合取决于实际启用策略，不能把候选方法都算作已挂补丁。除 P1-011 外，下表同目标未证实冲突。事件订阅者没有自动获得独立的 Harmony 顺序。

|Helpers.cs 行|目标|Basic 调用|节|已识别第三方写入或消费|
|---|---|---|---|---|
|53|GeneralHelper.CreateGeneralItemTooltip|IL_0040|Title|—|
|54|StolenHelper.CreateStolenItemTooltip|IL_00f3|Title|—|
|55|ItemPinHelper.CreatePinnedTooltip|IL_00fa|Title|—|
|56|CommonTooltipHelper.CreateItemTypeTooltip|IL_0101|Title|—|
|57|ToggleAppearanceHelper.CreateToggleAppearanceTooltip|IL_0108|Title|—|
|58|ContrabandHelper.CreateContrabandItemTooltip|IL_010f|Title|—|
|59|BarterHelper.CreateDiscountedBarteringItemTooltip|IL_03c1|Value|—|
|60|BarterHelper.CreateTaggedItemAsPaymentTooltip|IL_03c8|Value|—|
|61|ModInternal.CreateTooltipEarly|IL_03cf|Mods|Early 事件，Client Insight、Pen Self-Learning|
|62|ModInternal.CreateDevTooltipEarly|IL_03e2|Dev|—|
|63|AppraisalHelper.CreateAppraisalTooltip|IL_03e9|Appraisal|Item Details DoubleClickInspect|
|64|AppraisalRankHelper.CreateCertificateTooltip|IL_03f0|Appraisal|—|
|65|PowerHelper.CreatePowerSourceItemTooltip|IL_03f7|Power|Item Details BatteryEnergyLine P0，Nevermore 范围 P/F|
|66|EquipmentHelper.CreateEquipmentTooltip|IL_03fe|Equipment|—|
|67|InspectableHelper.CreateInspectableTooltip|IL_040c|Appraisal|Item Details DoubleClickInspect|
|68|InsCigaretteHelper.CreateDebugTooltip|IL_0413|Dev|—|
|69|InsStampHelper.CreateDebugTooltip|IL_041a|Dev|—|
|70|InsInjectorHelper.CreateDebugTooltip|IL_0421|Dev|—|
|71|RibwichHelper.CreateDebugTooltip|IL_0428|Dev|—|
|72|AppHandHelper.CreateDebugTooltip|IL_042f|Dev|—|
|73|TechnicianBackpackHelper.CreateComplexeEquipmentTooltip|IL_0436|Equipment|—|
|74|TechnicianBackpackHelper.CreateComplexeModuleTooltip|IL_043d|Equipment|—|
|75|TechnicianBackpackHelper.CreateComplexeSystemTooltip|IL_0444|Equipment|—|
|76|UseCountHelper.CreateUseCountItemTooltip|IL_044b|Condition|Nevermore 范围 P/F|
|77|ToolboxHelper.CreateToolboxTooltip|IL_0452|Condition|—|
|78|DebrisHelper.CreateTooltip|IL_0459|Info|—|
|79|ReactorHelper.CreateTooltip|IL_0460|Power|—|
|80|StorageExpansionHelper.CreateTooltip|IL_0467|Machine|—|
|81|MachineStorageCoordinator.CreateTooltip|IL_046e|Machine|—|
|82|HopperHelper.CreateTooltip|IL_0475|Machine|—|
|83|OrganHelper.CreateOrganItemTooltip|IL_0491|Bio|—|
|84|MachineDesequencer.CreateMachineDesequencerTooltip|IL_0498|Machine|—|
|85|MachineBlender.CreateTooltip|IL_049f|Machine|—|
|86|MachineHeatingPlate.CreateTooltip|IL_04a6|Machine|—|
|87|MachineChemFinisher.CreateTooltip|IL_04ad|Machine|—|
|88|MachineAlarm.CreateAlarmTooltip|IL_04b4|Machine|—|
|89|MachineProjector.CreateProjectorTooltip|IL_04bb|Machine|—|
|90|MachineDealMaker.CreateTooltip|IL_04c2|Machine|—|
|91|MachineMoistureFarm.CreateTooltip|IL_04c9|Machine|—|
|92|MachinePurifier.CreateTooltip|IL_04d0|Machine|水质直显 P、Purifier Tomorrow O|
|93|MachineBottlePrinter.CreateTooltip|IL_04d7|Machine|—|
|94|VendingMachineHelper.CreateTooltip|IL_04ec|Machine|—|
|95|VendingFountainHelper.CreateTooltip|IL_04f3|Machine|—|
|96|ScavHelper.CreateTooltip|IL_04fa|Machine|—|
|97|HusbandryHelper.CreateVacuumRobotTooltip|IL_0501|Machine|—|
|98|MachineryHelper.CreateMachineryTooltip|IL_0508|Machine|Item Details MachineBatteryInfo、MachineSpeedLine P/O 与 Add/AddLine，Power Source O、Evaporator O|
|99|MachineProgressHelper.CreateMachineTooltip|IL_050f|Machine|Item Details DefaultStatusPrefix、Nevermore 范围 P/F|
|100|MachineHydroponic.CreateMachineTooltip|IL_0516|Machine|Item Details MachineHydroponicLine P|
|101|MachineDnaManipulator.CreateMachineTooltip|IL_051d|Machine|—|
|102|MachineTurboBoosterAdv.CreateMachineTooltip|IL_052b|Machine|Nevermore 范围 P/F|
|103|CurrentConverterHelper.CreateTooltip|IL_054e|Power|—|
|104|HypertechBatteryHelper.CreateTooltip|IL_0555|Power|—|
|105|MindReprogrammerHelper.CreateTooltip|IL_055c|Machine|—|
|106|PropulsionHelper.CreatePropulsionSystemTooltip|IL_0563|Machine|—|
|107|MachineryHelper.CreateTrashPileTooltip|IL_056a|Info|—|
|108|CanteenHelper.CreateCanteenTooltip|IL_0571|Liquid|—|
|109|WaterFeatureHelper.CreateWaterFeatureTooltip|IL_0578|Liquid|AquaSense O|
|110|WaterHelper.CreateWaterContainerTooltip|IL_057f|Liquid|AquaSense O、Item Details WaterContainerLine.Skip、Readable Fonts P/O、水质直显 P/T/O、AquaSense Add-on O、Nevermore 条件 P/F，P2-003|
|111|IngotPurityHelper.CreateIngotTooltip|IL_0586|Material|—|
|112|DurabilityHelper.CreateIngotTooltip|IL_058d|Condition|Nevermore PsBtuBeforeTested/AfterTested P/O|
|113|GunHelper.CreateTooltip|IL_0594|Weapon|—|
|114|GunModHelper.CreateTooltip|IL_059b|Weapon|—|
|115|LockHelper.CreateLockerContainerTooltip|IL_05a2|Security|—|
|116|LotteryHelper.CreateLotteryTicketTooltip|IL_05b0|Lottery|—|
|117|SecuredContainerHelper.CreateKeyItemTip|IL_05b7|Security|—|
|118|SecuredContainerHelper.CreateSecuredContainerToolTip|IL_05be|Security|—|
|119|HydroponicHelper.CreateSeedItemTooltip|IL_05c5|Plant|Item Details SeedBaseDelta.Reset|
|120|PlantGeneticsHelper.CreateSeedGeneticsTooltip|IL_05cc|Plant|Item Details SeedGenes P0|
|121|PlantGeneticsHelper.CreateDiskTooltip|IL_05d3|Plant|—|
|122|MachineProgressHelper.CreateSourceItemDefaultTooltip|IL_05e1|Machine|—|
|123|LabelerHelper.CreateLabeledItemTooltip|IL_05ef|Label|AquaSense Add-on P|
|124|ModuleHelper.CreateModuleTooltip|IL_05f6|Module|Item Details ModuleItemRows P0|
|125|HusbandryHelper.CreateItemTooltip|IL_05fd|Husbandry|Item Details AnimalGenes.ReplaceStatBlock P0、Better Rat Display 可选 O|
|126|HusbandryHelper.CreateButcherTallyTooltip|IL_0604|Husbandry|—|
|127|LotteryHelper.CreateGamblersCoinTooltip|IL_060b|Lottery|—|
|128|AnimalMarkHelper.CreateTooltip|IL_0612|Husbandry|—|
|129|IngesterHelper.CreateIngesterTooltip|IL_0619|Food|—|
|130|FoodItemHelper.CreateFoodItemTooltip|IL_0620|Food|—|
|131|AnimalCage.CreateTooltip|IL_0627|Husbandry|—|
|132|MachineFridge.CreateTooltip|IL_062e|Machine|—|
|133|MachineFeedDispenser.CreateTooltip|IL_0635|Husbandry|—|
|134|MachineAutoButcher.CreateTooltip|IL_063c|Husbandry|—|
|135|AquacultureHelper.CreateTooltip|IL_0643|Husbandry|Advanced Fish P|
|136|MachineRAS.CreateTooltip|IL_064a|Husbandry|Advanced Fish P|
|137|GutterflowPelletHelper.CreateTooltip|IL_0651|Husbandry|—|
|138|IndustrialFishFeedHelper.CreateTooltip|IL_0658|Husbandry|—|
|139|AugScanner.CreateTooltip|IL_065f|Bio|—|
|140|WineHelper.CreateTooltip|IL_0666|Brew|—|
|141|BlackLampHelper.CreateBlackLampTooltip|IL_066d|Appraisal|—|
|142|ModInternal.CreateTooltipLate|IL_0674|Mods|Late 事件，鉴定助手、Spot On、Item Drawer、Charge Preview、Pen 系、Chemical Analysis、小窝特性|
|143|ModInternal.CreateDevTooltipLate|IL_0687|Dev|—|
|144|ContainerHelper.CreateContainerTooltip|IL_06f0|Container|Power Source P，速度被省略 P1-011|
|145|ScratcherHelper.CreateScratcherTooltip|IL_06f7|Lottery|—|
|146|LotteryHelper.CreateLotteryRedeemTooltip|IL_06fe|Lottery|—|

Capture.Enter/Exit 只把最外层标为一个区间。嵌套时子 Helper 写入归外层，空节不制造正文。Layout.AssignKeys 将边界钳在切片数内，无标记间隙用 GapKey 推断。原版与第三方在同一间隙写入时，单靠顺序不能推断所有者。多行、混色在 SplitLines 分拆后按行归组，纯空白与可见图标必须区分。若内部抛错后被其他代码捕获，缺失 O 可能干扰本帧剩余标记。本帧最终弹栈并不证明当帧标记正确。Helpers.R 先登记序号，再逐个尝试安装，失败保留空位避免整体错序。EnsureHelpers 提前置位，本次启用不自动重试，OnDisable 清标记。查日志 patched n/94、helper not found、could not patch，不能把失败推成必然崩溃。

### 8.3 双向接口核对

- **布局和锚点。** ItemDetailsBridge.cs 14–116 在启用时对 `item_details.tooltip_layout.v1` 注册 `Func<GameItem,int?>`，对 `item_details.tooltip_anchor.v1` 注册 `Func<RectTransform>`，先 Remove 同一委托再 Combine，停用仅撤自身。对方 0.9.7 的 SectionedLayout.Read、ThirdPartyProviders.TryTooltipAnchor 消费。位 1 原生条、2 流式文本、4 内容自绘。无物品、停用、布局或 Ticket 熔断时不宣称接管。内容位要求开内容、非已装物抽屉且签名非零，表示计划绘制，不能保证本帧已经画成。锚点只返回活动卡。反向由对方 Integration.ItemDetailsClient.RegisterTooltipBadge 提供 `item_details.tooltip_badge.v1`，本方读活动 RectTransform。多播 Func 的返回依赖最后一个返回者，多个排版者不能靠 Combine 自动协商。
- **分节。** ItemDetailsSections.cs 10–16、46–103、128–175、301–357 与 ItemDetails.TooltipSections.Listeners/Read、启停路径核对。`item_details.tooltip_sections.v1.watch` 是 Action 监听标记，去重再加，停用 Remove。`item_details.tooltip_sections.v1.read` 由对方发布，按 builder 弱键查找，签名为 `Func<RichTextBuilder,Action<string,Runs,Fields>,bool>`。Runs 为只读七元组列表，依次 string、string、Palette、float、int、Palette、string，Fields 为只读 string→object 字典。换 builder 后旧记录不跟随。缺槽、类型不合或读取失败退回现有文本。watch 的存在不等于一定读到数据。
- **净化预测。** machine-interior 的 rowData 每项为索引、种类、对象。purification 要求合法行号、line、无已有 % 且三整数元组后两项均在 0–10000。只补到唯一同文 Machine 行，除以 100 按语言格式输出两位，ptbr 映射 pt-BR。线程临时状态在 finally 恢复。重复同文宁可不补。一般映射与这种唯一性检查不同，见 P2-006。
- **成分。** AquaSense 1.13.2 的 CompositionApi.Register/Unregister 对 `aquasense.composition.v1` 和版本槽 SetData/清空，Hooks.GetCompositionApiRows 提供 `Func<GameItem,IReadOnlyList<(string,string,string,float,int)>>`。AquaSense.cs 20–100 按名称、量、百分比、比例、RGB 读取。Hooks.AddCompositionRow 产生 `AquaSenseCompositionBar:`，本方在 Ticket 有标记才顺次替换。颜色按 16/8/0 位取，普通越界用 Clamp01，关闭条仍保留文字。缺行或读取异常保留未配对的源行，多余元组不显示。不按名称对齐，不读版本槽，不额外校验 NaN。Classic 的液体侧栏与 Ticket 逐行重写路径不同。对方为单发布者，清空可能影响其他冒用同槽者，未发现实际同槽竞争。
- **三方所有权。** Item Details 管分节和徽标，AquaSense 管成分，鉴定助手经 HostDriver.OnTooltip 向 Late 追加，本方负责排版和原窗透明度。Better Liquid Scanner 的扫描仪界面和 Chemical Analysis 的 Late 行需分别比对。多条预报可能口径不同，不能按数值相同直接去重。CounterPick 的侧按钮和排除交互用独立提示，需在物品退场后观察旧窗。各组合的成功与否均留给 §12。

## 9. UI/UX 专项检查结果

### 9.1 尺寸与四角

**A/D，条件计算。** Panels.cs 491–503 将根 Canvas 两角逆变换到父坐标，无画布取 parent.rect。Ticket.cs 116–118、201–204 使用原窗 localScale 乘 TicketScale。以下假设父坐标与屏幕像素 1∶1、原窗各轴缩放 1、无徽标，列出建卡前可用的逻辑宽×高，向下取整。它们是输入预算，并非测得的卡片尺寸。遇到游戏 UI 缩放、Windows 高 DPI、窗口缩放或不同根画布，应重读取世界角点和两个轴的实际比例，不能再机械乘一次 DPI。

|窗口示例|50%|100%|150%|
|---|---|---|---|
|1280×720|2560×1440|1280×720|853×480|
|1366×768|2732×1536|1366×768|910×512|
|1600×900|3200×1800|1600×900|1066×600|
|1920×1080|3840×2160|1920×1080|1280×720|
|2560×1440|5120×2880|2560×1440|1706×960|
|3840×2160|7680×4320|3840×2160|2560×1440|
|2520×1080 21∶9|5040×2160|2520×1080|1680×720|
|3840×1080 32∶9|7680×2160|3840×1080|2560×720|
|720×900|1440×1800|720×900|480×600|
|1280×480|2560×960|1280×480|853×320|

TicketBuild.cs 384–422、634–660 先乘内部 lift，超高时从粗排转细排并分栏，侧栏阈值为正且行数超过阈值也会分。最后 `fit=min(1,roomW/(主栏总宽+pack.Out))`，局部缩放再除 lift。**宽适配没有独立的高适配兜底。** 例如可用高 480、不可拆首块高 530、总宽小于预算，空栏不会为这个首块再次分割，fit 为 1。仅这块已超 50。此为几何反例，未证明真实物品会生成 530 高的首块，归 P2-008。旧卡缩窗不重新 fit 是独立的 P1-007。

Ticket.cs 227–286 在左右边缘尝试换装箱单方向，先钳右再钳左。下沿不足向上抬，最后再给顶侧徽标腾位置。主卡高加上徽标占位大于可用高时，上下条件不能同时满足。左上看左单换边和徽标，右上看右单及徽标，左下和右下看底部抬升后是否遮住鼠标或顶端。重复测试侧栏从有变无、两页变一页、缩放中不离开和离开后再进。超宽屏增加横向预算，同为 1080 高时不缓解首块过高。记录卡片、装箱单、徽标的世界角点和原窗 alpha，排除仅阴影超界。

### 9.2 布局、输入与设置

|类别|静态证据和判断|后续可观察标准|
|---|---|---|
|估价单|TicketBuild.cs 452–537 的标题宽度上界用 26 倍行高，普通长文按面积估算，TextWidth 上界 22 倍行高。外层取 Max，不将已有宽标题压回 22。PriceSize 最高 2.2 倍。TicketHeader 与 TicketGrid 另测标签、价格、备注、横条、列宽与换行|长名加图标、分类、非本人和多旗标，巨额负值和长描述。观察最大字号下是否压价、标签跨行、列被挤、折叠后虚线或底注孤立。已证 P1-001/008|
|经典布局|LayoutClassic.cs 22–50、62–148、206–264 用 TextUnits.Cell=12。CJK 时空格 5 单位、框线 24，否则均 12。宽度不够先折标签再折值，树线和图标缩进占宽，背景用零宽空格补偿。Swap 清空后加回重新生成的 builder|对比中文、英文、全角数字、货币、连续长串、混色、sprite 和第三方行的字符范围。换字体后等宽假设及覆盖层有偏移风险。Classic 没有与 Ticket 等价的整套折叠和纸色效果|
|字体与色彩|ReadableFonts.cs 15–48 识别 ReadableFonts.Controller，约 2 秒重查，状态变化递增 Version。Boost 1.2、Floor 16.5 与面板实际度量一起看。TicketInk.cs 59、92–113 缓存转换后的颜色。背景、删除线、下划线参与原始签名，Ticket 单色渲染并不逐项复刻原样|不同字体逐个启用再叠缩放，切换浅深纸、40% 透明度、保留原色和纯色模式。检查细字、黑底、对比、价格、行距及底纹。像素结果 E|
|容器内容物|Contents.cs 78–195、433–488 跳过隐藏面板、module/note、空引用与锁后项，只取当前层。空容器没有有效列表。按 identifier＋显示名聚合，每对象至少计 1，品质未独立入键。同名不同 ID 不合并，同 ID 同名不同品质可能合并。符合条件的组内量条单列（一般液体上限 3、电池上限 4，专用电源另判），合并表仍计入。极端总量未见饱和处理|空、1 件、满柜、混合堆、同名异质、嵌套、锁变更、已销毁元素、未知窗口和异常大数。分别比对原始可见件数、类别、行和量条，不能假定递归列出所有后代|
|两种清单|TicketBody.cs 171–230 用列数×行数，省略格统计剩余件数。TicketPacking.cs 56–84、193 默认每档 5 行，分组标题占行，有限空间至少给 3 行，尾部统计剩余种类，保留页号，名称按约 7–13 字宽截断|两者的“更多”单位不同，不能逐数字比较。按同一可见集合重算。翻到空页、末页被移除、单页时看页提示和旧侧栏。过短窗口仍须实测|
|特殊物品|Contents.cs 517–568 对非正容量不造条，量条钳制，数量文字按来源显示。液体色解析失败用后备色，亮色压暗。水质、过滤耐久、储能、种子、动物、净化器走不同路径|0、极小正量、满量、越界、混合液、负数、空比例与 NaN，检查比例与文字一致、过滤器不重复。原始数值不由审计方重算。P1-005/006、P2-003|
|输入交互|Expand.cs 14–124 有 15 组键，默认 Shift 按住、Tab 翻页。失效键回索引 0/3，同键禁翻页且 PageCap 为空。切换模式跨物品保持，改模式和 OnDisable 归零。Contents.cs 382–430 只预览合格非机器 tabs，少于两页不翻，越界回 selected|同帧两物品、暂停、开设置、失焦时松键、鼠标侧键及改键拦截均实测。区分 Toggle 全局保持和页码残留。ShowOnKey 直接读取开关，未订阅 Version 不足以判失效|
|第三方 UI|Overlay.cs 321–398 与 Ticket.cs 136–159 管透明度。对方若主动压制原窗，本方后置仍有机会展示。Tooltip Auto Scale 和浮窗位置优化影响不止一个层级|只允许一个最终主提示，辅助徽标、鼠类带、Classic 侧面板与目标同步。退出、停用、失败和切换非物品后原窗可再次显示|

**设置窗口。** ModEntry.cs 130–155、181–271 共 34 个非标签色设置和 10 个分组颜色。中英 CSV 各 147 个唯一键，两侧键集相符，不能由此保证字宽或语义完全一致。按定义和消费路径归并如下。

|范围|默认与边界|生效路径和限制|
|---|---|---|
|总开关、样式与诊断|启用、Ticket、DebugLog 关|Enabled 在 Arrange 和显示层检查，另见 P1-013。样式切换递增 Version。历史本机 DebugLog 开、CollapsePrices/Contents 关、CollapsePriceFactors 开，不代表出厂值|
|纸张|TicketScale 100〔50–150〕，PriceSize 220〔100–220〕，TicketOpacity 100〔40–100〕，ModsColumnLines 8〔0–30〕|IntOf 取默认或钳制。0 不按行数主动分栏，超高仍可分栏。本人/非本人取 PaperNames 第 1/2 项，TextColors、TagBackground 开，十组 TagColor 各有 TagDefaults|
|内容|图标、图形条、分数条、内容、价格明细、描述、Mod 信息、底注默认开。ContentsLayout 默认装箱单，未知字符串也回装箱单，ContentRows 2〔1–6〕|主条关时依赖条的功能受限，关内容后不画侧单。明细开关不应改变主价。TicketSample 的草稿问题为 P1-009|
|折叠|总开，价、内容、描述默认折，Mod 信息和价格因素默认不折，ShowOnKey 关|与直接隐藏开关区分。按住不能找回已经在 Layout 被过滤的行。未知模式非 Toggle。旧配置多余键不能据其存在判断已接线|
|经典|MaxWidth 46〔30–80〕，TreeLines、LiquidPanel 开|宽度和树线在 Classic 消费，液体面板还要求图形条。未见对每对相互依赖的控件统一设置 interactable，不能把控件可点等同当前模式必定显示|

SettingsPanel.cs 84–87 防同根重复装饰，193–255 依赖 ScrollRect 和布局父级，支持嵌入式预览。并排时加宽 round(12f)+round(f)，字号 f=20 时增加 260。382–443 的堆叠分支每个标题占 round(0.8f×1.6)+6，间距 round(1.2f)，余量为 H−88。H≤88 时二次计算的比例可以非正，实际是否能获得这样的高度需验证。SettingsStyle.cs 157–169 使用省略，255–267 依据 Toggle 修改轨道及滑块。要分别核对滚动到末项、中文长说明、英文长选项、取消后重开、快速调色和预览裁切。窗口结构不符时保留原设置优于半装饰状态。

## 10. 性能及健壮性专项结果

### 10.1 命中条件和失效审计

|所有者|键及有效期|失效与遗漏|
|---|---|---|
|SliceAccess.cs 14–68、Capture.cs 40–65|缓存 FieldInfo，每次对切片数、文本哈希、粗体、斜体、下划线、删除线、换行、前景、背景、下划线色、删除线色累乘 31。相同 builder 或未绑定时再计 Helper 序号和范围、条范围、比例、前背景色|颜色、换行、分节和条已入键，不能复报旧问题。换 builder 不套旧标记。32 位散列无深比较，碰撞仅为理论边界|
|Layout.cs 17–64、120–155、202–215|最多 32 个 GameItem 引用，命中前移。再比较上述 hash、净化签名、ContentsSignature、Settings.Version，并要求非 stress。Classic 另缓存输出 builder|不同引用同名不直接命中。同对象耐久、数量、售价在源切片变化时失效。旧引用复用且所有签名相同会命中。语言代码和所有第三方开关未独立入键。淘汰前保留对象及派生结果|
|Compat.cs 33–46、ItemDetailsSections.cs 33–77、AquaSense.cs 26–52|净化数据未命中为 0，有效为 1＋Before×10001＋After，非零再混入 hash。其他分节匹配和成分重写主要在布局未命中时做|同文本只变净化比例已有保护。若仅变成分 API 值而标记、文本、颜色等均不变，可能仍用旧布局。需联动采样，不能直接认定真实提供者会这样返回|
|Contents.cs 225–355、397–430|8 个签名槽，item、window 引用一致，未满 0.35 秒且旧列表可见性未变可返回。页、页数、仓型、可见子项哈希、件数、量条当前电量或微升量参与重算。换页主动清签名|新加入、移动、出售、删除在短窗内可能延迟，既有锁变化可提前绕开。与超时仍不刷新的 P1-005 区分。缓存只看选定页。空或锁定可返回 0|
|Overlay.cs 18–105、321–362|pending 持有最终文本、布局、外物及展示对象。Show 先比引用，副本需 0–2 帧及非空 QuickEquals。Note 有独立同物复用路径|同引用没有该帧限。旧结果带内容且本帧未重建时复查内容签名，不通过则 Hide。若上次没有内容，不靠此分支发现后加的第一件。快速同文切换和替代返回走 P2-004/007|
|Ticket.cs 87–121、352–435|当前卡看 result、item、sourceItem、full 和 root。8 张留存卡另比 Settings.Version、Card 存活。Keep 清旧版、同源旧结果和超过上限的卡。失败对象按 result、item 短路|换设置通常经重建布局换引用。当前卡不直接比 Version，留存键与当前键均漏可用尺寸。展开状态能分卡，翻页依赖内容签名。失败后同结果不反复建卡。P1-007|
|Panels.cs 27–35、160–188、489–503，TicketBuild.cs 35–65|侧栏依赖布局、物品和尺寸。行高按 TMP 字体引用、字号、CJK。根区缓存窗口与画布引用，重算角点。每次建卡的文本测量按字号和富文本，表格计划按 Block|同字体原地改字距、回退字库、边距或父级，未必换引用。开发与实际字体需分测。局部测量字典不跨所有卡片永久增长|
|LocTemplates.cs 34–63、ReadableFonts.cs 21–39、TicketInk.cs 59–113|模板按 locale，字体控制器按探测时点，墨色转换按 RGB，重设配色时清颜色表|同语言替换词条或字体生效先后须测，切换语言且源文完全不变时，检查已生成标题和提示|
|Icons.cs 31–35、95–179、231–267|裁剪按 sprite 实例 ID，放大缓存拼 ID、倍率、point。pending 延迟处理，失败可记 null|无明确容量淘汰，旧图换内容而实例未变可能继续命中。存档重载或动态换图时查 Unity 已销毁引用。没有堆快照，不判持续泄漏|
|Capture.cs 73–159、Overlay.cs 26–35、TicketBuild.cs 98–145|捕获帧栈按嵌套深度，覆盖图池按使用量，临时文字池上限 300，scratch 限同父。静态引用可跨场景|堆栈非并发结构，正常主线程嵌套与后台并发须区分。同物递归和异物递归均要测最外层释放。峰值留存与无界增长分开看|

### 10.2 热路径和建议

以下调用条件由源码或 IL 可知，开销大小均未测量。优化项不计入问题数。

|位置|实际触发|证据和成本|需分析器确认|最小方向|兼容性代价|
|---|---|---|---|---|---|
|SliceAccess.Hash、Frame.HashMarks|每次真正进入外层 Layout，命中缓存也执行|A，GetValue 多次反射，值类型装箱，切片和标记线性遍历|是，按切片数量分组|先定位取值成本，字段绑定只初始化一次|删颜色、换行、条会重引 1.10.2 已修问题|
|Layout.cs 67–140、LayoutRows.MergeSplitSections、TextUnits.Wrap|新布局|A，拆行、字符串、列表、两层查找与追加，长文本分配，未见该主路径重复构造 Regex 或依赖密集 LINQ，SettingsStyle.InfoLink 为静态 Regex|是，长描述和大量同节|先做保持原序的一遍归组|不能改首节位置或复用仍被旧卡持有的数组|
|Contents.Signature/Collect、ItemDetailsSections.ReadPurification|缓存检查和内容重采样|A/B，可见性检查仍遍历旧项，重算建列表，未命中又采集，桥接读取经过委托|是，比较空柜和满柜|复用同一次有效快照，补画面依赖|跨页或锁变后不得沿用旧清单，不宜再延长时限|
|TicketBuild.cs 57–145、174–179、383–422，Ui.cs|卡片未命中，超高可能再建一次|A，TMP 测量、GameObject、Quads、布局和 Canvas 变化，局部测量及池已减量|是，分开测首次、复用、展开与翻页|按有效尺寸失效，复用同字体同字号同文测量|频繁浮点抖动会重建，过度共用会错宽|
|Panels.cs 67–127、Ticket.cs 227–347、Overlay.cs 321–398|Show/Validate、父级或结果改变|A，角点换算、找徽标、贴图定位，旧根和子对象 Destroy。徽标缺失有父级、子数和 30 帧复查|是，分离 Layout 与 Canvas|只在位置或层级改变时重设|不能压住动态徽标、其它模组的重新排序或 alpha 恢复|
|Icons.Make|首见精灵、倍率或采样变化|A，像素数组、Texture2D、Sprite.Create，临时读取对象有 Destroy。新建纹理与缩放 Sprite 需关注持有周期|是，原生内存和对象数|只对自有副本做有界回收并清失败项|不可销毁游戏 Sprite、共享字体或仍在旧卡上使用的图。未见每帧显式创建独立字体和材质的证据|
|SettingsPanel.cs 260–267、342–458|设置窗 Update|A，轮询控件，预览变化后重新测量绘制和删旧对象|是，连续拖动滑块|相同预览输入不重建，必要时合并同帧变化|应保留草稿、取消和即时回显|
|Stats.cs 23–99、TicketLog.cs 37–59、Layout.cs 129–141|开 Debug 且构建或 Canvas 回调|A，时间戳、格式化、逐物品 Dump。Stats 约每秒检查阈值并有限额，非每帧都写日志。停用未撤委托为 P1-012|回调存在无需，耗时需要|成对订撤，保留限频，分开测试 Debug 开关|清理后重新启用必须重新挂一次|
|Fuse.cs 16–42、Helpers.cs 152–192、Ticket.cs 393–405|异常时|A，部分 catch 静默，反复失败可消耗 CPU。熔断限制布局和卡片异常，不涵盖所有读字段失败|是，记录每目标首错及次数|只在生命周期边界重试失败目标，记录首次失败|重复注册会重复捕获，重试不能吞掉原始异常|

## 11. 用户反馈与历史回归调查

Steam 用户评论时间按北京时间换日，更新记录保留 Steam 页显示日期。只摘述与本项目有关的症状。F 是线索，下面的“已修”限于记录和对应实现，不是本轮实机通过。

|反馈来源|反馈日期|涉及版本|用户描述|现有代码对应位置|当前状态|问题编号|
|---|---|---|---|---|---|---|
|[本项目评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3830180473)|2026-12-12|本项目 1.10.2、抽屉 0.9.7|悬停反复闪，Classic 也发生，停用美化后消失。跟帖称关 Lag Fixes 缓存后恢复|ItemDrawerTooltip.cs 21–78、Overlay.cs 321–362|F，未复现。现下载抽屉 0.9.10 和 Lag Fixes 1.1.0，不能直接延用旧归因|P2-004|
|[Item Drawer 评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3849397295)|2026-12-12|评论未注明|同报悬停冲突，建议从原生入口展示|Patches.cs 137–199|F，同类症状合并计数，待观察实际 builder|P2-004|
|[Item Details 评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3828868413)、[评论所指项目](https://steamcommunity.com/sharedfiles/filedetails/?id=3848183361)|2026-12-10|未注明|顶部徽标闪、内容框短暂出现，反馈者指向 LateGameTurbo|ItemDetailsBridge.cs 70–116、Ticket.cs 249–335|F/B，对方确有快速移动和缓存，症状可能由其他 Mod 引起|P2-002/004|
|[本项目评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3830180473)|2026-12-11|1.10.2 公告前|无价格时其他属性占据价格栏，部分条目只见买价|TicketHeader.cs 73–93、LocTemplates.cs 93–128|A/F，无价格误取已在 1.10.2 按标签和数字过滤。源价格消失与买价优先仍待比对|P2-006，区别 P1-001|
|[本项目评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3830180473)|2026-12-11|1.10.2 公告前|净化器预测缺百分比|ItemDetailsSections.cs 56–77、328–357|A/B，已在 1.10.2 为唯一规范行补充。多预测组合尚未复现|P2-003|
|[本项目评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3830180473)|2026-12-06|未注明|揭示真实属性与图形条、分数条同开时的重复显示线索|LayoutRows.cs 159–190、405–425|F，已有特定去重，不能保证跨来源和多行都适用|P2-006|
|[本项目评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3830180473)|2026-12-04|未注明|看不到种子基因|ItemDetailsSections.cs 301–324、Helpers.cs 53–146|F，1.10.1 记录已修，需原种子与相同开关复查|P2-006|
|[Better Rat Display 评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3835385518)|2026-11-20|未注明|鼠类属性被详情类排版覆盖，换优先顺序仍有差异|TicketGrid.cs 331–392、RatLens.TooltipModule.Initialize|F/B，当前有可选接管和兼容分支，未复现|P2-006|
|[更好的性能优化评论](https://steamcommunity.com/sharedfiles/filedetails/?id=3831227725)|2026-11-06|未注明|讨论 PixelWindow.Show 和设置窗口重叠，后续重新归因|SettingsPanel.cs 193–255、Ticket.cs 227–286|F，归因互相矛盾，静态检查无法确认|P2-008/009|
|[本项目更新记录](https://steamcommunity.com/sharedfiles/filedetails/changelog/3830180473)|2026-12-09|1.10.1|记录修正详情闪烁、徽标、种子、重复耐久和间距|ItemDetailsBridge.cs 70–116、LayoutRows.cs 159–190|已在旧版本处理。与 12 月 12 日的抽屉反馈分开验|P2-002/006|
|[本项目更新记录](https://steamcommunity.com/sharedfiles/filedetails/changelog/3830180473)|2026-12-11|1.10.2|记录加强抽屉、净化预测、锁和样式缓存、透明度恢复与停用清理|Capture.cs 40–65、SliceAccess.cs 47–68、Contents.cs 248–259、ModEntry.cs 56–65|A，能看到对应防护。当前仍存在的容量键遗漏和诊断监听是另两条路径|P1-005/012|

**历史日志 C。** `%USERPROFILE%\AppData\LocalLow\Questing Goose Studio\Probably Stolen\Player.log` 第 34 行为加载，73 和 341 行显示 2026-12-11 的本地 1.10.1 曾启用运行。该会话没有证明本次基线、刚订阅的组合或当前加载顺序。未从评论中推导崩溃。

### 11.1 现有测试能力

- 只读核对 `tests/test.bat` 的 HEADLESS 文件集与 `tests/HeadlessTests.cs`。Widths、Wrapping、Fractions、Templates、Captions、ItemDetailsShapes、PercentLists、NameNumbers、TrailingPercents、ConditionDedup、ItemDetailsPurification、Replay 覆盖字符宽、换行、部分模板规则、数字/百分比、条件去重、净化和分组。PureShim 代替真实类型与环境，不能验真实反射、TMP、游戏物价、Harmony 优先级和画布。回放从进入 Group 的行开始，之前丢行不会因此恢复。
- 仓库本地忽略的 `tests/corpus/rows-ticket.txt` 历史样本有 635 项、18,371 行，62 项有 Container 行，例如第 1021 行的双击操作提示。未见三段分离的同一非标题/描述节直接覆盖 P1-003。不是本次 1.10.2 重新生成的快照。未获得同等完整的 Classic 新样本。
- `Modding/tool/corpus` 既有 40 个文件。历史 `report.txt` 的 635 项有 7 个提醒，含 5 个耐久和 2 个缺条线索。`report-all.txt` 同为 635 项，851 个提示包括长标签等启发式检查。`report-templates.txt` 记录 0 错误，仍有语言差异提示。以上不相加为 Bug，不代表本轮通过。
- `tests/test.bat` 会生成、运行再删除 headless.exe，`tests/accept.bat` 会复制并覆盖语料，`build.bat` 及 dev 入口会生成安装产物。Dev、DumpAll、RowCorpus、Stress、Shots 的导出和压力场景均没有执行。禁止把未经人工核对的输出直接接受为正确答案。

|分层|最小增量用例|通过条件|
|---|---|---|
|纯逻辑|P1-002、003 可直接扩展规则和分组。P1-001、004、006、008 的分割、判重、格式化和标签保真需先暴露最小纯函数或测试接缝|判定输入输出和顺序，不能用快照自证。每一例另跑普通原文对照|
|对象与生命周期|P1-005 的同引用变上限与换水，P1-013 的共享效果快照，P1-012 的事件计数|区分节流期内与期后，检验原对象不变及订撤平衡|
|真实 Harmony 与第三方|P1-010、011 对比原生、Classic、Ticket 的追加位置、次数和内容，补测跳过原调用、异常和嵌套|按实际 owner、阶段、builder 身份核实，零重复零丢行，原异常可见|
|实际 UI|P1-007、009 的旧卡尺寸和草稿对照，加上全部 P2|坐标、按键和逐帧录像共同判定。单元测试不能替代|

## 12. 实机回归测试矩阵

**以下全部未执行。** 后续获准实机测试后，先核对运行日志确为 1.10.2 对照和待验构建，记录 Mod ID、版本、开关、实际补丁顺序、语言、窗口和 UI 比例。表中组合默认含本项目。先只开数据提供者保存原文，再加本项目，两个样式各测，最后逐个引入其他变量。调换顺序另开一组，不能在同组同时改设置、版本与顺序。对照使用同存档副本、相同物品状态和目标位置。优先 R02、R03、R09、R08、R05。

|用例|组合与编号|操作步骤|预期|失败判据|
|---|---|---|---|---|
|R01 基线|仅本项目，P1-001/002/008|原生截取同物的已知/未知、买入/未买、非本人、不可售、零值和大数，分别打开 Ticket 和 Classic、普通和高级提示，折叠再展开|标签、值、单位、颜色意义和可见图元与对应来源相符|无源主价、尾注消失、残留半个数、分数条与来源不符|
|R02 后追加|Owned Count 单开再加本项目，P1-010|普通物、同种多堆、零库存，变动持有数后重悬停，再用抽屉及高级提示|开启 Mod 信息后源行恰好一次|原生 builder 有行但 Ticket 无，或回补后重复|
|R03 容器段|Power Source 单开再加本项目，P1-011|powerblock、recharger 各测一次，升级前后对照，开关内容面板、折叠和 Charge Preview|原始每晚速度保留，实际电量和速度各有归属|仅余电量、重复速度或多出无关操作行|
|R04 双向接口|Item Details，P2-002/006|种子、过滤器、动物和有纯度的水龙头。开按键显示，不按、按下、松开，交换加载顺序再测|不按时隐，按住仅一张，徽标不闪，基因和耐久各一份|绕开按键、双条、悬空徽标|
|R05 混合液|AquaSense，依次加 Item Details、Better Liquid Scanner、Chemical Analysis，P2-003|先测单独配对，再三开。空、单成分、混合、等量换水、净水器、过滤器。观察量、比率、颜色、预测，关图形条后复核|对每个标记和元组，保留原数据及唯一预测|条顺序错、旧色、漏行、百分比加两次|
|R06 预报竞争|AquaSense Add-on 加 AquaSense，再逐个加入水质直显、Purifier Tomorrow、Evaporator，P2-003|比较当下和明日的纯度、量及设备开关，切 Classic 后返回|时间、口径可区分，预报未被误并成当前值|T 后标记与分节错位或者真正的重复|
|R07 鉴定|鉴定助手，另加 Item Details、Spot On、Client Insight，P2-006|未鉴定、伪装、鉴定成功及交易桌切换。对照原生与 Late 文案，分别开关价明细和价格因素|原始估值、建议价、成交价标签清楚，隐藏信息不额外泄出|鉴定值改写主价、同节乱序或已隐藏信息重现|
|R08 双主窗|Nevermore、AdvancedUI、ContainerPeek 逐个配对，再任选两者叠加，P2-001|交换加载顺序，对普通物、机器和箱子快速移动，主动压制原提示并离开|只有一个主要文档，辅助窗跟随，离开后原生恢复|两层、全空、错误透明或截获他方结果|
|R09 抽屉|Item Drawer 0.9.10，逐个加 Lag Fixes 1.1.0、LateGameTurbo、Performance Core、Tooltip Delay，P2-004|空抽屉、堆叠抽屉、带料斗，分别静置 10 秒，再在同名子项之间来回扫。记录 BuildOrReuse、Basic、Show、Hide 的调用帧|子项、总价与料斗信息一致。缓存命中不造成可见层切换|周期闪烁、旧子项、重复建卡。现版无缓存选项时记录缺项，不虚构开关|
|R10 缩放|三种字体模组分别配对，再加 Tooltip Auto Scale 和浮窗位置优化，P1-007、P2-008|按 §9 各窗口尺寸和 50/100/150%，四角、左右中线和底边。游戏 UI 两端、系统 100/150% 环境。静止缩窗、重进旧卡、切中英与长词语言|文字可读、徽标在可用区，缩窗后重新分栏，Classic 图标与文字不相撞|裁切、遮价、上下层错位、旧尺寸不变|
|R11 内容实时性|本项目，后加 Smart Inventory Arrange、更好的性能优化、激进箱子优化，P1-004/005/006、P2-007|空变满、取出最后一件、锁解锁、堆叠、换品质、同电量换上限、1 ml 和等量换水。立即、0.4 秒后及重新悬停对比。分别测装箱单和网格|可见总件数与各页相符。省略单位正确，独立告警保留|解锁仍旧、锁后泄露、速度/量条未更新、正量显示零|
|R12 输入|Item Quick Info、改键管理器、Storage & Window QoL，P2-005|多页柜末页按 Tab，动态删页。再同键绑定、换侧键、按住/切换、Alt-Tab 松开、暂停、打开设置和返回|每次有效按下只翻一页，单页无提示，同键禁翻，未改变真实页。切换状态符合设置|多触发、卡键、越界、旧页继承、同时触发他方动作|
|R13 拖放|CounterPick，再加拖动互换、万能撤销与需求高亮，P2-007|侧按钮、排除、拖出、交换、撤销、出售和移除悬停物，快速扫两个同名不同值样本|侧提示独立，物品消失后不再展示旧卡|错物、幽灵提示、失去可点击性|
|R14 预览|本项目，另加改 Open 的 UI 项，P1-009、P2-009|窄窗、低高、最大字体，先保存关闭价明细，重开勾选，取消后再应用。滚至末项，换纸色、透明度、标签、树线、语言和样式|草稿立即反映，取消恢复，重开与保存一致，所有选项可访问|预览与草稿相反、滚动区被裁、重复装饰|
|R15 其他追加|Advanced Fish、Better Rat Display、Visible Item Durability、Cabinet Contents，P2-006|分别测试 RAS、动物基因、电池和储物柜，再加 Item Details。并列记录原文、角标和最终模型|不同指标不互相覆盖，世界图标和悬停信息一致|同平台多次重复、错误归类、完全没有原字段|
|R16 生命周期|单开和 Item Details 加 AquaSense，P1-012/013、P2-010|记录原始模块名，关 Enabled 后换语言，Debug 开关两态下停用和重启 3 次，悬停中停用，重载存档|共享文案保持，alpha 恢复，令牌和监听各一份，helper 成功计数稳定|停用仍回调、重启失效、重复分节、遗留对象|
|R17 耐久与异常|独立测试环境，P2-010|同一组物品循环至少 30 分钟，固定间隔记录托管与原生对象快照，重载两次。另在测试夹具模拟空引用、嵌套同物/异物、Helper 抛错、跳过原方法、登记失败|缓存升温后趋稳。F 释放栈，原异常保留，故障局部回退|同路径反复无界增长、跨物串行、意外吞错、原窗一直隐藏|

每例记录时间、目标引用或稳定物品标识、源行、实际显示行、异常首帧和恢复帧。对 R08/R09 同步观察 Get/Adv 是否跳原调用、是否返回同一 RichText、Show 时 pending 是否匹配、主窗 alpha 和卡片是否活动。对性能记录相同路径首次和热缓存的 Profiler 采样、Canvas 重建和 GC，不拿全游戏帧时反推单个 Mod 成本。

## 13. 未验证事项与证据缺口

1. **基线和材料。** 已读正式树的 47 个源文件和 2 个测试文件。全文提取后结合调用、分支和字段检索，关键路径逐段复读，未对每一行做形式化证明。检查了 manifest.xml、manifest.dev.xml、Localization/zh.csv、Localization/en.csv、README.md、.gitignore、build.bat 和测试脚本。安装版与开发分支不替代正式树。未比较新旧游戏程序集、未研究迁移。
2. **第三方。** 61 个 Workshop 包和 CounterPick 均可取清单与二进制，未完成订阅或下载 0。工坊包中只有 3828914511 检出随包 C#，其余 60 个按第三方二进制验证，未获得可证明同一构建的完整源码。CounterPick 另有开发源码交叉参考。未选的 18 项只做公开信息筛选，没有取包。动态分派、配置条件、全局扫描、运行时生成方法和实际启停后的补丁列表不能由字符串穷尽。
3. **公开材料。** 对本项目、30 个新增和 8 个原有重点项目共 39 项尝试评论及记录查询。评论接口有空列表和截断，非完整历史。首批可读更新记录包括本项目、Nevermore、Tooltip Auto Scale、Tooltip Delay、Item Quick Info、Cabinet Contents、Visible Item Durability、Immersive Item ＆ UI。其余未全部取得，多次 HTTP 429。讨论区仅部分取到概况，例如[本项目讨论](https://steamcommunity.com/sharedfiles/filedetails/discussions/3830180473)返回 4 个活跃主题，未逐帖验证。没有可靠的第二个同名 Auto Scale ID，不能补列虚构条目。以上缺口不计入缺 DLL 数。
4. **执行限制。** 未取得 1.10.2 实机日志、原始闪烁画面、反馈者同版配置、具体存档和触发物品。未运行编译、语料更新、无头测试、游戏、第三方程序集或动态插桩。本机已有历史材料不能证明新组合通过。各 P1 限给定输入及执行路径，静态可证不等于实际发生频率。所有 P2、屏幕像素、真实焦点、重载、补丁最终顺序及性能需 §12。
5. **变更边界。** 除本报告和 Steam 官方订阅、下载及随之发生的普通维护，没有执行项目、游戏、配置、存档或第三方文件修改。未改变加载顺序，未手动切换启停、取消原有订阅、购买、发布、留言、构建、切分支或提交。Steam 自动维护包括原订阅 Smart Inventory Arrange 的版本变化。

### 正式树文件索引

为便于复核，以下是从 71a6b0e 提取的非空尾行截止行号。按对应路径执行 `git --no-optional-locks show 71a6b0e:src/Patches.cs`，替换冒号后的路径即可。行号与当前工作区可能不一致。

|文件|行|文件|行|
|---|---|---|---|
|src/AquaSense.cs|103|src/Sections.cs|86|
|src/Capture.cs|162|src/SettingsPanel.cs|479|
|src/Compat.cs|104|src/SettingsStyle.cs|313|
|src/Contents.cs|586|src/Shots.cs|108|
|src/Dev.cs|72|src/SliceAccess.cs|88|
|src/DumpAll.cs|477|src/States.cs|219|
|src/Expand.cs|128|src/Stats.cs|102|
|src/Fuse.cs|45|src/Stress.cs|592|
|src/Helpers.cs|195|src/TextRules.cs|419|
|src/Icons.cs|269|src/TextUnits.cs|382|
|src/ItemDetailsBridge.cs|119|src/Ticket.cs|438|
|src/ItemDetailsSections.cs|452|src/TicketBody.cs|370|
|src/ItemDrawerTooltip.cs|81|src/TicketBuild.cs|675|
|src/Layout.cs|499|src/TicketGrid.cs|1334|
|src/LayoutClassic.cs|276|src/TicketHeader.cs|557|
|src/LayoutModel.cs|122|src/TicketInk.cs|163|
|src/LayoutRows.cs|457|src/TicketLog.cs|168|
|src/LocTemplates.cs|145|src/TicketPacking.cs|237|
|src/ModEntry.cs|279|src/TicketPlan.cs|492|
|src/Overlay.cs|605|src/TicketSample.cs|282|
|src/Panels.cs|506|src/TicketTags.cs|224|
|src/Patches.cs|267|src/Ui.cs|195|
|src/ReadableFonts.cs|51|tests/HeadlessTests.cs|520|
|src/Relocalize.cs|66|tests/PureShim.cs|68|
|src/RowCorpus.cs|234|—|—|

## 14. 1.10.3 原子修复任务拆解

以下只规划，不执行。每项限定为一个可独立回退的提交，沿用 C# 5、.NET Framework 4.x、现有构建与测试框架。各自带最小测试，不引入新依赖，不调整 GameVersions 或版本号。P2 未复现前只作为验收场景。

### Task 01：保留晚到的持有数与容器中的独立附加行

- **状态**　已修复（待实机验证）
- **核实与检查**　基于 71a6b0e，核对本机 Assembly-CSharp、Harmony、OwnedCountTooltip 与 PowerSourceTooltip 的 IL。普通和高级入口核对请求、builder 前缀及返回引用，Container 逐行过滤原生提示。临时目录 C# 5 构建、git diff --check 通过；无头断言 140/140（新增 16），本地语料 630/635，另 5 项耐久度差异在基线同样复现。
- **实机待测**　R02 持有数与来源名、R03 每晚速度与操作提示、R08 短路及原窗恢复、R09 抽屉归属与复用。未启动游戏。
- **优先级**　P1，首批
- **关联问题编号**　P1-010、P1-011，观察 P2-001/004
- **任务目标**　让两条已证实丢失的第三方信息各出现一次
- **涉及源码文件**　Patches.cs、ItemDrawerTooltip.cs、TicketBuild.cs，必要时 LayoutModel.cs
- **允许修改的范围**　Source 阶段的只读增量识别、Container 的单行保留规则
- **禁止修改的范围**　不重算库存、电量和玩法，不固定全局加载顺序，不在第三方 DLL 上打补丁
- **建议实现方案**　按请求和 builder 身份区分采样前后，保留可归属新增段。不能证明对应时让原始文档可见。容器只省略明确匹配的原生操作提示，未知行保留。两个入口分别断言
- **需要保持的现有行为**　抽屉内外物区分、原模组来源名、禁用折叠、原异常与 Classic 的后追加
- **与其他任务的依赖关系**　与 05 可能共享 TicketBuild，本任务只管 OnSlip 和分段，先合本任务
- **是否适合并行开发**　可与 02、03、04 并行，和 06 分开修改 Patches.cs 的不同回调
- **独立验收标准**　原生已有的持有数和充电速度在指定设置各显示一次，无重复原生操作提示，退出恢复原窗
- **必须回归的第三方 Mod**　Owned Count、Power Source、Item Drawer、Item Details、Nevermore
- **必要测试**　R02、03、08、09，普通和高级返回、短路及替换 builder
- **推荐中文 Git Commit Message**　修复估价单遗漏持有数和容器充电速度

### Task 02：统一数字消费边界并保留富文本

- **状态**　已修复（待实机验证）
- **核实与检查**　基于 c81c2c6 核对本机 GetTooltipBasic、RichTextBuilder、CultureBootstrap 和 TMP。跨段主价只消费一次，非键值尾注回填，单色富文本保留原段。两入口按线程文化校验分组，de-DE 的 1,5/10 为 15%，原版固定 InvariantCulture 时该输入不画条。临时目录 C# 5 正式和开发构建、git diff --check、完整源码 Ticket 断言 9/9、无头 148/148 通过。
- **语料**　630/635，与基线逐行相同。water_filter 与 water_filter_adv 各 400/400、portable_water_purifier 300/300、hydroreed_filter 250/250、kotton_fabric 1000/1000 均是原有耐久度行从带「标签」的灰字（-1）变为浅青色（89），数值未变，未改期望。
- **实机待测**　未启动游戏。R01 两种样式核对价格、警示、分数条和图元，搭配 Readable Fonts 检查换行。R04 配合 Item Details 检查按键与重复条。R07 配合 Appraisal Assistant、Spot On 对照鉴定前后及交易桌的原价、建议价和明细。
- **优先级**　P1，首批
- **关联问题编号**　P1-001、P1-002、P1-008，观察 P2-006
- **任务目标**　确保可见数字、单位、尾注、图标与量条来自同一份源数据
- **涉及源码文件**　TicketHeader.cs、TextRules.cs、TicketGrid.cs
- **允许修改的范围**　数字区间映射、分数解析与单色值的绘制
- **禁止修改的范围**　不改估值公式，不改原价标签优先级，不加外部解析库
- **建议实现方案**　对合并文本只识别一次数字，映射回原 Seg。未识别尾部保留原样。按已知文化解析，不明分隔符不画推测条。含可见 TMP 标签时保留原图元
- **需要保持的现有行为**　原有报价标签白名单、同价去重、混色、非本人标记、原生交易数据
- **与其他任务的依赖关系**　05 在此后调整 ShowPriceRow 或约定各自只改不同方法
- **是否适合并行开发**　与 01、03、04、06 并行
- **独立验收标准**　分色 12＋34 仅得 1234，警示尾注保留。已知小数逗号环境的 1,5/10 为 15%，sprite 恰好一个
- **必须回归的第三方 Mod**　Appraisal Assistant、Spot On、Item Details、Readable Fonts
- **必要测试**　纯规则与分段用例，R01、04、07，逗号千分位、空行、负数、极长数字
- **推荐中文 Git Commit Message**　修复价格跨段重复、分数解析和单色图标丢失

### Task 03：让分节和清单去重只移除可证明的重复项

- **状态**　已修复（待实机验证）
- **核实与修复**　对照 b5ec1bf 的 Collect、Group 及 Item Details 0.9.7 的 ListRemaining、Names、ReadStack 和中文本地化。正序并入首块，保留标题、描述与条件条规则。仅按中英文内含标题或唯一匹配的机器隔间逐项核对全名和堆叠数，保留独立读数、告警及 ContainerPeek 1.0.1 的锁定和嵌套信息。
- **离线检查**　临时目录正式及 DEVDUMP 编译、git diff --check 通过。无头 153/153，完整源码 Ticket 原 9/9、新增 22/22。历史语料 630/635，五项耐久度差异与基线逐项相同。
- **实机待测**　R01 两种样式核对分节顺序和条件条。R05 配合 Chemical Analysis 检查混合液读数。R11 配合 ContainerPeek、Item Details 检查堆叠、分组、锁定和告警。R15 加 Advanced Fish 核对多次追加的先后及完整性。

- **优先级**　P1，首批
- **关联问题编号**　P1-003、P1-004，观察 P2-006/007
- **任务目标**　保留同节原始顺序和所有独立告警
- **涉及源码文件**　LayoutRows.cs、Layout.cs
- **允许修改的范围**　MergeSplitSections 与 DropContentLists 的判断及对应测试
- **禁止修改的范围**　不改第三方协议、原始清单、物品标识与游戏文案
- **建议实现方案**　正序合并到首次块，保持首块位置。要求完整的清单结构和条目边界，名称子串或量条标题本身不足以删除整行
- **需要保持的现有行为**　标题描述例外、真正重复的列表、条件条专门去重
- **与其他任务的依赖关系**　01 处理最终卡片，03 处理模型形成前的过滤，两者在合并后共同回放
- **是否适合并行开发**　可独立提交，和 01 共用语料需同步期望
- **独立验收标准**　同一键三段仍为 A/B/C，电池过热告警保留，真实冗余清单不重现
- **必须回归的第三方 Mod**　ContainerPeek、Item Details、Advanced Fish、Chemical Analysis
- **必要测试**　分组与判重双向反例，R01、05、11、15，历史语料差异逐项看
- **推荐中文 Git Commit Message**　修复分节合并乱序和容器告警误删

### Task 04：补齐容器展示签名和小容量精度

- **状态**　已修复（待实机验证）
- **依据**　核对本机 Assembly-CSharp.dll，液体当前量 GetCurrentCapacityUL 和上限 GetTotalCapacity 均为微升，按同一单位保留至微升。签名与采集共用名称、面板标签及量条分类和显示逻辑，沿用游戏可见水质与混合色。保留即时锁检查、0.35 秒节流和 8 槽页失效。
- **离线验证**　正式及 DEVDUMP 临时编译、diff 检查、无头 153/153、完整源码 Ticket 31/31 通过。语料 630/635，逐项核对仅原 5 项耐久度差异。ContentsTests 模拟输入跑生产代码，同引用 50/100→50/200 超期为 25%，等量换水、锁与隐藏、空满、零容量、999/1000 ml 分界与微量通过。100 子项含 1 液体，预热后每轮 1 万次重采样，三轮中位约 3.16→8.62 µs/次，窗内 1 万次未重读名称。模拟耗时不代表游戏帧耗。
- **实机重点**　R05/R06 联测 AquaSense、Better Liquid Scanner、Item Details 的混合色、水质与预测分离。R11/R13 加 Smart Inventory Arrange，核对翻页、拖放、锁定及 0.4 秒后量条和总数，检查长数字宽度与大仓库 GC。
- **优先级**　P1
- **关联问题编号**　P1-005、P1-006，观察 P2-003/007
- **任务目标**　同一对象的可见数据变化在重采样后反映到量条
- **涉及源码文件**　Contents.cs，必要时只读扩展内容模型
- **允许修改的范围**　签名中与显示一致的量值、容量、分类、水质、色彩及格式化
- **禁止修改的范围**　不绕开锁定和隐藏过滤，不取消节流，不改变堆叠业务或直接写 tabs
- **建议实现方案**　让量条读取与签名共用相同单位和可见字段。优先简单快照，正余量按毫升或保留三位升。测量新增字段读取成本
- **需要保持的现有行为**　现有 8 槽与页失效、未知类型回退、空槽不造条、同屏清单总数
- **与其他任务的依赖关系**　与 03 约定不改 Layout.cs。与 01 不需要共享 TicketBuild.cs
- **是否适合并行开发**　可独立并行
- **独立验收标准**　同引用 50/100→50/200 超期为 25%，等量换水同步，1 ml 不显示 0，未解锁项始终隐藏
- **必须回归的第三方 Mod**　AquaSense、Better Liquid Scanner、Item Details、Smart Inventory Arrange
- **必要测试**　R05、06、11、13，锁、零容量、超时前后、空转满、极小量及高频采样
- **推荐中文 Git Commit Message**　修复容器容量与水质缓存失效并保留毫升精度

### Task 05：按当前尺寸和草稿刷新估价单

- **状态**　已修复（待实机验证）
- **修复依据**　按本机 PixelWindow、Unity/TMP 和建卡度量路径，当前卡与留存卡共用逻辑宽高、缩放、字体、间距及版本判定，微小抖动与建卡值比较。预览价格行读取 SampleLook 草稿，实物沿用已应用设置。
- **离线验证**　正式及 DEVDUMP 临时编译、diff 检查、无头 153/153、完整源码 Ticket 原 31/31 和容器专项通过。新增模拟验证首项与留存项 1280→700→1280、变矮与恢复、换字体和缩放、重复与抖动、明细双向草稿及实物每格价。语料 630/635，输出与 9f3648e 相同，仅原 5 项耐久度差异。
- **实机重点**　R10 配 Tooltip Auto Scale、Readable Fonts、浮窗位置优化，测同父缩放、窄矮窗四角、含侧单宽 900 缩至 700 后恢复、重进旧卡、换字体及快速换物。R14 加 Storage & Window QoL，测明细双向切换、取消重开、默认值与应用后重开。

- **优先级**　P1
- **关联问题编号**　P1-007、P1-009，观察 P2-008/009
- **任务目标**　缓存命中反映当前可用区域，预览只读同一份草稿
- **涉及源码文件**　Ticket.cs、TicketSample.cs、SettingsPanel.cs、TicketHeader.cs，必要时 TicketBuild.cs 的 Ctx
- **允许修改的范围**　卡片几何键和预览价格明细开关
- **禁止修改的范围**　不重排整个设置页，不替其他模组改缩放，不提前落盘草稿
- **建议实现方案**　统一 current 与 Reuse 的逻辑宽高、测量环境和版本判定，避免浮点抖动。把明细是否可见传入预览上下文，实物仍用已应用设置
- **需要保持的现有行为**　切换展开、八张卡上限、固定场景复用、取消与默认值
- **与其他任务的依赖关系**　先接 02 的价格分割，再核对 01 的 TicketBuild 改动
- **是否适合并行开发**　可先写验收样例，修改共享文件建议串行
- **独立验收标准**　宽 900 的旧卡缩至 700 预算后发生重排，静止帧不持续重建。草稿 false→true 与反向均匹配，取消不污染全局
- **必须回归的第三方 Mod**　Tooltip Auto Scale、Readable Fonts、浮窗位置优化、Storage & Window QoL
- **必要测试**　R10、14，加同父缩窗、换字体、快速换物与重开
- **推荐中文 Git Commit Message**　修复缩窗后旧卡越界和价格明细预览不同步

### Task 06：对称撤回诊断事件并隔离关闭时的文案写入

- **状态**　已修复（待实机验证）
- **修复依据**　核对本机加载器、Harmony、Canvas 和 ModuleEffectHelper。Stats 与 Ticket 分别按需成对订撤，失败回滚，关闭 Debug、Enabled 或停用时清计时。Basic 在查缓存前检查语言，语言变化才递增版本。Layout 在 AssignKeys 后仅加一行，因这里已有本方 Seg 副本和分节键。只替换可核对的英文或已见语言整对原文，未知来源或自定义文案原样保留，不写共享字段。
- **离线验证**　正式及 DEVDUMP 临时编译、diff 检查、无头 153/153、完整 Ticket（含缓存与草稿）及独立容器专项通过。语料 630/635，与 5f958e0 同语料输出逐行一致，仅原五处耐久度差异。生命周期专项模拟配置、Canvas、时钟和翻译，覆盖重复 Init/Enable、三轮启停、Debug 双态、部分挂接失败与重试、第三方监听与桥接、关闭及同物切语言、嵌套异常与熔断。未启动游戏。
- **实机重点**　R04/R16 配 Item Details、AquaSense 查按键、共享文案、悬停停用后原窗 alpha、重启监听与桥接。R09 配 Item Drawer 和性能模组查嵌套与复用。R17 连测至少 30 分钟、重载两次，观察对象数、Helper 计数和异常恢复，P2-010 仅观察。

- **优先级**　P1
- **关联问题编号**　P1-012、P1-013，观察 P2-010
- **任务目标**　停用后没有本方诊断回调，配置关闭时不写共享效果对象
- **涉及源码文件**　Stats.cs、TicketLog.cs、ModEntry.cs、Relocalize.cs，必要时 Patches.cs 的 Basic 前置
- **允许修改的范围**　事件订撤、状态重置、文案读取和配置边界
- **禁止修改的范围**　不撤销其他 owner 的补丁，不覆盖第三方新文案，不扩大为加载器重构
- **建议实现方案**　命名回调或持有委托，幂等 Hook/Unhook，清时间戳和门闩。先查 Enabled，优先在本方副本本地化。若须恢复值，先校验仍为自己写入的版本
- **需要保持的现有行为**　正常调试统计、重新启用再次挂接、原异常传播、桥接按实例注销
- **与其他任务的依赖关系**　和 01 涉及 Patches.cs 的不同回调，最终合并时检查 __state
- **是否适合并行开发**　可并行准备，冲突时 01 先合
- **独立验收标准**　启停三轮后活动监听各一份，停用为零。关闭后切语言保留第三方自定义描述，原窗恢复
- **必须回归的第三方 Mod**　Item Details、AquaSense、Item Drawer、性能模组
- **必要测试**　R04、09、16、17，重复 Init/Enable、首次失败、熔断及异常返回
- **推荐中文 Git Commit Message**　修复停用后诊断监听残留并隔离共享文案写入
