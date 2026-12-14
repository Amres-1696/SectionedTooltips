using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using Palette = RenderHandler.ColorPalette;

namespace SectionedTooltips
{
    /// “当铺估价单”风格：把 tooltip 画成一张纸单。它顶替游戏的 tooltip 窗口（窗口留在原地淡出，游戏还在给它定位），内容用文本排版分好的节，颜色转成深色墨。
    internal static partial class Ticket
    {
        private static RectTransform root;
        private static RectTransform card;
        private static RectTransform box;
        private static PixelWindow boxWindow;
        private static LayoutResult builtFor;
        private static GameItemElement builtItem;
        private static GameItemElement builtSourceItem;
        /// 当前这张是完整的还是收起的。
        private static bool builtFull;
        private static Vector2 cardSize;
        private static Geometry builtGeometry;

        // 始终与建卡时的值比较，避免微小抖动逐帧累积。
        private struct Geometry
        {
            public int Version;
            public float Width, Height, ScaleX, ScaleY, TextScale, Pixels;
            public TMP_FontAsset Font;
            public Material Material;
            public float Size, Character, Word, Line, Paragraph, Boost, Floor;
            public bool Cjk;

            public bool Matches(Geometry g)
            {
                return Version == g.Version && Cjk == g.Cjk && ReferenceEquals(Font, g.Font)
                    && ReferenceEquals(Material, g.Material) && Boost == g.Boost && Floor == g.Floor
                    && Math.Abs(Width - g.Width) < 0.05f && Math.Abs(Height - g.Height) < 0.05f
                    && Math.Abs(ScaleX - g.ScaleX) < 0.0001f && Math.Abs(ScaleY - g.ScaleY) < 0.0001f
                    && Math.Abs(TextScale - g.TextScale) < 0.0001f && Math.Abs(Pixels - g.Pixels) < 0.0001f
                    && Math.Abs(Size - g.Size) < 0.001f && Math.Abs(Character - g.Character) < 0.001f
                    && Math.Abs(Word - g.Word) < 0.001f && Math.Abs(Line - g.Line) < 0.001f
                    && Math.Abs(Paragraph - g.Paragraph) < 0.001f;
            }
        }

        private static Geometry MeasureGeometry(TMP_Text tmp, Rect screen)
        {
            Geometry g = new Geometry();
            Vector3 scale = root.localScale;
            g.ScaleX = Mathf.Abs(scale.x);
            g.ScaleY = Mathf.Abs(scale.y);
            g.Width = g.ScaleX > 0f ? screen.width / g.ScaleX : float.MaxValue;
            g.Height = g.ScaleY > 0f ? screen.height / g.ScaleY : float.MaxValue;
            float rs = Mathf.Abs(root.lossyScale.y), ts = Mathf.Abs(tmp.rectTransform.lossyScale.y);
            g.TextScale = ts > 0f && rs > 0f ? ts / rs : 1f;
            Canvas canvas = rootCanvas.rootCanvas;
            float cs = Mathf.Abs(canvas.transform.lossyScale.y);
            g.Pixels = cs > 0f && rs > 0f ? rs / cs * canvas.scaleFactor : 1f;
            g.Font = tmp.font;
            g.Material = tmp.fontSharedMaterial;
            g.Size = tmp.fontSize;
            g.Character = tmp.characterSpacing;
            g.Word = tmp.wordSpacing;
            g.Line = tmp.lineSpacing;
            g.Paragraph = tmp.paragraphSpacing;
            g.Cjk = TextUnits.CjkLocale;
            // 兼容层探测字体模组时可能递增 Version。
            Compat.SmallTextResized(out g.Boost, out g.Floor);
            g.Version = Settings.Version;
            return g;
        }

        /// 已经建好、藏在根节点下的估价单，回到同一个物品时只需再显示一次。
        private sealed class Built
        {
            public LayoutResult For;
            public GameItemElement Item;
            public GameItemElement SourceItem;
            public Geometry Geometry;
            public RectTransform Card;
            public Vector2 Size;
            /// 完整的单子（展开键按着，或者没开收起）。
            public bool Full;
            /// 订在旁边的装箱单（卡片的子物体），见 TicketPacking；没有为 null。
            public PackSlip Pack;

            public bool Matches(LayoutResult r, GameItemElement item, GameItemElement sourceItem, bool full, Geometry geometry)
            {
                return ReferenceEquals(For, r) && ReferenceEquals(Item, item) && ReferenceEquals(SourceItem, sourceItem)
                    && Full == full && Geometry.Matches(geometry);
            }
        }

