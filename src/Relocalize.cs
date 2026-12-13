using System;
using System.Collections.Generic;
using UnityEngine.Localization.Settings;

namespace SectionedTooltips
{
    /// 游戏可能在玩家选语言之前缓存效果文案。只翻译本方副本中能核实来源的完整名称和描述。
    internal static class Relocalize
    {
        // 效果 id、名字键、描述键和描述的参数，照游戏静态构造函数里的写法。
        private static readonly object[][] Effects =
        {
            new object[] { "MODULE_EFFECT_PREMIUM", "mech_module_effect_premium_name", "mech_module_effect_premium_desc", new object[] { 20 } },
            new object[] { "MODULE_EFFECT_INFERIOR", "mech_module_effect_inferior_name", "mech_module_effect_inferior_desc", new object[] { 19 } },
            new object[] { "MODULE_EFFECT_RECEIVER", "mech_module_effect_receiver_name", "mech_module_effect_receiver_desc", new object[] { 10 } },
            new object[] { "MODULE_EFFECT_TOP_MOUNT", "mech_module_effect_top_mount_name", "mech_module_effect_top_mount_desc", new object[] { 20 } },
            new object[] { "MODULE_EFFECT_SIDE_MOUNT", "mech_module_effect_side_mount_name", "mech_module_effect_side_mount_desc", new object[] { 20 } },
            new object[] { "MODULE_EFFECT_OVERVOLTED", "mech_module_effect_overvolted_name", "mech_module_effect_overvolted_desc", new object[] { 200, 10 } },
            new object[] { "MODULE_EFFECT_DEGRADING", "mech_module_effect_degrading_name", "mech_module_effect_degrading_desc", new object[] { 1 } },
            new object[] { "MODULE_EFFECT_LEARNING_ALGORITHM", "mech_module_effect_learning_algorithm_name", "mech_module_effect_learning_algorithm_desc", new object[] { 1 } },
            new object[] { "MODULE_EFFECT_NEGATIVE_FEEDBACK", "mech_module_effect_negative_feedback_name", "mech_module_effect_negative_feedback_desc", new object[] { 25, 25 } },
            new object[] { "NODE_EFFECT_SUPPORT", "mech_module_effect_support_node_name", "mech_module_effect_support_node_desc", new object[] { 20 } },
        };

        private static string checkedFor;
        private static readonly HashSet<string> sources = new HashSet<string> { "en" };

        // 同一物品的原始切片可能一直不变，须在 Layout 查缓存之前检查语言。
        internal static void Check()
        {
            string locale;
            try { locale = LocHelper.GetCurrentLocaleCode(); }
            catch { locale = null; }
            if (locale == checkedFor) return;
            checkedFor = locale;
            if (!string.IsNullOrEmpty(locale)) sources.Add(locale);
            Settings.Version++;
        }

        internal static void Apply(List<Seg> segs, string[] keys)
        {
            if (!SectionedTooltipsMod.Active || !Settings.On(Settings.Enabled) || string.IsNullOrEmpty(checkedFor)) return;
            try
            {
                for (int i = 0; i + 2 < segs.Count; i++)
                {
                    if (keys[i] != Sections.Module || keys[i + 1] != Sections.Module || keys[i + 2] != Sections.Module ||
                        !segs[i + 1].NewLine || (i > 0 && !segs[i - 1].NewLine) || (i + 3 < segs.Count && !segs[i + 3].NewLine) ||
                        segs[i].Color != RenderHandler.ColorPalette.LightBlue || segs[i + 2].Color != RenderHandler.ColorPalette.LightBlue)
                        continue;
                    Translate(segs[i], segs[i + 2]);
                }
            }
            catch (Exception e)
            {
                SectionedTooltipsMod.Error("re-localising module effects failed: " + e.Message);
            }
        }

        private static void Translate(Seg title, Seg body)
        {
            foreach (object[] fx in Effects)
            {
                ModuleEffectHelper.ModuleEffect effect;
                if (!ModuleEffectHelper.moduleEffects.TryGetValue((string)fx[0], out effect) || effect == null ||
                    title.Text != effect.displayName || body.Text != effect.description) continue;

                string nameKey = (string)fx[1], descKey = (string)fx[2];
                object[] args = (object[])fx[3];
                string name = LocHelper.GetLocalizedMechanic(nameKey);
                string desc = LocHelper.GetLocalizedMechanic(descKey, args);
                if ((name == title.Text && desc == body.Text) || Missing(name) || Missing(desc) ||
                    name == nameKey || desc == descKey) return;

                // 任一字段被第三方改写就整对保留。只查英文和已见语言，不切换全局语言。
                var db = LocalizationSettings.StringDatabase;
                foreach (var locale in LocalizationSettings.AvailableLocales.Locales)
                {
                    string code = locale.Identifier.Code;
                    if (code == checkedFor || !sources.Contains(code)) continue;
                    if (db.GetLocalizedString("Mechanic", nameKey, locale) != title.Text ||
                        db.GetLocalizedString("Mechanic", descKey, args, locale) != body.Text) continue;
                    title.Text = name;
                    body.Text = desc;
                    return;
                }
                return;
            }
        }

        /// 空，或者本地化系统的“找不到翻译”文本：保留游戏原来的。
        private static bool Missing(string text)
        {
            if (string.IsNullOrEmpty(text)) return true;
            string table, key;
            try { return LocHelper.TryParseMissingTranslation(text, out table, out key); }
            catch { return true; }
        }
    }
}
