using System.Collections;
using System.Collections.Generic;

namespace SectionedTooltips
{
    /// 物品抽屉可用内部物品的 builder 替换抽屉本体的 builder，并在上面追加总价、料斗等行。
    /// 等游戏选定最终 builder 后再排；只接受这次请求里捕获到的同一个 builder。
    internal static class ItemDrawerTooltip
    {
        private const string DrawerId = "item_drawer";
        private static Request current;

        internal sealed class Request
        {
            public GameItemElement Owner;
            public bool Drawer, SourceSeen;
            public object[] Prefix;
            public int PrefixHash;
            public Request Previous;
            public Frame StoredFrame;
            public RichTextBuilder StoredBuilder;
            public LayoutResult Result, BaseResult;
            public GameItemElement Subject;
            public RichText Text;
        }

        internal static Request Begin(GameItemElement item)
        {
            bool drawer = IsInventoriedDrawer(item);
            if ((!drawer && !Settings.IsTicket) || Capture.Depth != 0 ||
                !SectionedTooltipsMod.Active || !Settings.On(Settings.Enabled) || Fuse.IsOpen(Fuse.LayoutKey) || Dev.Dumping) return null;

            Request request = new Request { Owner = item, Drawer = drawer, Previous = current };
            current = request;
            return request;
        }

        internal static bool IsInventoriedDrawer(GameItem item)
        {
            return item != null && item.identifier == DrawerId && item.parentInventory != null;
        }

        internal static void End(Request request)
        {
            if (request == null || !ReferenceEquals(current, request)) return;
            current = request.Previous;
            Capture.Release(request.StoredFrame);
        }

        internal static bool IsOuterBase(GameItemElement item)
        {
            return current != null && current.Drawer && ReferenceEquals(item, current.Owner);
        }

        internal static bool Keep(Frame frame, RichTextBuilder builder)
        {
            Request request = current;
            if (request == null || !request.Drawer || frame == null || builder == null) return false;

            GameInventory parent = frame.Item != null ? frame.Item.parentInventory : null;
            if (parent == null || !ReferenceEquals(parent.GetParentItem(), request.Owner)) return false;

            Capture.Release(request.StoredFrame);
            request.StoredFrame = frame;
            request.StoredBuilder = builder;
            return true;
        }

        internal static void Basic(GameItemElement item, RichTextBuilder builder)
        {
            Request r = current;
            if (r == null || r.Drawer || !ReferenceEquals(r.Owner, item)) return;
            if (r.SourceSeen) { r.Result = null; return; }
            r.StoredBuilder = builder;
            Record(r, item, builder);
        }

        private static void Record(Request r, GameItemElement subject, RichTextBuilder builder)
        {
            r.Result = null;
            if (!ReferenceEquals(Layout.LastItem, subject) || Layout.LastResult == null) return;
            if (Settings.IsTicket)
            {
                IList slices = SliceAccess.Slices(builder);
                r.Prefix = new object[slices.Count];
                slices.CopyTo(r.Prefix, 0);
                r.PrefixHash = SliceAccess.Hash(r.Prefix, forBuild: true);
            }
            r.Subject = subject;
            r.BaseResult = r.Result = Layout.LastResult;
        }

        internal static void Arrange(GameItem item, RichTextBuilder builder)
        {
            Request r = current;
            if (r == null || Capture.Depth != 0 || !ReferenceEquals(r.Owner, item)) return;
            if (r.SourceSeen || builder == null || !ReferenceEquals(r.StoredBuilder, builder)
                || !SectionedTooltipsMod.Active || !Settings.On(Settings.Enabled) || Fuse.IsOpen(Fuse.LayoutKey))
            {
                r.Result = null;
                return;
            }
            // 普通物品从 Basic 到 Source 之间若又改了行数，不能归为 Source 的增量。
            if (!r.Drawer && (r.Prefix == null || SliceAccess.Slices(builder).Count != r.Prefix.Length)) return;
            r.SourceSeen = true;
            if (r.Drawer)
            {
                Layout.Apply(r.StoredFrame, builder);
                Record(r, (GameItemElement)r.StoredFrame.Item, builder);
                Fuse.Ok(Fuse.LayoutKey);
            }
        }

        internal static void NoteOriginal(GameItemElement item, RichText text)
        {
            Request r = current;
            if (r == null || Capture.Depth != 0 || !r.SourceSeen || r.Result == null || !ReferenceEquals(item, r.Owner)) return;
            if (Settings.IsTicket)
            {
                // Build 复制列表。原前缀切片的身份和内容必须仍然一致。
                IList slices = SliceAccess.Slices(r.StoredBuilder);
                if (r.Prefix == null || slices.Count < r.Prefix.Length) return;
                for (int i = 0; i < r.Prefix.Length; i++)
                    if (!ReferenceEquals(slices[i], r.Prefix[i])) return;
                if (SliceAccess.Hash(r.Prefix, forBuild: true) != r.PrefixHash) return;
                if (slices.Count > r.Prefix.Length && Settings.On(Settings.ShowModInfo))
                {
                    string name = EmporiumOption.ShowModSourceInTooltip ? ModSourceHelper.GetItemModName(item) : null;
                    List<Seg> tail = new List<Seg>();
                    for (int i = r.Prefix.Length; i < slices.Count; i++) tail.Add(SliceAccess.Read(slices[i]));
                    r.Result = r.Result.WithSource(tail, System.Text.RegularExpressions.Regex.Replace(name ?? "", "<[^>]*>", "").Trim());
                    if (r.Result == null) return;
                }
            }
            r.Text = text;
        }

        internal static Request Match(Request r, GameItemElement item, RichText text)
        {
            return r != null && ReferenceEquals(r, current) && ReferenceEquals(r.Owner, item)
                && text != null && ReferenceEquals(r.Text, text) && r.Result != null ? r : null;
        }
    }
}
