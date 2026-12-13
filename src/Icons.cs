using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using Object = UnityEngine.Object;

namespace SectionedTooltips
{
    /// <summary>
    /// 物品图标的副本：裁掉透明边，再按要画的大小放大。
    /// 游戏的图标 sprite 四周常有一圈透明，大小也不一（矿石比助溶剂的画布大），直接塞进方框时有的只占一半。
    /// 像素画只能按整数倍放大，否则有的像素行变宽、有的被吞掉：能放整数倍时用点采样直接放大；
    /// 放不下整数倍时，先最近邻放大到不小于目标的整数倍，再让双线性缩小那一点零头，边缘只软一个像素。
    /// </summary>
    internal static class Icons
    {
        /// 一个图标裁好后的像素（从下往上逐行），透明处的颜色已经从旁边的像素借过来，双线性插值时边缘不会发黑。
        private sealed class Trim
        {
            public int W, H;
            public Color32[] Pixels;
        }

        /// 已分配临时 RenderTexture 的图标。Blit 失败也留到批末统一释放。
        private sealed class Pending
        {
            public Sprite Sprite;
            public RenderTexture Rt;
            public bool BlitSucceeded;
            public int W, H;
        }

        // 16 MiB 可留 256 张 128² 裁剪；48 MiB 可留 192 张 256² 无 mip 副本。
        // 小图及失败键另受条目数限制。这里只计 RGBA32 像素，不估算驱动和对象开销。
        private static readonly Cache<int, Trim> trims = new Cache<int, Trim>(512, 16L << 20);
        private static readonly Cache<long, Copy> scaled = new Cache<long, Copy>(768, 48L << 20);

        private sealed class Copy
        {
            public Sprite Sprite;
            public Texture2D Texture;
        }

        private sealed class Cache<K, V> where V : class
        {
            private sealed class Entry
            {
                public K Key;
                public V Value;
                public long Bytes;
            }

            private readonly Dictionary<K, LinkedListNode<Entry>> map = new Dictionary<K, LinkedListNode<Entry>>();
            private readonly LinkedList<Entry> failed = new LinkedList<Entry>(), live = new LinkedList<Entry>();
            private readonly int limit;
            private readonly long budget;
            private long bytes;

            public Cache(int count, long size) { limit = count; budget = size; }
            public bool Over { get { return map.Count > limit || bytes > budget; } }

            public bool Get(K key, out V value)
            {
                LinkedListNode<Entry> node;
                value = null;
                if (!map.TryGetValue(key, out node)) return false;
                value = node.Value.Value;
                LinkedList<Entry> list = node.List;
                if (node != list.Last) { list.Remove(node); list.AddLast(node); }
                return true;
            }

            public void Put(K key, V value, long size)
            {
                LinkedListNode<Entry> node;
                // Prepare 先占失败位，Finish 成功再转入正常队列。
                if (map.TryGetValue(key, out node))
                {
                    bytes -= node.Value.Bytes;
                    node.List.Remove(node);
                }
                else
                {
                    node = new LinkedListNode<Entry>(new Entry { Key = key });
                    map.Add(key, node);
                }
                node.Value.Value = value;
                node.Value.Bytes = size;
                (value == null ? failed : live).AddLast(node);
                bytes += size;
            }

            private void Remove(LinkedListNode<Entry> node)
            {
                bytes -= node.Value.Bytes;
                map.Remove(node.Value.Key);
                node.List.Remove(node);
            }

            public void Collect(bool clear, Func<V, bool> release)
            {
                // 失败键只占条目。超限的维度留 1/8 余量，避免接下来每添一图都检查 UI。
                int count = clear ? 0 : limit;
                long size = clear ? 0 : budget;
                while (failed.First != null && map.Count > count) Remove(failed.First);
                if (map.Count > count) count -= count / 8;
                if (bytes > size) size -= size / 8;
                var node = live.First;
                while (node != null && (map.Count > count || bytes > size))
                {
                    var next = node.Next;
                    if (release == null || release(node.Value.Value)) Remove(node);
                    node = next;
                }
            }
        }

        // 三种 UI 都在挂图前登记根。旧根即使已交给 Destroy，也要一直检查到 Unity 确认销毁。
        private static readonly List<Transform> roots = new List<Transform>();
        private static readonly List<Image> images = new List<Image>();
        private static readonly HashSet<Sprite> owned = new HashSet<Sprite>();
        private static readonly HashSet<Sprite> displayed = new HashSet<Sprite>();
        private static readonly HashSet<Texture2D> held = new HashSet<Texture2D>();
        private static int depth;
        private static bool dirty, disabling, scanned, collecting;
        private static int retiredFrame = -1;

