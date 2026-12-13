using System;
using System.Collections.Generic;
using SectionedTooltips;
using ItemDetailsFields = System.Collections.Generic.IReadOnlyDictionary<string, object>;
using ItemDetailsRun = System.ValueTuple<string, string, RenderHandler.ColorPalette, float, int, RenderHandler.ColorPalette, string>;

/// <summary>
/// 无头自检：只编不引用游戏程序集的那几个文件（文本规则、文本单元、并块拆列），
/// 用桌面 .NET Framework 直接跑，不需要启动游戏。tests/corpus 里有回放语料时也一起回放（见 Replay）。
/// 用 tests\test.bat 编译并运行；返回码即失败的用例数。
/// </summary>
internal static class HeadlessTests
{
    private static int failed;
    private static int passed;

    public static int Main(string[] args)
    {
        try
        {
            Run();
            Replay(args.Length > 0 ? args[0] : null);
        }
        catch (Exception e)
        {
            Console.WriteLine("CRASH " + e.GetType().Name + ": " + e.Message);
            return 99;
        }
        Console.WriteLine("{0} passed, {1} failed", passed, failed);
        return failed;
    }

    private static void Run()
    {
        TooltipLines();
        Widths();
        Wrapping();
        Fractions();
        Templates();
        Captions();
        ItemDetailsShapes();
        ItemDetailsPurification();
        PercentLists();
        TrailingPercents();
        NameNumbers();
        ConditionDedup();
        SplitSections();
    }

    // ---------------------------------------------------------------- 用例

    private static void Widths()
    {
        Check(TextRules.PerCellValue("89.6（806/9格）"), "性价比：数后面括号里一个比值");
        Check(TextRules.PerCellValue("1051.6 (16826/16格)"), "性价比：半角括号");
        Check(!TextRules.PerCellValue("26807"), "单个数不是性价比");
        Check(!TextRules.PerCellValue("优质水 (+50%)"), "括号里没有比值不是性价比");
        Check(TextRules.StartsWithNumber("+0.61%") && TextRules.StartsWithNumber("<0.01%") && !TextRules.StartsWithNumber("按Ctrl"), "以数字开头");
        Check(TextUnits.CharWidth('A') == TextUnits.Cell, "ASCII 算一格");
        Check(TextUnits.CharWidth('中') == 2 * TextUnits.Cell, "汉字算两格");
        Check(TextUnits.CharWidth('　') == 2 * TextUnits.Cell, "全角空格算两格");
        Check(TextUnits.CharWidth(' ') == TextUnits.SpaceW, "半角空格用 SpaceW");
        Check(TextUnits.CharWidth('\u200b') == 0, "零宽空格没有宽度");
        Check(TextUnits.Width("中A") == 3 * TextUnits.Cell, "中英混排宽度");
        Check(TextUnits.Pad(TextUnits.Cell).Length == 1, "一格填充是一个空格");
        Check(TextUnits.Plain("<color=#fff>字</color>") == "字", "剥掉富文本标签");
        Check(TextUnits.RawChars("<b>x</b>") == 8, "背景层按原始字符数画");
    }

    private static void Wrapping()
    {
        List<List<Unit>> lines = TextUnits.Wrap(Units("中文中文中文"), 4 * TextUnits.Cell, 4 * TextUnits.Cell);
        Check(lines.Count == 3, "六个汉字按四格折成三行，实际 " + lines.Count);
        Check(TextUnits.Plain(lines[0]) == "中文", "第一行是两个汉字");

        lines = TextUnits.Wrap(Units("aaa bbb ccc"), 4 * TextUnits.Cell, 4 * TextUnits.Cell);
        Check(lines.Count >= 2, "英文按空格折行，实际 " + lines.Count);
        Check(TextUnits.Plain(lines[0]).Trim().Length > 0, "第一行不为空");

        // 中文里夹着空格分隔的条目时，优先在空格处断，别把“紫外线灯”拆开。
        lines = TextUnits.Wrap(Units("海德拉科技微型净水器 +6.96% 紫外线灯 +1.34% 滤水器 +1.03%"), 370, 370);
        Check(TextUnits.Plain(lines[0]) == "海德拉科技微型净水器 +6.96%", "在空格处断行，实际第一行：" + TextUnits.Plain(lines[0]));
        Check(TextUnits.Plain(lines[1]).StartsWith("紫外线灯", StringComparison.Ordinal), "名字没有被拆开");

        // 纯中文没有空格时仍然到处都能断。
        lines = TextUnits.Wrap(Units("中文中文中文中文中文"), 4 * TextUnits.Cell, 4 * TextUnits.Cell);
        Check(lines.Count == 5, "纯中文仍按宽度断，实际 " + lines.Count);

        // 收尾标点不能落在行首：。会被带到下一行，和它前面那个字一起。
        lines = TextUnits.Wrap(Units("中文。中文"), 4 * TextUnits.Cell, 4 * TextUnits.Cell);
        bool noneStartsWithStop = true;
        for (int i = 0; i < lines.Count; i++) if (TextUnits.Plain(lines[i]).StartsWith("。", StringComparison.Ordinal)) noneStartsWithStop = false;
        Check(noneStartsWithStop, "句号不落在行首");
    }

