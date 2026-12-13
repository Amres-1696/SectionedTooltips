// Compile only with src/Contents.cs. Game and Unity inputs are simulated.
using System;
using System.Collections.Generic;
using System.Diagnostics;
using SectionedTooltips;
using UnityEngine;

class ContentsTests
{
    static readonly GameGridInventory grid = new GameGridInventory();
    static readonly MachineryPanel panel = new MachineryPanel { content = grid };
    static readonly GameItem parent = new GameItem { contentWindow = new PixelWindow {
        childElement = new MachineryPanelRow { Panels = new[] { panel } } } };
    static readonly GameItem child = new GameItem { power = true, now = 50, max = 100 };
    static int sig;
    static ContentsInfo data;

    // Hold the parent text constant. Recollect only when the production signature changes.
    static void Refresh(string reason)
    {
        Time.unscaledTime += .4f;
        int next = ContentsInfo.Signature(parent);
        Check(next != sig, reason);
        sig = next;
        data = ContentsInfo.Collect(parent);
    }
    static void Check(bool ok, string why) { if (!ok) throw new Exception(why); }
    static void Main(string[] args)
    {
        Check(ContentsInfo.Signature(parent) == 0 && ContentsInfo.Collect(parent) == null, "empty");
        grid.childItems.Add(child);
        if (args.Length > 0) { Measure(); return; }
        Refresh("insert");
        Check(data.Gauges[0].Ratio == .5f, "initial");
        child.max = 200;
        int reads = GameItem.reads;
        for (int i = 0; i < 10000; i++)
        {
            Time.unscaledTime = .4f + i * .000034f;
            Check(ContentsInfo.Signature(parent) == sig, "throttle");
        }
        Check(reads == GameItem.reads, "hot reads");
        Refresh("capacity");
        Check(data.Gauges[0].Ratio == .25f && data.Gauges[0].Amount == "50 / 200", "power");
        child.hidden = true;
        Check(ContentsInfo.Signature(parent) == 0 && ContentsInfo.Collect(parent) == null, "hidden");
        child.hidden = false;
        Check(ContentsInfo.Signature(parent) == sig, "revealed");
        parent.contentWindow.isLocked = true;
        Check(ContentsInfo.Signature(parent) == 0 && ContentsInfo.Collect(parent) == null, "window");
        parent.contentWindow.isLocked = false;
        parent.locked = true;
        Check(ContentsInfo.Signature(parent) == 0 && ContentsInfo.Collect(parent) == null, "lock");
        parent.locked = false;
        Check(ContentsInfo.Signature(parent) == sig, "unlock");
        child.display = "new"; Refresh("display");
        child.name = "raw"; Refresh("name");
        child.identifier = "id"; Refresh("kind");
        panel.text = "tank:"; Refresh("label");
        Check(data.Groups[0].Label == "tank", "trim");
        child.power = false; Refresh("unknown");
        Check(data.Gauges.Count == 0 && data.Total == 1, "fallback");
        child.water = true; child.now = 1000; child.max = 1000000; Refresh("water");
        child.grade = "fresh"; Refresh("grade");
        child.hex = "0000ff"; Refresh("color");
        Check(data.Gauges[0].Note == "fresh" && data.Gauges[0].Fill.b == 1, "same volume");
        child.max = 999000; Refresh("liquid capacity");
        foreach (int max in new[] { 999, 1000 })
        foreach (int ml in new[] { 0, 1, 4, 5, 10, 999, 1000 })
        {
            child.now = ml * 1000; child.max = max * 1000;
            Refresh("volume");
            Gauge g = data.Gauges[0];
            string expected = max == 999 ? ml + " / 999 ml" :
                (ml / 1000m).ToString(System.Globalization.CultureInfo.InvariantCulture) + " / 1 L";
            Check(g.Amount == expected && g.Ratio == Math.Min(1f, (float)ml / max), g.Amount);
            Check((g.Note == "") == (ml == 0), "empty grade");
        }
        child.now = 1; Refresh("microliter");
        Check(data.Gauges[0].Amount == "0.000001 / 1 L", "positive");
        child.max = 0; Refresh("zero capacity");
        Check(data.Gauges.Count == 0 && data.Entries.Count == 1, "no bar");
        child.max = 1000000; child.unitCount = 2;
        for (int i = 0; i < 3; i++) grid.childItems.Add(new GameItem { water = true, max = 1000 });
        Refresh("crowded");
        Check(data.Total == 5 && data.Gauges.Count == 0, "threshold");
        grid.childItems.Clear(); Refresh("removed");
        Check(sig == 0 && data == null, "empty again");
        Console.WriteLine("Contents tests passed");
    }
    static void Measure()
    {
        child.power = false; child.water = true; child.max = 1000000;
        for (int i = 1; i < 100; i++) grid.childItems.Add(new GameItem());
        for (int pass = 0; pass < 4; pass++)
        {
            GameItem.reads = 0;
            Stopwatch sw = Stopwatch.StartNew();
            for (int i = 0; i < 10000; i++) { Time.unscaledTime += .4f; ContentsInfo.Signature(parent); }
            Console.WriteLine("{0:F2} us/sample, {1} names", sw.Elapsed.TotalMilliseconds / 10, GameItem.reads);
        }
    }
}