        internal static void Register(Transform root)
        {
            PruneRoots();
            roots.Add(root);
            dirty = true;
        }

        private static void PruneRoots()
        {
            for (int i = roots.Count - 1; i >= 0; i--)
                if (roots[i] == null) roots.RemoveAt(i);
        }

        internal static void Retired()
        {
            int frame = Time.frameCount;
            if (retiredFrame >= 0 && retiredFrame != frame) dirty = true;
            retiredFrame = frame;
        }

        internal static void Changed() { dirty = true; }
        internal static void BeginShow()
        {
            // UI 回调若在清理期间重入，已有的引用快照不再可信。
            if (collecting) dirty = true;
            depth++;
        }

        internal static void Disable()
        {
            disabling = true;
            if (depth == 0) Collect();
        }

        internal static void EndShow()
        {
            if (--depth == 0) Collect();
        }

        private static void Collect()
        {
            // 仅在最外层 UI 调用结束时检查，Fit 到赋值、嵌套显示及分栏重试期间不淘汰。
            bool checkCopies = disabling || dirty || (retiredFrame >= 0 && retiredFrame != Time.frameCount);
            if (!checkCopies && !trims.Over) return;
            depth++;
            collecting = true;
            try
            {
                dirty = false;
                if (retiredFrame >= 0 && retiredFrame != Time.frameCount) retiredFrame = -1;
                if (disabling) Overlay.ResetIcons();
                trims.Collect(disabling, null);
                if (disabling || (checkCopies && scaled.Over)) scaled.Collect(disabling, Release);
            }
            catch (Exception e)
            {
                SectionedTooltipsMod.Log("图标清理未完成，保留未确认的副本：" + e.Message);
            }
            finally
            {
                collecting = disabling = scanned = false;
                displayed.Clear();
                images.Clear();
                held.Clear();
                depth--;
            }
        }

        private static bool Release(Copy copy)
        {
            if (!scanned)
            {
                PruneRoots();
                foreach (Transform root in roots)
                {
                    images.Clear();
                    root.GetComponentsInChildren<Image>(true, images);
                    foreach (Image image in images)
                    {
                        if (image == null) continue;
                        if (disabling)
                        {
                            if (owned.Contains(image.sprite)) image.sprite = null;
                            if (owned.Contains(image.overrideSprite)) image.overrideSprite = null;
                        }
                        Sprite sprite = image.sprite, over = image.overrideSprite;
                        if (sprite != null && displayed.Add(sprite)) held.Add(sprite.texture);
                        if (over != null && displayed.Add(over)) held.Add(over.texture);
                    }
                }
                scanned = true;
            }
            if (dirty || displayed.Contains(copy.Sprite) || held.Contains(copy.Texture)) return false;
            if (copy.Sprite != null) Object.Destroy(copy.Sprite);
            if (copy.Texture != null) Object.Destroy(copy.Texture);
            owned.Remove(copy.Sprite);
            return true;
        }

        private static readonly List<Pending> pending = new List<Pending>();
        private static readonly List<Sprite> one = new List<Sprite>(1);
        /// 限制放大倍率，不缩小已经超过上限的原图。
        private const int MaxSide = 256;
        /// 整数倍比实际可放的小不到这么多时，就用整数倍（每个像素一样大，最清楚）。
        private const float IntegerShare = 0.9f;

        /// 游戏给这件物品画的图标；没有时返回 null。
        internal static Sprite IconOf(GameItem item)
        {
            GameItemElement e = item as GameItemElement;
            if (e == null) return null;
            try
            {
                TreeNodeRender bg = e.background;
                if (bg == null || bg.image == null) return null;
                return bg.image.sprite;
            }
            catch { return null; }
        }

        /// <summary>
        /// 把图标放进 w×h（卡片单位）的框里：px 是每单位多少屏幕像素。返回要画的 sprite 和它的大小；做不了时返回 null，调用方照旧画原图。
        /// </summary>
        internal static Sprite Fit(Sprite sprite, float w, float h, float px, out float outW, out float outH)
        {
            outW = outH = 0f;
            if (sprite == null || w <= 0f || h <= 0f || px <= 0f) return null;
            Trim t = TrimOf(sprite);
            if (t == null) return null;

            // 图标每个像素占多少屏幕像素。
            float s = Mathf.Min(w * px / t.W, h * px / t.H);
            float k = Mathf.Floor(s);
            bool point = k >= 1f && k / s >= IntegerShare;
            int n;
            if (point)
            {
                // 整数倍：原尺寸的副本用点采样放大。位置不一定落在整屏幕像素上（卡片单位取整），点采样也不会混色。
                s = k;
                n = 1;
            }
            else
            {
                n = Mathf.CeilToInt(s - 0.001f);
                int cap = Mathf.Max(1, MaxSide / Mathf.Max(t.W, t.H));
                // 放大的副本封顶了，就按副本原大画，不再让双线性往上拉（会糊）。
                if (n > cap) { n = cap; s = cap; }
                if (n < 1) n = 1;
            }
            Sprite result = Scaled(sprite, t, n, point);
            if (result == null) return null;
            outW = t.W * s / px;
            outH = t.H * s / px;
            return result;
        }