    private static void Fractions()
    {
        float a, b;
        var thread = System.Threading.Thread.CurrentThread;
        var saved = thread.CurrentCulture;
        try
        {
            thread.CurrentCulture = new System.Globalization.CultureInfo("de-DE");
            Check(TextRules.ReadFraction("1,5/10", false, null, null, out a, out b) && a / b == 0.15f, "逗号小数分数条");
            Check(TextRules.ReadFraction("余 1,5 kg/10 kg", true, "余 ", "/", out a, out b) && a / b == 0.15f, "模板逗号小数");
            Check(TextRules.ParseNumber("-1.234,5 kg", out a) && a == -1234.5f, "负数和本地化分组");
            thread.CurrentCulture = System.Globalization.CultureInfo.InvariantCulture;
            Check(TextRules.Number("-1,234.5 kg", out a) && a == -1234.5f, "原版千位和点小数");
            Check(!TextRules.ReadFraction("1,5/10", true, "", "/", out a, out b), "来源与分组冲突时不猜测");
            Check(!TextRules.ParseNumber("1,23,456", out a) && !TextRules.Number("1.2.3", out b), "拒绝错误分组与重复小数点");
            Check(!TextRules.Number("", out a) && !TextRules.ParseNumber("   ", out b), "空行");
            Check(!TextRules.ReadFraction(new string('9', 4096) + "/10", false, null, null, out a, out b), "极长数字不画条");
        }
        finally { thread.CurrentCulture = saved; }

        Check(TextRules.ParseFraction("400/400", out a, out b) && a == 400f && b == 400f, "解析 400/400");
        Check(TextRules.ParseFraction("20.23/12 kg", out a, out b) && a == 20.23f && b == 12f, "带小数和单位");
        Check(!TextRules.ParseFraction("耐久度 311/400", out a, out b), "整段不是纯分数时不认");
        Check(!TextRules.ParseFraction("1/2/3", out a, out b), "两个斜杠不算");

        Check(TextRules.FractionPart("311/400") == "311/400", "整段是分数");
        Check(TextRules.FractionPart("耐久度 311/400（已耗尽，不再过滤）") == "311/400", "带前缀和括号");
        Check(TextRules.FractionPart("2498 ml / 3000 ml") == "2498 ml / 3000 ml", "带单位");
        Check(TextRules.FractionPart("没有数字") == null, "没有分数返回 null");
        Check(TextRules.FractionPart("12 / 12 L  幽灵水") == "12 / 12 L", "分数后面两个空格跟着名字");
        Check(TextRules.FractionPart("6/6升，98.47% 基础水") == "6/6升", "分数后面全角逗号跟着说明");
        Check(TextRules.FractionPart("4 / 100  自充电能量电池") == "4 / 100", "电池读数");
        Check(TextRules.ReadFraction("1,000/2,000，备注", false, null, null, out a, out b) && a == 1000f && b == 2000f, "千位分隔符不当说明分隔");

        // 模板没探到时退回通用规则。
        Check(TextRules.ReadFraction("耐久度 311/400", false, null, null, out a, out b) && a == 311f && b == 400f, "退回通用规则");
        Check(!TextRules.ReadFraction("没有数字", false, null, null, out a, out b), "没有分数时不画条");
        Check(!TextRules.ReadFraction("3/0", false, null, null, out a, out b), "上限为 0 时不画条");

        // 有模板时按模板读，语言无关。
        Check(TextRules.ReadFraction("耐久度 311/400", true, "耐久度 ", "/", out a, out b) && a == 311f && b == 400f, "按模板读");
        Check(TextRules.ReadFraction("耐久度 0/400（已耗尽）", true, "耐久度 ", "/", out a, out b) && b == 400f, "模板读法忽略末尾注解");
        Check(TextRules.ReadFraction("其它行 311/400", true, "耐久度 ", "/", out a, out b), "模板对不上时退回通用规则");

        // 末尾括号里的分数（物品详情伪装耐久度注解等）。
        Check(TextRules.ParenFraction("150/400（显示 400/400）", out a, out b) && a == 400f && b == 400f, "括号分数：中文带前缀");
        Check(TextRules.ParenFraction("（显示 400/400）", out a, out b) && a == 400f && b == 400f, "括号分数：纯中文括号");
        Check(TextRules.ParenFraction("150/400 (shown 400/400)", out a, out b) && a == 400f && b == 400f, "括号分数：英文带前缀");
        Check(TextRules.ParenFraction("(shown 400/400)", out a, out b) && a == 400f && b == 400f, "括号分数：纯英文括号");
        Check(TextRules.ParenFraction("(400/400)", out a, out b) && a == 400f && b == 400f, "括号分数：纯分数括号");
        Check(!TextRules.ParenFraction("400/400", out a, out b), "括号分数：无括号返回 false");
        Check(!TextRules.ParenFraction("150/400 (no fraction)", out a, out b), "括号分数：括号里无分数返回 false");
        Check(!TextRules.ParenFraction("150/400（已耗尽）", out a, out b), "括号分数：中文括号无分数返回 false");
        Check(!TextRules.ParenFraction("150/400 (shown 400/0)", out a, out b), "括号分数：分母为 0 返回 false");
        Check(!TextRules.ParenFraction(null, out a, out b) && !TextRules.ParenFraction("", out a, out b), "括号分数：空串返回 false");
    }

