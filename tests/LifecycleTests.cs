// Compile with all src files and the file-local aliases in lifecycle.ps1.
// No Unity player, real config files or Harmony patch installation.
using System;
using System.Collections.Generic;
using System.Reflection;
using SectionedTooltips;

class LifecycleTests
{
    const BindingFlags Private = BindingFlags.NonPublic | BindingFlags.Static;
    public static int frameCount = 1;
    public static float unscaledDeltaTime = .01f, unscaledTime = 1;
    public delegate void WillRenderCanvases();
    static WillRenderCanvases before = Other, after = Other;
    static int fail, other;
    static void Other() { other++; }
    public static event WillRenderCanvases preWillRenderCanvases
    {
        add { if (fail == 1) throw new Exception(); before += value; }
        remove { before -= value; }
    }
    public static event WillRenderCanvases willRenderCanvases
    {
        add { after += value; if (fail == 2) throw new Exception(); }
        remove { after -= value; }
    }
    public static LifecycleTests For(string id) { return new LifecycleTests(); }
    public LifecycleTests(ModManifest manifest = null) { }
    public void Log(string s) { }
    public void Error(string s) { }
    public void Save() {}
    public ConfigEntry<T> Define<T>(string key, T value, params object[] args)
    {
        return (ConfigEntry<T>)Activator.CreateInstance(typeof(ConfigEntry<T>),
            BindingFlags.Instance | BindingFlags.NonPublic, null, new object[] { value }, null);
    }
    public ConfigEntry<T> DefineEnum<T>(string key, T value, params object[] args) { return Define(key, value); }

    public class ModuleEffect { public string displayName = "en-name", description = "en-20"; }
    static ModuleEffect effect = new ModuleEffect();
    public static Dictionary<string, ModuleEffect> moduleEffects =
        new Dictionary<string, ModuleEffect> { { "MODULE_EFFECT_PREMIUM", effect } };
    public static LifecycleTests StringDatabase = new LifecycleTests(), AvailableLocales = StringDatabase;
    public LifecycleTests[] Locales { get { return new[] { this }; } }
    public LifecycleTests Identifier { get { return this; } }
    public string Code = "en";
    public string GetLocalizedString(string table, string key, LifecycleTests locale) { return "en-name"; }
    public string GetLocalizedString(string table, string key, object[] args, LifecycleTests locale) { return "en-" + args[0]; }
    static string language = "zh";
    static int reads;
    public static string GetCurrentLocaleCode() { reads++; return language; }
    public static string GetLocalizedMechanic(string key, params object[] args)
    {
        return language + "-" + (args.Length == 0 ? "name" : args[0].ToString());
    }
    public static bool TryParseMissingTranslation(string s, out string table, out string key) { table = key = null; return false; }