        /// <summary>
        /// 先把这些图标一起读出来：每个图标读回像素都要等显卡画完，一格格读就是等很多次；
        /// 先全部画到 RenderTexture 上再逐张读回。内容物网格在画图标之前调用。
        /// </summary>
        internal static void Prepare(IList<Sprite> sprites)
        {
            RenderTexture previous = RenderTexture.active;
            Dictionary<long, Texture2D> reads = null;
            try
            {
                for (int i = 0; i < sprites.Count; i++)
                {
                    Sprite s = sprites[i];
                    Trim cached;
                    if (s == null || trims.Get(s.GetInstanceID(), out cached)) continue;
                    trims.Put(s.GetInstanceID(), null, 0); // 同一批里重复的只读一次；读失败也就留着 null
                    try { Begin(s); }
                    catch (Exception e) { SectionedTooltipsMod.Log("读图标 " + s.name + " 失败，照原图画：" + e.Message); }
                }
                if (pending.Count > 1) reads = new Dictionary<long, Texture2D>();
                for (int i = 0; i < pending.Count; i++)
                {
                    if (!pending[i].BlitSucceeded) continue;
                    try { Finish(pending[i], reads); }
                    catch (Exception e) { SectionedTooltipsMod.Log("读图标 " + pending[i].Sprite.name + " 失败，照原图画：" + e.Message); }
                }
            }
            finally
            {
                RenderTexture.active = previous;
                if (reads != null)
                    foreach (Texture2D read in reads.Values)
                        if (read != null) Object.Destroy(read);
                for (int i = 0; i < pending.Count; i++) RenderTexture.ReleaseTemporary(pending[i].Rt);
                pending.Clear();
            }
        }

        /// t 下面每单位占多少屏幕像素（经典风格的图标用；估价单自己算好了 Ctx.Px）。
        internal static float PxOf(Transform t)
        {
            Canvas cv = t != null ? t.GetComponentInParent<Canvas>() : null;
            if (cv == null) return 1f;
            Canvas top = cv.rootCanvas;
            float cs = top.transform.lossyScale.x, ts = t.lossyScale.x;
            return cs > 0f && ts > 0f ? ts / cs * top.scaleFactor : top.scaleFactor;
        }

        private static Trim TrimOf(Sprite sprite)
        {
            Trim t;
            if (trims.Get(sprite.GetInstanceID(), out t)) return t;
            one.Clear();
            one.Add(sprite);
            Prepare(one);
            one.Clear();
            trims.Get(sprite.GetInstanceID(), out t);
            return t;
        }

        /// 一比一画到 RenderTexture 上：图标贴图一般不可读。采样点正好落在纹素中心，点采样或双线性都不会混色。
        private static void Begin(Sprite sprite)
        {
            Texture2D src = sprite.texture;
            if (src == null) return;
            // 紧密打包或旋转过的图集里没有正放的矩形区域。
            if (sprite.packed && (sprite.packingMode == SpritePackingMode.Tight || sprite.packingRotation != SpritePackingRotation.None)) return;
            Rect r = sprite.textureRect;
            int x0 = Mathf.RoundToInt(r.x), y0 = Mathf.RoundToInt(r.y);
            int w = Mathf.RoundToInt(r.width), h = Mathf.RoundToInt(r.height);
            if (w <= 0 || h <= 0) return;

            Pending p = new Pending();
            p.Sprite = sprite;
            p.W = w;
            p.H = h;
            p.Rt = RenderTexture.GetTemporary(w, h, 0, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default);
            pending.Add(p);
            Graphics.Blit(src, p.Rt, new Vector2((float)w / src.width, (float)h / src.height), new Vector2((float)x0 / src.width, (float)y0 / src.height));
            p.BlitSucceeded = true;
        }