        private const int KeptSlips = 8;
        /// 最近显示过的在前；当前这张也在里面。
        private static readonly List<Built> slips = new List<Built>();
        private static CanvasGroup faded;
        private static RectTransform fadedWin;
        private static float originalAlpha;
        private static Canvas rootCanvas;
        private static Canvas parentCanvas;
        private static RectTransform parentCanvasOwner;
        private static PackSlip lastPack;
        private static bool lastPackRight;
        private static readonly Vector3[] corners = new Vector3[4];

        /// 当前估价单的根；交给 Item Details 当 tooltip 锚点用，没显示时返回 null。
        internal static RectTransform Card
        {
            get
            {
                return root != null && root.gameObject.activeSelf && card != null && card.gameObject.activeSelf
                    ? card : null;
            }
        }

        // dev 构建的钩子，实现在 Stress.cs；普通构建里没有实现，调用会被编译器去掉。
        /// 显示之前：有排好的压力用例或样本等着这件物品，就先把它们逐个建成单子写进日志。
        static partial void DevBeforeShow(TMP_Text tmp, GameItemElement item, RectTransform parent, RectTransform win);
        /// 这一帧显示的单子（截图用）。
        static partial void DevShown(GameItemElement item);

        internal static void Show(PixelWindow window, TMP_Text tmp, LayoutResult r, GameItemElement item, GameItemElement sourceItem)
        {
            RectTransform win = window != null ? window.rectTransform : null;
            RectTransform parent = win != null ? win.parent as RectTransform : null;
            if (parent == null || tmp == null || r == null || r.Blocks == null)
            {
                Hide();
                return;
            }
            // 连续建失败到上限就不再画，显示游戏自己的 tooltip。
            if (Fuse.IsOpen(Fuse.TicketKey))
            {
                Hide();
                return;
            }
            if (box == null || !ReferenceEquals(boxWindow, window))
            {
                box = Panels.FindBox(win, tmp);
                boxWindow = window;
            }
            EnsureRoot(parent, win);
            // 构建前先激活：TextMeshPro 只给激活状态的文字排版和测量。
            if (!root.gameObject.activeSelf) root.gameObject.SetActive(true);
            SyncRootCanvas(parent);
            DevBeforeShow(tmp, item, parent, win);
            bool full = Expand.Full;
            Rect screen = Panels.ScreenRect(parent, win);
            Geometry geometry = MeasureGeometry(tmp, screen);
            if (!Reuse(r, item, sourceItem, full, geometry))
            {
                if (!BuildNow(r, item, sourceItem, full, geometry))
                {
                    Hide();
                    return;
                }
                builtGeometry = geometry;
                Build(tmp, r, item, sourceItem, full, geometry.Height, geometry.Width);
            }
            if (card != null && !card.gameObject.activeSelf) card.gameObject.SetActive(true);
            Position(parent, win, screen);
            Raise();
            Fade(win);
            DevShown(item);
        }

        internal static void Hide()
        {
            if (root != null && root.gameObject.activeSelf)
            {
                root.gameObject.SetActive(false);
            }
            RestoreFade();
        }

        internal static void ResetIcons()
        {
            slips.Clear();
            spareTexts.Clear();
            failed = null;
            card = null;
            pack = lastPack = null;
            builtFor = null;
            builtItem = builtSourceItem = null;
            if (root != null) UnityEngine.Object.Destroy(root.gameObject);
            root = null;
        }

        private static void RestoreFade()
        {
            // 其他模组如果刚改过透明度，保留它的新值。
            if (faded != null && faded.alpha == 0f) faded.alpha = originalAlpha;
            faded = null;
            fadedWin = null;
        }

        /// 把游戏自己的 tooltip 窗口淡出（它照常排版、跟着鼠标）。
        private static void Fade(RectTransform win)
        {
            if (faded == null || !ReferenceEquals(fadedWin, win))
            {
                RestoreFade();
                faded = win.GetComponent<CanvasGroup>();
                if (faded == null) faded = win.gameObject.AddComponent<CanvasGroup>();
                fadedWin = win;
                originalAlpha = faded.alpha;
            }
            if (faded.alpha != 0f)
            {
                originalAlpha = faded.alpha;
                faded.alpha = 0f;
            }
        }