    static void Check(bool ok, string label) { if (!ok) throw new Exception(label); }
    static void Counts(int n)
    {
        Check(before.GetInvocationList().Length == n + 1 && after.GetInvocationList().Length == n + 1, "subscriptions");
        int saved = other;
        before(); after();
        Check(other == saved + 2, "foreign listener");
    }
    static void Probe()
    {
        Stats.Tooltip(null, 1, 1, true);
        typeof(Ticket).GetMethod("StartProbe", Private).Invoke(null, null);
    }
    static bool Begin()
    {
        object[] args = { null, false };
        typeof(TooltipBasicPatch).GetMethod("Prefix", Private).Invoke(null, args);
        return (bool)args[1];
    }
    static void End(bool state, Exception error)
    {
        object result = typeof(TooltipBasicPatch).GetMethod("Finalizer", Private)
            .Invoke(null, new object[] { error, null, null, state });
        Check(ReferenceEquals(error, result), "original exception");
    }
    static void Hover(string title, string desc)
    {
        var a = new Seg { Text = effect.displayName, Color = RenderHandler.ColorPalette.LightBlue };
        var b = new Seg { Text = effect.description, Color = a.Color };
        bool state = Begin();
        Check(state && Capture.Depth == 1, "capture");
        Relocalize.Apply(new List<Seg> { a, new Seg { NewLine = true }, b },
            new[] { Sections.Module, Sections.Module, Sections.Module });
        End(state, null);
        Check(a.Text == title && b.Text == desc && Capture.Depth == 0, "copy");
    }
    static void TicketPrefix()
    {
        var item = (GameItemElement)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(GameItemElement));
        var text = (RichText)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(RichText));
        var builder = new RichTextBuilder(80);
        var slices = SliceAccess.Slices(builder);
        var type = slices.GetType().GetGenericArguments()[0];
        var slice = Activator.CreateInstance(type, new object[] { false });
        const BindingFlags fields = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        type.GetField("text", fields).SetValue(slice, "test");
        type.GetField("length", fields).SetValue(slice, 4);
        type.GetField("color", fields).SetValue(slice, RenderHandler.ColorPalette.Gray);
        slices.Add(slice);
        var request = ItemDrawerTooltip.Begin(item);
        try
        {
            Layout.LastItem = item;
            Layout.LastResult = new LayoutResult();
            ItemDrawerTooltip.Basic(item, builder);
            ItemDrawerTooltip.Arrange(item, builder);
            Check(request.SourceSeen, "source reached");
            // Build copies the list but calls the real GetString on its shared slices.
            type.GetMethod("GetString", fields).Invoke(slice, new object[] { -1 });
            var seg = SliceAccess.Read(slice);
            Check(seg.UnderlineColor == seg.Color && seg.StrikeColor == seg.Color, "native color defaults");
            ItemDrawerTooltip.NoteOriginal(item, text);
            Check(ItemDrawerTooltip.Match(request, item, text) == request, "native GetString rejected ticket");
            request.Text = null;
            type.GetField("underlineColor", fields).SetValue(slice, RenderHandler.ColorPalette.LightBlue);
            ItemDrawerTooltip.NoteOriginal(item, text);
            Check(ItemDrawerTooltip.Match(request, item, text) == null, "changed decoration accepted");
        }
        finally
        {
            ItemDrawerTooltip.End(request);
            Layout.LastItem = null;
            Layout.LastResult = null;
        }
    }
    static void Main()
    {
        var mod = new SectionedTooltipsMod();
        const string slot = "item_details.tooltip_layout.v1";
        Func<GameItem, int?> foreign = delegate { return null; };
        AppDomain.CurrentDomain.SetData(slot, foreign);
        mod.Init(null); mod.Init(null);
        for (int i = 0; i < 3; i++)
        {
            mod.OnEnable(); mod.OnEnable();
            Check(((Delegate)AppDomain.CurrentDomain.GetData(slot)).GetInvocationList().Length == 2, "bridge");
            typeof(SectionedTooltipsMod).GetField("helpersPatched", Private).SetValue(null, true);
            if (i == 0) TicketPrefix();
            Settings.Enabled.Set(false);
            int old = reads;
            Hover("en-name", "en-20"); language = "de"; Hover("en-name", "en-20");
            Check(reads == old, "disabled locale read");
            Settings.Enabled.Set(true);
            Hover("de-name", "de-20");
            int version = Settings.Version;
            Hover("de-name", "de-20"); Check(version == Settings.Version, "warm cache");
            language = "zh"; Hover("zh-name", "zh-20");
            Check(Settings.Version == version + 1 && effect.displayName == "en-name" && effect.description == "en-20", "locale");
            effect.description = "custom"; Hover("en-name", "custom"); effect.description = "en-20";
            effect.displayName = "custom"; Hover("custom", "en-20"); effect.displayName = "en-name";
            Settings.Debug.Set(false); Probe(); Counts(0);
            Settings.Debug.Set(true);
            for (fail = 1; fail <= 2; fail++) { Probe(); Counts(0); }
            fail = 0; Probe(); Probe(); Counts(2);
            Check((int)typeof(Stats).GetField("frames", Private).GetValue(null) == 1, "stats frame");
            Settings.Debug.Set(false); Counts(0);
            Settings.Debug.Set(true); Probe(); Counts(2);
            Settings.Enabled.Set(false); Probe(); Counts(0);
            Settings.Enabled.Set(true); Probe(); Counts(2);
            bool outer = Begin(), inner = Begin();
            Check(outer && inner && Capture.Depth == 2, "nested push");
            if (i == 1) Settings.Debug.Set(false);
            End(inner, new Exception()); Check(Capture.Depth == 1, "nested");
            mod.OnDisable(); End(outer, new Exception()); mod.OnDisable();
            Check(foreign.Equals(AppDomain.CurrentDomain.GetData(slot)), "bridge owner");
            Check(!Begin() && Capture.Depth == 0 && !TooltipBasicPatch.BasicTimer.IsRunning, "disabled");
            Check((int)typeof(Stats).GetField("frames", Private).GetValue(null) == 0 &&
                typeof(Ticket).GetField("probe", Private).GetValue(null) == null, "reset");
            Probe(); Counts(0);
            Settings.Enabled.Set(false);
        }
        mod.OnEnable();
        Settings.Enabled.Set(true);
        typeof(SectionedTooltipsMod).GetField("helpersPatched", Private).SetValue(null, true);
        for (int i = 0; i < 3; i++) Fuse.Fail(Fuse.LayoutKey, new Exception());
        int prior = reads;
        End(Begin(), null);
        Check(Fuse.IsOpen(Fuse.LayoutKey) && reads == prior && Capture.Depth == 0, "fuse");
        mod.OnDisable(); Counts(0);
        Console.WriteLine("Lifecycle tests passed");
    }
}
