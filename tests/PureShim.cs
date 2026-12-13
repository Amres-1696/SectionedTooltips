#pragma warning disable 0649
// 离线自检用的替身：游戏和 Unity 的几个类型，桌面 .NET Framework 装载不了真的。
// 只提供被测文件（TextRules、TextUnits、LayoutModel、LayoutRows、Sections、RowCorpus）用到的成员，
// 只在 tests\test.bat 的编译里出现，不进 mod 产物。

/// 游戏的调色板。名字和数值照抄游戏 0.46D 的 RenderHandler.ColorPalette（数值是 RGB）。
internal static class RenderHandler
{
    internal enum ColorPalette
    {
        None = -1, White = 12895408, VeryLightGray = 11058895, LightGray = 8624059, Gray = 8950922, DarkGray = 5198736,
        VeryDarkGray = 4275576, Black = 2297671, LightPurple = 11567781, Purple = 10312861, DarkPurple = 8407419,
        VeryLightRed = 12822958, LightRed = 12615037, Red = 12472652, DarkRed = 9454675, VeryDarkRed = 6502234,
        LightOrange = 12092762, Orange = 11362567, DarkOrange = 8932401, LightYellow = 9672266, Yellow = 8877056,
        DarkYellow = 6511905, VeryLightGreen = 10533268, LightGreen = 8035658, Green = 5538048, DarkGreen = 4875297,
        VeryDarkGreen = 4212545, LightTurquoise = 4366987, Turquoise = 35154, DarkTurquoise = 1206625,
        VeryLightCyan = 8699076, LightCyan = 4367018, Cyan = 35216, DarkCyan = 1206656, VeryDarkCyan = 2378096,
        LightBlue = 4365501, Blue = 31927, DarkBlue = 1204883, EGreen = 8698449, ERed = 10177085,
    }
}

/// TextUnits.Configure 读这个判断是不是中文排版。Scale 大于 1 时当作中文界面；默认当作没有界面设置。
internal sealed class UISettings
{
    internal static float Scale = 1f;
    private static readonly UISettings one = new UISettings();

    internal static UISettings current { get { return Scale > 1f ? one : null; } }

    internal float GetCharWidthScale() { return Scale; }
}

internal sealed class RichTextBuilder : System.Collections.Generic.List<SectionedTooltips.Seg> { }
internal sealed class RichText { }
internal class GameItem { internal string identifier; internal GameInventory parentInventory; }
internal sealed class GameItemElement : GameItem { }
internal sealed class GameInventory { internal GameItem Parent; internal GameItem GetParentItem() { return Parent; } }
internal static class EmporiumOption { internal static bool ShowModSourceInTooltip = true; }
internal static class ModSourceHelper { internal static string GetItemModName(GameItem item) { return "Example"; } }

internal static class LocHelper
{
    internal static string GetCurrentLocaleCode() { return "zh-CN"; }
}

namespace UnityEngine
{
    /// BarMark.Rgb 的类型；离线不看它的值。
    internal struct Color32
    {
        public byte r, g, b, a;
    }
}

namespace SectionedTooltips
{
    /// LayoutResult 带着它；离线不用。
    internal sealed class ContentsInfo
    {
    }

    /// Sections.TitleOf 要的文案入口；离线直接返回 key。
    internal static class SectionedTooltipsMod
    {
        internal static bool Active = true;
        internal static string L(string key) { return key; }
        internal static void Log(string message) { }
    }

    internal static class Settings
    {
        internal sealed class Switch { internal bool Value; }
        internal static Switch Debug, Enabled, ShowModInfo;
        internal static bool IsTicket = true;
        internal static bool On(Switch s) { return s == null || s.Value; }
    }

    internal static class Fuse
    {
        internal const string LayoutKey = "layout";
        internal static bool IsOpen(string key) { return false; }
        internal static void Ok(string key) { }
    }
    internal static class Dev { internal static bool Dumping; }
    internal sealed class Frame { internal GameItem Item; }
    internal static class Capture
    {
        internal static int Depth;
        internal static void Release(Frame frame) { }
    }
    internal static partial class Layout
    {
        internal static GameItem LastItem;
        internal static LayoutResult LastResult;
        internal static void Apply(Frame frame, RichTextBuilder b) { LastItem = frame.Item; }
    }
    internal static class SliceAccess
    {
        internal static System.Collections.IList Slices(RichTextBuilder b) { return b; }
        internal static Seg Read(object s) { return (Seg)s; }
        internal static int Hash(System.Collections.IList list, bool forBuild = false)
        {
            int h = 0;
            foreach (Seg s in list) h = h * 31 + s.Text.GetHashCode();
            return h;
        }
    }
}
