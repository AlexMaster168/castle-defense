using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

public class SpritePool
{
    readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
    readonly Transform root;
    public SpritePool(Transform root) { this.root = root; }

    public SpriteRenderer Get(Sprite s, int order, Color c)
    {
        SpriteRenderer sr;
        if (free.Count > 0) { sr = free.Pop(); sr.gameObject.SetActive(true); }
        else
        {
            var go = new GameObject("sp");
            go.transform.SetParent(root, false);
            sr = go.AddComponent<SpriteRenderer>();
        }
        sr.sprite = s; sr.sortingOrder = order; sr.color = c;
        sr.transform.localScale = Vector3.one;
        sr.transform.rotation = Quaternion.identity;
        return sr;
    }

    public void Put(SpriteRenderer sr)
    {
        if (sr == null) return;
        sr.gameObject.SetActive(false);
        free.Push(sr);
    }
}

public class LinePool
{
    readonly Stack<LineRenderer> free = new Stack<LineRenderer>();
    readonly Transform root;
    readonly Material mat;
    public LinePool(Transform root, Material mat) { this.root = root; this.mat = mat; }

    public LineRenderer Get(int order)
    {
        LineRenderer lr;
        if (free.Count > 0) { lr = free.Pop(); lr.gameObject.SetActive(true); }
        else
        {
            var go = new GameObject("line");
            go.transform.SetParent(root, false);
            lr = go.AddComponent<LineRenderer>();
            lr.sharedMaterial = mat;
            lr.useWorldSpace = true;
            lr.numCapVertices = 3;
            lr.numCornerVertices = 2;
            lr.shadowCastingMode = ShadowCastingMode.Off;
            lr.receiveShadows = false;
        }
        lr.sortingOrder = order;
        lr.loop = false;
        lr.positionCount = 0;
        lr.enabled = true;
        return lr;
    }

    public void Put(LineRenderer lr)
    {
        if (lr == null) return;
        lr.gameObject.SetActive(false);
        free.Push(lr);
    }
}

public partial class Game
{
    Camera cam, bgCam;
    Transform worldRoot, fxRoot;
    Material lineMat;
    SpritePool sp;
    LinePool lp;
    SpriteRenderer bgSr, freezeOverlay, flashOverlay, invalidCell, ghostBase, ghostIcon, targetIcon, redGlow, shieldGlow,
        portalGlow, portalCore, selFrame, heroTomb, heroFlag, dragMark, heroSel;
    readonly List<SpriteRenderer> dashes = new List<SpriteRenderer>();
    LineRenderer selRange, placeRange, targetShape, dragLine;
    Vector2 hover; bool hasHover;

    static Vector3 W(float x, float y, float z = 0) => new Vector3(x, ROWS - y, z);

