// Compile with all src files and the file-local aliases in lifecycle.ps1.
// No Unity player, real config files or Harmony patch installation.
using System;
using System.Collections.Generic;
using System.Reflection;
using SectionedTooltips;

// Overlay reads Unity's frame counter outside the player.
static class Time
{
    public static int frameCount { get { return LifecycleTests.frameCount; } }
    public static float unscaledTime { get { return LifecycleTests.unscaledTime; } }
}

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
    static void TicketCache(GameItemElement item, RichText text, RichTextBuilder builder)
    {
        var post = typeof(GetItemTooltipPatch).GetMethod("Postfix", Private);
        var result = typeof(Overlay).GetField("pendingResult", Private);
        var basis = new LayoutResult { Blocks = new List<Block>() };
        var view = basis.WithSource(new List<Seg> { new Seg { NewLine = true }, new Seg { Text = "extra" } }, "");
        var other = (GameItemElement)System.Runtime.Serialization.FormatterServices.GetUninitializedObject(typeof(GameItemElement));
        var clone = typeof(object).GetMethod("MemberwiseClone", BindingFlags.Instance | BindingFlags.NonPublic);
        var second = (RichText)clone.Invoke(text, null);
        var advanced = (RichText)clone.Invoke(text, null);
        var otherBasis = new LayoutResult();
        foreach (var target in GetItemTooltipPatch.TargetMethods())
        {
            var method = target;
            Action<GameItemElement, RichText, LayoutResult, LayoutResult> seed = (owner, value, layout, display) => {
                Layout.LastItem = owner;
                Layout.LastResult = layout;
                var request = ItemDrawerTooltip.Begin(owner);
                try
                {
                    ItemDrawerTooltip.Basic(owner, builder);
                    ItemDrawerTooltip.Arrange(owner, builder);
                    ItemDrawerTooltip.NoteOriginal(owner, value);
                    request.Result = display; // Simulate the source tail without the live mod registry.
                    post.Invoke(null, new object[] { owner, value, request, true, method });
                }
                finally { ItemDrawerTooltip.End(request); }
                Check(ReferenceEquals(result.GetValue(null), display), "matched ticket");
            };
            Action<GameItemElement, RichText, LayoutResult, LayoutResult, string> hit = (owner, value, layout, expected, label) => {
                // LateGameTurbo restores these fields and returns the exact cached RichText.
                Layout.LastItem = owner;
                Layout.LastResult = layout;
                var state = ItemDrawerTooltip.Begin(owner);
                try
                {
                    frameCount++;
                    post.Invoke(null, new object[] { owner, value, state, false, method });
                    Check(ReferenceEquals(result.GetValue(null), expected), method.Name + " " + label);
                    if (expected != null)
                    {
                        Check((int)typeof(Overlay).GetField("pendingFrame", Private).GetValue(null) == frameCount
                            && ReferenceEquals(typeof(Overlay).GetField("pendingItem", Private).GetValue(null), owner)
                            && ReferenceEquals(typeof(Overlay).GetField("pendingSubject", Private).GetValue(null), owner)
                            && ReferenceEquals(typeof(Overlay).GetField("pendingText", Private).GetValue(null), value), "cached identity");
                    }
                }
                finally { ItemDrawerTooltip.End(state); }
            };
            for (int i = 0; i < 4; i++)
            {
                frameCount++;
                var next = (GameItemElement)clone.Invoke(item, null);
                var layout = new LayoutResult();
                var value = (RichText)clone.Invoke(text, null);
                seed(next, value, layout, layout);
                if (i == 3)
                {
                    hit(next, value, layout, layout, "first stationary frame");
                    hit(next, value, layout, layout, "second stationary frame");
                }
            }
            seed(item, text, basis, view);
            hit(item, text, basis, view, "repeat");
            Overlay.Hide();
            hit(item, text, basis, view, "A-Hide-A");
            seed(other, second, otherBasis, otherBasis);
            hit(item, text, basis, view, "A-B-A");
            hit(other, second, otherBasis, otherBasis, "A-B-A-B");
            Overlay.Hide();
            Check(result.GetValue(null) == null, "hide");
            post.Invoke(null, new object[] { other, second, null, false, method });
            Check(result.GetValue(null) == null, "missing request");
            hit(other, second, otherBasis, otherBasis, "B-Hide-B");
            Check(view.Blocks[0].Rows[0].Segs[0].Text == "extra", "source row");
            method = typeof(GameItemElement).GetMethod(target.Name == "GetTooltip" ? "GetTooltipAdvanced" : "GetTooltip");
            hit(item, text, basis, null, "wrong mode");
            seed(item, advanced, basis, basis);
            method = target;
            hit(item, text, basis, view, "return from opposite mode");
            hit(item, advanced, basis, null, "different mode text");
            hit(item, (RichText)clone.Invoke(text, null), basis, null, "clone");
            hit(item, text, otherBasis, null, "different layout");
            hit(other, text, basis, null, "different item");
            var invalid = ItemDrawerTooltip.Begin(item);
            try { post.Invoke(null, new object[] { item, text, invalid, true, method }); }
            finally { ItemDrawerTooltip.End(invalid); }
            hit(item, text, basis, null, "unmatched original");
            seed(item, text, basis, view);
            Settings.ShowModInfo.Set(!Settings.ShowModInfo.Value);
            Settings.ShowModInfo.Set(!Settings.ShowModInfo.Value);
            hit(item, text, basis, null, "version change");
        }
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
        TicketCache(item, text, builder);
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