class GameItem
{
    public static int reads;
    public PixelWindow contentWindow;
    public bool hidden, locked, power, water;
    public int now, max, unitCount = 1;
    public string name = "", display = "", identifier = "", grade = "", hex = "ff0000";
    public bool IsGameItemType(string type) { return type == "MACHINE"; }
    public bool IsTag(string tag) { return tag == "power_source_item" ? power : tag == "water" ? water : hidden; }
    public string GetDisplayName(bool custom) { reads++; return display; }
    public Tag GetTagReadonly(string key) { return new Tag { value = key.Contains("_max_") ? max : now }; }
}
struct Tag { public int value; public int GetInt() { return value; } }
class PixelElement {}
class PixelWindow { public bool isLocked; public PixelElement childElement; public object child; }
class MachineryPanelRow : PixelElement { public IReadOnlyList<MachineryPanel> Panels; }
class MachineryPanel {
    public bool isHidden; public string role, text; public PixelElement content;
    public MachineryPanel label { get { return this; } }
    public string GetText() { return text; }
}
class MachineryTabs : PixelElement { public int count, selected; public PixelElement GetPage(int i) { return null; } }
class GraphNodeStorage : PixelElement {}
class GameInventory : GraphNodeStorage { public List<GameItem> childItems = new List<GameItem>(); }
class GameGridInventory : GameInventory {}
class GameSlotInventory : GameInventory {}
static class MachineryContainerUtils {
    public static List<GraphNodeStorage> Collect(PixelElement e) { return new List<GraphNodeStorage> { (GameInventory)e }; }
}
static class MachineHelper { public static GameSlotInventory GetBatterySlot(GameItem i) { return null; } }
static class LockHelper {
    public const string ITEM_BEHIND_LOCK_TAG = "hidden";
    public static bool IsCurrentlyLocked(GameItem i) { return i.locked; }
}
static class WaterHelper {
    public const string LIQUID_CONTAINER_TAG = "water";
    public static int GetCurrentCapacityUL(GameItem i) { return i.now; }
    public static int GetTotalCapacity(GameItem i) { return i.max; }
    public static int GetCurrentCapacityML(GameItem i) { return i.now / 1000; }
    public static int GetTotalCapacityML(GameItem i) { return i.max / 1000; }
    public static string GetLiquidContainerColor(GameItem i) { return i.hex; }
}
static class WaterFeatureHelper { public static string GetCurrentWaterDisplay(GameItem i) { return i.grade; } }
static class TextUnits { public static string Plain(string s) { return s; } }
static class Stats { public static bool On; public static void Fingerprint(double t) {} public static void Read(double t, int n) {} }
namespace UnityEngine {
    static class Time { public static float unscaledTime; public static int frameCount; }
    static class Mathf { public static float Clamp01(float v) { return Math.Max(0, Math.Min(1, v)); } }
    struct Color32 {
        public Color32(byte r, byte g, byte b, byte a) {}
        public static implicit operator Color(Color32 c) { return new Color(); }
    }
    struct Color {
        public float r, g, b, a;
        public static Color black;
        public static Color Lerp(Color x, Color y, float t) { throw new NotSupportedException(); }
    }
    static class ColorUtility {
        public static bool TryParseHtmlString(string s, out Color c) {
            c = s == "#0000ff" ? new Color { b = 1 } : new Color { r = 1 };
            return true;
        }
    }
}