    private static void Templates()
    {
        string prefix, mid, suffix;
        TextRules.SplitTemplate("耐久度 987/654 点", "987", "654", out prefix, out mid, out suffix);
        Check(prefix == "耐久度 " && mid == "/" && suffix == " 点", "切出前缀、中间和后缀");

        TextRules.SplitTemplate("耐久度 987/654", "987", "654", out prefix, out mid, out suffix);
        Check(suffix != null && suffix.Length == 0, "没有后缀时是空串");

        TextRules.SplitTemplate("没有数字", "987", "654", out prefix, out mid, out suffix);
        Check(prefix == null, "哨兵不在时切不出来");

        TextRules.SplitTemplate("只有 654 一个 987", "987", "654", out prefix, out mid, out suffix);
        Check(prefix == null, "顺序反了也切不出来");

        float a, b;
        Check(TextRules.MatchTemplate("耐久度 311/400", "耐久度 ", "/", out a, out b) && a == 311f, "按模板取到第一个数");
        Check(!TextRules.MatchTemplate("耐久度", "耐久度 ", "/", out a, out b), "没有斜杠读不出来");
    }

    private static void Captions()
    {
        Check(TextRules.TrailingGroup("去除的污染物（昨夜）") == 6, "末尾括号的起点");
        Check(TextRules.TrailingGroup("效率（电子元件（普通））") == 2, "嵌套括号取最外层");
        Check(TextRules.TrailingGroup("纯度") == -1, "没有括号返回 -1");
        Check(TextRules.TrailingGroup("）") == -1, "单字符返回 -1");

        Check(TextRules.CaptionList("内含：铁锭、铜锭"), "认出“说明：清单”");
        Check(TextRules.CaptionList("Contents: iron, copper"), "英文的说明也认");
        Check(!TextRules.CaptionList("价格：500（铁锭×2）"), "带括号注解的不算清单");
        Check(!TextRules.CaptionList("没有冒号"), "没有冒号不算");
        Check(!TextRules.CaptionList("这是一个特别长的说明句子：内容"), "说明太长不算");
        Check(!TextRules.CaptionList("数量 3：铁锭"), "说明里有数字不算");
    }