        private static void EnsureRoot(RectTransform parent, RectTransform win)
        {
            if (root == null || root.parent != parent)
            {
                if (root != null) { UnityEngine.Object.Destroy(root.gameObject); Icons.Retired(); }
                // 独立 Canvas（overrideSorting，不挂 GraphicRaycaster）：叠在原版 tooltip 之上，
                // 不再每帧和 tooltipWindow.ToFront(true) 互抢 sibling 导致整张父 Canvas 重建。
                GameObject go = new GameObject("SectionedTooltipsTicket", typeof(RectTransform), typeof(Canvas), typeof(CanvasGroup));
                go.layer = win.gameObject.layer;
                root = (RectTransform)go.transform;
                Icons.Register(root);
                root.SetParent(parent, false);
                root.anchorMin = new Vector2(0.5f, 0.5f);
                root.anchorMax = new Vector2(0.5f, 0.5f);
                root.pivot = new Vector2(0f, 1f);
                root.sizeDelta = Vector2.zero;
                rootCanvas = go.GetComponent<Canvas>();
                parentCanvas = null;
                parentCanvasOwner = null;
                CanvasGroup cg = go.GetComponent<CanvasGroup>();
                if (cg != null)
                {
                    cg.interactable = false;
                    cg.blocksRaycasts = false;
                }
                card = null;
                pack = null;
                builtFor = null;
                builtItem = null;
                builtSourceItem = null;
                lastPack = null;
                cachedBadge = null;
                badgeMissParent = null;
                badgeMissChildCount = -1;
                failed = null;
                slips.Clear(); // 它们的卡片跟着旧根节点一起没了
                spareTexts.Clear(); // 复用的文字也一样
            }
            SyncRootCanvas(parent);
            // 玩家的缩放设置叠在游戏自己的 UI 缩放上。
            Vector3 scale = win.localScale * Settings.ScaleFactor;
            // 估价单按这个大小构建（Build 用 ScaleFactor 量）；大小改了会加 Settings.Version。
            if (root.localScale != scale) root.localScale = scale;
            if (root.localRotation != Quaternion.identity) root.localRotation = Quaternion.identity;
        }

        private static void SyncRootCanvas(RectTransform parent)
        {
            if (rootCanvas == null || parent == null) return;
            if (parentCanvas == null || !ReferenceEquals(parentCanvasOwner, parent))
            {
                Canvas p = parent.GetComponentInParent<Canvas>();
                Canvas r = p != null ? (p.overrideSorting ? p : p.rootCanvas) : null;
                parentCanvas = r != null ? r : p;
                parentCanvasOwner = parent;
            }
            if (parentCanvas == null) return;
            int targetLayer = parentCanvas.sortingLayerID;
            int targetOrder = parentCanvas.sortingOrder + 1;
            if (!rootCanvas.overrideSorting) rootCanvas.overrideSorting = true;
            if (rootCanvas.sortingLayerID != targetLayer) rootCanvas.sortingLayerID = targetLayer;
            if (rootCanvas.sortingOrder != targetOrder) rootCanvas.sortingOrder = targetOrder;
        }

