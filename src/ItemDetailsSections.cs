using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace SectionedTooltips
{
    // Item Details 区块协议里的两种类型（见它的 sdk，v1）。元组在 C# 5 里写不出语法糖，
    // 但类型本身可以直接写全名——这样编译期就有确定的类型，不用反射，也就不会触发模组扫描器。
    using Runs = IReadOnlyList<ValueTuple<string, string, RenderHandler.ColorPalette, float, int, RenderHandler.ColorPalette, string>>;
    using Fields = IReadOnlyDictionary<string, object>;
    using RowsList = IReadOnlyList<ValueTuple<string, string, string, string>>;
    using RowDataList = IReadOnlyList<ValueTuple<int, string, object>>;
    using ReadDelegate = Func<RichTextBuilder, Action<string,
        IReadOnlyList<ValueTuple<string, string, RenderHandler.ColorPalette, float, int, RenderHandler.ColorPalette, string>>,
        IReadOnlyDictionary<string, object>>, bool>;

    /// <summary>
    /// 读 Item Details 的区块协议。它把一次 tooltip 的输出划分成若干区块（water、storage、seed …），
    /// 我们只取“区块 id + 这个区块里每一行的文字”，把它的行归到我们对应的小节，不再靠文本形状去猜。
    /// </summary>
    internal static class ItemDetailsSections
    {
        private const string WatchSlot = "item_details.tooltip_sections.v1.watch";
        private const string ReadSlot = "item_details.tooltip_sections.v1.read";
        private const string MachineInterior = "machine-interior";
        private const int FullPurity = 10000; // Item Details 的纯度单位是万分比。

        private static readonly Action watch = delegate { };
        private static readonly Action<string, Runs, Fields> readPurification = CollectPurification;
        [ThreadStatic] private static PurificationForecast currentPurification;

        internal struct PurificationForecast
        {
            internal string Canonical;
            internal int Before, After;

            // 即使规范文本的净化量和水质档位没变，百分比变了也要重新排版。
            internal int Signature
            {
                get { return Canonical == null ? 0 : 1 + Before * (FullPurity + 1) + After; }
            }
        }

        /// 只读缓存依赖的数据。完整的分节与文本匹配留到缓存未命中时处理。
        internal static PurificationForecast ReadPurification(RichTextBuilder builder)
        {
            ReadDelegate read = AppDomain.CurrentDomain.GetData(ReadSlot) as ReadDelegate;
            if (read == null || builder == null) return default(PurificationForecast);
            PurificationForecast saved = currentPurification;
            currentPurification = default(PurificationForecast);
            try { return read(builder, readPurification) ? currentPurification : default(PurificationForecast); }
            finally { currentPurification = saved; }
        }

        private static void CollectPurification(string id, Runs runs, Fields fields)
        {
            if (id != MachineInterior || runs == null || fields == null || currentPurification.Canonical != null) return;
            object value;
            if (!fields.TryGetValue("rowData", out value)) return;
            RowDataList rows = value as RowDataList;
            if (rows == null) return;
            for (int i = 0; i < rows.Count; i++)
            {
                var row = rows[i];
                if (row.Item2 != "purification" || row.Item1 < 0 || row.Item1 >= runs.Count
                    || !(row.Item3 is ValueTuple<int, int, int>)) continue;
                var run = runs[row.Item1]; // ItemDetails.LineOutput 为这里的每行写入且仅写入一个 run。
                var forecast = (ValueTuple<int, int, int>)row.Item3;
                if (run.Item1 != "line" || string.IsNullOrEmpty(run.Item2) || run.Item2.IndexOf('%') >= 0
                    || forecast.Item2 < 0 || forecast.Item2 > FullPurity || forecast.Item3 < 0 || forecast.Item3 > FullPurity) continue;
                currentPurification = new PurificationForecast
                {
                    Canonical = run.Item2,
                    Before = forecast.Item2,
                    After = forecast.Item3
                };
                return;
            }
        }

        internal static void Register()
        {
            try
            {
                AppDomain domain = AppDomain.CurrentDomain;
                Delegate existing = Delegate.Remove(domain.GetData(WatchSlot) as Delegate, watch);
                domain.SetData(WatchSlot, Delegate.Combine(existing, watch));
            }
            catch (Exception e)
            {
                SectionedTooltipsMod.Log("Item Details 区块监听注册失败：" + e.Message);
            }
        }

        internal static void Unregister()
        {
            try
            {
                AppDomain domain = AppDomain.CurrentDomain;
                domain.SetData(WatchSlot, Delegate.Remove(domain.GetData(WatchSlot) as Delegate, watch));
            }
            catch { }
        }

        /// <summary>区块里的一行成分：名称、用量、百分比（Item Details 的 rows 字段）。</summary>
        internal sealed class ComponentRow
        {
            internal string Name = "";
            internal string Amount = "";
            internal string Percent = "";
        }

        /// <summary>这次构建读到的东西：每行属于哪个区块、可选归属组，以及区块给出的成分行。</summary>
        internal sealed class Result
        {
            internal readonly Dictionary<string, string> LineToSection = new Dictionary<string, string>();
            internal readonly Dictionary<string, string> LineToGroup = new Dictionary<string, string>();
            internal readonly List<ComponentRow> Components = new List<ComponentRow>();
        }

        /// <summary>
        /// 读这次构建的区块。没装 Item Details、它没启用区块协议，或者什么都读不到时返回 null。
        /// </summary>
        private static Result Read(RichTextBuilder builder)
        {
            if (builder == null) return null;
            ReadDelegate read;
            try { read = AppDomain.CurrentDomain.GetData(ReadSlot) as ReadDelegate; }
            catch { return null; }
            if (read == null) return null;
            Result result = new Result();
            try
            {
                bool debug = Settings.Debug != null && Settings.Debug.Value;
                bool any = read(builder, delegate(string id, Runs runs, Fields fields)
                {
                    try { Collect(result, id, runs, fields); }
                    catch { }
                    try { CollectRows(result, fields); }
                    catch { }
                    if (debug)
                    {
                        try { Dump(id, runs, fields); }
                        catch { }
                    }
                });
                return any && (result.LineToSection.Count > 0 || result.Components.Count > 0) ? result : null;
            }
            catch (Exception e)
            {
                SectionedTooltipsMod.Log("读 Item Details 区块失败，按文本处理：" + e.Message);
                return null;
            }
        }

        /// <summary>
        /// rows 字段：IReadOnlyList<(string Kind, string Name, string Amount, string Percent)>。
        /// 这是它算好的成分行（名称/用量/百分比），不用再从文本里反推。
        /// </summary>
        private static void CollectRows(Result result, Fields fields)
        {
            if (result == null || fields == null) return;
            object value;
            if (!fields.TryGetValue("rows", out value) || value == null) return;
            RowsList rows = value as RowsList;
            if (rows == null) return;
            for (int i = 0; i < rows.Count; i++)
            {
                // component 是成分行，fold-hint 是“按Ctrl展开杂质”那一行，都属于这张表。
                string name = rows[i].Item2;
                if (string.IsNullOrEmpty(name)) continue;
                ComponentRow row = new ComponentRow();
                row.Name = name.Trim();
                row.Amount = (rows[i].Item3 ?? "").Trim();
                row.Percent = (rows[i].Item4 ?? "").Trim();
                if (row.Name.Length > 0) result.Components.Add(row);
            }
        }

        /// 调试用：把这个区块的每一行、以及它带的字段名写进日志。
        private static void Dump(string id, Runs runs, Fields fields)
        {
            if (runs != null) DumpRuns(id, runs);
            if (fields == null) return;
            StringBuilder keys = new StringBuilder();
            foreach (KeyValuePair<string, object> kv in fields)
            {
                if (kv.Key == null) continue;
                keys.Append(kv.Key);
                System.Collections.ICollection set = kv.Value as System.Collections.ICollection;
                if (set != null) keys.Append('(').Append(set.Count).Append(')');
                keys.Append(' ');
            }
            if (keys.Length > 0) SectionedTooltipsMod.Log("区块字段 " + id + "：" + keys.ToString().Trim());

            // rowData：(行号, 数据键, 值)。用来判断这行的结构化数据里有没有文本。
            object raw;
            if (fields.TryGetValue("rowData", out raw))
            {
                RowDataList data = raw as RowDataList;
                if (data != null)
                {
                    StringBuilder text = new StringBuilder();
                    for (int i = 0; i < data.Count && i < 6; i++)
                    {
                        text.Append('[').Append(data[i].Item1).Append(' ').Append(data[i].Item2).Append(" = ");
                        object v = data[i].Item3;
                        string shown = v == null ? "null" : v.ToString();
                        if (shown != null && shown.Length > 40) shown = shown.Substring(0, 40) + "…";
                        text.Append(shown).Append("] ");
                    }
                    SectionedTooltipsMod.Log("  rowData " + id + "：" + text.ToString().Trim());
                }
            }
            if (runs != null) SectionedTooltipsMod.Log("  runs " + id + "：" + runs.Count);
        }

        private static void DumpRuns(string id, Runs runs)
        {
            if (runs == null) return;
            StringBuilder line = new StringBuilder();
            StringBuilder all = new StringBuilder();
            for (int i = 0; i < runs.Count; i++)
            {
                string kind = runs[i].Item1, text = runs[i].Item2;
                if (!string.IsNullOrEmpty(text)) line.Append(text.Replace('\n', ' ').Replace('\r', ' '));
                if (kind == "line" || kind == "break")
                {
                    if (line.Length > 0) all.Append(" | ").Append(line.ToString());
                    line.Length = 0;
                }
            }
            if (line.Length > 0) all.Append(" | ").Append(line.ToString());
            string text2 = TextUnits.Plain(all.ToString());
            if (text2.Length > 200) text2 = text2.Substring(0, 200) + "…";
            SectionedTooltipsMod.Log("区块 " + id + "：" + text2.Trim());
        }

        private static void Collect(Result result, string id, Runs runs, Fields fields)
        {
            if (result == null || string.IsNullOrEmpty(id) || runs == null) return;
            string group = GroupOf(fields);
            System.Text.StringBuilder line = new System.Text.StringBuilder();
            for (int i = 0; i < runs.Count; i++)
            {
                string kind = runs[i].Item1, text = runs[i].Item2;
                // bar / inline-bar 也是整行：文本 + 条 + 后缀，收完就断行。
                if (kind == "bar" || kind == "inline-bar")
                {
                    if (!string.IsNullOrEmpty(text)) line.Append(text);
                    string tail = runs[i].Item7;
                    if (!string.IsNullOrEmpty(tail)) line.Append(tail);
                    Put(result, id, line, group);
                    continue;
                }
                // kind == "line"：整个 run 就是一行，文本在它自己身上，要先收再断行。
                if (string.IsNullOrEmpty(text))
                {
                    if (kind == "line" || kind == "break") Put(result, id, line, group);
                    continue;
                }
                // 一个 run 里可能塞了整块多行文字（水质成分表就是），按换行再切一次。
                for (int k = 0; k < text.Length; k++)
                {
                    char ch = text[k];
                    if (ch == '\n' || ch == '\r') { Put(result, id, line, group); continue; }
                    line.Append(ch);
                }
                if (kind == "line") Put(result, id, line, group);
            }
            Put(result, id, line, group);
        }

        /// <summary>可选字段；旧版不提供、或类型不符时保持原有归类。</summary>
        private static string GroupOf(Fields fields)
        {
            if (fields == null) return "";
            object value;
            if (!fields.TryGetValue("group", out value) || value == null) return "";
            return value as string ?? "";
        }

        private static void Put(Result result, string id, System.Text.StringBuilder line, string group)
        {
            if (result == null || line == null) return;
            string plain = TextUnits.Plain(line.ToString());
            line.Length = 0;
            if (string.IsNullOrEmpty(plain)) return;
            plain = plain.Trim();
            if (plain.Length == 0) return;
            // 同一行文字出现在多个区块里时先到先得；我们的行本来也不会重复。
            if (!result.LineToSection.ContainsKey(plain))
            {
                result.LineToSection[plain] = id;
                if (!string.IsNullOrEmpty(group)) result.LineToGroup[plain] = group;
            }
        }

        /// 用 Item Details 的区块把它的行改判到我们的小节（没装它、没读到区块时什么都不做）。
        internal static void Apply(List<Line> lines, RichTextBuilder builder, PurificationForecast forecast)
        {
            if (lines == null || lines.Count == 0 || builder == null) return;
            Result data = Read(builder);
            if (data == null) return;
            Dictionary<string, string> sections = data.LineToSection;
            for (int i = 0; i < lines.Count; i++)
            {
                Line line = lines[i];
                if (line == null || string.IsNullOrEmpty(line.Plain)) continue;
                string id;
                if (!sections.TryGetValue(line.Plain, out id)) continue;
                string key = SectionOf(id);
                // 既有 id 映射优先；认不出时才采用可选归属组，减少新增区块的映射维护。
                if (key == null)
                {
                    string group;
                    if (data.LineToGroup.TryGetValue(line.Plain, out group)) key = SectionOfGroup(group);
                }
                if (key != null) line.Key = key;
            }
            // 成分表不在区块的 runs 里，但 rows 字段给了每行的名称/用量/百分比，按它认。
            if (data.Components.Count > 0) RekeyComponents(lines, data.Components);
            AddPurification(lines, forecast);
        }

        /// 用 Item Details 已给出的净化预测补足规范文本。原始行不存在时不另造一行。
        private static void AddPurification(List<Line> lines, PurificationForecast forecast)
        {
            if (forecast.Canonical == null) return;
            string canonical = TextUnits.Plain(forecast.Canonical).Trim();
            Line target = null;
            for (int i = 0; i < lines.Count; i++)
            {
                Line line = lines[i];
                if (line == null || line.Key != Sections.Machine || line.Plain != canonical || line.Segs.Count == 0) continue;
                if (target != null) return; // 同一文本另有来处，不能确定该补在哪一行。
                target = line;
            }
            if (target == null) return;
            CultureInfo culture = PurityCulture();
            string suffix = string.Format(culture, " ({0:0.00}% → {1:0.00}%)",
                forecast.Before / 100.0, forecast.After / 100.0);
            Seg change = target.Segs[target.Segs.Count - 1].With(suffix);
            change.PurityChange = true;
            target.Segs.Add(change);
            target.Plain += suffix;
        }

        private static CultureInfo PurityCulture()
        {
            try
            {
                string code = LocHelper.GetCurrentLocaleCode();
                if (code == "ptbr") code = "pt-BR";
                if (!string.IsNullOrEmpty(code)) return CultureInfo.GetCultureInfo(code);
            }
            catch (CultureNotFoundException) { }
            return CultureInfo.InvariantCulture;
        }

        /// 用区块给出的成分行（“水 9.1L 91.04%”）把对应的文本行归到液体。
        private static void RekeyComponents(List<Line> lines, List<ComponentRow> rows)
        {
            if (lines == null || rows == null) return;
            for (int i = 0; i < lines.Count; i++)
            {
                Line l = lines[i];
                if (l == null || string.IsNullOrEmpty(l.Plain)) continue;
                if (l.Key != Sections.Mods && l.Key != Sections.Info) continue;
                for (int k = 0; k < rows.Count; k++)
                {
                    ComponentRow r = rows[k];
                    if (r == null || string.IsNullOrEmpty(r.Name) || !l.Plain.StartsWith(r.Name, StringComparison.Ordinal)) continue;
                    if (!string.IsNullOrEmpty(r.Amount) && l.Plain.IndexOf(r.Amount, StringComparison.Ordinal) < 0) continue;
                    if (!string.IsNullOrEmpty(r.Percent) && l.Plain.IndexOf(r.Percent, StringComparison.Ordinal) < 0) continue;
                    l.Key = Sections.Liquid;
                    break;
                }
            }
        }

        /// 可选归属组；只收画法固定、真有标题栏的小节。
        /// label / price / contents 保持原有处理：标签列、价值节自己解析、内容物面板各有各的规矩。
        /// description 同理不收：描述不是小节——它会随「显示描述」开关整类删掉，并按段落排版。
        private static string SectionOfGroup(string group)
        {
            switch (group)
            {
                case "liquid": return Sections.Liquid;
                case "plant": return Sections.Plant;
                case "machine": return Sections.Machine;
                case "condition": return Sections.Condition;
                case "appraisal": return Sections.Appraisal;
                case "module": return Sections.Module;
                case "lottery": return Sections.Lottery;
                case "brew": return Sections.Brew;
                case "food": return Sections.Food;
                default: return null;
            }
        }

        /// 区块 id 对应到我们哪一节；null 表示保持原样。
        private static string SectionOf(string id)
        {
            switch (id)
            {
                // 区块 id 来自 Item Details 的 sdk（TooltipSectionIds），是它自己声明的归属，不是我们猜的。
                case "water":
                case "water-advice":
                    return Sections.Liquid;
                case "seed":
                    return Sections.Plant;
                case MachineInterior:
                case "machine-speed":
                case "machine-power":
                case "machine-effect":
                    return Sections.Machine;
                case "conditions":
                case "hidden":
                case "feature-reveal":
                    return Sections.Condition;   // 瑕疵、真实耐久、被伪装的特性
                case "auth":
                case "value":
                case "injected-value":
                case "ribwich":
                    return Sections.Appraisal;   // 真伪、价值分解
                case "module-learning":
                    return Sections.Module;
                case "lottery":
                case "scratcher":
                    return Sections.Lottery;
                case "wine":
                    return Sections.Brew;
                case "meat":
                case "calories":
                case "berry":
                    return Sections.Food;
                case "label":
                    return Sections.Label;
                case "description":
                    return Sections.Desc;
                default:
                    // storage / sealed-box 保持原样：0.8.x 的 storage 只剩压缩率那一行，
                    // sealed-box 是玩家开了“透视”才有的密封箱内容——这两样我们的面板都不画，
                    // 映射到“装载”（不画）会把它们吞掉。
                    // price / value-enhance / market / categories 同理：价值一节有自己的价格解析。
                    // price / value-enhance / market / categories 等保持原样：
                    // 价值一节有自己的价格处理，塞进去反而会被当售价解析。
                    return null;
            }
        }
    }
}