    SpriteRenderer NewSR(Transform parent, Sprite s, int order, Color c, Vector2 local, Vector2 scale, string name = "sr")
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = local;
        go.transform.localScale = new Vector3(scale.x, scale.y, 1);
        var sr = go.AddComponent<SpriteRenderer>();
        sr.sprite = s; sr.sortingOrder = order; sr.color = c;
        return sr;
    }

    void SetupScene()
    {
        foreach (var c in FindObjectsByType<Camera>(FindObjectsSortMode.None)) c.gameObject.SetActive(false);

        bgCam = new GameObject("BgCam").AddComponent<Camera>();
        bgCam.clearFlags = CameraClearFlags.SolidColor;
        bgCam.backgroundColor = Defs.Hex("#15181f");
        bgCam.cullingMask = 0;
        bgCam.depth = -10;
        bgCam.orthographic = true;

        cam = new GameObject("MapCam").AddComponent<Camera>();
        cam.gameObject.AddComponent<AudioListener>();
        cam.orthographic = true;
        cam.orthographicSize = ROWS / 2f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.depth = 0;
        cam.transform.position = new Vector3(COLS / 2f, ROWS / 2f, -10);

        worldRoot = new GameObject("World").transform;
        fxRoot = new GameObject("FX").transform;
        // материал для линий: берём дефолтный спрайтовый (гарантированно есть в билде)
        var probe = new GameObject("probe").AddComponent<SpriteRenderer>();
        lineMat = probe.sharedMaterial != null ? probe.sharedMaterial : new Material(Shader.Find("Sprites/Default"));
        Destroy(probe.gameObject);
        sp = new SpritePool(fxRoot);
        lp = new LinePool(fxRoot, lineMat);

        bgSr = NewSR(worldRoot, null, -1000, Color.white, Vector2.zero, Vector2.one, "Background");

        // красная линия: свечение + бегущий пунктир
        redGlow = NewSR(worldRoot, Art.Get("px"), 5, new Color(1, .09f, .27f, .3f), W(COLS / 2f, Defs.RED_Y), new Vector2(COLS, .32f), "RedGlow");
        shieldGlow = NewSR(worldRoot, Art.Get("px"), 7, new Color(.4f, .7f, 1, 0), W(COLS / 2f, Defs.RED_Y), new Vector2(COLS, .5f), "Shield");
        for (int i = 0; i < 50; i++)
            dashes.Add(NewSR(worldRoot, Art.Get("px"), 6, Defs.Hex("#ff1744"), Vector2.zero, new Vector2(18f / 46f, 4f / 46f), "Dash"));

        portalGlow = NewSR(worldRoot, Art.Get("glow"), 4, Defs.Hex("#7c4dff", .9f), Vector2.zero, Vector2.one, "Portal");
        portalCore = NewSR(worldRoot, Art.Get("dot"), 4, new Color(.05f, 0, .1f, .95f), Vector2.zero, Vector2.one, "PortalCore");

        freezeOverlay = NewSR(worldRoot, Art.Get("px"), 2500, new Color(.63f, .86f, 1, 0), W(COLS / 2f, ROWS / 2f), new Vector2(COLS, ROWS), "Freeze");
        flashOverlay = NewSR(worldRoot, Art.Get("px"), 2550, new Color(1, 1, 1, 0), W(COLS / 2f, ROWS / 2f), new Vector2(COLS, ROWS), "Flash");
        invalidCell = NewSR(worldRoot, Art.Get("px"), 15, new Color(1, 0, 0, .35f), Vector2.zero, Vector2.one, "Invalid");
        ghostBase = NewSR(worldRoot, Art.Get("base"), 16, new Color(1, 1, 1, .55f), Vector2.zero, Vector2.one * .84f, "GhostBase");
        ghostIcon = NewSR(worldRoot, Art.Get("archer"), 17, new Color(1, 1, 1, .6f), Vector2.zero, Vector2.one * .6f, "GhostIcon");
        targetIcon = NewSR(worldRoot, Art.Get("meteor"), 2610, Color.white, Vector2.zero, Vector2.one * .6f, "TargetIcon");
        selFrame = NewSR(worldRoot, Art.Get("frame"), 26, GOLD, Vector2.zero, Vector2.one * .98f, "SelFrame");
        heroTomb = NewSR(worldRoot, Art.Get("tomb"), 90, Color.white, Vector2.zero, Vector2.one * .6f, "Tomb");
        heroFlag = NewSR(worldRoot, Art.Get("flag"), 89, new Color(1, 1, 1, .85f), Vector2.zero, Vector2.one * .5f, "HeroFlag");
        dragMark = NewSR(worldRoot, Art.Get("ring"), 2620, GOLD, Vector2.zero, Vector2.one * .9f, "DragMark");
        heroSel = NewSR(worldRoot, Art.Get("ring"), 95, GOLD, Vector2.zero, Vector2.one * 1.1f, "HeroSel");

        selRange = lp.Get(12);
        placeRange = lp.Get(12);
        targetShape = lp.Get(2600);
        dragLine = lp.Get(2615);
    }

    // ---------- создание визуала ----------
    void MakeTowerGO(Tower t)
    {
        var go = new GameObject("Tower_" + t.T.id);
        go.transform.SetParent(worldRoot, false);
        go.transform.position = W(t.x, t.y);
        t.go = go;
        var tr = go.transform;
        NewSR(tr, Art.Get("dot"), 19, new Color(0, 0, 0, .3f), new Vector2(.07f, -.4f), new Vector2(.95f, .26f));
        t.baseSr = NewSR(tr, Art.Get("base"), 20, Color.white, Vector2.zero, Vector2.one * .84f);
        t.frame = NewSR(tr, Art.Get("frame"), 21, t.T.col, Vector2.zero, Vector2.one * .84f);
        var c = t.T.col; c.a = .33f;
        NewSR(tr, Art.Get("dot"), 21, c, new Vector2(0, .04f), Vector2.one * .58f);
        t.icon = NewSR(tr, Art.Get(t.T.id), 22, Color.white, new Vector2(0, .06f), Vector2.one * .56f);
        t.badge = NewSR(tr, Art.Get("crown"), 25, Color.white, new Vector2(.3f, .32f), Vector2.one * .34f);
        t.hpBg = NewSR(tr, Art.Get("px"), 26, new Color(0, 0, 0, .65f), Vector2.zero, Vector2.one);
        t.hpFill = NewSR(tr, Art.Get("px"), 27, GOOD, Vector2.zero, Vector2.one);
        RefreshTowerVisual(t);
    }

    void RefreshTowerVisual(Tower t)
    {
        foreach (var p in t.pips) Destroy(p.gameObject);
        t.pips.Clear();
        for (int i = 0; i < t.lvl; i++)
        {
            float x = -(t.lvl - 1) * .098f + i * .196f;
            t.pips.Add(NewSR(t.go.transform, Art.Get("dot"), 23, Defs.Hex("#7a5c00"), new Vector2(x, -.31f), Vector2.one * .16f));
            t.pips.Add(NewSR(t.go.transform, Art.Get("dot"), 24, GOLD, new Vector2(x, -.31f), Vector2.one * .12f));
        }
        t.icon.transform.localScale = Vector3.one * (.56f + .05f * (t.lvl - 1) + (t.spec > 0 ? .05f : 0));
        t.frame.color = t.lvl >= Defs.MAXLVL ? GOLD : t.T.col;
        t.badge.enabled = t.spec > 0;
        t.badge.color = t.spec == 2 ? Defs.Hex("#ff8a80") : Color.white;
    }

    void MakeEnemyGO(Enemy e)
    {
        var go = new GameObject("Enemy_" + e.T.id);
        go.transform.SetParent(worldRoot, false);
        go.transform.position = W(e.x, e.y);
        e.go = go;
        e.sg = go.AddComponent<SortingGroup>();
        e.sz = .62f * e.T.size;
        float sz = e.sz;
        var tr = go.transform;
        NewSR(tr, Art.Get("dot"), 0, new Color(0, 0, 0, e.T.fly ? .15f : .28f), new Vector2(0, -.45f * sz - (e.T.fly ? .25f : 0)), new Vector2(.9f * sz, .32f * sz));
        if (e.T.boss) NewSR(tr, Art.Get("glow"), 1, e.T.id == "lich" ? new Color(.6f, .3f, 1, .5f) : e.T.id == "bonedrake" ? new Color(.4f, 1, .9f, .45f) : new Color(1, .3f, .1f, .45f), Vector2.zero, Vector2.one * 1.7f * sz);
        e.body = NewSR(tr, Art.Get(e.T.id), 2, Color.white, Vector2.zero, Vector2.one * sz * 1.2f);
        e.flashSr = NewSR(tr, Art.Get("dot"), 3, new Color(1, 1, 1, 0), Vector2.zero, Vector2.one * .9f * sz);
        e.slowRing = NewSR(tr, Art.Get("ring"), 4, Defs.Hex("#81d4fa", .9f), Vector2.zero, Vector2.one * 1.15f * sz);
        e.stunStar = NewSR(tr, Art.Get("star"), 5, Color.white, Vector2.zero, Vector2.one * .3f);
        e.hpBg = NewSR(tr, Art.Get("px"), 6, new Color(0, 0, 0, .6f), Vector2.zero, Vector2.one);
        e.hpFill = NewSR(tr, Art.Get("px"), 7, Color.green, Vector2.zero, Vector2.one);
    }

    void MakeUnitGO(Unit u)
    {
        var go = new GameObject(u.isHero ? "Hero" : "Soldier");
        go.transform.SetParent(worldRoot, false);
        go.transform.position = W(u.x, u.y);
        u.go = go;
        u.sg = go.AddComponent<SortingGroup>();
        var tr = go.transform;
        float s = u.isHero ? .8f : .55f;
        NewSR(tr, Art.Get("dot"), 0, new Color(0, 0, 0, .28f), new Vector2(0, -.4f * s), new Vector2(.7f * s, .25f * s));
        if (u.isHero) { var gc = u.H.col; gc.a = .55f; NewSR(tr, Art.Get("glow"), 1, gc, Vector2.zero, Vector2.one * 1.5f); }
        u.body = NewSR(tr, Art.Get(u.isHero ? u.H.sprite : "soldier"), 2, Color.white, Vector2.zero, Vector2.one * s * (u.isHero && u.H.fly ? 1.15f : 1));
        u.hit = NewSR(tr, Art.Get("dot"), 3, new Color(1, 0, 0, 0), Vector2.zero, Vector2.one * s * .8f);
        u.hpBg = NewSR(tr, Art.Get("px"), 4, new Color(0, 0, 0, .6f), Vector2.zero, Vector2.one);
        u.hpFill = NewSR(tr, Art.Get("px"), 5, Defs.Hex("#42a5f5"), Vector2.zero, Vector2.one);
    }

    // ---------- линии ----------
    static void LineColor(LineRenderer lr, Color c) { lr.startColor = c; lr.endColor = c; }

    static void SetCircle(LineRenderer lr, float x, float y, float r, float width, Color c)
    {
        const int n = 48;
        lr.loop = true;
        lr.positionCount = n;
        lr.widthMultiplier = width;
        LineColor(lr, c);
        for (int i = 0; i < n; i++)
        {
            float a = i * Mathf.PI * 2 / n;
            lr.SetPosition(i, W(x + Mathf.Cos(a) * r, y + Mathf.Sin(a) * r));
        }
    }

    static void Bar(SpriteRenderer bg, SpriteRenderer fill, float cy, float w, float h, float k, Color col)
    {
        k = Mathf.Clamp01(k);
        bg.transform.localPosition = new Vector3(0, cy, 0);
        bg.transform.localScale = new Vector3(w + .04f, h + .04f, 1);
        fill.transform.localPosition = new Vector3(-w / 2 + w * k / 2, cy, 0);
        fill.transform.localScale = new Vector3(w * k, h, 1);
        fill.color = col;
    }

    static Color HpCol(float k) => k > .5f ? Defs.Hex("#66bb6a") : k > .25f ? Defs.Hex("#ffca28") : Defs.Hex("#ef5350");

    // ================== ОТРИСОВКА КАДРА ==================
    void Render()
    {
        if (mapPx.width > 10)
            cam.rect = new Rect(mapPx.x / Screen.width, 1 - mapPx.yMax / Screen.height, mapPx.width / Screen.width, mapPx.height / Screen.height);
        Vector3 cp = new Vector3(COLS / 2f, ROWS / 2f, -10);
        float sh = shake > 0 && !paused ? Mathf.Min(shake, 1f) * .22f : 0;
        if (sh > 0) cp += new Vector3(Random.Range(-1f, 1f), Random.Range(-1f, 1f), 0) * sh;
        cam.orthographicSize = ROWS / 2f - sh; // слегка зумим, чтобы тряска не показывала край карты
        cam.transform.position = cp;

        // красная линия и щит
        float period = 28f / 46f, off = (time * 30f / 46f) % period;
        for (int i = 0; i < dashes.Count; i++)
            dashes[i].transform.position = W(-period + off + i * period + 9f / 46f, Defs.RED_Y);
        redGlow.color = new Color(1, .09f, .27f, .22f + .1f * Mathf.Sin(time * 5));
        shieldGlow.color = new Color(.4f, .75f, 1, shieldT > 0 ? .35f + .15f * Mathf.Sin(time * 8) : 0);

        float pr = .55f + Mathf.Sin(time * 3) * .065f;
        portalGlow.transform.localScale = new Vector3(pr * 3f, pr * 2.1f, 1);
        portalCore.transform.localScale = new Vector3(pr * 1.5f, pr * .8f, 1);

        // выбор башни
        if (sel != null && !towers.Contains(sel)) sel = null;
        selFrame.enabled = sel != null;
        selRange.enabled = sel != null && !sel.T.mine;
        if (sel != null)
        {
            selFrame.transform.position = W(sel.x, sel.y);
            if (!sel.T.mine)
            {
                var st = Stat(sel);
                if (sel.T.barracks) SetCircle(selRange, sel.rx, sel.ry, st.range, .035f, new Color(.6f, .85f, 1, .6f));
                else SetCircle(selRange, sel.x, sel.y, st.range, .035f, new Color(1, 1, 1, .55f));
            }
        }

        // превью постройки
        bool showPlace = place != null && hasHover && ability == null && !over && overlay == Overlay.None;
        placeRange.enabled = ghostBase.enabled = ghostIcon.enabled = invalidCell.enabled = false;
        if (showPlace)
        {
            int c = Mathf.FloorToInt(hover.x), r = Mathf.FloorToInt(hover.y);
            bool ok = CanBuild(c, r) && gold >= place.cost;
            float hx = c + .5f, hy = r + .5f;
            if (!place.mine)
            {
                placeRange.enabled = true;
                SetCircle(placeRange, hx, hy, place.range, .035f, ok ? new Color(1, 1, 1, .55f) : new Color(1, .3f, .3f, .75f));
            }
            if (ok)
            {
                ghostBase.enabled = ghostIcon.enabled = true;
                ghostBase.transform.position = W(hx, hy);
                ghostIcon.transform.position = W(hx, hy - .06f);
                ghostIcon.sprite = Art.Get(place.id);
            }
            else
            {
                invalidCell.enabled = true;
                invalidCell.transform.position = W(hx, hy);
            }
        }

        // башни: HP и вспышка удара
        foreach (var t in towers)
        {
            bool dmg = t.hpK < .999f;
            t.hpBg.enabled = t.hpFill.enabled = dmg;
            if (dmg) Bar(t.hpBg, t.hpFill, .5f, .7f, .07f, t.hpK, HpCol(t.hpK));
            t.baseSr.color = t.hitT > 0 ? new Color(1, .55f, .55f) : Color.white;
        }

        // враги
        foreach (var e in enemies) RenderEnemy(e);
        foreach (var e in pending) e.go.transform.position = W(e.x, e.y);

        // бойцы и герой
        foreach (var t in towers) foreach (var u in t.units) RenderUnit(u);
        if (hero != null) RenderUnit(hero);
        bool heroDead = hero != null && hero.dead;
        heroTomb.enabled = heroDead;
        if (heroDead) heroTomb.transform.position = W(tombX, tombY);
        heroFlag.enabled = hero != null && !hero.dead && (hero.moving || selHero);
        if (heroFlag.enabled) heroFlag.transform.position = W(hero.hx + .1f, hero.hy - .2f);
        heroSel.enabled = hero != null && !hero.dead && (selHero || dragging);
        if (heroSel.enabled) { heroSel.transform.position = W(hero.x, hero.y); heroSel.color = new Color(1, .84f, .3f, .6f + .3f * Mathf.Sin(time * 6)); }

        // перетаскивание героя
        bool showDrag = dragging && dragMoved && hasHover && hero != null && !hero.dead;
        dragLine.enabled = dragMark.enabled = showDrag;
        if (showDrag)
        {
            dragLine.loop = false;
            dragLine.positionCount = 2;
            dragLine.widthMultiplier = .06f;
            LineColor(dragLine, new Color(1, .84f, .3f, .85f));
            dragLine.SetPosition(0, W(hero.x, hero.y));
            dragLine.SetPosition(1, W(hover.x, hover.y));
            dragMark.transform.position = W(hover.x, hover.y);
        }

        // снаряды
        foreach (var p in projs)
        {
            p.sr.transform.position = W(p.x, p.y);
            float s = p.kind == "arrow" ? .42f : p.kind == "orb" ? .34f : p.kind == "ice" ? .3f : .26f;
            p.sr.transform.localScale = Vector3.one * s;
            p.sr.transform.rotation = p.kind == "arrow" ? Quaternion.Euler(0, 0, -p.ang * Mathf.Rad2Deg) : Quaternion.identity;
            p.sr.color = p.kind == "orb" && p.curse > 0 ? new Color(.6f, 1, .4f) : Color.white;
        }

        foreach (var p in parts)
        {
            p.sr.transform.position = W(p.x, p.y);
            p.sr.transform.localScale = Vector3.one * p.sz;
            var c = p.col; c.a = Mathf.Clamp01(p.life / p.max);
            p.sr.color = c;
        }

        foreach (var r in rings)
        {
            float k = 1 - r.life / r.max;
            var c = r.col; c.a = Mathf.Clamp01(r.life / r.max);
            SetCircle(r.lr, r.x, r.y, r.r * (.4f + .6f * k), .065f, c);
        }

        foreach (var s in swings)
        {
            float k = 1 - s.life / s.max;
            const int n = 12;
            s.lr.loop = false;
            s.lr.positionCount = n;
            s.lr.widthMultiplier = .08f;
            var c = s.col; c.a = Mathf.Clamp01(s.life / s.max);
            LineColor(s.lr, c);
            float rr = s.r * (.6f + .4f * k);
            for (int i = 0; i < n; i++)
            {
                float a = s.ang - 1.1f + k * .6f + 1.7f * i / (n - 1);
                s.lr.SetPosition(i, W(s.x + Mathf.Cos(a) * rr, s.y + Mathf.Sin(a) * rr));
            }
        }

        foreach (var b in bolts) DrawBolt(b);

        foreach (var r in rubble) { var c = Color.white; c.a = Mathf.Clamp01(r.life / 2); r.sr.color = c; }

        foreach (var b in bombs)
        {
            float k = b.t / b.T;
            b.shadow.transform.position = W(b.x, b.y);
            b.shadow.transform.localScale = Vector3.one * (4 + (1 - k) * 6) * 2 / 46f;
            b.sr.transform.position = W(b.x, b.y - k * .65f);
            b.sr.transform.localScale = Vector3.one * (3 + k * 5) * 3 / 46f;
        }

        foreach (var p in planes)
        {
            p.shadow.transform.position = W(p.x - .22f, p.y + .65f);
            p.shadow.transform.localScale = new Vector3(1.3f, .43f, 1);
            p.sr.transform.position = W(p.x, p.y - .22f);
            p.sr.transform.localScale = Vector3.one * 1.15f;
        }

        foreach (var m in meteors)
        {
            float k = 1 - m.t / m.T;
            SetCircle(m.target, m.x, m.y, m.r, .045f, new Color(1, .24f, 0, .4f + .4f * Mathf.Sin(time * 20)));
            m.shadow.transform.position = W(m.x, m.y);
            m.shadow.transform.localScale = Vector3.one * m.r * k;
            m.shadow.color = new Color(0, 0, 0, .15f + .35f * k);
            m.rock.transform.position = W(m.x + 7 * (1 - k), m.y - 10 * (1 - k));
            m.rock.transform.localScale = Vector3.one * (40 + k * 20) / 46f * 1.6f;
        }

        var fc = freezeOverlay.color;
        fc.a = Mathf.Max(freezeT > 0 ? .14f * Mathf.Min(1, freezeT) : 0, timeStopFx > 0 ? .2f * timeStopFx : 0);
        fc.r = timeStopFx > 0 && freezeT <= 0 ? .7f : .63f; fc.g = timeStopFx > 0 && freezeT <= 0 ? .55f : .86f;
        freezeOverlay.color = fc;
        flashOverlay.color = new Color(1, .95f, .8f, Mathf.Clamp01(nukeFlash) * .85f);

        // прицел спецсредства
        bool showTarget = ability != null && hasHover && !over && overlay == Overlay.None;
        targetShape.enabled = targetIcon.enabled = showTarget;
        if (showTarget)
        {
            float mx = hover.x, my = hover.y;
            var tc = new Color(1, .92f, .23f, .9f);
            if (ability.id == "air")
            {
                targetShape.loop = true;
                targetShape.positionCount = 4;
                targetShape.widthMultiplier = .045f;
                LineColor(targetShape, tc);
                targetShape.SetPosition(0, W(mx - 5.1f, my - 1.1f));
                targetShape.SetPosition(1, W(mx + 5.1f, my - 1.1f));
                targetShape.SetPosition(2, W(mx + 5.1f, my + 1.1f));
                targetShape.SetPosition(3, W(mx - 5.1f, my + 1.1f));
            }
            else SetCircle(targetShape, mx, my, ability.id == "meteor" ? 1.9f : 2.5f, .045f, tc);
            targetIcon.sprite = Art.Get(ability.icon);
            targetIcon.transform.position = W(mx, my);
        }
    }

    void RenderEnemy(Enemy e)
    {
        e.go.transform.position = W(e.x, e.y);
        e.sg.sortingOrder = 100 + Mathf.RoundToInt(e.y * 20) + (e.T.fly ? 400 : 0);
        float bob = Mathf.Sin(time * (e.T.fly ? 14 : 10) + e.id) * (e.T.fly ? .08f : .043f) + (e.T.fly ? .2f : 0);
        e.body.transform.localPosition = new Vector3(0, bob, 0);
        float alpha = e.T.ghost ? .65f + Mathf.Sin(time * 4 + e.id) * .15f : 1;
        e.body.color = e.curseT > 0 ? new Color(.75f, 1, .6f, alpha) : new Color(1, 1, 1, alpha);
        e.flashSr.transform.localPosition = new Vector3(0, bob, 0);
        e.flashSr.color = new Color(1, 1, 1, e.flash > 0 ? .45f : 0);
        e.slowRing.enabled = e.slowT > 0 || freezeT > 0;
        e.slowRing.transform.localPosition = new Vector3(0, bob, 0);
        e.stunStar.enabled = e.stun > 0;
        if (e.stun > 0)
        {
            e.stunStar.transform.localPosition = new Vector3(Mathf.Cos(time * 8) * .17f, .55f * e.sz + bob, 0);
            e.stunStar.transform.localRotation = Quaternion.Euler(0, 0, time * 300);
        }
        bool showHp = e.hp < e.max || e.T.boss;
        e.hpBg.enabled = e.hpFill.enabled = showHp;
        if (showHp)
        {
            float k = e.hp / e.max;
            Bar(e.hpBg, e.hpFill, .72f * e.sz + bob, Mathf.Max(26f / 46f, e.sz * 1.1f), 4f / 46f, k, HpCol(k));
        }
    }

    void RenderUnit(Unit u)
    {
        if (u.dead) return;
        u.go.transform.position = W(u.x, u.y);
        bool flyer = u.isHero && u.H.fly;
        u.sg.sortingOrder = 100 + Mathf.RoundToInt(u.y * 20) + 1 + (flyer ? 400 : 0);
        float s = u.isHero ? .8f : .55f;
        bool walking = u.moving || (u.target != null && Dist(u.x, u.y, u.target.x, u.target.y) > .45f);
        float bob = flyer ? .28f + Mathf.Sin(time * 7 + u.slot) * .07f
            : walking ? Mathf.Abs(Mathf.Sin(time * 12 + u.slot)) * .06f : Mathf.Sin(time * 4 + u.slot) * .015f;
        u.body.transform.localPosition = new Vector3(0, bob, 0);
        u.hit.color = new Color(1, 0, 0, u.hitT > 0 ? .4f : 0);
        bool showHp = u.hp < u.max || u.isHero;
        u.hpBg.enabled = u.hpFill.enabled = showHp;
        if (showHp) Bar(u.hpBg, u.hpFill, s * .62f + (flyer ? .28f : 0), u.isHero ? .7f : .45f, u.isHero ? .08f : .06f, u.hp / u.max, u.isHero ? GOLD : Defs.Hex("#42a5f5"));
    }

    void DrawBolt(Bolt b)
    {
        float a = Mathf.Clamp01(b.life / b.max * 1.5f);
        var pts = new List<Vector3>();
        for (int i = 0; i < b.pts.Count - 1; i++)
        {
            Vector2 p = b.pts[i], q = b.pts[i + 1];
            Vector2 n = new Vector2(-(q.y - p.y), q.x - p.x).normalized;
            if (i == 0) pts.Add(W(p.x, p.y));
            for (int k = 1; k <= 6; k++)
            {
                float t = k / 6f, j = k == 6 ? 0 : Random.Range(-.17f, .17f);
                var v = Vector2.Lerp(p, q, t) + n * j;
                pts.Add(W(v.x, v.y));
            }
        }
        var arr = pts.ToArray();
        foreach (var (lr, w, col) in new[] { (b.a, b.w * 2.2f / 46f, b.col), (b.b, b.w * .7f / 46f, Color.white) })
        {
            lr.loop = false;
            lr.positionCount = arr.Length;
            lr.SetPositions(arr);
            lr.widthMultiplier = w;
            var c = col; c.a = a * (lr == b.a ? .75f : 1);
            LineColor(lr, c);
        }
    }
}
