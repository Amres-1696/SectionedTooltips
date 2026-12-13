using System;
using System.Collections.Generic;
using Palette = RenderHandler.ColorPalette;

namespace SectionedTooltips
{
    internal static partial class Layout
    {
        private static void CheckList(ContentsInfo contents, string key, string text, bool drop)
        {
            var line = new Line { Key = key, Plain = text };
            line.Segs.Add(new Seg { Text = text });
            var lines = new List<Line> { line };
            DropContentLists(lines, contents);
            if (lines.Count != (drop ? 0 : 1)) throw new Exception(key + " " + text);
        }

        internal static void TestContentLists()
        {
            var contents = new ContentsInfo();
            var battery = new ContentEntry { Name = "电池", RawName = "Battery", Count = 1 };
            contents.Entries.Add(battery);
            contents.Gauges.Add(new Gauge { Name = "电池", Power = true, Amount = "55 / 100" });
            CheckList(contents, Sections.Info, "内含：电池", true);
            CheckList(contents, Sections.Machine, "Contains: Battery", true);
            CheckList(contents, Sections.Info, "警告：电池过热", false);
            CheckList(contents, Sections.Info, "配方：电池", false);
            CheckList(contents, Sections.Machine, "电池：电量 12/100", false);
            CheckList(contents, Sections.Machine, "电池：过热", false);
            CheckList(contents, Sections.Mods, "内含：旧电池", false);
            CheckList(contents, Sections.Mods, "内含：电池（已锁定）", false);
            CheckList(contents, Sections.Container, "充电速度：每晚 +6", false);
            CheckList(contents, Sections.Title, "内含：电池", false);
            CheckList(contents, Sections.Desc, "内含：电池", false);

            var decorated = new Line { Key = Sections.Info, Plain = "内含：电池" };
            decorated.Segs.Add(new Seg { Text = "内含：电池<sprite index=0>" });
            var lines = new List<Line> { decorated };
            DropContentLists(lines, contents);
            if (lines.Count != 1) throw new Exception("content sprite");

            var scrap = new ContentEntry { Name = "零件", Count = 2 };
            contents.Entries.Add(scrap);
            CheckList(contents, Sections.Mods, "内含：零件×2、电池", true);
            CheckList(contents, Sections.Info, "内含：电池、零件×3", false);
            CheckList(contents, Sections.Info, "内含：电池、零件", false);
            CheckList(contents, Sections.Info, "内含：电池、电池", false);
            CheckList(contents, Sections.Info, "内含：电池", false);
            CheckList(contents, Sections.Mods, "配方：零件×2、电池", false);
            CheckList(contents, Sections.Mods, "内含：零件×2、电池过热", false);
            var group = new ContentGroup { Label = "输入" };
            group.Entries.Add(scrap);
            contents.Groups.Add(group);
            CheckList(contents, Sections.Machine, "输入：零件×2", true);
            CheckList(contents, Sections.Machine, "输入：电池", false);
            contents.Groups.Add(new ContentGroup { Label = "输入" });
            CheckList(contents, Sections.Machine, "输入：零件×2", false);
        }
    }

    // 用 build.bat 的引用将 src/*.cs 和本文件一起编译成 exe，旁置 Managed 依赖（含 netstandard 和 UnityEngine.SharedInternalsModule），用 dotnet 10 运行。
    internal static partial class Ticket
    {
        private static Parts TestPrice(params Seg[] value)
        {
            Row row = PairFromPlain("售价：0");
            row.Value = new List<Seg>(value);
            Block block = new Block { Key = Sections.Value };
            block.Rows.Add(row);
            return Parts.From(new LayoutResult { Blocks = new List<Block> { block } });
        }

        private static void TestSlipKeys()
        {
            var wide = new Geometry { Width = 1280, Height = 720, ScaleX = 1, ScaleY = 1, Size = 16 };
            var target = new Built { For = new LayoutResult(), Geometry = wide };
            slips.Add(target);
            for (int i = 0; i < 2; i++)
            {
                if (i == 1) slips.Insert(0, new Built());
                Func<Geometry, int> find = g => FindSlip(target.For, null, null, false, g);
                var changed = wide;
                for (int n = 0; n < 100; n++)
                {
                    changed.Width = 1280 + (n % 2 == 0 ? .002f : -.002f);
                    changed.ScaleY = 1.000001f;
                    if (find(wide) != i || find(changed) != i) throw new Exception("unstable cache");
                }
                changed = wide; changed.Width = 700;
                if (find(changed) != -1) throw new Exception("900 span in 700");
                target.Geometry = changed;
                if (find(wide) != -1 || find(changed) != i) throw new Exception("restore width");
                target.Geometry = wide;
                changed = wide; changed.Height = 480;
                if (find(changed) != -1) throw new Exception("short");
                target.Geometry = changed;
                if (find(wide) != -1) throw new Exception("restore height");
                target.Geometry = wide;
                changed = wide; changed.Size++;
                if (find(changed) != -1) throw new Exception("font size");
                changed = wide; changed.Font = (TMPro.TMP_FontAsset)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(TMPro.TMP_FontAsset));
                if (find(changed) != -1) throw new Exception("font");
                changed = wide; changed.TextScale = 1.2f;
                if (find(changed) != -1) throw new Exception("text scale");
                changed = wide; changed.ScaleX = .8f;
                if (find(changed) != -1) throw new Exception("window scale");
                changed = wide; changed.Version++;
                if (find(changed) != -1 || FindSlip(target.For, null, null, true, wide) != -1) throw new Exception("version/full");
            }
            slips.Clear();
        }