    /// 物品详情（Item Details 0.7.7）实际写出的几种文本，按它的 zh.csv 抄的。
    private static void ItemDetailsShapes()
    {
        float a, b;
        // hidden.durability “耐久度：{0}/{1}”：冒号拆列后数值就是纯分数
        Check(TextRules.ReadFraction("311/400", true, "耐久度 ", "/", out a, out b) && b == 400f, "耐久度：311/400");

        // inner.durability “{0}：耐久度 {1}/{2}”：按模板读
        Check(TextRules.ReadFraction("耐久度 311/400", true, "耐久度 ", "/", out a, out b) && a == 311f, "滤水器：耐久度 311/400");

        // inner.filters “{0} ×{1}：最低耐久度 {2}/{3}”：前缀不是模板，退回通用规则
        Check(TextRules.ReadFraction("最低耐久度 311/400", true, "耐久度 ", "/", out a, out b) && a == 311f, "最低耐久度 311/400 退回通用规则");

        // hidden.durability_faked “真实耐久度：{0}/{1}（显示 {2}/{3}）”
        Check(TextRules.ReadFraction("311/400（显示 400/400）", true, "耐久度 ", "/", out a, out b) && b == 400f, "真实耐久度带括号注解");

        // storage.contains “内含：A×2、B、C”
        Check(TextRules.CaptionList("内含：铁锭×2、铜锭×1、塑料"), "内含清单");
        Check(TextRules.CaptionList("Contains: iron x2, copper"), "英文内含清单");

        // wine.composition “成分：糖度 {0}‰、污染物 {1}‰”
        Check(TextRules.CaptionList("成分：糖度 12‰、污染物 3‰"), "成分清单");

        // 带括号注解的耐久度行不是内容物清单，不能删
        Check(!TextRules.CaptionList("真实耐久度：311/400（显示 400/400）"), "带括号的耐久度行不算清单");
    }


    /// 一行里好几组“名字 +N%”时应当拆成多行，名字靠左、百分比右对齐。
    private static void PercentLists()
    {
        List<string[]> pairs = TextRules.PercentPairs("海德拉科技微型净水器 +6.96% 紫外线灯 +1.34% 滤水器 +1.03%");
        Check(pairs != null && pairs.Count == 3, "拆出三组，实际 " + (pairs == null ? 0 : pairs.Count));
        Check(pairs != null && pairs[0][0] == "海德拉科技微型净水器" && pairs[0][1] == "+6.96%", "第一组是名字加百分比");
        Check(pairs != null && pairs[2][0] == "滤水器" && pairs[2][1] == "+1.03%", "最后一组也对");

        pairs = TextRules.PercentPairs("净水器 +0.77% 净水药片 +0.23%");
        Check(pairs != null && pairs.Count == 2 && pairs[1][0] == "净水药片", "两组也能拆");

        Check(TextRules.PercentPairs("破旧 -75%") == null, "只有一组不拆");
        Check(TextRules.PercentPairs("每次使用 +5% 速度 +2% 的加成") == null, "后面还有别的字不拆");
        Check(TextRules.PercentPairs("+5% +2%") == null, "没有名字不拆");
        Check(TextRules.PercentPairs("没有百分比") == null, "没有百分比不拆");

        // 种子词条那种一整句里夹了三个百分比的，是句子不是列表，不能拆。
        Check(TextRules.PercentPairs("多年生（固有）: 收获后仍会存活，并再次结果。 收获数量 -25%, 生长速度 -20%, 种子产量 -50%") == null,
            "带句子标点的长行不拆");

        // 行首的项目符号要去掉。
        pairs = TextRules.PercentPairs("-净水器 +0.77% 净水药片 +0.23%");
        Check(pairs != null && pairs[0][0] == "净水器", "去掉行首的 -");
    }


    /// 没有冒号、行尾是“+25%”的行，前面的短名字当标签。
    /// 竖线隔开的段里没有冒号的“名字 数值”。
    private static void NameNumbers()
    {
        string label, value;
        Check(TextRules.NameNumber("精工扩舱 0", out label, out value) && label == "精工扩舱" && value == "0", "精工扩舱 0");
        Check(TextRules.NameNumber("储水箱扩容 0/6", out label, out value) && value == "0/6", "储水箱扩容 0/6");
        Check(TextRules.NameNumber("水量 0/12 升", out label, out value) && label == "水量" && value == "0/12 升", "单位留在数值里");
        Check(TextRules.NameNumber("酒瓶区 6x4", out label, out value) && value == "6x4", "酒瓶区 6x4");
        Check(TextRules.NameNumber("温度 -5", out label, out value) && value == "-5", "带负号");
        Check(!TextRules.NameNumber("3号仓 12", out label, out value), "名字里有数字不拆");
        Check(!TextRules.NameNumber("没有数字", out label, out value), "没有数字不拆");
        Check(!TextRules.NameNumber("等级12", out label, out value), "数字前没有空格不拆");
        Check(!TextRules.NameNumber("收获后仍会存活，并再次结果 3", out label, out value), "句子不拆");
        Check(TextRules.NameNumber("Precision expansion 0", out label, out value) && label == "Precision expansion" && value == "0", "英文长名字");
        Check(TextRules.NameNumber("Water tank expansion 0/6", out label, out value) && value == "0/6", "Water tank expansion 0/6");
        Check(TextRules.NameNumber("Tier 2 filter 3/5", out label, out value) && label == "Tier 2 filter" && value == "3/5", "名字中间的数字不拆");
        Check(TextRules.NameNumber("Mk 2 扩展 1", out label, out value) && label == "Mk 2 扩展" && value == "1", "Mk 2 扩展 1");
        Check(!TextRules.NameNumber("数值 1.20 (1.17)", out label, out value), "数字后面有括号不拆");
        Check(!TextRules.NameNumber("一二三四五六七八九十一二三 5", out label, out value), "中文名字超过 12 个字不拆");
        Check(TextRules.TrailingPercent("Illegal weapons smuggling -35%", out label, out value) && value == "-35%", "英文百分比名字");
    }

