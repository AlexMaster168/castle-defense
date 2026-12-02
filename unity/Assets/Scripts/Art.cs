using System.Collections.Generic;
using UnityEngine;

/// <summary>Мини-«растеризатор»: рисует сглаженные фигуры через SDF в массив пикселей. Координаты: x вправо, y вниз.</summary>
public class Painter
{
    public readonly int W, H;
    readonly Color[] px;

    public Painter(int w, int h, bool whiteBase = false)
    {
        W = w; H = h;
        px = new Color[w * h];
        if (whiteBase) for (int i = 0; i < px.Length; i++) px[i] = new Color(1, 1, 1, 0);
    }

    void Blend(int x, int y, Color c, float a)
    {
        if (x < 0 || y < 0 || x >= W || y >= H) return;
        a *= c.a;
        if (a <= 0f) return;
        int i = (H - 1 - y) * W + x;
        Color d = px[i];
        float k = d.a * (1 - a);
        float oa = a + k;
        if (oa <= 0.0001f) return;
        px[i] = new Color((c.r * a + d.r * k) / oa, (c.g * a + d.g * k) / oa, (c.b * a + d.b * k) / oa, oa);
    }

    public void FillC(float x0, float y0, float x1, float y1, System.Func<float, float, float> sdf, System.Func<float, float, Color> colf, Color c)
    {
        int ix0 = Mathf.Max(0, Mathf.FloorToInt(x0) - 2), iy0 = Mathf.Max(0, Mathf.FloorToInt(y0) - 2);
        int ix1 = Mathf.Min(W - 1, Mathf.CeilToInt(x1) + 2), iy1 = Mathf.Min(H - 1, Mathf.CeilToInt(y1) + 2);
        for (int y = iy0; y <= iy1; y++)
            for (int x = ix0; x <= ix1; x++)
            {
                float fx = x + .5f, fy = y + .5f;
                float a = Mathf.Clamp01(.5f - sdf(fx, fy));
                if (a > 0) Blend(x, y, colf != null ? colf(fx, fy) : c, a);
            }
    }

    public void Fill(float x0, float y0, float x1, float y1, System.Func<float, float, float> sdf, Color c) => FillC(x0, y0, x1, y1, sdf, null, c);

    static float Len(float x, float y) => Mathf.Sqrt(x * x + y * y);

    static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float dx = bx - ax, dy = by - ay, l2 = dx * dx + dy * dy;
        float t = l2 > 0 ? Mathf.Clamp01(((px - ax) * dx + (py - ay) * dy) / l2) : 0;
        return Len(ax + dx * t - px, ay + dy * t - py);
    }

    static float BoxSdf(float px, float py, float cx, float cy, float hw, float hh, float r)
    {
        float qx = Mathf.Abs(px - cx) - hw + r, qy = Mathf.Abs(py - cy) - hh + r;
        return Len(Mathf.Max(qx, 0), Mathf.Max(qy, 0)) + Mathf.Min(Mathf.Max(qx, qy), 0) - r;
    }

    public void Circle(float cx, float cy, float r, Color c) =>
        Fill(cx - r, cy - r, cx + r, cy + r, (x, y) => Len(x - cx, y - cy) - r, c);

    public void Ring(float cx, float cy, float r, float w, Color c) =>
        Fill(cx - r - w, cy - r - w, cx + r + w, cy + r + w, (x, y) => Mathf.Abs(Len(x - cx, y - cy) - r) - w / 2, c);

    public void Ellipse(float cx, float cy, float rx, float ry, Color c) =>
        Fill(cx - rx, cy - ry, cx + rx, cy + ry, (x, y) => (Len((x - cx) / rx, (y - cy) / ry) - 1) * Mathf.Min(rx, ry), c);

    public void Line(float x0, float y0, float x1, float y1, float w, Color c) =>
        Fill(Mathf.Min(x0, x1) - w, Mathf.Min(y0, y1) - w, Mathf.Max(x0, x1) + w, Mathf.Max(y0, y1) + w,
            (x, y) => SegDist(x, y, x0, y0, x1, y1) - w / 2, c);

    public void Rect(float x, float y, float w, float h, Color c) =>
        Fill(x, y, x + w, y + h, (px, py) => BoxSdf(px, py, x + w / 2, y + h / 2, w / 2, h / 2, 0), c);

    public void RoundRect(float x, float y, float w, float h, float r, Color c) =>
        Fill(x, y, x + w, y + h, (px, py) => BoxSdf(px, py, x + w / 2, y + h / 2, w / 2, h / 2, r), c);

    public void RoundRectGrad(float x, float y, float w, float h, float r, Color top, Color bot) =>
        FillC(x, y, x + w, y + h, (px, py) => BoxSdf(px, py, x + w / 2, y + h / 2, w / 2, h / 2, r),
            (px, py) => Color.Lerp(top, bot, (py - y) / h), top);

    public void RoundFrame(float x, float y, float w, float h, float r, float t, Color c) =>
        Fill(x, y, x + w, y + h, (px, py) => Mathf.Abs(BoxSdf(px, py, x + w / 2, y + h / 2, w / 2, h / 2, r) + t / 2) - t / 2, c);

    public void Poly(Color c, params Vector2[] p)
    {
        float x0 = float.MaxValue, y0 = float.MaxValue, x1 = float.MinValue, y1 = float.MinValue;
        foreach (var v in p) { x0 = Mathf.Min(x0, v.x); y0 = Mathf.Min(y0, v.y); x1 = Mathf.Max(x1, v.x); y1 = Mathf.Max(y1, v.y); }
        Fill(x0, y0, x1, y1, (x, y) =>
        {
            float d = float.MaxValue; bool inside = false;
            for (int i = 0, j = p.Length - 1; i < p.Length; j = i++)
            {
                d = Mathf.Min(d, SegDist(x, y, p[i].x, p[i].y, p[j].x, p[j].y));
                if ((p[i].y > y) != (p[j].y > y) && x < (p[j].x - p[i].x) * (y - p[i].y) / (p[j].y - p[i].y) + p[i].x) inside = !inside;
            }
            return inside ? -d : d;
        }, c);
    }

    public void Polyline(float w, Color c, params Vector2[] p)
    {
        for (int i = 0; i < p.Length - 1; i++) Line(p[i].x, p[i].y, p[i + 1].x, p[i + 1].y, w, c);
    }

    public void Glow(float cx, float cy, float r, Color c)
    {
        for (int y = Mathf.Max(0, (int)(cy - r)); y <= Mathf.Min(H - 1, (int)(cy + r)); y++)
            for (int x = Mathf.Max(0, (int)(cx - r)); x <= Mathf.Min(W - 1, (int)(cx + r)); x++)
            {
                float d = Len(x + .5f - cx, y + .5f - cy) / r;
                if (d < 1) { float a = 1 - d; Blend(x, y, c, a * a); }
            }
    }

    /// <summary>Тёмная обводка вокруг уже нарисованного (рисуется «под» картинкой).</summary>
    public void Outline(Color oc, int passes = 2)
    {
        for (int p = 0; p < passes; p++)
        {
            var src = (Color[])px.Clone();
            for (int y = 0; y < H; y++)
                for (int x = 0; x < W; x++)
                {
                    int i = y * W + x;
                    Color e = src[i];
                    if (e.a >= .5f) continue;
                    float m = 0;
                    for (int dy = -1; dy <= 1; dy++)
                        for (int dx = -1; dx <= 1; dx++)
                        {
                            int nx = x + dx, ny = y + dy;
                            if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                            m = Mathf.Max(m, src[ny * W + nx].a);
                        }
                    if (m < .5f) continue;
                    float oa = oc.a;
                    float ra = e.a + oa * (1 - e.a);
                    px[i] = new Color((e.r * e.a + oc.r * oa * (1 - e.a)) / ra, (e.g * e.a + oc.g * oa * (1 - e.a)) / ra, (e.b * e.a + oc.b * oa * (1 - e.a)) / ra, ra);
                }
        }
    }

    public Texture2D ToTex()
    {
        var t = new Texture2D(W, H, TextureFormat.RGBA32, false);
        t.SetPixels(px);
        t.wrapMode = TextureWrapMode.Clamp;
        t.filterMode = FilterMode.Bilinear;
        t.Apply();
        return t;
    }

    public Sprite ToSprite(Vector2 pivot, float ppu) => Sprite.Create(ToTex(), new Rect(0, 0, W, H), pivot, ppu);
}