        // 最后运行：第三次真实计数会在本测试进程中永久熔断。
        private static void TestBuildFailure()
        {
            var r = new LayoutResult();
            var item = (GameItemElement)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(GameItemElement));
            var wide = new Geometry { Width = 1280, Height = 720 };
            slips.Add(new Built { For = r, Item = item, SourceItem = item, Geometry = wide });
            for (int i = 0; i < 4; i++)
            {
                var next = (GameItemElement)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(GameItemElement));
                if (!BuildNow(new LayoutResult(), next, next, false, wide)) throw new Exception("new item delayed");
                builtSourceItem = next;
            }
            var fault = new Exception("injected ticket failure");
            builtGeometry = wide;
            RecordFailure(r, item, item, true, fault);
            var jitter = wide;
            jitter.Width += .002f;
            for (int i = 0; i < 100; i++)
                if (BuildNow(r, item, item, true, jitter)) throw new Exception("retry every frame");
            if (FindSlip(r, item, item, false, wide) != 0 || !BuildNow(r, item, item, false, wide))
                throw new Exception("collapsed card blocked");
            if (!BuildNow(new LayoutResult(), item, item, true, wide)
                || !BuildNow(r, null, item, true, wide) || !BuildNow(r, item, null, true, wide))
                throw new Exception("different layout/item/source blocked");
            var narrow = wide;
            narrow.Width = 700;
            if (!BuildNow(r, item, item, true, narrow)) throw new Exception("resize blocked");
            builtGeometry = narrow;
            RecordFailure(r, item, item, true, fault);
            if (Fuse.IsOpen(Fuse.TicketKey) || !BuildNow(r, item, item, true, wide)
                || BuildNow(r, item, item, true, narrow)) throw new Exception("replacement failure");
            narrow.Version++;
            if (!BuildNow(r, item, item, true, narrow)) throw new Exception("version blocked");
            builtGeometry = narrow;
            RecordFailure(r, item, item, true, fault);
            if (!Fuse.IsOpen(Fuse.TicketKey) || failed != null) throw new Exception("ticket fuse");
        }

        private static void TestDraft()
        {
            var original = Settings.ShowPriceDetails;
            try
            {
                foreach (bool saved in new[] { false, true })
                {
                    Settings.ShowPriceDetails = (ConfigEntry<bool>)Activator.CreateInstance(typeof(ConfigEntry<bool>),
                        System.Reflection.BindingFlags.Instance | System.Reflection.BindingFlags.NonPublic, null, new object[] { saved }, null);
                    Parts real = TestPrice(new Seg { Text = "1478" });
                    Row cell = Pair("每格", "89.6（806/9格）", Palette.None);
                    real.Prices.Add(cell);
                    foreach (bool draft in new[] { !saved, saved })
                    {
                        Parts sample = SamplePrices(new SampleLook { Prices = draft }, "1478");
                        if (sample.Prices.Count != (draft ? 2 : 0) || BigPrice(sample) != "<b>1478</b>"
                            || ShowPriceRow(sample, cell) != draft) throw new Exception("draft");
                        foreach (Row row in sample.Prices)
                            if (!ShowPriceRow(sample, row)) throw new Exception("hidden preview");
                        if (Settings.ShowPriceDetails.Value != saved || ShowPriceRow(real, cell) != saved
                            || (PerCellRow(real) != null) != saved) throw new Exception("real price");
                    }
                }
            }
            finally { Settings.ShowPriceDetails = original; }
        }

        public static void Main()
        {
            Parts p = TestPrice(new Seg { Text = " 12", Color = Palette.Gray }, new Seg { Text = "34" });
            if (BigPrice(p) != "<b>1234</b>" || p.NoteSegs.Count != 0 || p.Prices.Count != 0) throw new Exception("split");
            p = TestPrice(new Seg { Text = "100（折扣）不可转售" });
            if (TextUnits.Plain(p.PriceNote) != "折扣不可转售" || p.Prices.Count != 0) throw new Exception("warning");
            p = TestPrice(new Seg { Text = "<b>-1," }, new Seg { Text = "234</b>（折扣） 标价：-1,234" });
            if (p.PriceNumber != "-1,234" || TextUnits.Plain(p.NoteSegs) != "（折扣）" || p.Prices.Count != 0) throw new Exception("list");
            if (TestPrice(new Seg { Text = "0" }).PriceNumber != "0" || TestPrice(new Seg()).Price != null) throw new Exception("zero");

            if (BigPrice(new Parts { Price = PairFromPlain("示例：1478") }) != "<b>1478</b>") throw new Exception("preview");
            const string icon = "<sprite index=0>";
            string rich = PairValue(new List<Seg> { new Seg { Text = icon + " 5" } }, null);
            if (rich.IndexOf(icon) < 0 || rich.IndexOf(icon) != rich.LastIndexOf(icon) || TextUnits.Plain(rich).Trim() != "5") throw new Exception("sprite");
            rich = ValueRich(new List<Seg> { new Seg { Text = icon }, new Seg { Text = "<i>5</i>" } });
            if (!rich.Contains(icon) || !rich.Contains("<i>5</i>")) throw new Exception("rich");
            if (TextUnits.Plain(ValueRich(new List<Seg> { new Seg { Text = "5 (kg)" } })) != "5  kg") throw new Exception("plain");
            rich = ValueRich(new List<Seg> { new Seg { Text = "2", Color = Palette.Gray }, new Seg { Text = "3" } });
            if (TextUnits.Plain(rich) != "23" || rich.IndexOf("<color") == rich.LastIndexOf("<color")) throw new Exception("colors");
            Layout.TestContentLists();
            TestSlipKeys();
            TestDraft();
            TestBuildFailure();
            Console.WriteLine("Ticket tests passed");
        }
    }
}