    private static void TrailingPercents()
    {
        string label, value;
        Check(TextRules.TrailingPercent("种子产量 +25%", out label, out value) && label == "种子产量" && value == "+25%", "种子产量 +25%");
        Check(TextRules.TrailingPercent("黑市溢价 -70%", out label, out value) && label == "黑市溢价", "负数也认");
        Check(!TextRules.TrailingPercent("生长速度 -20%, 种子产量 -50%", out label, out value), "列表行不认");
        Check(!TextRules.TrailingPercent("收获后仍会存活，并再次结果。 收获数量 -25%", out label, out value), "句子不认");
        Check(!TextRules.TrailingPercent("复杂度：+2", out label, out value), "没有百分比不认");
        Check(!TextRules.TrailingPercent("+25%", out label, out value), "只有百分比没有名字不认");
    }

    /// 滤水器标签行挪进状态节后，与物品详情或原版耐久度行重复时只保留正式那一条。
    private static void SplitSections()
    {
        string[] gaps = { Sections.Power, Sections.Liquid, Sections.Machine };
        var lines = new List<Line>();
        for (int i = 0; i < 4; i++)
        {
            if (i > 0) lines.Add(MakeLine(gaps[i - 1], "gap"));
            lines.Add(MakeLine(Sections.Mods, "ABCD"[i].ToString()));
            var blocks = Layout.Group(lines, new RowOptions { Ticket = true });
            bool ok = blocks.Count == i + 1 && blocks[0].Key == Sections.Mods && blocks[0].Rows.Count == i + 1;
            for (int j = 0; ok && j <= i; j++)
                ok = blocks[0].Rows[j].Plain == "ABCD"[j].ToString() && (j == 0 || blocks[j].Key == gaps[j - 1]);
            Check(ok, "分节按首见顺序合并 " + (i + 1));
        }
        var separate = Layout.Group(new List<Line> {
            MakeLine(Sections.Title, "A"), MakeLine(Sections.Desc, "B"),
            MakeLine(Sections.Title, "C"), MakeLine(Sections.Desc, "D")
        }, new RowOptions { Ticket = true });
        Check(separate.Count == 4 && separate[2].Rows[0].Plain == "C" && separate[3].Rows[0].Plain == "D",
            "标题描述保留原位");
    }

    private static void ConditionDedup()
    {
        RowOptions zh = new RowOptions();
        zh.Ticket = true;
        zh.MaxChars = 46;
        zh.FractionBars = true;
        zh.TemplateKnown = true;
        zh.TemplatePrefix = "耐久度 ";
        zh.TemplateMid = "/";

        RowOptions en = new RowOptions();
        en.Ticket = true;
        en.MaxChars = 46;
        en.FractionBars = true;
        en.TemplateKnown = true;
        en.TemplatePrefix = "Durability ";
        en.TemplateMid = "/";

        // 中文精确重复（中间隔了别的节，验证先合并再去重）
        List<Line> lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        lines.Add(MakeLine(Sections.Info, "重量：1 kg"));
        lines.Add(MakeLine(Sections.Condition, "耐久度：400/400"));
        Block cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "耐久度",
            "滤水器中文精确重复：只保留耐久度行");