        private static void Finish(Pending p, Dictionary<long, Texture2D> reads)
        {
            int w = p.W, h = p.H;
            RenderTexture prev = RenderTexture.active;
            Texture2D tmp = null;
            Color32[] all;
            try
            {
                RenderTexture.active = p.Rt;
                // 全批固定 RGBA32、无 mip、默认颜色空间，只有宽高不同。
                long key = ((long)w << 32) | (uint)h;
                if (reads != null && reads.TryGetValue(key, out tmp)) reads.Remove(key);
                if (tmp == null) tmp = new Texture2D(w, h, TextureFormat.RGBA32, false);
                tmp.ReadPixels(new Rect(0f, 0f, w, h), 0, 0);
                all = tmp.GetPixels32();
                // 完整取到独立像素后才归还，失败时由本次 finally 销毁。
                if (reads != null && all != null && all.Length == w * h)
                {
                    reads.Add(key, tmp);
                    tmp = null;
                }
            }
            finally
            {
                RenderTexture.active = prev;
                if (tmp != null) Object.Destroy(tmp);
            }

            // 不透明部分的外框。
            int minX = w, minY = h, maxX = -1, maxY = -1;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    if (all[y * w + x].a < 8) continue;
                    if (x < minX) minX = x;
                    if (x > maxX) maxX = x;
                    if (y < minY) minY = y;
                    if (y > maxY) maxY = y;
                }
            if (maxX < 0) return;

            Trim t = new Trim();
            t.W = maxX - minX + 1;
            t.H = maxY - minY + 1;
            t.Pixels = new Color32[t.W * t.H];
            for (int y = 0; y < t.H; y++)
                Array.Copy(all, (minY + y) * w + minX, t.Pixels, y * t.W, t.W);
            Bleed(t);
            trims.Put(p.Sprite.GetInstanceID(), t, 4L * t.Pixels.LongLength);
            if (Settings.Debug != null && Settings.Debug.Value)
                SectionedTooltipsMod.Log(string.Format("[icon] {0} {1}x{2} -> {3}x{4}", p.Sprite.name, w, h, t.W, t.H));
        }

        /// 透明像素借相邻不透明像素的颜色（透明度不变）。
        private static void Bleed(Trim t)
        {
            Color32[] p = t.Pixels;
            Color32[] src = (Color32[])p.Clone();
            for (int y = 0; y < t.H; y++)
                for (int x = 0; x < t.W; x++)
                {
                    int i = y * t.W + x;
                    if (src[i].a >= 8) continue;
                    int r = 0, g = 0, b = 0, n = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= t.W || ny >= t.H) continue;
                            Color32 q = src[ny * t.W + nx];
                            if (q.a < 8) continue;
                            r += q.r; g += q.g; b += q.b; n++;
                        }
                    if (n > 0) p[i] = new Color32((byte)(r / n), (byte)(g / n), (byte)(b / n), src[i].a);
                }
        }

        private static Sprite Scaled(Sprite sprite, Trim t, int n, bool point)
        {
            long key = ((long)sprite.GetInstanceID() << 12) | ((long)n << 1) | (point ? 1L : 0L);
            Copy copy;
            if (!scaled.Get(key, out copy))
            {
                dirty = true;
                copy = new Copy();
                long bytes = 0;
                try { bytes = Make(sprite, t, n, point, copy); }
                catch (Exception e)
                {
                    if (copy.Sprite != null) Object.Destroy(copy.Sprite);
                    if (copy.Texture != null) Object.Destroy(copy.Texture);
                    copy = null;
                    SectionedTooltipsMod.Log("放大图标 " + sprite.name + " 失败，照原图画：" + e.Message);
                }
                scaled.Put(key, copy, bytes);
                if (copy != null) owned.Add(copy.Sprite);
            }
            return copy == null ? null : copy.Sprite;
        }

        private static long Make(Sprite sprite, Trim t, int n, bool point, Copy copy)
        {
            int w = t.W * n, h = t.H * n;
            Color32[] big = t.Pixels;
            if (n > 1)
            {
                big = new Color32[w * h];
                for (int y = 0; y < h; y++)
                {
                    int row = (y / n) * t.W;
                    for (int x = 0; x < w; x++) big[y * w + x] = t.Pixels[row + x / n];
                }
            }
            // 只有比原图还小时才要 mipmap（缩得多也不会跳着取像素）；放大的副本缩小不到一半，带了反而会挑小一级、整张发糊。
            bool mips = !point && n == 1;
            Texture2D tex = copy.Texture = new Texture2D(w, h, TextureFormat.RGBA32, mips);
            tex.name = "SectionedTooltips icon " + sprite.name;
            tex.filterMode = point ? FilterMode.Point : FilterMode.Bilinear;
            tex.wrapMode = TextureWrapMode.Clamp;
            tex.SetPixels32(big);
            tex.Apply(mips, true);
            Sprite s = copy.Sprite = Sprite.Create(tex, new Rect(0f, 0f, w, h), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
            s.name = tex.name;
            long bytes = 4L * w * h;
            while (mips && (w > 1 || h > 1))
            {
                w = Math.Max(1, w / 2);
                h = Math.Max(1, h / 2);
                bytes += 4L * w * h;
            }
            return bytes;
        }
    }
}
