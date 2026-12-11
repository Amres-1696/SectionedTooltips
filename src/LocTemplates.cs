using System;
using System.Collections.Generic;
using System.Globalization;

namespace SectionedTooltips
{
    /// <summary>
    /// 用哨兵数字反查游戏本地化的模板。工具提示里的“耐久度 311/400”是
    /// LocHelper.GetLocalizedMechanic("mech_durability_display", 当前, 上限) 拼出来的，
    /// 把前缀写死只对一种语言有效。这里传进哨兵数字，从结果里切出两个数字前后的字面量，
    /// 于是任何语言都能解析。交易价格和枪械属性的标签也从当前语言读取。
    /// </summary>
    internal static class LocTemplates
    {
        private const string DurabilityKey = "mech_durability_display";
        private const string StorageTabsKey = "mech_storage_bay_tabs";
        private const string EstimatedValueKey = "mech_tooltip_est_value";

        private static readonly string[] PriceKeys =
        {
            EstimatedValueKey, "mech_tooltip_unit_barter", "mech_tooltip_total_barter", "mech_tooltip_bought_at"
        };

        private static readonly string[] GunStatKeys =
        {
            "mech_gun_firepower", "mech_gun_style", "mech_gun_reliability", "mech_gun_recoil",
            "mech_gun_ergonomics", "mech_gun_accuracy"
        };

        // 三位数哨兵：模板里不会有别的数字，也基本不会被千位分隔符拆开。
        private const int SentinelNow = 987;
        private const int SentinelMax = 654;

        private static string checkedLocale;
        private static bool known;
        private static string prefix = "", mid = "";
        private static string storageTabs = "";
        private static readonly HashSet<string> priceLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static readonly HashSet<string> gunStatLabels = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static string baseValueLabel = "";

        /// <summary>是否探到了模板。</summary>
        internal static bool Known { get { return known; } }

        /// <summary>模板里第一个数字前面、两个数字中间的字面量。</summary>
        internal static string Prefix { get { return prefix; } }
        internal static string Mid { get { return mid; } }

        /// <summary>储藏区“储物标签页 1/5”那一行的标签（去掉冒号）；没探到时为空。</summary>
        internal static string StorageTabs { get { return storageTabs; } }

        internal static bool IsPriceLabel(string label)
        {
            return priceLabels.Contains(label) || label == "Sell" || label == "售价" || label == "售價" ||
                label == "Purchase Price" || label == "购买价格" || label == "購買價格" || label == "預估價值";
        }

        internal static bool IsListPriceLabel(string label)
        {
            return (baseValueLabel.Length > 0 && string.Equals(label, baseValueLabel, StringComparison.OrdinalIgnoreCase)) ||
                label == "List" || label == "标价" || label == "標價" || label == "基礎價值";
        }

        internal static bool IsGunStatLabel(string label)
        {
            return gunStatLabels.Contains(label) || label == "火力" || label == "Firepower";
        }

        /// <summary>换语言后重探一次；同一个语言里只做一次。</summary>
        internal static void Check()
        {
            string locale;
            try { locale = LocHelper.GetCurrentLocaleCode(); }
            catch { return; }
            if (locale == checkedLocale) return;
            checkedLocale = locale;
            known = false;
            storageTabs = ProbeLabel(StorageTabsKey);
            ProbeValueLabels();
            string sample;
            try { sample = LocHelper.GetLocalizedMechanic(DurabilityKey, new object[] { SentinelNow, SentinelMax }); }
            catch { return; }
            string head, between, tail;
            TextRules.SplitTemplate(sample, SentinelNow.ToString(CultureInfo.InvariantCulture),
                SentinelMax.ToString(CultureInfo.InvariantCulture), out head, out between, out tail);
            if (head == null) return;
            prefix = head;
            mid = between;
            known = true;
        }

        /// 工具提示从游戏已有的交易模板取标签，避免把恰好归进价值节的其他数字当作价格。
        private static void ProbeValueLabels()
        {
            priceLabels.Clear();
            gunStatLabels.Clear();
            baseValueLabel = "";
            string number = SentinelNow.ToString(CultureInfo.InvariantCulture);
            string next = SentinelMax.ToString(CultureInfo.InvariantCulture);
            for (int i = 0; i < PriceKeys.Length; i++)
            {
                try
                {
                    bool estimated = PriceKeys[i] == EstimatedValueKey;
                    object[] args = estimated ? new object[] { SentinelNow, SentinelMax } : new object[] { SentinelNow };
                    string sample = TextUnits.Plain(LocHelper.GetLocalizedMechanic(PriceKeys[i], args) ?? "");
                    int first = sample.IndexOf(number, StringComparison.Ordinal);
                    if (first <= 0) continue;
                    string label = sample.Substring(0, first).Trim().TrimEnd(':', '：').Trim();
                    if (label.Length > 0) priceLabels.Add(label);
                    if (!estimated) continue;
                    int start = first + number.Length;
                    int second = sample.IndexOf(next, start, StringComparison.Ordinal);
                    if (second > start)
                        baseValueLabel = sample.Substring(start, second - start)
                            .Trim().TrimStart(',', '，', '、').Trim().TrimEnd(':', '：').Trim();
                }
                catch { }
            }
            for (int i = 0; i < GunStatKeys.Length; i++)
            {
                try
                {
                    string label = TextUnits.Plain(LocHelper.GetLocalizedMechanic(GunStatKeys[i]) ?? "").Trim();
                    if (label.Length > 0) gunStatLabels.Add(label);
                }
                catch { }
            }
        }

        /// 两个数字的模板里第一个数字前面的字，去掉空白和冒号；探不到返回空串。
        private static string ProbeLabel(string key)
        {
            try
            {
                string sample = LocHelper.GetLocalizedMechanic(key, new object[] { SentinelNow, SentinelMax });
                string head, between, tail;
                TextRules.SplitTemplate(sample, SentinelNow.ToString(CultureInfo.InvariantCulture),
                    SentinelMax.ToString(CultureInfo.InvariantCulture), out head, out between, out tail);
                return head == null ? "" : head.Trim().TrimEnd(':', '：').Trim();
            }
            catch { return ""; }
        }
    }
}
