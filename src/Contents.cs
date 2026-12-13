using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;

namespace SectionedTooltips
{
    /// 容器里的同一种物品：显示成一个带数量的格子。
    internal sealed class ContentEntry
    {
        public GameItem Item;
        public string Name = "";
        /// GameItem.name：和显示名不同时，其他模组按这个名字列物品。
        public string RawName = "";
        public int Count;
    }

    /// 机器的电池，或面板里的液体容器：显示为量条，不是格子。
    internal sealed class Gauge
    {
        public GameItem Item;
        public string Name = "";
        public string RawName = "";
        public float Ratio;
        /// 量文本，如 "55 / 100"、"6 / 6 L"。
        public string Amount = "";
        /// 玩家能看到的水质等级（如"基础水"）；未知或不是水时为空。
        public string Note = "";
        public Color Fill;
        /// 电池是电量，其余都是液体。
        public bool Power;
    }

    /// 一个隔间：整个容器，或机器的一个面板（"输入"、"芯片"、"输出"）。
    internal sealed class ContentGroup
    {
        /// 面板自己的标题；普通容器为空。
        public string Label = "";
        public readonly List<ContentEntry> Entries = new List<ContentEntry>();
        /// 这里的电池和液体容器，画成量条而不是格子。
        public readonly List<Gauge> Gauges = new List<Gauge>();
        public int Total;
    }

    /// 容器里装了什么，供内容物面板使用。只算玩家打开容器能看到的：上锁、密封、锁后物品都不算。
    internal sealed class ContentsInfo
    {
        public readonly List<ContentGroup> Groups = new List<ContentGroup>();
        /// 所有分组按种类合并后的列表（经典风格只画一个网格）。
        public readonly List<ContentEntry> Entries = new List<ContentEntry>();
        /// 所有分组的量条。
        public readonly List<Gauge> Gauges = new List<Gauge>();
        public int Total;
        /// 扩建后有几个标签页的储藏区：现在显示的是第几页（从 1 起）、一共几页；只有一页时都是 0。
        public int Page, Pages;

        // 不是玩家填的储物面板：模组槽和备注槽。电池面板只用来读量条。
        private static readonly string[] SkippedRoles = { "module", "note" };
        private const string PowerRole = "power";
        private const string PowerTag = "power_source_item";
        private const string EnergyTag = "power_source_item_energy";
        private const string MaxEnergyTag = "power_source_item_max_energy";
        /// 一个面板里液体容器超过这个数（一整架瓶子）就还是画格子。
        private const int MaxLiquidGauges = 3;
        private const int MaxBatteryGauges = 4;

        /// 一个隔间的物品，以及能不能画成量条（机器的面板可以）。
        private sealed class Part
        {
            public string Label = "";
            public List<GameItem> Items;
            public bool Power;
            public bool Gauged;
            public bool LiquidGauges, BatteryGauges;
            public bool[] HiddenItems;
        }