/// <summary>Кэш процедурных спрайтов. Каждый спрайт 64x64 = 1 юнит (1 клетка).</summary>
public static class Art
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();
    static readonly Color OL = C("#1d1b22", .95f);

    static Color C(string h, float a = 1f) => Defs.Hex(h, a);
    static Vector2 V(float x, float y) => new Vector2(x, y);

    public static Sprite Get(string id)
    {
        if (!cache.TryGetValue(id, out var s)) { s = Make(id); cache[id] = s; }
        return s;
    }

    public static Texture2D Tex(string id) => Get(id).texture;

    static Sprite Make(string id)
    {
        if (id == "px")
        {
            var q = new Painter(4, 4, true);
            q.Rect(-1, -1, 6, 6, Color.white);
            return q.ToSprite(new Vector2(.5f, .5f), 4);
        }
        bool white = id == "dot" || id == "glow" || id == "ring" || id == "frame" || id == "orb" || id == "ice" || id == "fire";
        var p = new Painter(64, 64, white);
        switch (id)
        {
            // ---------- служебные ----------
            case "dot": p.Circle(32, 32, 31.5f, Color.white); break;
            case "glow": p.Glow(32, 32, 32, Color.white); break;
            case "ring": p.Ring(32, 32, 29, 4, Color.white); break;
            case "frame": p.RoundFrame(1, 1, 62, 62, 10, 5, Color.white); break;
            case "base":
                p.RoundRectGrad(1, 1, 62, 62, 10, C("#8f95a1"), C("#4c515c"));
                p.Line(6, 22, 58, 22, 1.2f, C("#000000", .18f));
                p.Line(6, 42, 58, 42, 1.2f, C("#000000", .18f));
                p.Line(24, 3, 24, 22, 1.2f, C("#000000", .18f));
                p.Line(42, 22, 42, 42, 1.2f, C("#000000", .18f));
                p.Line(20, 42, 20, 61, 1.2f, C("#000000", .18f));
                break;
            case "star":
            {
                var pts = new Vector2[10];
                for (int i = 0; i < 10; i++)
                {
                    float a = -Mathf.PI / 2 + i * Mathf.PI / 5, r = i % 2 == 0 ? 28 : 12;
                    pts[i] = V(32 + Mathf.Cos(a) * r, 33 + Mathf.Sin(a) * r);
                }
                p.Poly(C("#ffeb3b"), pts); p.Outline(C("#5d4000")); break;
            }
            case "heart":
                Heart(p, C("#e53935")); p.Outline(OL); break;
            case "repair":
                Heart(p, C("#43a047"));
                p.Line(32, 20, 32, 42, 6, Color.white); p.Line(21, 31, 43, 31, 6, Color.white);
                p.Outline(OL); break;
            case "coin":
                p.Circle(32, 32, 27, C("#ffca28")); p.Ring(32, 32, 19, 3, C("#ff8f00"));
                p.Circle(25, 24, 5, C("#ffffff", .6f)); p.Outline(C("#6b4f00")); break;
            case "skull":
                p.Circle(32, 27, 21, C("#eeeeee")); p.RoundRect(21, 36, 22, 17, 5, C("#eeeeee"));
                p.Circle(24, 27, 6, C("#212121")); p.Circle(40, 27, 6, C("#212121"));
                p.Poly(C("#212121"), V(32, 33), V(28, 40), V(36, 40));
                p.Line(27, 45, 27, 52, 2, C("#424242")); p.Line(32, 45, 32, 52, 2, C("#424242")); p.Line(37, 45, 37, 52, 2, C("#424242"));
                p.Outline(OL); break;
            case "wave":
                for (int k = 0; k < 3; k++)
                {
                    var pts = new Vector2[13];
                    for (int i = 0; i < 13; i++) pts[i] = V(6 + i * 4.3f, 18 + k * 13 + Mathf.Sin(i * .9f) * 4);
                    p.Polyline(5, C(k == 1 ? "#81d4fa" : "#29b6f6"), pts);
                }
                p.Outline(C("#01395e")); break;

            // ---------- монстры ----------
            case "goblin":
                p.Poly(C("#689f38"), V(17, 34), V(1, 18), V(20, 25));
                p.Poly(C("#689f38"), V(47, 34), V(63, 18), V(44, 25));
                p.Circle(32, 36, 18, C("#7cb342"));
                p.Circle(25, 32, 5, C("#ffeb3b")); p.Circle(39, 32, 5, C("#ffeb3b"));
                p.Circle(25, 33, 2.4f, C("#b71c1c")); p.Circle(39, 33, 2.4f, C("#b71c1c"));
                p.Line(24, 44, 40, 44, 3, C("#33691e"));
                p.Poly(Color.white, V(27, 44), V(29, 49), V(31, 44)); p.Poly(Color.white, V(34, 44), V(36, 49), V(38, 44));
                p.Line(29, 39, 35, 39, 2, C("#558b2f"));
                p.Outline(OL); break;
            case "wolf":
                p.Poly(C("#757580"), V(14, 30), V(16, 5), V(30, 19));
                p.Poly(C("#757580"), V(50, 30), V(48, 5), V(34, 19));
                p.Poly(C("#f8bbd0"), V(18, 24), V(19, 12), V(26, 19));
                p.Poly(C("#f8bbd0"), V(46, 24), V(45, 12), V(38, 19));
                p.Circle(32, 34, 18, C("#8d8d97"));
                p.Ellipse(32, 45, 10, 8, C("#cfcfd6"));
                p.Circle(32, 40, 3.5f, C("#212121"));
                p.Line(28, 50, 36, 50, 2, C("#424242"));
                p.Circle(24, 30, 3.5f, C("#ffb300")); p.Circle(40, 30, 3.5f, C("#ffb300"));
                p.Line(24, 28, 24, 32, 1.5f, Color.black); p.Line(40, 28, 40, 32, 1.5f, Color.black);
                p.Outline(OL); break;
            case "orc":
                p.RoundRect(13, 17, 38, 40, 13, C("#558b2f"));
                p.Ellipse(32, 16, 20, 11, C("#9e9e9e"));
                p.Rect(12, 16, 40, 6, C("#757575"));
                p.Poly(C("#bdbdbd"), V(30, 4), V(32, -2), V(34, 4));
                p.Line(21, 30, 29, 33, 3, C("#33691e")); p.Line(43, 30, 35, 33, 3, C("#33691e"));
                p.Circle(25, 35, 3.5f, C("#ff1744")); p.Circle(39, 35, 3.5f, C("#ff1744"));
                p.Line(22, 47, 42, 47, 3, C("#1b3d0a"));
                p.Poly(Color.white, V(22, 48), V(25, 39), V(28, 48)); p.Poly(Color.white, V(36, 48), V(39, 39), V(42, 48));
                p.Outline(OL); break;
            case "ghost":
                p.Circle(32, 26, 19, Color.white);
                p.Rect(13, 26, 38, 22, Color.white);
                p.Circle(19, 48, 6.5f, Color.white); p.Circle(32, 48, 6.5f, Color.white); p.Circle(45, 48, 6.5f, Color.white);
                p.Ellipse(25, 26, 4, 5.5f, C("#263238")); p.Ellipse(39, 26, 4, 5.5f, C("#263238"));
                p.Ellipse(32, 38, 4.5f, 5.5f, C("#263238"));
                p.Circle(24, 18, 3, C("#e1f5fe"));
                p.Outline(C("#455a64", .9f)); break;
            case "shaman":
                p.Line(53, 10, 53, 60, 3.5f, C("#6d4c41"));
                p.Poly(C("#7b1fa2"), V(32, 12), V(52, 60), V(12, 60));
                p.Circle(32, 23, 12, C("#4a148c"));
                p.Circle(32, 26, 7.5f, C("#d7a77a"));
                p.Circle(29, 25, 1.6f, C("#212121")); p.Circle(35, 25, 1.6f, C("#212121"));
                p.Line(22, 44, 42, 44, 3, C("#ffd54a"));
                p.Circle(53, 10, 7, C("#69f0ae")); p.Circle(51, 8, 2.5f, C("#ffffff", .8f));
                p.Outline(OL); break;
            case "troll":
                p.Circle(32, 36, 25, C("#7e8f6a"));
                p.Circle(14, 22, 6, C("#7e8f6a")); p.Circle(50, 22, 6, C("#7e8f6a"));
                p.Line(19, 25, 29, 28, 3, C("#4f5a40")); p.Line(45, 25, 35, 28, 3, C("#4f5a40"));
                p.Circle(24, 31, 4, Color.white); p.Circle(40, 31, 4, Color.white);
                p.Circle(24, 32, 2, Color.black); p.Circle(40, 32, 2, Color.black);
                p.Ellipse(32, 39, 6, 7, C("#66744f"));
                p.Line(20, 50, 44, 50, 3.5f, C("#2e3324"));
                p.Poly(Color.white, V(23, 50), V(25, 44), V(27, 50)); p.Poly(Color.white, V(37, 50), V(39, 44), V(41, 50));
                p.Outline(OL); break;
            case "boss":
                p.Poly(C("#b71c1c"), V(4, 12), V(26, 30), V(13, 46), V(9, 30));
                p.Poly(C("#b71c1c"), V(60, 12), V(38, 30), V(51, 46), V(55, 30));
                p.Circle(32, 40, 17, C("#e53935"));
                p.Ellipse(32, 46, 9, 10, C("#ffcc80"));
                p.Poly(C("#fff3e0"), V(23, 17), V(18, 2), V(28, 13));
                p.Poly(C("#fff3e0"), V(41, 17), V(46, 2), V(36, 13));
                p.Circle(32, 23, 13, C("#ef5350"));
                p.Ellipse(32, 30, 8, 5, C("#e57373"));
                p.Circle(29, 29, 1.4f, Color.black); p.Circle(35, 29, 1.4f, Color.black);
                p.Circle(26, 20, 3.5f, C("#ffeb3b")); p.Circle(38, 20, 3.5f, C("#ffeb3b"));
                p.Line(26, 18, 26, 22, 1.5f, Color.black); p.Line(38, 18, 38, 22, 1.5f, Color.black);
                p.Outline(OL); break;
            case "hero":
                p.Poly(C("#d32f2f"), V(18, 25), V(46, 25), V(56, 60), V(8, 60));
                p.RoundRect(21, 25, 22, 28, 7, C("#1e88e5"));
                p.Rect(21, 44, 22, 4, C("#ffd54a"));
                p.Circle(32, 17, 11, C("#ffcc80"));
                p.Ellipse(32, 9, 11, 5, C("#4e342e"));
                p.Circle(28, 17, 1.6f, Color.black); p.Circle(36, 17, 1.6f, Color.black);
                p.Line(29, 22, 35, 22, 1.5f, C("#8d4b2a"));
                p.Circle(32, 35, 5.5f, C("#ffd54a"));
                p.Line(43, 30, 58, 14, 4, C("#e0e0e0")); p.Line(41, 34, 47, 28, 4, C("#ffb300"));
                p.Outline(OL); break;

            // ---------- башни ----------
            case "archer":
            {
                var arc = new Vector2[13];
                for (int i = 0; i < 13; i++)
                {
                    float a = Mathf.Deg2Rad * (-65 + i * 130f / 12);
                    arc[i] = V(22 + Mathf.Cos(a) * 24, 32 + Mathf.Sin(a) * 24);
                }
                p.Line(arc[0].x, arc[0].y, arc[12].x, arc[12].y, 1.6f, C("#eeeeee"));
                p.Polyline(5, C("#8d6e63"), arc);
                p.Line(8, 32, 50, 32, 3, C("#5d4037"));
                p.Poly(C("#cfd8dc"), V(59, 32), V(48, 25), V(48, 39));
                p.Poly(C("#e53935"), V(10, 32), V(3, 25), V(14, 28)); p.Poly(C("#e53935"), V(10, 32), V(3, 39), V(14, 36));
                p.Outline(OL); break;
            }
            case "sword":
                Sword(p, true); Sword(p, false); p.Outline(OL); break;
            case "mage":
                p.Poly(C("#ffb300"), V(19, 57), V(45, 57), V(39, 44), V(25, 44));
                p.Circle(32, 28, 16, C("#8e24aa"));
                p.Circle(32, 28, 11, C("#ce93d8"));
                p.Circle(32, 28, 5, C("#f3e5f5"));
                p.Circle(26, 22, 3.5f, C("#ffffff", .9f));
                p.Outline(OL); break;
            case "cannon":
                p.Line(20, 42, 50, 22, 14, C("#455a64"));
                p.Line(30, 36, 34, 33, 15, C("#37474f"));
                p.Circle(51, 21, 8, C("#263238")); p.Circle(51, 21, 4, Color.black);
                p.Circle(24, 45, 12, C("#6d4c41")); p.Circle(24, 45, 4.5f, C("#a1887f"));
                p.Line(16, 45, 32, 45, 1.5f, C("#4e342e")); p.Line(24, 37, 24, 53, 1.5f, C("#4e342e"));
                p.Outline(OL); break;
            case "frost":
                for (int k = 0; k < 3; k++)
                {
                    float a = k * Mathf.PI / 3, dx = Mathf.Cos(a), dy = Mathf.Sin(a);
                    p.Line(32 - dx * 25, 32 - dy * 25, 32 + dx * 25, 32 + dy * 25, 5, C("#e1f5fe"));
                    for (int s = -1; s <= 1; s += 2)
                    {
                        float bx = 32 + dx * 15 * s, by = 32 + dy * 15 * s;
                        float a1 = a + (s > 0 ? 0 : Mathf.PI);
                        p.Line(bx, by, bx + Mathf.Cos(a1 + .8f) * 8, by + Mathf.Sin(a1 + .8f) * 8, 3.5f, C("#e1f5fe"));
                        p.Line(bx, by, bx + Mathf.Cos(a1 - .8f) * 8, by + Mathf.Sin(a1 - .8f) * 8, 3.5f, C("#e1f5fe"));
                    }
                }
                p.Circle(32, 32, 6, C("#b3e5fc"));
                p.Outline(C("#01579b")); break;
            case "tesla":
                p.Poly(C("#fdd835"), V(37, 3), V(15, 36), V(29, 36), V(22, 61), V(49, 24), V(35, 24), V(45, 3));
                p.Poly(C("#fff59d"), V(36, 8), V(22, 32), V(30, 32), V(38, 12));
                p.Outline(C("#3e2f00")); break;

            // ---------- снаряды / спецсредства ----------
            case "arrow":
                p.Line(6, 32, 50, 32, 3.5f, C("#6d4c41"));
                p.Poly(C("#eceff1"), V(61, 32), V(47, 24), V(47, 40));
                p.Poly(C("#e53935"), V(9, 32), V(2, 25), V(14, 29)); p.Poly(C("#e53935"), V(9, 32), V(2, 39), V(14, 35));
                p.Outline(OL, 1); break;
            case "orb":
                p.Glow(32, 32, 32, C("#e040fb"));
                p.Circle(32, 32, 12, C("#f8e1ff")); break;
            case "ball":
                p.Circle(32, 32, 27, C("#212121")); p.Circle(23, 23, 8, C("#ffffff", .3f)); break;
            case "ice":
                p.Glow(32, 32, 32, C("#4fc3f7", .8f));
                p.Poly(C("#e1f5fe"), V(32, 10), V(45, 32), V(32, 54), V(19, 32)); break;
            case "bomb":
                p.Line(32, 14, 38, 4, 3, C("#8d6e63"));
                p.Circle(32, 36, 22, C("#263238")); p.Circle(25, 29, 6, C("#ffffff", .3f));
                p.Circle(39, 4, 4, C("#ffab00"));
                p.Outline(OL, 1); break;
            case "plane":
                p.Poly(C("#78909c"), V(26, 32), V(18, 4), V(30, 4), V(40, 32));
                p.Poly(C("#78909c"), V(26, 32), V(18, 60), V(30, 60), V(40, 32));
                p.Poly(C("#78909c"), V(8, 32), V(3, 20), V(10, 20), V(15, 32));
                p.Poly(C("#78909c"), V(8, 32), V(3, 44), V(10, 44), V(15, 32));
                p.Ellipse(33, 32, 27, 6.5f, C("#b0bec5"));
                p.Ellipse(50, 32, 6, 3.5f, C("#4fc3f7"));
                p.Circle(24, 11, 3, C("#e53935")); p.Circle(24, 53, 3, C("#e53935"));
                p.Outline(OL); break;
            case "meteor":
                p.Line(26, 38, 62, 2, 20, C("#ff9100", .35f));
                p.Line(26, 38, 56, 8, 11, C("#ffd54f", .55f));
                p.Glow(26, 38, 28, C("#ff6d00", .9f));
                p.Circle(26, 38, 14, C("#5d4037"));
                p.Circle(21, 34, 3.5f, C("#3e2723")); p.Circle(30, 43, 3, C("#3e2723")); p.Circle(31, 32, 2, C("#3e2723"));
                p.Circle(20, 42, 2, C("#ff8a65"));
                break;
            case "strike":
                p.Poly(C("#80d8ff"), V(34, 30), V(22, 48), V(31, 48), V(25, 63), V(45, 40), V(36, 40), V(42, 30));
                p.Circle(20, 22, 11, C("#90a4ae")); p.Circle(34, 16, 14, C("#90a4ae")); p.Circle(48, 23, 10, C("#90a4ae"));
                p.RoundRect(11, 20, 46, 13, 6, C("#90a4ae"));
                p.Circle(30, 12, 5, C("#cfd8dc"));
                p.Outline(OL); break;
            case "freeze":
                p.RoundRect(11, 11, 42, 42, 9, C("#81d4fa", .95f));
                p.RoundRect(15, 15, 34, 34, 7, C("#e1f5fe", .95f));
                p.Line(20, 21, 31, 21, 3, Color.white); p.Line(20, 21, 20, 32, 3, Color.white);
                p.Line(38, 44, 44, 38, 2.5f, C("#81d4fa"));
                p.Outline(C("#01579b")); break;
            // ---------- новые монстры ----------
            case "bat":
                p.Poly(C("#4a148c"), V(30, 30), V(3, 12), V(9, 28), V(1, 42), V(22, 38));
                p.Poly(C("#4a148c"), V(34, 30), V(61, 12), V(55, 28), V(63, 42), V(42, 38));
                p.Poly(C("#5e35b1"), V(24, 24), V(26, 14), V(31, 22)); p.Poly(C("#5e35b1"), V(40, 24), V(38, 14), V(33, 22));
                p.Circle(32, 34, 11, C("#5e35b1"));
                p.Circle(28, 32, 2.6f, C("#ff1744")); p.Circle(36, 32, 2.6f, C("#ff1744"));
                p.Poly(Color.white, V(28, 39), V(30, 44), V(31, 39)); p.Poly(Color.white, V(33, 39), V(34, 44), V(36, 39));
                p.Outline(OL); break;
            case "skeleton":
                p.Line(32, 36, 32, 58, 3, C("#e0e0e0"));
                p.Line(22, 43, 42, 43, 3, C("#e0e0e0")); p.Line(23, 49, 41, 49, 3, C("#e0e0e0")); p.Line(25, 55, 39, 55, 3, C("#e0e0e0"));
                p.Circle(32, 22, 14, C("#eeeeee"));
                p.RoundRect(25, 29, 14, 9, 3, C("#eeeeee"));
                p.Circle(27, 22, 4, C("#212121")); p.Circle(37, 22, 4, C("#212121"));
                p.Line(28, 34, 36, 34, 1.5f, C("#616161"));
                p.Outline(OL); break;
            case "knight":
                p.RoundRect(12, 34, 40, 24, 9, C("#37474f"));
                p.Circle(14, 36, 7, C("#455a64")); p.Circle(50, 36, 7, C("#455a64"));
                p.Poly(C("#d50000"), V(30, 10), V(35, 10), V(48, 0), V(38, 3));
                p.RoundRect(18, 9, 28, 30, 10, C("#607d8b"));
                p.Rect(18, 22, 28, 6, C("#263238"));
                p.Line(22, 25, 42, 25, 2.5f, C("#ff1744"));
                p.Line(32, 30, 32, 38, 2, C("#263238"));
                p.Outline(OL); break;
            case "necro":
                p.Line(52, 12, 52, 60, 3.5f, C("#3e2723"));
                p.Poly(C("#1b5e20"), V(32, 12), V(53, 60), V(11, 60));
                p.Poly(C("#2e7d32"), V(32, 30), V(40, 60), V(24, 60));
                p.Circle(32, 23, 12, C("#212121"));
                p.Circle(32, 26, 7, C("#e0e0e0"));
                p.Circle(29, 25, 2, C("#76ff03")); p.Circle(35, 25, 2, C("#76ff03"));
                p.Circle(52, 10, 7, C("#d500f9")); p.Circle(50, 8, 2.5f, C("#ffffff", .7f));
                p.Outline(OL); break;
            case "golem":
                p.Circle(32, 37, 24, C("#78909c"));
                p.Circle(12, 24, 9, C("#90a4ae")); p.Circle(52, 24, 9, C("#90a4ae"));
                p.Ellipse(32, 16, 11, 4.5f, C("#7cb342"));
                p.Line(18, 42, 26, 50, 2, C("#455a64")); p.Line(44, 40, 38, 52, 2, C("#455a64")); p.Line(30, 18, 34, 26, 2, C("#455a64"));
                p.Circle(24, 32, 4, C("#18ffff")); p.Circle(40, 32, 4, C("#18ffff"));
                p.Line(24, 46, 40, 46, 3, C("#37474f"));
                p.Outline(OL); break;
            case "stone":
                p.Circle(32, 35, 21, C("#8d9ca6"));
                p.Circle(24, 31, 3.5f, C("#18ffff")); p.Circle(40, 31, 3.5f, C("#18ffff"));
                p.Line(20, 22, 30, 40, 2, C("#546e7a")); p.Line(28, 45, 38, 45, 2.5f, C("#37474f"));
                p.Outline(OL); break;
            case "lich":
                p.Poly(C("#4a148c"), V(32, 18), V(60, 63), V(4, 63));
                p.Poly(C("#7b1fa2"), V(32, 34), V(42, 63), V(22, 63));
                p.Circle(32, 25, 13, C("#e0e0e0"));
                p.Circle(27, 24, 4, C("#212121")); p.Circle(37, 24, 4, C("#212121"));
                p.Circle(27, 24, 2, C("#40c4ff")); p.Circle(37, 24, 2, C("#40c4ff"));
                p.Line(27, 33, 37, 33, 1.5f, C("#616161"));
                p.Poly(C("#ffd600"), V(18, 15), V(21, 2), V(26, 10), V(32, 0), V(38, 10), V(43, 2), V(46, 15));
                p.Circle(32, 8, 2.5f, C("#e53935"));
                p.Outline(OL); break;

            // ---------- юниты и всякое ----------
            case "soldier":
                p.Line(44, 42, 56, 16, 4, C("#eceff1"));
                p.Line(40, 38, 49, 43, 3.5f, C("#ffb300"));
                p.RoundRect(21, 28, 22, 26, 7, C("#1e88e5"));
                p.Rect(21, 44, 22, 4, C("#5d4037"));
                p.Circle(32, 20, 9, C("#ffcc80"));
                p.RoundRect(21, 7, 22, 11, 5, C("#b0bec5"));
                p.Line(32, 12, 32, 24, 2.5f, C("#90a4ae"));
                p.Circle(28, 21, 1.4f, Color.black); p.Circle(36, 21, 1.4f, Color.black);
                p.Circle(17, 41, 11, C("#1565c0")); p.Circle(17, 41, 4, C("#ffd54a"));
                p.Outline(OL); break;
            case "crown":
                p.Poly(C("#ffd600"), V(8, 50), V(8, 18), V(20, 32), V(32, 10), V(44, 32), V(56, 18), V(56, 50));
                p.Circle(32, 40, 5, C("#e53935")); p.Circle(18, 42, 3.5f, C("#2979ff")); p.Circle(46, 42, 3.5f, C("#00e676"));
                p.Outline(C("#5d4000")); break;
            case "rubble":
                p.Circle(20, 44, 11, C("#757575")); p.Circle(38, 46, 13, C("#616161")); p.Circle(30, 32, 9, C("#8d8d8d"));
                p.Circle(48, 34, 6, C("#6d4c41")); p.Circle(14, 30, 5, C("#8d6e63"));
                p.Line(22, 40, 30, 46, 1.5f, C("#424242"));
                p.Outline(C("#212121", .7f), 1); break;
            case "tomb":
                p.Ellipse(32, 55, 21, 5, C("#5d4037"));
                p.RoundRect(18, 12, 28, 42, 12, C("#9e9e9e"));
                p.Line(32, 20, 32, 42, 4, C("#616161")); p.Line(25, 27, 39, 27, 4, C("#616161"));
                p.Outline(OL); break;
            case "slam":
            {
                var pts = new Vector2[24];
                for (int i = 0; i < 24; i++) { float a = i * Mathf.PI / 12, r = i % 2 == 0 ? 30 : 17; pts[i] = V(32 + Mathf.Cos(a) * r, 32 + Mathf.Sin(a) * r); }
                p.Poly(C("#ff9100"), pts);
                p.Circle(32, 32, 12, C("#ffeb3b"));
                p.RoundRect(25, 24, 14, 16, 4, C("#ffcc80"));
                p.Outline(OL); break;
            }
            case "note":
                p.Line(30, 46, 30, 10, 4, Color.white); p.Line(30, 11, 48, 18, 6, Color.white);
                p.Ellipse(21, 47, 10, 7.5f, Color.white);
                p.Outline(OL); break;
            case "speaker":
            {
                p.Poly(Color.white, V(8, 24), V(20, 24), V(34, 11), V(34, 53), V(20, 40), V(8, 40));
                for (int r = 0; r < 2; r++)
                {
                    var arc = new Vector2[7];
                    for (int i = 0; i < 7; i++) { float a = Mathf.Deg2Rad * (-45 + i * 15); arc[i] = V(34 + Mathf.Cos(a) * (12 + r * 10), 32 + Mathf.Sin(a) * (12 + r * 10)); }
                    p.Polyline(4, Color.white, arc);
                }
                p.Outline(OL); break;
            }
            case "flag":
                p.Line(20, 8, 20, 58, 3.5f, C("#5d4037"));
                p.Poly(C("#ffd54a"), V(21, 8), V(50, 16), V(21, 27));
                p.Ellipse(20, 58, 9, 3, C("#000000", .4f));
                p.Outline(OL); break;
            case "mine":
                p.Line(12, 12, 42, 42, 4.5f, C("#6d4c41"));
                p.Line(4, 22, 22, 4, 6, C("#90a4ae"));
                p.Circle(22, 48, 11, C("#ffb300")); p.Circle(42, 48, 11, C("#ffb300")); p.Circle(32, 39, 11, C("#ffca28"));
                p.Circle(28, 35, 3, C("#ffffff", .7f)); p.Circle(40, 46, 2, C("#ffffff", .6f));
                p.Outline(OL); break;
            case "crystal":
                p.Poly(C("#00b8d4"), V(32, 3), V(55, 23), V(32, 61), V(9, 23));
                p.Poly(C("#84ffff"), V(32, 3), V(42, 23), V(32, 61), V(22, 23));
                p.Line(9, 23, 55, 23, 2, C("#e0ffff"));
                p.Outline(C("#004d61")); break;
            case "nuke":
                p.Circle(32, 32, 28, C("#ffd600"));
                for (int k = 0; k < 3; k++)
                {
                    float a0 = -Mathf.PI / 2 + k * 2 * Mathf.PI / 3;
                    var w = new Vector2[8];
                    for (int i = 0; i < 4; i++) { float a = a0 - .5f + i * (1f / 3); w[i] = V(32 + Mathf.Cos(a) * 24, 32 + Mathf.Sin(a) * 24); }
                    for (int i = 0; i < 4; i++) { float a = a0 + .5f - i * (1f / 3); w[4 + i] = V(32 + Mathf.Cos(a) * 8, 32 + Mathf.Sin(a) * 8); }
                    p.Poly(C("#212121"), w);
                }
                p.Circle(32, 32, 5, C("#212121"));
                p.Outline(OL); break;
            case "goldbag":
                p.Ellipse(32, 42, 21, 18, C("#8d6e63"));
                p.Poly(C("#8d6e63"), V(22, 12), V(42, 12), V(36, 26), V(28, 26));
                p.Line(24, 25, 40, 25, 3.5f, C("#ffb300"));
                p.Circle(32, 43, 9, C("#ffca28")); p.Ring(32, 43, 6, 2, C("#ff8f00"));
                p.Outline(OL); break;
            case "shield":
                p.Poly(C("#1e88e5"), V(32, 3), V(55, 11), V(53, 34), V(32, 61), V(11, 34), V(9, 11));
                p.Poly(C("#90caf9"), V(32, 10), V(48, 16), V(46, 33), V(32, 52), V(18, 33), V(16, 16));
                p.Line(32, 16, 32, 44, 5, C("#ffd54a")); p.Line(21, 27, 43, 27, 5, C("#ffd54a"));
                p.Outline(OL); break;
            case "hourglass":
                p.Rect(12, 5, 40, 7, C("#ffb300")); p.Rect(12, 52, 40, 7, C("#ffb300"));
                p.Poly(C("#b3e5fc"), V(16, 12), V(48, 12), V(34, 32), V(48, 52), V(16, 52), V(30, 32));
                p.Poly(C("#ffd54f"), V(22, 16), V(42, 16), V(32, 28));
                p.Poly(C("#ffd54f"), V(32, 38), V(44, 51), V(20, 51));
                p.Outline(OL); break;
            case "lock":
                p.Ring(32, 26, 11, 6, C("#bdbdbd"));
                p.RoundRect(14, 28, 36, 28, 6, C("#ffb300"));
                p.Circle(32, 39, 4, C("#5d4037")); p.Line(32, 40, 32, 48, 3, C("#5d4037"));
                p.Outline(OL); break;
            case "chest":
                p.RoundRect(9, 24, 46, 30, 5, C("#8d6e63"));
                p.Circle(24, 22, 7, C("#ffca28")); p.Circle(38, 21, 7, C("#ffca28")); p.Circle(31, 16, 7, C("#ffd54f"));
                p.Rect(9, 30, 46, 5, C("#5d4037"));
                p.RoundRect(28, 32, 8, 9, 2, C("#ffd54a"));
                p.Outline(OL); break;
            // ---------- герои ----------
            case "hero_archer":
            {
                var arc = new Vector2[11];
                for (int i = 0; i < 11; i++) { float a = Mathf.Deg2Rad * (-70 + i * 14); arc[i] = V(40 + Mathf.Cos(a) * 20, 34 + Mathf.Sin(a) * 20); }
                p.Polyline(4, C("#6d4c41"), arc);
                p.Line(arc[0].x, arc[0].y, arc[10].x, arc[10].y, 1.4f, C("#eeeeee"));
                p.Poly(C("#33691e"), V(18, 24), V(44, 24), V(52, 60), V(10, 60));
                p.RoundRect(21, 25, 22, 27, 7, C("#7cb342"));
                p.Rect(21, 42, 22, 4, C("#5d4037"));
                p.Circle(32, 17, 11, C("#ffcc80"));
                p.Poly(C("#ffb300"), V(21, 12), V(43, 12), V(48, 34), V(40, 20), V(24, 20), V(16, 34));
                p.Poly(C("#558b2f"), V(19, 13), V(32, 1), V(45, 13));
                p.Circle(28, 18, 1.6f, Color.black); p.Circle(36, 18, 1.6f, Color.black);
                p.Line(29, 23, 35, 23, 1.4f, C("#c2185b"));
                p.Line(14, 22, 22, 50, 3, C("#8d6e63")); p.Poly(C("#eceff1"), V(13, 18), V(11, 25), V(17, 24));
                p.Outline(OL); break;
            }
            case "hero_valk":
                p.Poly(C("#e3f2fd"), V(24, 30), V(2, 8), V(6, 22), V(0, 30), V(8, 34), V(4, 42), V(22, 40));
                p.Poly(C("#e3f2fd"), V(40, 30), V(62, 8), V(58, 22), V(64, 30), V(56, 34), V(60, 42), V(42, 40));
                p.Poly(C("#90caf9"), V(22, 32), V(8, 20), V(12, 34), V(20, 38));
                p.Poly(C("#90caf9"), V(42, 32), V(56, 20), V(52, 34), V(44, 38));
                p.Poly(C("#1565c0"), V(20, 26), V(44, 26), V(50, 60), V(14, 60));
                p.RoundRect(22, 26, 20, 24, 7, C("#cfd8dc"));
                p.Circle(32, 37, 4, C("#ffd54a"));
                p.Circle(32, 17, 10, C("#ffe0b2"));
                p.Poly(C("#fff59d"), V(22, 14), V(42, 14), V(46, 36), V(38, 22), V(26, 22), V(18, 36));
                p.RoundRect(21, 4, 22, 10, 5, C("#b0bec5"));
                p.Poly(Color.white, V(21, 9), V(12, 0), V(20, 4)); p.Poly(Color.white, V(43, 9), V(52, 0), V(44, 4));
                p.Circle(28, 18, 1.5f, Color.black); p.Circle(36, 18, 1.5f, Color.black);
                p.Line(52, 8, 46, 60, 3, C("#8d6e63")); p.Poly(C("#e0e0e0"), V(53, 0), V(49, 10), V(56, 10));
                p.Outline(OL); break;
            case "hero_griffin":
                p.Poly(C("#a1887f"), V(26, 30), V(2, 6), V(4, 20), V(0, 26), V(6, 30), V(2, 38), V(24, 40));
                p.Poly(C("#a1887f"), V(38, 30), V(62, 6), V(60, 20), V(64, 26), V(58, 30), V(62, 38), V(40, 40));
                p.Poly(C("#d7ccc8"), V(24, 32), V(8, 14), V(10, 28), V(22, 38));
                p.Poly(C("#d7ccc8"), V(40, 32), V(56, 14), V(54, 28), V(42, 38));
                p.Ellipse(32, 44, 14, 13, C("#c49a5c"));
                p.Line(48, 52, 60, 58, 3, C("#c49a5c")); p.Circle(60, 58, 3, C("#6d4c41"));
                p.Circle(32, 24, 11, C("#f5f5f5"));
                p.Poly(C("#ffb300"), V(28, 28), V(36, 28), V(32, 38));
                p.Circle(27, 22, 2, Color.black); p.Circle(37, 22, 2, Color.black);
                p.Poly(C("#eeeeee"), V(24, 16), V(22, 6), V(28, 14)); p.Poly(C("#eeeeee"), V(40, 16), V(42, 6), V(36, 14));
                p.Line(24, 56, 24, 62, 3, C("#ffb300")); p.Line(40, 56, 40, 62, 3, C("#ffb300"));
                p.Outline(OL); break;
            case "hero_phoenix":
                p.Glow(32, 34, 30, C("#ff6d00", .45f));
                p.Poly(C("#ff7043"), V(28, 32), V(0, 10), V(8, 26), V(2, 34), V(14, 36), V(10, 46), V(26, 40));
                p.Poly(C("#ff7043"), V(36, 32), V(64, 10), V(56, 26), V(62, 34), V(50, 36), V(54, 46), V(38, 40));
                p.Poly(C("#ffca28"), V(26, 34), V(8, 18), V(14, 32), V(24, 38));
                p.Poly(C("#ffca28"), V(38, 34), V(56, 18), V(50, 32), V(40, 38));
                p.Poly(C("#ff3d00"), V(26, 44), V(38, 44), V(44, 63), V(32, 54), V(20, 63));
                p.Ellipse(32, 38, 9, 11, C("#ff8f00"));
                p.Circle(32, 22, 9, C("#ffb300"));
                p.Poly(C("#ffeb3b"), V(26, 16), V(28, 2), V(32, 12), V(36, 2), V(38, 16));
                p.Poly(C("#5d4037"), V(29, 25), V(35, 25), V(32, 31));
                p.Circle(28, 21, 1.8f, Color.black); p.Circle(36, 21, 1.8f, Color.black);
                p.Outline(C("#4e1a00", .9f)); break;
            case "fire":
                p.Glow(32, 32, 32, C("#ff6d00", .9f));
                p.Circle(32, 32, 13, C("#ffca28")); p.Circle(30, 30, 7, C("#fff8e1")); break;
            // ---------- летуны ----------
            case "harpy":
                p.Poly(C("#6d4c41"), V(26, 30), V(2, 14), V(6, 26), V(0, 34), V(22, 38));
                p.Poly(C("#6d4c41"), V(38, 30), V(62, 14), V(58, 26), V(64, 34), V(42, 38));
                p.Poly(C("#8d6e63"), V(24, 30), V(10, 20), V(12, 30));
                p.Poly(C("#8d6e63"), V(40, 30), V(54, 20), V(52, 30));
                p.Ellipse(32, 40, 9, 12, C("#a1887f"));
                p.Circle(32, 24, 9, C("#c5e1a5"));
                p.Poly(C("#4e342e"), V(22, 22), V(32, 12), V(42, 22), V(40, 30), V(32, 20), V(24, 30));
                p.Circle(29, 25, 1.8f, C("#ff1744")); p.Circle(35, 25, 1.8f, C("#ff1744"));
                p.Line(27, 52, 25, 60, 2.5f, C("#ffb300")); p.Line(37, 52, 39, 60, 2.5f, C("#ffb300"));
                p.Outline(OL); break;
            case "wyvern":
                p.Poly(C("#2e7d32"), V(26, 28), V(0, 4), V(4, 22), V(0, 36), V(22, 38));
                p.Poly(C("#2e7d32"), V(38, 28), V(64, 4), V(60, 22), V(64, 36), V(42, 38));
                p.Poly(C("#66bb6a"), V(24, 30), V(6, 12), V(8, 30));
                p.Poly(C("#66bb6a"), V(40, 30), V(58, 12), V(56, 30));
                p.Line(32, 46, 44, 62, 5, C("#388e3c")); p.Poly(C("#1b5e20"), V(44, 58), V(52, 62), V(44, 64));
                p.Ellipse(32, 40, 11, 13, C("#43a047"));
                p.Ellipse(32, 42, 6, 9, C("#c5e1a5"));
                p.Ellipse(32, 20, 9, 11, C("#4caf50"));
                p.Poly(C("#cfd8dc"), V(25, 14), V(22, 3), V(29, 11)); p.Poly(C("#cfd8dc"), V(39, 14), V(42, 3), V(35, 11));
                p.Circle(28, 20, 2, C("#ffeb3b")); p.Circle(36, 20, 2, C("#ffeb3b"));
                p.Outline(OL); break;
            case "gargoyle":
                p.Poly(C("#546e7a"), V(26, 28), V(2, 10), V(8, 24), V(2, 34), V(22, 36));
                p.Poly(C("#546e7a"), V(38, 28), V(62, 10), V(56, 24), V(62, 34), V(42, 36));
                p.Line(10, 18, 22, 32, 1.5f, C("#37474f")); p.Line(54, 18, 42, 32, 1.5f, C("#37474f"));
                p.Circle(32, 40, 14, C("#78909c"));
                p.Circle(32, 22, 11, C("#90a4ae"));
                p.Poly(C("#607d8b"), V(22, 16), V(18, 2), V(28, 12)); p.Poly(C("#607d8b"), V(42, 16), V(46, 2), V(36, 12));
                p.Circle(28, 22, 2.5f, C("#ff9100")); p.Circle(36, 22, 2.5f, C("#ff9100"));
                p.Line(27, 29, 37, 29, 2, C("#37474f"));
                p.Line(26, 46, 34, 40, 1.5f, C("#455a64"));
                p.Line(22, 52, 20, 60, 3, C("#607d8b")); p.Line(42, 52, 44, 60, 3, C("#607d8b"));
                p.Outline(OL); break;
            case "firebird":
                p.Glow(32, 32, 30, C("#ff3d00", .4f));
                p.Poly(C("#e64a19"), V(28, 30), V(2, 12), V(10, 26), V(4, 36), V(24, 38));
                p.Poly(C("#e64a19"), V(36, 30), V(62, 12), V(54, 26), V(60, 36), V(40, 38));
                p.Poly(C("#ffa000"), V(26, 32), V(10, 20), V(14, 32));
                p.Poly(C("#ffa000"), V(38, 32), V(54, 20), V(50, 32));
                p.Poly(C("#ffca28"), V(28, 44), V(36, 44), V(40, 62), V(32, 56), V(24, 62));
                p.Ellipse(32, 38, 8, 10, C("#ff6f00"));
                p.Circle(32, 23, 8, C("#ff8f00"));
                p.Poly(C("#ffeb3b"), V(28, 17), V(32, 6), V(36, 17));
                p.Poly(C("#3e2723"), V(29, 26), V(35, 26), V(32, 31));
                p.Circle(29, 22, 1.6f, Color.black); p.Circle(35, 22, 1.6f, Color.black);
                p.Outline(C("#3e1000", .9f)); break;
            case "spark":
                p.Glow(32, 32, 30, C("#ffab00", .7f));
                p.Poly(C("#ffeb3b"), V(32, 8), V(38, 26), V(56, 32), V(38, 38), V(32, 56), V(26, 38), V(8, 32), V(26, 26));
                p.Circle(32, 32, 6, Color.white); break;
            case "bonedrake":
                p.Poly(C("#cfd8dc", .9f), V(26, 30), V(0, 2), V(2, 20), V(0, 34), V(20, 40));
                p.Poly(C("#cfd8dc", .9f), V(38, 30), V(64, 2), V(62, 20), V(64, 34), V(44, 40));
                p.Line(24, 30, 4, 6, 2, C("#90a4ae")); p.Line(22, 34, 2, 22, 2, C("#90a4ae"));
                p.Line(40, 30, 60, 6, 2, C("#90a4ae")); p.Line(42, 34, 62, 22, 2, C("#90a4ae"));
                p.Line(32, 44, 40, 62, 4, C("#eceff1"));
                p.Ellipse(32, 40, 10, 12, C("#455a64"));
                for (int k = 0; k < 4; k++) p.Line(24, 34 + k * 5, 40, 34 + k * 5, 2, C("#eceff1"));
                p.Ellipse(32, 20, 10, 12, C("#eceff1"));
                p.Poly(C("#b0bec5"), V(24, 12), V(18, 0), V(28, 8)); p.Poly(C("#b0bec5"), V(40, 12), V(46, 0), V(36, 8));
                p.Circle(28, 19, 3, C("#263238")); p.Circle(36, 19, 3, C("#263238"));
                p.Circle(28, 19, 1.5f, C("#1de9b6")); p.Circle(36, 19, 1.5f, C("#1de9b6"));
                p.Line(27, 28, 37, 28, 1.5f, C("#455a64"));
                p.Outline(OL); break;
            default:
                p.Circle(32, 32, 20, Color.magenta); break;
        }
        return p.ToSprite(new Vector2(.5f, .5f), 64);
    }

    static void Heart(Painter p, Color c)
    {
        p.Circle(22, 24, 13, c); p.Circle(42, 24, 13, c);
        p.Poly(c, V(10, 29), V(54, 29), V(32, 55));
    }

    static void Sword(Painter p, bool mirror)
    {
        float M(float x) => mirror ? 64 - x : x;
        p.Line(M(17), 47, M(55), 9, 5.5f, C("#eceff1"));
        p.Line(M(14), 36, M(28), 50, 4.5f, C("#ffb300"));
        p.Line(M(8), 56, M(19), 45, 5.5f, C("#6d4c41"));
        p.Circle(M(7), 57, 4, C("#ffb300"));
    }

    class Theme
    {
        public string c1, c2, bladeDark, bladeLight, edge, road, pebDark, pebLight, wall;
        public string[] deco;
        public float bladeA = .45f;
        /// <summary>Трещины (лава, адское пламя) и пятна (лужи, камни, облака, кристаллы).</summary>
        public string crack, blob;
        public int blobN;
        public float blobR = 10;
    }

    static readonly Dictionary<string, Theme> Themes = new Dictionary<string, Theme>
    {
        ["grass"] = new Theme { c1 = "#4f8a3c", c2 = "#4a8338", bladeDark = "#1e4614", bladeLight = "#8cc85a", edge = "#6d5435", road = "#c4a06a", pebDark = "#785a32", pebLight = "#e6c896", wall = "#78787f", deco = new[] { "#fff59d", "#f8bbd0", "#ffffff", "#b3e5fc" } },
        ["desert"] = new Theme { c1 = "#d9b96e", c2 = "#d2b062", bladeDark = "#a07d3c", bladeLight = "#f2dca0", edge = "#6b5a46", road = "#9e8b73", pebDark = "#7d6b55", pebLight = "#c2b199", wall = "#a1887f", deco = new[] { "#558b2f", "#689f38", "#8d6e63" } },
        ["snow"] = new Theme { c1 = "#e9f1f8", c2 = "#dfe9f3", bladeDark = "#a9bfd6", bladeLight = "#ffffff", edge = "#6f7f92", road = "#a9b8c8", pebDark = "#8a9bb0", pebLight = "#e0e8f0", wall = "#90a4ae", deco = new[] { "#81d4fa", "#b3e5fc" } },
        ["lava"] = new Theme { c1 = "#3b2c2c", c2 = "#362727", bladeDark = "#1d1414", bladeLight = "#5a3d34", edge = "#120c0c", road = "#4e3f3a", pebDark = "#2e2422", pebLight = "#6d5a52", wall = "#5d4037", deco = new[] { "#ff6d00", "#ffab00", "#ff3d00" }, crack = "#ff3d00" },
        ["swamp"] = new Theme { c1 = "#4a5a34", c2 = "#45552f", bladeDark = "#26321a", bladeLight = "#7d9150", edge = "#3a3022", road = "#7a6a4a", pebDark = "#4d4230", pebLight = "#a8946a", wall = "#5f6b5a", deco = new[] { "#c5e1a5", "#dce775", "#a1887f" }, blob = "#2e4a3a", blobN = 22, blobR = 18 },
        ["autumn"] = new Theme { c1 = "#8a6a2c", c2 = "#846528", bladeDark = "#5d3a12", bladeLight = "#d39a3a", edge = "#5a3e28", road = "#b08a5a", pebDark = "#6e5030", pebLight = "#e0c090", wall = "#7d6e64", deco = new[] { "#ff7043", "#ffca28", "#d84315", "#8d6e63" }, blob = "#a1451a", blobN = 30, blobR = 7 },
        ["grave"] = new Theme { c1 = "#33403a", c2 = "#2f3b35", bladeDark = "#18201b", bladeLight = "#55695c", edge = "#1a1a1e", road = "#6b6570", pebDark = "#3c3840", pebLight = "#9a94a0", wall = "#55555e", deco = new[] { "#b39ddb", "#80cbc4", "#cfd8dc" }, blob = "#8a8f96", blobN = 26, blobR = 5 },
        ["crystal"] = new Theme { c1 = "#2c2a44", c2 = "#28263f", bladeDark = "#16142a", bladeLight = "#4a4672", edge = "#121022", road = "#5a5470", pebDark = "#38334f", pebLight = "#8e86b0", wall = "#4e4a66", deco = new[] { "#80deea", "#ce93d8", "#b388ff", "#84ffff" }, blob = "#7c4dff", blobN = 18, blobR = 6, crack = "#18ffff" },
        ["beach"] = new Theme { c1 = "#e8d39a", c2 = "#e2cc92", bladeDark = "#c2a868", bladeLight = "#fff1c4", edge = "#8a7552", road = "#b89c70", pebDark = "#8f7650", pebLight = "#d8c49a", wall = "#a1887f", deco = new[] { "#ffffff", "#ef9a9a", "#4dd0e1" }, blob = "#29b6f6", blobN = 10, blobR = 22 },
        ["sky"] = new Theme { c1 = "#9cc8ec", c2 = "#96c2e8", bladeDark = "#6fa0cc", bladeLight = "#e3f2fd", edge = "#5c6f88", road = "#c8c4bc", pebDark = "#8c8880", pebLight = "#f0ece4", wall = "#b0bec5", deco = new[] { "#ffffff", "#fff59d" }, blob = "#ffffff", blobN = 16, blobR = 20, bladeA = .3f },
        ["abyss"] = new Theme { c1 = "#16141c", c2 = "#131118", bladeDark = "#060508", bladeLight = "#302a3c", edge = "#000000", road = "#3e3846", pebDark = "#24202a", pebLight = "#5e566a", wall = "#3a3540", deco = new[] { "#7e57c2", "#5e35b1", "#e040fb" }, blob = "#000000", blobN = 14, blobR = 16, crack = "#651fff" },
        ["hell"] = new Theme { c1 = "#4a1712", c2 = "#44140f", bladeDark = "#240806", bladeLight = "#7a2a1c", edge = "#140404", road = "#5a3a32", pebDark = "#30201c", pebLight = "#8a5a4e", wall = "#4e2a24", deco = new[] { "#ff1744", "#ff9100", "#ffea00" }, crack = "#ff6d00", blob = "#1a0505", blobN = 10, blobR = 12 },
        ["cloud"] = new Theme { c1 = "#dbe9f7", c2 = "#d4e3f3", bladeDark = "#b4c8e0", bladeLight = "#ffffff", edge = "#8aa0bc", road = "#f3e9c8", pebDark = "#c8b890", pebLight = "#fffbe8", wall = "#b0bec5", deco = new[] { "#ffffff", "#fff9c4", "#e1f5fe" }, blob = "#ffffff", blobN = 24, blobR = 22, bladeA = .25f },
        ["cliff"] = new Theme { c1 = "#7d7468", c2 = "#776e62", bladeDark = "#4e463c", bladeLight = "#a89e8e", edge = "#3a332b", road = "#b8a888", pebDark = "#6e6250", pebLight = "#d6c8aa", wall = "#6d6560", deco = new[] { "#ffffff", "#a1887f", "#c5e1a5" }, blob = "#4a4238", blobN = 22, blobR = 10 },
        ["storm"] = new Theme { c1 = "#3c4654", c2 = "#37414e", bladeDark = "#1e252e", bladeLight = "#5e6c7e", edge = "#161b22", road = "#6e7684", pebDark = "#434a56", pebLight = "#9aa3b0", wall = "#4f5866", deco = new[] { "#80d8ff", "#e1f5fe" }, blob = "#1c232c", blobN = 16, blobR = 14, crack = "#80d8ff" },
        ["gold"] = new Theme { c1 = "#efe6d2", c2 = "#e8dfca", bladeDark = "#cfc0a0", bladeLight = "#ffffff", edge = "#a08a52", road = "#e0bb5a", pebDark = "#b8902e", pebLight = "#fff0b0", wall = "#c8b88a", deco = new[] { "#ffd600", "#ffffff", "#ffab00" }, blob = "#ffd54f", blobN = 14, blobR = 8, bladeA = .3f },
        ["ash"] = new Theme { c1 = "#5a5653", c2 = "#55514e", bladeDark = "#38342f", bladeLight = "#7e7974", edge = "#2a2725", road = "#857b72", pebDark = "#5e5650", pebLight = "#aaa098", wall = "#5d5552", deco = new[] { "#ff6d00", "#bdbdbd", "#ff9100" }, blob = "#3a3633", blobN = 20, blobR = 12, crack = "#ff6d00" },
        ["rift"] = new Theme { c1 = "#2a1838", c2 = "#261533", bladeDark = "#140a1c", bladeLight = "#4a2c60", edge = "#0c0612", road = "#5a4668", pebDark = "#3a2a46", pebLight = "#8e74a0", wall = "#46344f", deco = new[] { "#ea80fc", "#18ffff", "#b388ff" }, blob = "#e040fb", blobN = 12, blobR = 9, crack = "#ea80fc" },
        ["star"] = new Theme { c1 = "#141c3a", c2 = "#121935", bladeDark = "#080c1c", bladeLight = "#2c3866", edge = "#05070f", road = "#4a5274", pebDark = "#2c3350", pebLight = "#8c94b8", wall = "#3a4260", deco = new[] { "#ffffff", "#fff59d", "#b3e5fc", "#ffffff" }, blob = "#3949ab", blobN = 10, blobR = 16 },
        ["void"] = new Theme { c1 = "#120808", c2 = "#0f0606", bladeDark = "#000000", bladeLight = "#3a1010", edge = "#000000", road = "#3e2a2a", pebDark = "#241616", pebLight = "#6e4848", wall = "#2e1a1a", deco = new[] { "#ff1744", "#d50000", "#ffffff" }, blob = "#000000", blobN = 16, blobR = 15, crack = "#ff1744" },
    };

    /// <summary>Фон карты по теме уровня: земля, дорога, стена замка под красной линией. 32 px на клетку.</summary>
    public static Sprite Background(string theme, Vector2[] pts, System.Func<float, Vector2> posAt, float total)
    {
        const int P = 32;
        var th = Themes.TryGetValue(theme, out var tt) ? tt : Themes["grass"];
        int w = Defs.COLS * P, h = Defs.ROWS * P;
        var p = new Painter(w, h);
        var st = Random.state;
        Random.InitState(theme.GetHashCode());
        for (int c = 0; c < Defs.COLS; c++)
            for (int r = 0; r < Defs.ROWS; r++)
                p.Rect(c * P, r * P, P, P, (c + r) % 2 == 1 ? C(th.c1) : C(th.c2));
        for (int i = 0; i < th.blobN; i++)
        {
            float x = Random.value * w, y = Random.value * h, rr = th.blobR * Random.Range(.6f, 1.3f);
            p.Circle(x, y, rr, C(th.blob, .35f));
            p.Circle(x + rr * .3f, y - rr * .2f, rr * .55f, C(th.blob, .3f));
        }
        if (th.crack != null)
            for (int i = 0; i < 26; i++)
            {
                float x = Random.value * w, y = Random.value * h;
                p.Line(x, y, x + Random.Range(-30f, 30f), y + Random.Range(-30f, 30f), 2.5f, C(th.crack, .55f));
            }
        for (int i = 0; i < 1100; i++)
        {
            float x = Random.value * w, y = Random.value * h;
            p.Line(x, y, x + Random.Range(-2f, 2f), y - 2 - Random.value * 3, 1f, Random.value < .5f ? C(th.bladeDark, th.bladeA) : C(th.bladeLight, th.bladeA));
        }
        for (int i = 0; i < 60; i++)
            p.Circle(Random.value * w, Random.value * h, theme == "desert" ? 2.2f : 1.4f, C(th.deco[i % th.deco.Length]));
        foreach (var (width, col) in new[] { (.92f * P, C(th.edge)), (.78f * P, C(th.road)) })
        {
            for (int i = 0; i < pts.Length - 1; i++)
                p.Line(pts[i].x * P, pts[i].y * P, pts[i + 1].x * P, pts[i + 1].y * P, width, col);
        }
        for (int i = 0; i < 1200; i++)
        {
            var q = posAt(Random.value * total);
            float x = (q.x + Random.Range(-.35f, .35f)) * P, y = (q.y + Random.Range(-.35f, .35f)) * P;
            p.Rect(x, y, 1.5f, 1.5f, Random.value < .5f ? C(th.pebDark, .45f) : C(th.pebLight, .45f));
        }
        Random.state = st;
        float ry = Defs.RED_Y * P, gate = pts[pts.Length - 1].x * P;
        float bw = 22f * P / 46f;
        for (float x = 0; x < w; x += bw)
        {
            if (Mathf.Abs(x + bw / 2 - gate) < P * .5f) continue;
            p.Rect(x + .7f, ry + 1.5f, bw - 1.4f, h - ry, C(th.wall));
            p.Rect(x + .7f, ry + 5, bw - 1.4f, .8f, C("#5c5c63"));
        }
        return p.ToSprite(Vector2.zero, P);
    }
}