        private static void Position(RectTransform parent, RectTransform win, Rect screen)
        {
            (box != null ? box : win).GetWorldCorners(corners);
            Vector3 bl = parent.InverseTransformPoint(corners[0]), tr = parent.InverseTransformPoint(corners[2]);
            float sx = Mathf.Abs(root.localScale.x), sy = Mathf.Abs(root.localScale.y);
            float w = cardSize.x * sx, h = cardSize.y * sy;
            // 装箱单伸出单子的宽度，以及连同装箱单的总高度（root 单位）。
            float k = card != null ? Mathf.Abs(card.localScale.x) : 1f;
            float pw = pack != null ? pack.Out * k * sx : 0f;
            if (pack != null) h = Mathf.Max(h, (pack.Top + pack.H) * k * sy);
            // 钉在游戏窗口离鼠标最近的那个角，这样比窗口小（或大）的估价单也贴着鼠标，而不是贴着窗口另一边。
            float x = bl.x, y = tr.y;
            bool mouseRight = false;
            if (Overlay.Cursor.HasValue)
            {
                Vector2 c = Overlay.Cursor.Value;
                Vector3 m = parent.InverseTransformPoint(new Vector3(c.x, c.y, 0f));
                if (m.x > (bl.x + tr.x) / 2f) { x = tr.x - w; mouseRight = true; }
                if (m.y < (bl.y + tr.y) / 2f) y = bl.y + h;
            }
            // 估价单上方留给 Item Details 的分类标签（它自己贴在锚点上方，这里只留高度）。
            float above = 0f;
            RectTransform badge = Badge();
            if (badge != null)
            {
                float ps = Mathf.Abs(parent.lossyScale.y);
                float bs = Mathf.Abs(badge.lossyScale.y);
                if (bs <= 0f) bs = Mathf.Abs(win.lossyScale.y);
                if (ps > 0f && bs > 0f) above = (badge.rect.height + BadgeGap) * bs / ps;
            }
            // 装箱单挂在离鼠标远的那一边，不盖住鼠标和正在看的物品；那边放不下就换另一边，两边都放不下时整组往里挪。
            bool right = !mouseRight;
            if (pack != null)
            {
                if (right && x + w + pw > screen.xMax && x - pw >= screen.xMin) right = false;
                else if (!right && x - pw < screen.xMin && x + w + pw <= screen.xMax) right = true;
            }
            float rightW = right ? pw : 0f, leftW = right ? 0f : pw;
            if (x + w + rightW > screen.xMax) x = screen.xMax - w - rightW;
            if (x - leftW < screen.xMin) x = screen.xMin + leftW;
            if (y - h < screen.yMin) y = screen.yMin + h;
            if (pack != null && pack.Root != null)
            {
                if (!ReferenceEquals(pack, lastPack) || right != lastPackRight)
                {
                    PlacePacking(right);
                    lastPack = pack;
                    lastPackRight = right;
                }
            }
            else
            {
                lastPack = null;
            }
            if (y + above > screen.yMax) y = screen.yMax - above;
            Vector3 next = new Vector3(Mathf.Round(x), Mathf.Round(y), 0f);
            if ((root.localPosition - next).sqrMagnitude > 0.01f) root.localPosition = next;
        }

        // Item Details 会把“[机器]”那行换成一排彩色标签，画在锚点上方。我们把估价单的根注册成了
        // tooltip_anchor，位置由它自己摆；这里只按名字找到它，量个高度给上方留出空间。
        private const string BadgeName = "ItemDetailsTypeBadge";
        private const float BadgeGap = 4f; // Item Details 在窗口上方留的间距，窗口单位
        private static Transform cachedBadge;
        private static Transform badgeMissParent;
        private static int badgeMissChildCount = -1;
        private static int badgeMissFrame = -100;

        private static RectTransform Badge()
        {
            if (root == null) return null;
            RectTransform viaSlot = Compat.TooltipBadge();
            if (viaSlot != null)
            {
                cachedBadge = viaSlot;
                return viaSlot;
            }
            Transform parent = root.parent;
            if (cachedBadge != null && cachedBadge.parent != root && cachedBadge.parent != parent)
                cachedBadge = null;
            if (cachedBadge != null && !cachedBadge.gameObject.activeInHierarchy && cachedBadge.parent != root)
            {
                Transform underRoot = root.Find(BadgeName);
                if (underRoot != null) cachedBadge = underRoot;
            }
            if (cachedBadge == null)
            {
                // ItemDetails.TypeBadge.BuildChips(Ticket.Card) 把标签挂在 Ticket.Card.parent 也就是 root 下；
                // 兼容早期或回退情况，也查 root.parent。
                cachedBadge = root.Find(BadgeName);
                if (cachedBadge == null && parent != null)
                {
                    int frame = Time.frameCount;
                    int count = parent.childCount;
                    if (!ReferenceEquals(parent, badgeMissParent) || count != badgeMissChildCount || frame - badgeMissFrame >= 30)
                    {
                        cachedBadge = parent.Find(BadgeName);
                        if (cachedBadge == null)
                        {
                            badgeMissParent = parent;
                            badgeMissChildCount = count;
                            badgeMissFrame = frame;
                        }
                    }
                }
            }
            return cachedBadge != null && cachedBadge.gameObject.activeInHierarchy ? cachedBadge as RectTransform : null;
        }

        /// 把估价单提到最上层。有了独立 overrideSorting Canvas 后不再动父级 sibling；只确保挂在 root 下的分类标签在卡片之上。
        private static void Raise()
        {
            if (root == null) return;
            if (rootCanvas == null || !rootCanvas.overrideSorting)
            {
                Transform p = root.parent;
                if (p != null && root.GetSiblingIndex() != p.childCount - 1) root.SetAsLastSibling();
            }
            RectTransform badge = Badge();
            if (badge != null && badge.parent == root && badge.GetSiblingIndex() < root.childCount - 1)
                badge.SetAsLastSibling();
        }

