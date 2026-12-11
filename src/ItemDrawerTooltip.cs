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
            public GameItemElement Drawer;
            public Request Previous;
            public Frame StoredFrame;
            public RichTextBuilder StoredBuilder;
            public LayoutResult Result;
            public GameItemElement Subject;
            public RichText Text;
        }

        internal static Request Begin(GameItemElement item)
        {
            if (!IsInventoriedDrawer(item) || Capture.Depth != 0 ||
                !SectionedTooltipsMod.Active || !Settings.On(Settings.Enabled) || Fuse.IsOpen(Fuse.LayoutKey) || Dev.Dumping) return null;

            Request request = new Request { Drawer = item, Previous = current };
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
            return current != null && ReferenceEquals(item, current.Drawer);
        }

        internal static bool Keep(Frame frame, RichTextBuilder builder)
        {
            Request request = current;
            if (request == null || frame == null || builder == null) return false;

            GameInventory parent = frame.Item != null ? frame.Item.parentInventory : null;
            if (parent == null || !ReferenceEquals(parent.GetParentItem(), request.Drawer)) return false;

            Capture.Release(request.StoredFrame);
            request.StoredFrame = frame;
            request.StoredBuilder = builder;
            return true;
        }

        internal static void Arrange(GameItem item, RichTextBuilder builder)
        {
            Request request = current;
            if (request == null || !ReferenceEquals(request.Drawer, item) || builder == null) return;
            if (!ReferenceEquals(request.StoredBuilder, builder) || !SectionedTooltipsMod.Active
                || !Settings.On(Settings.Enabled) || Fuse.IsOpen(Fuse.LayoutKey)) return;

            Layout.Apply(request.StoredFrame, builder);
            request.Result = Layout.LastResult;
            request.Subject = (GameItemElement)request.StoredFrame.Item;
            Fuse.Ok(Fuse.LayoutKey);
        }

        internal static void NoteOriginal(GameItemElement item, RichText text)
        {
            Request request = current;
            if (request != null && request.Result != null && ReferenceEquals(item, request.Drawer)) request.Text = text;
        }
    }
}