        // 中文伪装耐久度揭示（真实耐久度 + 括号里显示值；反向顺序也一样去重）
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        lines.Add(MakeLine(Sections.Condition, "真实耐久度：150/400（显示 400/400）"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "真实耐久度",
            "滤水器中文伪装揭示：只保留真实耐久度行");

        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Condition, "真实耐久度：150/400（显示 400/400）"));
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "真实耐久度",
            "滤水器中文伪装揭示（反向顺序）：只保留真实耐久度行");

        // 英文精确重复
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[Label] Durability 400/400"));
        lines.Add(MakeLine(Sections.Condition, "Durability: 400/400"));
        cond = FindBlock(Layout.Group(lines, en), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "Durability",
            "滤水器英文精确重复：只保留 Durability 行");

        // 英文伪装耐久度揭示
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[Label] Durability 400/400"));
        lines.Add(MakeLine(Sections.Condition, "True durability: 150/400 (shown 400/400)"));
        cond = FindBlock(Layout.Group(lines, en), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "True durability",
            "滤水器英文伪装揭示：只保留 True durability 行");

        // 原版带进度条的耐久度行（条后裸分数 & 条后括号分数）
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        lines.Add(MakeBarLine(Sections.Condition, "耐久度 ", 1f, " 400/400"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "耐久度",
            "原版带进度条的耐久度（裸分数）：去掉重复标签行");

        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        lines.Add(MakeBarLine(Sections.Condition, "耐久度 ", 1f, " (400/400)"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && !cond.Rows[0].FromLabel && cond.Rows[0].Plain == "耐久度",
            "原版带进度条的耐久度（括号分数）：去掉重复标签行");

        // 不匹配的分数（不同上限）：标签行必须保留
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        lines.Add(MakeLine(Sections.Condition, "电量：50/100"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 2 && cond.Rows[0].FromLabel,
            "不同上限的状态行不误删标签行");

        // 括号分数相同但主分母不同：标签行保留
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 400/400"));
        lines.Add(MakeLine(Sections.Condition, "真实耐久度：150/500（显示 400/400）"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 2 && cond.Rows[0].FromLabel,
            "主分母不同时不误删标签行");

        // 只有标签耐久度行、没有其他耐久度行：保留标签行
        lines = new List<Line>();
        lines.Add(MakeLine(Sections.Label, "[标签] 耐久度 311/400"));
        cond = FindBlock(Layout.Group(lines, zh), Sections.Condition);
        Check(cond != null && cond.Rows.Count == 1 && cond.Rows[0].FromLabel && cond.Rows[0].Plain == "[标签]",
            "只有标签耐久度行时保留");
    }

    private static void ItemDetailsPurification()
    {
        const string slot = "item_details.tooltip_sections.v1.read";
        const string canonical = "预计今晚净化：25毫升（幽灵水 → 基础水）";
        RichTextBuilder builder = new RichTextBuilder();
        Check(ItemDetailsSections.ReadPurification(builder).Signature == 0, "没有物品详情时无预测");

        ItemDetailsRun[] runs = {
            new ItemDetailsRun("line", "滤水器：400/400", RenderHandler.ColorPalette.Cyan, 0, 0, 0, ""),
            new ItemDetailsRun("line", canonical, RenderHandler.ColorPalette.Cyan, 0, 0, 0, "")
        };
        var metadata = new ValueTuple<int, string, object>[] {
            new ValueTuple<int, string, object>(1, "purification", new ValueTuple<int, int, int>(25, 9650, 9880))
        };
        var fields = new Dictionary<string, object>();
        fields.Add("rowData", metadata);
        Func<RichTextBuilder, Action<string, IReadOnlyList<ItemDetailsRun>, ItemDetailsFields>, bool> send =
            delegate(RichTextBuilder readBuilder, Action<string, IReadOnlyList<ItemDetailsRun>, ItemDetailsFields> receive)
            {
                if (!ReferenceEquals(readBuilder, builder)) return false;
                receive("machine-interior", runs, fields);
                return true;
            };
        AppDomain.CurrentDomain.SetData(slot, send);
        try
        {
            var forecast = ItemDetailsSections.ReadPurification(builder);
            var lines = new List<Line> { MakeLine(Sections.Mods, runs[0].Item2), MakeLine(Sections.Mods, canonical) };
            ItemDetailsSections.Apply(lines, builder, forecast);
            Check(lines[1].Key == Sections.Machine && lines[1].Plain == canonical + " (96.50% → 98.80%)",
                "机器节保留水质档位、净化量及物品详情给出的前后百分比");
            Check(TextUnits.Plain(lines[1].Segs) == lines[1].Plain && lines[0].Plain == runs[0].Item2,
                "百分比进入真正显示的片段，同行标记没有影响其他机器信息");

            metadata[0].Item3 = new ValueTuple<int, int, int>(25, 9649, 9880);
            Check(ItemDetailsSections.ReadPurification(builder).Signature != forecast.Signature,
                "规范文本不变而实际纯度改变时，布局缓存签名也改变");
            Check(ItemDetailsSections.ReadPurification(new RichTextBuilder()).Signature == 0,
                "预测不串到没有区块的其他物品");

            var missing = new List<Line> { MakeLine(Sections.Mods, runs[0].Item2) };
            ItemDetailsSections.Apply(missing, builder, forecast);
            Check(missing.Count == 1 && missing[0].Plain == runs[0].Item2,
                "原始预测行不存在时不主动添加预测");

            metadata[0].Item3 = new ValueTuple<int, int, int>(25, 9650, 10001);
            Check(ItemDetailsSections.ReadPurification(builder).Signature == 0, "不展示超出范围的纯度");
            runs[1].Item2 += " (96.50% → 98.80%)";
            metadata[0].Item3 = new ValueTuple<int, int, int>(25, 9650, 9880);
            Check(ItemDetailsSections.ReadPurification(builder).Signature == 0, "上游已提供百分比时不重复补充");
        }
        finally { AppDomain.CurrentDomain.SetData(slot, null); }
    }

    private static void TooltipLines()
    {
        const string hint = "双击以打开";
        Line native = MakeLine(Sections.Container, " " + hint);
        native.Segs[0].Color = RenderHandler.ColorPalette.LightBlue;
        Block container = Layout.Group(new List<Line> { native, MakeLine(Sections.Container, "充电速度：每晚 +6"),
            MakeLine(Sections.Container, hint + "（额外）") }, new RowOptions { Ticket = true })[0];
        Block kept = container.WithoutContainerHint(hint);
        Check(kept.Rows.Count == 2 && TextUnits.Plain(kept.Rows[0].Value) == "每晚 +6"
            && kept.Rows[1].Plain == hint + "（额外）", "Container 只去掉原生提示，保留速度与未知行");
        Check(container.Rows.Count == 3 && container.WithoutContainerHint(null) == container, "缺译文保留原节");

        Settings.IsTicket = false;
        Check(ItemDrawerTooltip.Begin(new GameItemElement()) == null, "Classic 普通物不接管追加行");
        Settings.IsTicket = true;
        GameItemElement item = new GameItemElement();
        Layout.LastItem = item;
        LayoutResult basis = Layout.LastResult = new LayoutResult { Blocks = new List<Block>() };
        LayoutResult previous = null;
        // 两个入口共用同一套请求回调。模拟首建、复用、数量变化和被其他模组截断。
        foreach (string mode in new[] { "GetTooltip", "GetTooltipAdvanced", "changed", "skip", "builder", "text", "edit", "early", "hidden", "drawer" })
        {
            bool drawer = mode == "drawer";
            GameItemElement owner = drawer ? new GameItemElement { identifier = "item_drawer", parentInventory = new GameInventory() } : item;
            if (drawer) item.parentInventory = new GameInventory { Parent = owner };
            ItemDrawerTooltip.Request r = ItemDrawerTooltip.Begin(owner);
            try
            {
                RichTextBuilder b = new RichTextBuilder { new Seg { Text = "base" } };
                RichText text = new RichText();
                if (drawer) Check(ItemDrawerTooltip.Keep(new Frame { Item = item }, b), "抽屉捕获直接子物");
                else ItemDrawerTooltip.Basic(item, b);
                if (mode == "early") b.Add(new Seg { Text = "early" });
                ItemDrawerTooltip.Arrange(owner, mode == "builder" ? new RichTextBuilder() : b);
                string count = mode == "changed" ? "持有 0" : "持有 3";
                b.Add(new Seg { NewLine = true });
                b.Add(new Seg { Text = "Example", Italic = true, Color = RenderHandler.ColorPalette.LightBlue });
                b.Add(new Seg { NewLine = true });
                b.Add(new Seg { Text = count });
                if (mode == "edit") b[0].Text = "changed";
                if (mode == "hidden") Settings.ShowModInfo = new Settings.Switch { Value = false };
                if (mode != "skip") ItemDrawerTooltip.NoteOriginal(owner, text);
                var match = ItemDrawerTooltip.Match(r, owner, mode == "text" ? new RichText() : text);
                if (mode == "skip" || mode == "builder" || mode == "text" || mode == "edit" || mode == "early")
                    Check(match == null, mode + " 保留原窗");
                else if (mode == "hidden") Check(match != null && match.Result == basis, "关闭附加信息");
                else
                {
                    Check(match != null && match.Subject == item && match.Result.Blocks.Count == 1
                        && match.Result.Blocks[0].Key == Sections.Mods && match.Result.Blocks[0].Rows.Count == 1
                        && match.Result.Blocks[0].Rows[0].Plain == count && basis.Blocks.Count == 0, mode + " 持有数一次");
                    if (mode == "GetTooltipAdvanced") Check(match.Result == previous, "追加行相同复用视图");
                    if (mode == "changed") Check(match.Result != previous, "持有数变化刷新");
                    previous = match.Result;
                }
            }
            finally { ItemDrawerTooltip.End(r); Settings.ShowModInfo = null; }
        }
    }

    private static Line MakeLine(string key, string text)
    {
        Line l = new Line();
        l.Key = key;
        l.Plain = text;
        Seg s = new Seg();
        s.Text = text;
        l.Segs.Add(s);
        return l;
    }

    private static Line MakeBarLine(string key, string label, float ratio, string suffix)
    {
        Line l = new Line();
        l.Key = key;
        l.Plain = label + suffix;
        Seg s0 = new Seg();
        s0.Text = label;
        l.Segs.Add(s0);
        Seg bar = new Seg();
        bar.Text = "        ";
        bar.Bar = new BarMark();
        bar.Bar.Ratio = ratio;
        l.Segs.Add(bar);
        Seg s2 = new Seg();
        s2.Text = suffix;
        l.Segs.Add(s2);
        return l;
    }

    private static Block FindBlock(List<Block> blocks, string key)
    {
        for (int i = 0; i < blocks.Count; i++) if (blocks[i].Key == key) return blocks[i];
        return null;
    }

    // ---------------------------------------------------------------- 回放

    /// 回放语料（dev 构建全量导出写的 rows-*.txt，见 RowCorpus）：把每件物品进 Group 的行读回来重跑一遍，
    /// 结果要和导出时游戏里算的一模一样。语料是游戏的文字，不进仓库；目录不存在就跳过。
    private static void Replay(string dir)
    {
        if (dir == null || !System.IO.Directory.Exists(dir))
        {
            Console.WriteLine("replay: no corpus, skipped");
            return;
        }
        string[] files = System.IO.Directory.GetFiles(dir, "rows-*.txt");
        Array.Sort(files, StringComparer.Ordinal);
        for (int i = 0; i < files.Length; i++)
        {
            RowOptions options;
            bool cjk;
            List<RowCorpus.Item> items = RowCorpus.Read(System.IO.File.ReadAllText(files[i]), out options, out cjk);
            UISettings.Scale = cjk ? 1.2f : 1f;
            TextUnits.Configure();
            int same = 0, shown = 0;
            for (int k = 0; k < items.Count; k++)
            {
                RowCorpus.Item item = items[k];
                System.Text.StringBuilder sb = new System.Text.StringBuilder();
                string crash = null;
                try { RowCorpus.Describe(sb, Layout.Group(item.Lines, options)); }
                catch (Exception e) { crash = e.GetType().Name + ": " + e.Message; }
                string[] got = sb.ToString().Split(new char[] { (char)10 }, StringSplitOptions.RemoveEmptyEntries);
                int at = -1;
                if (crash == null)
                {
                    int n = Math.Max(got.Length, item.Expected.Count);
                    for (int j = 0; j < n && at < 0; j++)
                        if (j >= got.Length || j >= item.Expected.Count || got[j] != item.Expected[j]) at = j;
                }
                if (crash == null && at < 0)
                {
                    same++;
                    passed++;
                    continue;
                }
                failed++;
                if (shown++ >= 8) continue;
                Console.WriteLine("FAIL  replay " + System.IO.Path.GetFileName(files[i]) + " " + item.Id);
                if (crash != null) Console.WriteLine("      " + crash);
                else
                {
                    Console.WriteLine("      expected: " + (at < item.Expected.Count ? item.Expected[at] : "(nothing)"));
                    Console.WriteLine("      got:      " + (at < got.Length ? got[at] : "(nothing)"));
                }
            }
            Console.WriteLine("replay: {0} {1}/{2} items match", System.IO.Path.GetFileName(files[i]), same, items.Count);
        }
        UISettings.Scale = 1f;
        TextUnits.Configure();
    }

    // ---------------------------------------------------------------- 工具

    /// 直接拼 Unit，不经过 Seg。
    private static List<Unit> Units(string text)
    {
        List<Unit> list = new List<Unit>();
        TextUnits.Append(list, text, 0);
        return list;
    }

    private static void Check(bool ok, string name)
    {
        if (ok) { passed++; return; }
        failed++;
        Console.WriteLine("FAIL  " + name);
    }
}