        /// 物品的各个隔间和里面的物品，按游戏自己的窗口布局：机器一个面板一个隔间，其他容器整体算一个。
        private static List<Part> Compartments(GameItem item)
        {
            if (item == null) return null;
            try
            {
                // 先读 contentWindow / isLocked（廉价字段访问），非容器或已上锁窗口直接快速返回，避免不必要的锁标签检查与分配。
                PixelWindow window = item.contentWindow;
                if (window == null) return null;
                // 两套锁开锁前都会把窗口标成 isLocked：LOCK_TYPE（保险箱/枪柜，走 Lock）与
                // LOCKED_CONTAINER_TAG（物资箱/安全箱等，走 LockUpContainer）。不能只看
                // IsCurrentlyLocked：它要求物品已拥有（IS_OWNED_TAG），商店货架上还没买的
                // 箱子会被当成“没锁”，我们抢走内容物、又因 ITEM_BEHIND_LOCK_TAG 一件都画不
                // 出来，等于把 Item Details 的密封箱透视封死。
                if (window.isLocked) return null;
                if (LockHelper.IsCurrentlyLocked(item)) return null;

                List<Part> list = null;
                PixelElement root = window.childElement;
                MachineryPanelRow row = root as MachineryPanelRow;
                // 面板行本身也算储物，所以在这里停止收集，逐个面板读。机器每个面板一个隔间；其他用面板布局的（加了扩容的储物区、一个槽一个面板的工具箱）整体算一个隔间。
                if (row != null)
                {
                    bool machine = item.IsGameItemType("MACHINE");
                    IReadOnlyList<MachineryPanel> panels = row.Panels;
                    if (panels == null) return null;
                    List<GameItem> all = null;
                    bool powered = false;
                    for (int i = 0; i < panels.Count; i++)
                    {
                        MachineryPanel panel = panels[i];
                        if (panel == null || panel.isHidden || Array.IndexOf(SkippedRoles, panel.role ?? "") >= 0) continue;
                        bool power = panel.role == PowerRole;
                        if (power && !machine) continue;
                        // 储藏区扩建后面板里是几个标签页：只取当前选中的那页，和玩家打开窗口看到的一样。机器照旧全取。
                        List<GameItem> items = ItemsIn(panel.content, false, !machine);
                        if (power) powered = true;
                        if (items == null || items.Count == 0) continue;
                        if (machine)
                        {
                            if (list == null) list = new List<Part>();
                            list.Add(new Part { Label = LabelOf(panel), Items = items, Power = power, Gauged = true });
                        }
                        else
                        {
                            if (all == null) all = items;
                            else all.AddRange(items);
                        }
                    }
                    if (all != null && all.Count > 0)
                    {
                        if (list == null) list = new List<Part>(1);
                        list.Add(new Part { Items = all });
                    }
                    // 有些机器的电池放在单独的槽里，不在 "power" 面板。
                    if (machine && !powered)
                    {
                        GameSlotInventory slot = MachineHelper.GetBatterySlot(item);
                        GameItem battery = slot != null && slot.childItems != null && slot.childItems.Count > 0 ? slot.childItems[0] : null;
                        if (battery != null)
                        {
                            if (list == null) list = new List<Part>(1);
                            list.Insert(0, new Part { Items = new List<GameItem> { battery }, Power = true, Gauged = true });
                        }
                    }
                }
                else
                {
                    // 只取储物（可能是几个网格，比如金库）：不包括武器的弹匣槽。
                    List<GameItem> items = ItemsIn(root, true, !item.IsGameItemType("MACHINE"));
                    if (items == null || items.Count == 0)
                    {
                        GameGridInventory inv = window.child as GameGridInventory;
                        if (inv != null && inv.childItems != null && inv.childItems.Count > 0)
                        {
                            for (int i = 0; i < inv.childItems.Count; i++)
                            {
                                GameItem child = inv.childItems[i];
                                if (child == null) continue;
                                if (items == null) items = new List<GameItem>(inv.childItems.Count);
                                items.Add(child);
                            }
                        }
                    }
                    if (items != null && items.Count > 0)
                    {
                        list = new List<Part>(1);
                        list.Add(new Part { Items = items });
                    }
                }
                return list != null && list.Count > 0 ? list : null;
            }
            catch { return null; }
        }

        /// element 下面的物品；gridsOnly 时只有全都是网格才返回；selectedTab 时有标签页的只取当前页。空时返回 null 避免分配。
        private static List<GameItem> ItemsIn(PixelElement element, bool gridsOnly, bool selectedTab)
        {
            if (element == null) return null;
            // 游戏的 CollectSelectedTabStorage 遇到普通网格什么都不收，所以只在是标签页时自己换成当前页。
            MachineryTabs tabs = selectedTab ? element as MachineryTabs : null;
            if (tabs != null) element = tabs.GetPage(Shown(tabs));
            if (element == null) return null;
            List<GraphNodeStorage> storages = MachineryContainerUtils.Collect(element);
            if (storages == null || storages.Count == 0) return null;
            List<GameItem> items = null;
            for (int i = 0; i < storages.Count; i++)
            {
                if (gridsOnly && !(storages[i] is GameGridInventory)) return null;
                GameInventory inv = storages[i] as GameInventory;
                if (inv == null || inv.childItems == null || inv.childItems.Count == 0) continue;
                for (int j = 0; j < inv.childItems.Count; j++)
                {
                    GameItem child = inv.childItems[j];
                    if (child == null) continue;
                    if (items == null) items = new List<GameItem>();
                    items.Add(child);
                }
            }
            return items;
        }