        /// 列表首项是当前卡，其余为留存卡。
        private static int FindSlip(LayoutResult r, GameItemElement item, GameItemElement sourceItem, bool full, Geometry geometry)
        {
            for (int i = 0; i < slips.Count; i++)
            {
                if (slips[i].Matches(r, item, sourceItem, full, geometry)) return i;
            }
            return -1;
        }

        private static bool Reuse(LayoutResult r, GameItemElement item, GameItemElement sourceItem, bool full, Geometry geometry)
        {
            int i = FindSlip(r, item, sourceItem, full, geometry);
            if (i < 0) return false;
            Built s = slips[i];
            if (s.Card == null) return false;
            // 当前卡也走同一套键，命中时不移动列表或重复激活。
            if (i == 0 && ReferenceEquals(card, s.Card) && ReferenceEquals(builtFor, r) && ReferenceEquals(builtItem, item)) return true;
            slips.RemoveAt(i);
            slips.Insert(0, s);
            if (card != null && card != s.Card) card.gameObject.SetActive(false);
            card = s.Card;
            cardSize = s.Size;
            builtFor = s.For;
            builtItem = s.Item;
            builtSourceItem = s.SourceItem;
            builtFull = s.Full;
            pack = s.Pack;
            card.gameObject.SetActive(true);
            return true;
        }

        // 连续切物也要当帧建卡，只有相同条件下的失败才阻止重试。
        private static bool BuildNow(LayoutResult r, GameItemElement item, GameItemElement sourceItem, bool full, Geometry geometry)
        {
            return failed == null || !failed.Matches(r, item, sourceItem, full, geometry);
        }

        /// 只记最后一次失败的键，不持有卡片。复用不算重建成功。
        private static Built failed;

        /// 构建估价单，失败就把画到一半的丢掉：半张卡片绝不能当成这个物品的成品显示（Show 会一直显示它，而且永远不会销毁）。
        private static void Build(TMP_Text tmp, LayoutResult r, GameItemElement item, GameItemElement sourceItem, bool full, float room, float roomW)
        {
            RectTransform previous = card;
            try
            {
                BuildFlow(tmp, r, item, full, room, roomW, sourceItem);
                failed = null;
                Fuse.Ok(Fuse.TicketKey);
            }
            catch (Exception e)
            {
                // 新节点创建之前也可能抛错，此时 card 仍是缓存中的旧卡。
                if (!ReferenceEquals(card, previous)) Drop(card);
                card = null;
                pack = null;
                builtFor = null;
                builtItem = null;
                builtSourceItem = null;
                RecordFailure(r, item, sourceItem, full, e);
                throw;
            }
        }

        private static void RecordFailure(LayoutResult r, GameItemElement item, GameItemElement sourceItem, bool full, Exception e)
        {
            Fuse.Fail(Fuse.TicketKey, e);
            failed = Fuse.IsOpen(Fuse.TicketKey) ? null : new Built
            {
                For = r, Item = item, SourceItem = sourceItem, Full = full, Geometry = builtGeometry
            };
        }

        /// 把刚建好的卡片放到已存估价单的最前；丢掉最旧的、旧设置下建的，以及同一物品更早的：排版缓存每个物品只留一份，物品文字一变，旧估价单就再也显示不出来了。
        private static void Keep(LayoutResult r, GameItemElement item)
        {
            // dev 构建压力测试的单子建完就丢，不能挤掉存着的（尤其是同一件物品自己的那张）。
            if (Dev.Label != null) return;
            for (int i = slips.Count - 1; i >= 0; i--)
            {
                Built s = slips[i];
                if (s.Card == card) slips.RemoveAt(i);
                else if (s.Card == null || s.Geometry.Version != Settings.Version || slips.Count >= KeptSlips
                    || (ReferenceEquals(s.Item, item) && (s.Full == builtFull && ReferenceEquals(s.SourceItem, builtSourceItem)
                        || !ReferenceEquals(s.For, r))))
                {
                    Drop(s.Card);
                    slips.RemoveAt(i);
                }
            }
            Built b = new Built();
            b.For = r;
            b.Item = item;
            b.SourceItem = builtSourceItem;
            b.Geometry = builtGeometry;
            b.Card = card;
            b.Size = cardSize;
            b.Full = builtFull;
            b.Pack = pack;
            slips.Insert(0, b);
        }
    }
}