        /// 面板标题去掉末尾的冒号（"输入：" 变成 "输入"）。
        private static string LabelOf(MachineryPanel panel)
        {
            try
            {
                string s = panel.label != null ? panel.label.GetText() : null;
                return string.IsNullOrEmpty(s) ? "" : TextUnits.Plain(s).Trim().TrimEnd(':', '：').Trim();
            }
            catch { return ""; }
        }

        private static bool Hidden(GameItem child)
        {
            try { return child == null || child.IsTag(LockHelper.ITEM_BEHIND_LOCK_TAG); }
            catch { return true; }
        }

        private struct SigEntry
        {
            public GameItem Item;
            public PixelWindow Window;
            public List<Part> Parts;
            public int Sig;
            public float At;
        }

        private const int SigCacheSize = 8;
        private static readonly SigEntry[] sigCache = new SigEntry[SigCacheSize];
        private static int sigCount;
        /// 同一个物品的指纹缓存多久（秒）。
        private const float SignatureEvery = 0.35f;

        /// 没有可见内容物时返回 0。储物结构按 0.35 秒更新；锁定状态每次重新确认。
        internal static int Signature(GameItem item)
        {
            if (item == null) return 0;
            PixelWindow window;
            try
            {
                window = item.contentWindow;
                if (window == null) return 0;
                if (window.isLocked || LockHelper.IsCurrentlyLocked(item))
                {
                    InvalidateSignature(item);
                    return 0;
                }
            }
            catch { return 0; }

            float now = UnityEngine.Time.unscaledTime;
            int found = -1;
            for (int i = 0; i < sigCount; i++)
            {
                if (!ReferenceEquals(sigCache[i].Item, item)) continue;
                found = i;
                if (ReferenceEquals(sigCache[i].Window, window) && now - sigCache[i].At < SignatureEvery
                    && SameVisibility(sigCache[i].Parts))
                {
                    int cached = sigCache[i].Sig;
                    PromoteSig(i);
                    return cached;
                }
                break;
            }
            long t0 = Stats.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            List<Part> parts = Compartments(item);
            int sig = SignatureNow(item, parts);
            if (t0 != 0L) Stats.Fingerprint((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency);
            SigEntry entry = new SigEntry { Item = item, Window = window, Parts = parts, Sig = sig, At = now };
            if (found >= 0)
            {
                sigCache[found] = entry;
                PromoteSig(found);
            }
            else
            {
                int slot = sigCount < SigCacheSize ? sigCount++ : SigCacheSize - 1;
                for (int i = slot; i > 0; i--) sigCache[i] = sigCache[i - 1];
                sigCache[0] = entry;
            }
            return sig;
        }

        private static void PromoteSig(int index)
        {
            if (index <= 0) return;
            SigEntry e = sigCache[index];
            for (int i = index; i > 0; i--) sigCache[i] = sigCache[i - 1];
            sigCache[0] = e;
        }

        private static void InvalidateSignature(GameItem item)
        {
            if (item == null) return;
            for (int i = 0; i < sigCount; i++)
            {
                if (!ReferenceEquals(sigCache[i].Item, item)) continue;
                sigCount--;
                for (int j = i; j < sigCount; j++) sigCache[j] = sigCache[j + 1];
                sigCache[sigCount] = default(SigEntry);
                return;
            }
        }

        private static bool SameVisibility(List<Part> parts)
        {
            if (parts == null) return true;
            for (int p = 0; p < parts.Count; p++)
            {
                Part part = parts[p];
                for (int i = 0; i < part.Items.Count; i++)
                    if (Hidden(part.Items[i]) != (part.HiddenItems != null && part.HiddenItems[i])) return false;
            }
            return true;
        }

        private static int SignatureNow(GameItem item, List<Part> parts)
        {
            if (parts == null) return 0;
            int page, pages;
            PageOf(item, out page, out pages);
            unchecked
            {
                // 换页时就算两页装的一样，页码也要跟着变。
                int h = (17 + page * 7919) * 31 + pages;
                int visible = 0;
                for (int p = 0; p < parts.Count; p++)
                {
                    Part part = parts[p];
                    PrepareGauges(part);
                    h = h * 31 + part.Label.GetHashCode();
                    h = h * 31 + (part.Power ? 2 : part.Gauged ? 1 : 0);
                    for (int i = 0; i < part.Items.Count; i++)
                    {
                        GameItem child = part.Items[i];
                        if (Hidden(child))
                        {
                            if (part.HiddenItems == null) part.HiddenItems = new bool[part.Items.Count];
                            part.HiddenItems[i] = true;
                            continue;
                        }
                        visible++;
                        h = (h * 31 + child.GetHashCode()) * 31 + Units(child);
                        string name, raw, id;
                        Names(child, out name, out raw, out id);
                        h = ((h * 31 + name.GetHashCode()) * 31 + raw.GetHashCode()) * 31 + id.GetHashCode();
                        // 仅重采样时读取实际量条，含上限、可见水质和最终颜色。
                        Gauge gauge = GaugeFor(part, child);
                        h = h * 31 + (gauge == null ? 0 : gauge.Power ? 1 : 2);
                        if (gauge == null) continue;
                        h = (h * 31 + gauge.Amount.GetHashCode()) * 31 + gauge.Ratio.GetHashCode();
                        h = h * 31 + gauge.Note.GetHashCode();
                        h = (h * 31 + gauge.Fill.r.GetHashCode()) * 31 + gauge.Fill.g.GetHashCode();
                        h = h * 31 + gauge.Fill.b.GetHashCode();
                    }
                }
                return visible == 0 ? 0 : h == 0 ? 1 : h;
            }
        }

        private static void Names(GameItem child, out string name, out string raw, out string id)
        {
            name = raw = id = "";
            try { name = child.GetDisplayName(false) ?? ""; raw = child.name ?? ""; id = child.identifier ?? ""; }
            catch { }
        }

        private static void PrepareGauges(Part part)
        {
            part.LiquidGauges = part.Gauged && Liquids(part.Items) <= MaxLiquidGauges;
            part.BatteryGauges = part.Gauged && Batteries(part.Items) <= MaxBatteryGauges;
        }

        private static Gauge GaugeFor(Part part, GameItem child)
        {
            Gauge gauge = part.Power ? PowerGauge(child) : null;
            if (gauge == null && part.LiquidGauges) gauge = LiquidGauge(child);
            if (gauge == null && part.BatteryGauges) gauge = PowerGauge(child);
            return gauge;
        }

        internal static ContentsInfo Collect(GameItem item)
        {
            long t0 = Stats.On ? System.Diagnostics.Stopwatch.GetTimestamp() : 0L;
            ContentsInfo r = CollectNow(item);
            if (t0 != 0L) Stats.Read((System.Diagnostics.Stopwatch.GetTimestamp() - t0) * 1000.0 / System.Diagnostics.Stopwatch.Frequency, r != null ? r.Total : 0);
            return r;
        }

        /// 储藏区扩建后的标签页：显示的是第几页（从 0 起）、一共几页。机器和没有标签页的容器返回 false。
        private static bool PageOf(GameItem item, out int page, out int pages)
        {
            page = pages = 0;
            try
            {
                MachineryTabs tabs = TabsOf(item);
                if (tabs == null || tabs.count < 2) return false;
                page = Shown(tabs);
                pages = tabs.count;
                return true;
            }
            catch { return false; }
        }

        private static MachineryTabs TabsOf(GameItem item)
        {
            if (item == null || item.IsGameItemType("MACHINE")) return null;
            PixelWindow window = item.contentWindow;
            PixelElement root = window != null ? window.childElement : null;
            MachineryTabs tabs = root as MachineryTabs;
            MachineryPanelRow row = root as MachineryPanelRow;
            if (tabs == null && row != null && row.Panels != null)
                for (int i = 0; i < row.Panels.Count && tabs == null; i++)
                    if (row.Panels[i] != null && !row.Panels[i].isHidden) tabs = row.Panels[i].content as MachineryTabs;
            return tabs;
        }

        /// 按翻页键后，物品详情里看的是 viewTabs 的第 viewPage 页，不动游戏窗口自己选中的那页。
        /// 鼠标换到别的物品、或者离开过（中间有一帧没停在物品上），就回到游戏选中的那页。
        private static MachineryTabs viewTabs;
        private static int viewPage;
        private static GameItem viewItem;
        private static int hoverFrame = -10;

        /// 物品详情里显示这组标签页的哪一页。
        private static int Shown(MachineryTabs tabs)
        {
            return ReferenceEquals(tabs, viewTabs) && viewPage >= 0 && viewPage < tabs.count ? viewPage : tabs.selected;
        }

        /// 鼠标下的物品是 item；按了翻页键时 next 为 true，换到下一页（最后一页之后回到第一页）。
        internal static void Hover(GameItem item, bool next)
        {
            int frame = UnityEngine.Time.frameCount;
            bool away = frame - hoverFrame > 1;
            hoverFrame = frame;
            if (away || !ReferenceEquals(item, viewItem))
            {
                if (viewTabs != null && viewItem != null) InvalidateSignature(viewItem);
                viewItem = item;
                viewTabs = null;
            }
            if (!next) return;
            try
            {
                MachineryTabs tabs = TabsOf(item);
                if (tabs == null || tabs.count < 2) return;
                viewPage = (Shown(tabs) + 1) % tabs.count;
                viewTabs = tabs;
                // 指纹按 0.35 秒缓存，翻页要马上重排。
                InvalidateSignature(item);
            }
            catch { }
        }

        private static ContentsInfo CollectNow(GameItem item)
        {
            List<Part> parts = Compartments(item);
            if (parts == null) return null;
            ContentsInfo r = new ContentsInfo();
            int page, pages;
            if (PageOf(item, out page, out pages))
            {
                r.Page = page + 1;
                r.Pages = pages;
            }
            Dictionary<string, ContentEntry> merged = new Dictionary<string, ContentEntry>();
            for (int p = 0; p < parts.Count; p++)
            {
                ContentGroup g = new ContentGroup();
                g.Label = parts[p].Label;
                Dictionary<string, ContentEntry> byKind = new Dictionary<string, ContentEntry>();
                List<GameItem> items = parts[p].Items;
                PrepareGauges(parts[p]);
                for (int i = 0; i < items.Count; i++)
                {
                    GameItem child = items[i];
                    if (Hidden(child)) continue;
                    string name, raw, id;
                    Names(child, out name, out raw, out id);
                    string kind = id + "|" + name;
                    int units = Units(child);
                    Gauge gauge = GaugeFor(parts[p], child);
                    if (gauge != null)
                    {
                        gauge.Item = child;
                        gauge.Name = name;
                        gauge.RawName = raw;
                        g.Gauges.Add(gauge);
                        r.Gauges.Add(gauge);
                    }
                    else Add(g.Entries, byKind, kind, child, name, raw, units);
                    // 画成量条的物品仍留在合并列表里：经典风格的网格和文本去重都要用。
                    Add(r.Entries, merged, kind, child, name, raw, units);
                    g.Total += units;
                    r.Total += units;
                }
                if (g.Total > 0) r.Groups.Add(g);
            }
            return r.Total > 0 ? r : null;
        }

        /// 这个物品代表多少个：一叠 20 个螺丝是 1 个物体装 20 个。
        private static int Units(GameItem child)
        {
            try { return Math.Max(1, child.unitCount); }
            catch { return 1; }
        }

        private static int Liquids(List<GameItem> items)
        {
            return Tagged(items, WaterHelper.LIQUID_CONTAINER_TAG);
        }

        private static int Batteries(List<GameItem> items)
        {
            return Tagged(items, PowerTag);
        }

        private static int Tagged(List<GameItem> items, string tag)
        {
            int n = 0;
            for (int i = 0; i < items.Count; i++)
            {
                try { if (!Hidden(items[i]) && items[i].IsTag(tag)) n++; }
                catch { }
            }
            return n;
        }

        // 电池用游戏自己的琥珀色；液体用自身颜色，太浅就压暗。
        private static readonly Color PowerFill = new Color32(214, 146, 28, 255);
        private static readonly Color LiquidFallback = new Color32(64, 140, 200, 255);

        private static Gauge PowerGauge(GameItem child)
        {
            try
            {
                if (!child.IsTag(PowerTag)) return null;
                int now = child.GetTagReadonly(EnergyTag).GetInt(), max = child.GetTagReadonly(MaxEnergyTag).GetInt();
                if (max <= 0) return null;
                Gauge g = new Gauge();
                g.Ratio = Mathf.Clamp01((float)now / max);
                g.Amount = now.ToString(CultureInfo.InvariantCulture) + " / " + max.ToString(CultureInfo.InvariantCulture);
                g.Fill = PowerFill;
                g.Power = true;
                return g;
            }
            catch { return null; }
        }

        private static Gauge LiquidGauge(GameItem child)
        {
            try
            {
                if (!child.IsTag(WaterHelper.LIQUID_CONTAINER_TAG)) return null;
                // 两个原始值都是微升，ML 接口会截掉不足 1 ml 的余量。
                int now = WaterHelper.GetCurrentCapacityUL(child), max = WaterHelper.GetTotalCapacity(child);
                if (max <= 0) return null;
                Gauge g = new Gauge();
                g.Ratio = Mathf.Clamp01((float)now / max);
                bool liters = max >= 1000000;
                g.Amount = Volume(now, liters) + " / " + Volume(max, liters) + (liters ? " L" : " ml");
                // 游戏显示的水质：测过或贴过标签才有等级，之前为空。
                string grade = now > 0 ? WaterFeatureHelper.GetCurrentWaterDisplay(child) : "";
                g.Note = string.IsNullOrEmpty(grade) ? "" : TextUnits.Plain(grade).Trim();
                g.Fill = LiquidColor(child);
                return g;
            }
            catch { return null; }
        }

        private static string Volume(int ul, bool liters)
        {
            return (ul / (liters ? 1000000m : 1000m)).ToString("0.######", CultureInfo.InvariantCulture);
        }

        private static Color LiquidColor(GameItem child)
        {
            Color c;
            string hex = null;
            try { hex = WaterHelper.GetLiquidContainerColor(child); }
            catch { }
            if (string.IsNullOrEmpty(hex) || !ColorUtility.TryParseHtmlString(hex[0] == '#' ? hex : "#" + hex, out c)) return LiquidFallback;
            c.a = 1f;
            float lum = 0.299f * c.r + 0.587f * c.g + 0.114f * c.b;
            return lum > 0.65f ? Color.Lerp(c, Color.black, (lum - 0.65f) * 1.2f + 0.15f) : c;
        }

        private static void Add(List<ContentEntry> list, Dictionary<string, ContentEntry> byKind, string kind, GameItem child, string name, string raw, int units)
        {
            ContentEntry e;
            if (!byKind.TryGetValue(kind, out e))
            {
                e = new ContentEntry();
                e.Item = child;
                e.Name = name;
                e.RawName = raw;
                byKind[kind] = e;
                list.Add(e);
            }
            e.Count += units;
        }
    }
}
