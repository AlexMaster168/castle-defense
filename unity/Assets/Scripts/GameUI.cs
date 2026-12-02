using System.Collections.Generic;
using System.Linq;
using UnityEngine;

/// <summary>Интерфейс на IMGUI. Всё рисуется в «виртуальных» единицах (эталон 1320x800) и вручную масштабируется.</summary>
public partial class Game
{
    float s = 1;                // масштаб UI
    Rect vMap, vPanel, vHud;    // виртуальные прямоугольники
    Rect mapPx;                 // прямоугольник карты в пикселях (y вниз)
    bool resetConfirm;
    int menuPage = -1;
    readonly Dictionary<string, GUIStyle> styles = new Dictionary<string, GUIStyle>();

    static readonly Color PANEL = Defs.Hex("#232733"), BTN = Defs.Hex("#323846"), MUTED = Defs.Hex("#8a8fa3"), TXT = Defs.Hex("#e8e8ee"),
        SOFT = Defs.Hex("#bbbbcc"), CRYST = Defs.Hex("#4dd0e1"), GREEN = Defs.Hex("#2e7d32"), GREY = Defs.Hex("#3a4152");

    // ---------- примитивы ----------
    Rect R(Rect v) => new Rect(v.x * s, v.y * s, v.width * s, v.height * s);

    GUIStyle St(int size, TextAnchor anchor, bool bold, bool wrap)
    {
        int px = Mathf.Max(6, Mathf.RoundToInt(size * s));
        string key = px + "|" + anchor + "|" + bold + "|" + wrap;
        if (!styles.TryGetValue(key, out var st))
        {
            st = new GUIStyle(GUI.skin.label) { fontSize = px, alignment = anchor, wordWrap = wrap, richText = true, clipping = TextClipping.Overflow };
            st.fontStyle = bold ? FontStyle.Bold : FontStyle.Normal;
            st.padding = new RectOffset(0, 0, 0, 0);
            st.margin = new RectOffset(0, 0, 0, 0);
            styles[key] = st;
        }
        return st;
    }

    void Txt(Rect v, string t, int size, Color col, TextAnchor a = TextAnchor.MiddleLeft, bool bold = false, bool wrap = false, bool outline = false)
    {
        var st = St(size, a, bold, wrap);
        var r = R(v);
        if (outline)
        {
            st.normal.textColor = new Color(0, 0, 0, col.a * .85f);
            float o = Mathf.Max(1, 1.5f * s);
            GUI.Label(new Rect(r.x - o, r.y, r.width, r.height), t, st);
            GUI.Label(new Rect(r.x + o, r.y, r.width, r.height), t, st);
            GUI.Label(new Rect(r.x, r.y - o, r.width, r.height), t, st);
            GUI.Label(new Rect(r.x, r.y + o, r.width, r.height), t, st);
        }
        st.normal.textColor = col;
        GUI.Label(r, t, st);
    }

    float TxtH(string t, int size, float width, bool bold = false) => St(size, TextAnchor.UpperLeft, bold, true).CalcHeight(new GUIContent(t), width * s) / s;
    float TxtW(string t, int size, bool bold = false) => St(size, TextAnchor.MiddleLeft, bold, false).CalcSize(new GUIContent(t)).x / s;

    void Box(Rect v, Color c, float radius = 8)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(R(v), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c * GUI.color, 0, radius * s);
    }

    void Frame(Rect v, Color c, float width, float radius = 8)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(R(v), Texture2D.whiteTexture, ScaleMode.StretchToFill, true, 0, c * GUI.color, width * s, radius * s);
    }

    void Icon(Rect v, string id, float alpha = 1)
    {
        if (Event.current.type != EventType.Repaint) return;
        var old = GUI.color;
        GUI.color = new Color(1, 1, 1, alpha * old.a);
        GUI.DrawTexture(R(v), Art.Tex(id), ScaleMode.ScaleToFit, true);
        GUI.color = old;
    }

    void Tex(Rect v, Texture t, float radius = 6)
    {
        if (Event.current.type != EventType.Repaint) return;
        GUI.DrawTexture(R(v), t, ScaleMode.ScaleAndCrop, false, 0, GUI.color, 0, radius * s);
    }

    bool Hover(Rect v) => R(v).Contains(Event.current.mousePosition);

    bool Btn(Rect v, Color bg, bool enabled = true, float radius = 7)
    {
        bool hov = enabled && GUI.enabled && Hover(v);
        Box(v, hov ? Color.Lerp(bg, Color.white, .12f) : bg, radius);
        bool click = GUI.Button(R(v), GUIContent.none, GUIStyle.none) && enabled;
        if (click) Sfx.Play("click", .6f);
        return click;
    }

    bool TextBtn(Rect v, string label, Color bg, bool enabled = true, int size = 14)
    {
        var old = GUI.color;
        if (!enabled) GUI.color = new Color(1, 1, 1, .45f * old.a);
        bool r = Btn(v, bg, enabled);
        Txt(v, label, size, Color.white, TextAnchor.MiddleCenter, true);
        GUI.color = old;
        return r;
    }

    void Stars(float x, float y, float size, int n)
    {
        for (int i = 0; i < 3; i++) Icon(new Rect(x + i * (size + 2), y, size, size), "star", i < n ? 1 : .2f);
    }

    Vector2 ToV(float x, float y) => new Vector2(vMap.x + x / COLS * vMap.width, vMap.y + y / ROWS * vMap.height);
    Vector2 ToLogic(Vector2 px) => new Vector2((px.x - mapPx.x) / mapPx.width * COLS, (px.y - mapPx.y) / mapPx.height * ROWS);

    // ================== OnGUI ==================
    void OnGUI()
    {
        var ev = Event.current;
        s = Mathf.Max(.5f, Mathf.Min(Screen.width / 1320f, Screen.height / 800f));
        float vw = Screen.width / s, vh = Screen.height / s;
        const float panelW = 290;
        vPanel = new Rect(vw - panelW - 8, 8, panelW, vh - 16);
        vHud = new Rect(8, 8, vw - panelW - 24, 46);
        var area = new Rect(8, 62, vw - panelW - 24, vh - 62 - 86);
        float mw = area.width, mh = area.height;
        if (mw / mh > (float)COLS / ROWS) mw = mh * COLS / ROWS; else mh = mw * ROWS / COLS;
        vMap = new Rect(area.x + (area.width - mw) / 2, area.y, mw, mh);
        mapPx = R(vMap);

        // мышь на карте: наведение, клики, перетаскивание героя
        Vector2 mp = ev.mousePosition;
        bool inMap = mapPx.Contains(mp) && overlay == Overlay.None;
        var lm = ToLogic(mp);
        if (!forceHover)
        {
            hasHover = inMap || dragging;
            if (hasHover) hover = new Vector2(Mathf.Clamp(lm.x, 0, COLS), Mathf.Clamp(lm.y, 0, ROWS));
        }
        if (ev.type == EventType.MouseDown && inMap)
        {
            if (ev.button == 0)
            {
                if (ability != null || !TryGrabHero(lm.x, lm.y)) ClickMap(lm.x, lm.y);
            }
            else if (ev.button == 1) Cancel();
            ev.Use();
        }
        if (ev.type == EventType.MouseDrag && dragging) { DragHero(lm.x, lm.y); ev.Use(); }
        if (ev.type == EventType.MouseUp && dragging) { ReleaseHero(lm.x, lm.y); ev.Use(); }
        if (ev.type == EventType.KeyDown && ev.keyCode != KeyCode.None)
        {
            if (HandleKey(ev.keyCode)) ev.Use();
        }

        GUI.enabled = overlay == Overlay.None;
        DrawMapTexts();
        DrawHud();
        DrawPanel();
        DrawItemBar();
        GUI.enabled = true;
        DrawOverlay(vw, vh);
    }

    // ---------- тексты поверх карты ----------
    void DrawMapTexts()
    {
        float ms = vMap.width / 1040f;
        foreach (var t in texts)
        {
            var p = ToV(t.x, t.y);
            var c = t.col; c.a = Mathf.Clamp01(t.life * 2);
            Txt(new Rect(p.x - 120, p.y - 14, 240, 28), t.txt, Mathf.RoundToInt(t.size * ms * 1.1f), c, TextAnchor.MiddleCenter, true, false, true);
        }
        var ry = ToV(0, Defs.RED_Y).y;
        string wall = "Стена: " + lives + " / " + maxLives + (shieldT > 0 ? "   ЩИТ " + Mathf.CeilToInt(shieldT) + "с" : "");
        Txt(new Rect(vMap.x + 8, ry - 24, 400, 18), wall, 13, shieldT > 0 ? Defs.Hex("#90caf9") : Color.white, TextAnchor.MiddleLeft, true, false, true);
        Txt(new Rect(vMap.xMax - 408, ry - 24, 400, 18), "КРАСНАЯ ЛИНИЯ - не пускать!", 13, Defs.Hex("#ff8a80"), TextAnchor.MiddleRight, true, false, true);

        // герой: уровень и таймер воскрешения
        if (hero != null)
        {
            if (!hero.dead)
            {
                var hp = ToV(hero.x, hero.y - (hero.H.fly ? .3f : 0));
                Txt(new Rect(hp.x - 40, hp.y - vMap.height / ROWS * .95f, 80, 16), "Ур." + hero.level, 11, GOLD, TextAnchor.MiddleCenter, true, false, true);
            }
            else
            {
                var tp = ToV(tombX, tombY);
                Txt(new Rect(tp.x - 60, tp.y - vMap.height / ROWS * .8f, 120, 18), "Герой: " + Mathf.CeilToInt(hero.respawnT) + "с", 12, BAD, TextAnchor.MiddleCenter, true, false, true);
            }
        }

        var boss = enemies.FirstOrDefault(e => e.T.boss && !e.dead);
        if (boss != null)
        {
            float bw = 380, cx = vMap.center.x;
            Txt(new Rect(cx - 200, vMap.y + 4, 400, 18), boss.T.name.ToUpper() + " - " + Mathf.CeilToInt(boss.hp) + " / " + Mathf.CeilToInt(boss.max), 13, Defs.Hex("#ffab91"), TextAnchor.MiddleCenter, true, false, true);
            Box(new Rect(cx - bw / 2 - 1, vMap.y + 24, bw + 2, 11), new Color(0, 0, 0, .6f), 3);
            Box(new Rect(cx - bw / 2, vMap.y + 25, bw * Mathf.Clamp01(boss.hp / boss.max), 9), boss.T.id == "lich" ? Defs.Hex("#b388ff") : Defs.Hex("#ff5722"), 3);
        }
        if (bannerLife > 0)
        {
            var c = bannerCol; c.a = Mathf.Clamp01(bannerLife * 1.5f);
            Txt(new Rect(vMap.x, vMap.center.y - 80, vMap.width, 60), bannerTxt, 34, c, TextAnchor.MiddleCenter, true, false, true);
            if (bannerSub != null)
            {
                var c2 = Color.white; c2.a = c.a;
                Txt(new Rect(vMap.x, vMap.center.y - 26, vMap.width, 24), bannerSub, 16, c2, TextAnchor.MiddleCenter, true, false, true);
            }
        }
        if (paused && started && !over)
        {
            Box(vMap, new Color(0, 0, 0, .45f), 0);
            Txt(vMap, "ПАУЗА", 40, Color.white, TextAnchor.MiddleCenter, true);
        }
    }

    // ---------- верхняя панель ----------
    void DrawHud()
    {
        Box(vHud, PANEL);
        float x = vHud.x + 12, cy = vHud.y + vHud.height / 2;
        void Item(string icon, string text, Color col)
        {
            Icon(new Rect(x, cy - 11, 22, 22), icon);
            x += 26;
            Txt(new Rect(x, cy - 12, 200, 24), text, 17, col, TextAnchor.MiddleLeft, true);
            x += TxtW(text, 17, true) + 16;
        }
        Item("heart", lives.ToString(), Defs.Hex("#ff6b6b"));
        Item("coin", gold.ToString(), GOLD);
        Item("wave", "Волна " + wave + (endless ? " (беск.)" : " / " + maxWaves), TXT);
        Item("skull", kills.ToString(), TXT);

        // кнопки справа
        float bx = vHud.xMax - 8;
        bx -= 64;
        if (TextBtn(new Rect(bx, cy - 16, 64, 32), "Меню", GREY, true, 13)) { Cancel(); overlay = Overlay.Menu; }
        bx -= 42;
        var mr = new Rect(bx, cy - 16, 38, 32);
        if (Btn(mr, GREY)) Sfx.I?.ToggleSound();
        Icon(new Rect(mr.x + 8, mr.y + 5, 22, 22), "speaker", Sfx.I != null && Sfx.I.soundOn ? 1 : .25f);
        bx -= 42;
        mr = new Rect(bx, cy - 16, 38, 32);
        if (Btn(mr, GREY)) Sfx.I?.ToggleMusic();
        Icon(new Rect(mr.x + 8, mr.y + 5, 22, 22), "note", Sfx.I != null && Sfx.I.musicOn ? 1 : .25f);
        bx -= 42;
        if (TextBtn(new Rect(bx, cy - 16, 38, 32), paused ? "►" : "II", GREY)) paused = !paused;
        bx -= 46;
        if (TextBtn(new Rect(bx, cy - 16, 42, 32), "x" + speed, GREY)) speed = speed >= 3 ? 1 : speed + 1;
        bx -= 176;
        string sl = inWave ? "Идёт волна..." : autoT > 0 ? "Старт через " + Mathf.CeilToInt(autoT) + "..." : "► Волна " + (wave + 1) + " (Пробел)";
        if (TextBtn(new Rect(bx, cy - 16, 172, 32), sl, GREEN, !inWave && !over && started, 13)) StartWave();

        // превью следующей волны
        float nx = x + 2, maxX = bx - 8;
        if (inWave)
            Txt(new Rect(nx, cy - 10, maxX - nx, 20), "Осталось: " + (queue.Count + enemies.Count + pending.Count), 13, MUTED);
        else
        {
            Txt(new Rect(nx, cy - 10, 60, 20), "Далее:", 13, MUTED);
            nx += 46;
            foreach (var g in nextWave.GroupBy(t => t))
            {
                string cnt = "×" + g.Count();
                float w = 20 + TxtW(cnt, 12) + 6;
                if (nx + w > maxX) break;
                Icon(new Rect(nx, cy - 10, 20, 20), g.Key);
                Txt(new Rect(nx + 20, cy - 10, 60, 20), cnt, 12, TXT);
                nx += w;
            }
        }
    }

    // ---------- полоса супертоваров под картой ----------
    void DrawItemBar()
    {
        var bar = new Rect(vMap.x, vMap.yMax + 8, vMap.width, 52);
        Box(bar, PANEL);
        Icon(new Rect(bar.x + 10, bar.y + 13, 26, 26), "crystal");
        Txt(new Rect(bar.x + 40, bar.y, 120, 52), Meta.Crystals.ToString(), 17, CRYST, TextAnchor.MiddleLeft, true);
        Txt(new Rect(bar.x + 120, bar.y, 120, 52), "СУПЕРТОВАРЫ", 11, MUTED, TextAnchor.MiddleLeft, true);
        float x = bar.x + 230;
        foreach (var it in Defs.Items)
        {
            int n = Meta.Items(it.id);
            var r = new Rect(x, bar.y + 6, 172, 40);
            var old = GUI.color;
            if (n <= 0) GUI.color = new Color(1, 1, 1, .45f * old.a);
            if (Btn(r, BTN, n > 0)) UseItem(it);
            Icon(new Rect(r.x + 6, r.y + 5, 30, 30), it.icon);
            Txt(new Rect(r.x + 40, r.y + 3, 130, 18), it.name, 11, TXT, TextAnchor.MiddleLeft, true);
            Txt(new Rect(r.x + 40, r.y + 20, 130, 16), it.keyLabel + "  ·  в запасе: " + n, 10, MUTED);
            GUI.color = old;
            x += 180;
        }
        Txt(new Rect(vMap.x + 2, bar.yMax + 4, vMap.width, 18),
            "ЛКМ - строить / выбрать · ТАЩИ ГЕРОЯ мышкой · ПКМ/Esc - отмена · 1-7 башни · Q-Y спецсредства · F1-F4 супертовары · U прокачка · X продать · P пауза · M/N звук",
            11, MUTED);
    }

    // ---------- правая панель ----------
    void DrawPanel()
    {
        float x0 = vPanel.x, y = vPanel.y, W0 = vPanel.width;

        // башни
        float bw = (W0 - 26) / 2, bh = 66;
        int rows = (Defs.Towers.Length + 1) / 2;
        var shop = new Rect(x0, y, W0, 30 + rows * (bh + 6) + 2);
        Box(shop, PANEL);
        Txt(new Rect(x0 + 10, y + 6, 200, 18), "ПОСТРОЙКИ", 12, MUTED, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < Defs.Towers.Length; i++)
        {
            var T = Defs.Towers[i];
            var r = new Rect(x0 + 10 + (i % 2) * (bw + 6), y + 30 + (i / 2) * (bh + 6), bw, bh);
            bool can = gold >= T.cost, isSel = place == T;
            var old = GUI.color;
            if (!can) GUI.color = new Color(1, 1, 1, .45f * old.a);
            if (Btn(r, isSel ? Defs.Hex("#454b3a") : BTN)) SelectTowerType(T);
            if (isSel) Frame(r, GOLD, 2, 7);
            Txt(new Rect(r.x + 5, r.y + 2, 20, 14), (i + 1).ToString(), 10, MUTED);
            Icon(new Rect(r.center.x - 15, r.y + 3, 30, 30), T.id);
            Txt(new Rect(r.x, r.y + 33, r.width, 15), T.name, 11, TXT, TextAnchor.MiddleCenter);
            string cost = T.cost.ToString();
            float cw = 13 + 3 + TxtW(cost, 11, true);
            Icon(new Rect(r.center.x - cw / 2, r.y + 49, 13, 13), "coin");
            Txt(new Rect(r.center.x - cw / 2 + 16, r.y + 48, 60, 15), cost, 11, GOLD, TextAnchor.MiddleLeft, true);
            GUI.color = old;
        }
        y = shop.yMax + 8;

        // спецсредства
        float aw = (W0 - 32) / 3, ah = 62;
        var ab = new Rect(x0, y, W0, 30 + 2 * (ah + 6) + 2);
        Box(ab, PANEL);
        Txt(new Rect(x0 + 10, y + 6, 200, 18), "СПЕЦСРЕДСТВА", 12, MUTED, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < Defs.Abilities.Length; i++)
        {
            var a = Defs.Abilities[i];
            var r = new Rect(x0 + 10 + (i % 3) * (aw + 6), y + 30 + (i / 3) * (ah + 6), aw, ah);
            float cd = abCd[a.id];
            bool isSel = ability == a, dis = a.id == "slam" && (hero == null || hero.dead);
            var old = GUI.color;
            if (dis) GUI.color = new Color(1, 1, 1, .45f * old.a);
            if (Btn(r, isSel ? Defs.Hex("#454b3a") : BTN)) PressAbility(a);
            if (isSel) Frame(r, GOLD, 2, 7);
            Txt(new Rect(r.x + 5, r.y + 2, 20, 14), a.keyLabel, 10, MUTED);
            Icon(new Rect(r.center.x - 15, r.y + 5, 30, 30), a.icon);
            Txt(new Rect(r.x, r.y + 40, r.width, 16), a.name, 10, TXT, TextAnchor.MiddleCenter);
            if (cd > 0)
            {
                float k = cd / (a.cd * cdMult);
                Box(new Rect(r.x, r.yMax - r.height * k, r.width, r.height * k), new Color(0, 0, 0, .65f), 4);
                Txt(r, Mathf.CeilToInt(cd).ToString(), 18, Color.white, TextAnchor.MiddleCenter, true, false, true);
            }
            GUI.color = old;
        }
        y = ab.yMax + 8;

        // инфо
        var info = new Rect(x0, y, W0, Mathf.Max(170, vPanel.yMax - y - 32));
        Box(info, PANEL);
        DrawInfo(new Rect(info.x + 12, info.y + 10, info.width - 24, info.height - 20));

        // авто-старт
        var tr = new Rect(x0 + 4, vPanel.yMax - 24, W0 - 8, 22);
        if (GUI.Button(R(tr), GUIContent.none, GUIStyle.none)) autoStart = !autoStart;
        Box(new Rect(tr.x + 2, tr.y + 3, 16, 16), GREY, 3);
        if (autoStart) Box(new Rect(tr.x + 6, tr.y + 7, 8, 8), Defs.Hex("#66bb6a"), 2);
        Txt(new Rect(tr.x + 26, tr.y, 240, 22), "Авто-старт следующей волны", 13, SOFT);
    }

    float Para(Rect area, float y, string text, int size, Color col, bool bold = false)
    {
        float h = TxtH(text, size, area.width, bold);
        Txt(new Rect(area.x, y, area.width, h), text, size, col, TextAnchor.UpperLeft, bold, true);
        return y + h + 5;
    }

    void Row(Rect area, ref float y, string name, string val, string next = null)
    {
        Txt(new Rect(area.x, y, area.width, 20), name, 13, SOFT);
        string v = next != null && next != val ? val + "  <color=#69f0ae>→ " + next + "</color>" : val;
        Txt(new Rect(area.x, y, area.width, 20), v, 13, Color.white, TextAnchor.MiddleRight, true);
        y += 20;
    }

    void Title(Rect a, ref float y, string icon, string name, string sub)
    {
        Icon(new Rect(a.x, y, 26, 26), icon);
        Txt(new Rect(a.x + 32, y, a.width - 32, 26), name + (sub != null ? "  <size=" + Mathf.RoundToInt(12 * s) + "><color=#8a8fa3>" + sub + "</color></size>" : ""), 16, Color.white, TextAnchor.MiddleLeft, true);
        y += 30;
    }

    void DrawInfo(Rect a)
    {
        float y = a.y;
        float hw = (a.width - 6) / 2;
        if (selHero && hero != null)
        {
            var h = hero;
            Title(a, ref y, h.H.sprite, h.H.name, "ур. " + h.level + "/" + Defs.HERO_MAXLVL + " · " + h.H.title);
            if (h.level < Defs.HERO_MAXLVL)
            {
                float k = h.xp / XpNeed(h.level);
                Box(new Rect(a.x, y + 2, a.width, 8), new Color(0, 0, 0, .5f), 3);
                Box(new Rect(a.x, y + 2, a.width * Mathf.Clamp01(k), 8), CRYST, 3);
                Txt(new Rect(a.x, y + 10, a.width, 16), "опыт " + Mathf.FloorToInt(h.xp) + " / " + XpNeed(h.level), 11, MUTED, TextAnchor.MiddleRight);
                y += 28;
            }
            Row(a, ref y, "Здоровье", h.dead ? "погиб" : Mathf.CeilToInt(h.hp) + " / " + Mathf.CeilToInt(h.max));
            Row(a, ref y, "Урон (чистый)", Mathf.RoundToInt(h.dmg) + (h.H.range > 0 ? " · дальн. " + h.H.range.ToString("0.#") : h.H.splash > 0 ? " по площади" : " ×3 цели"));
            Row(a, ref y, "Держит врагов", h.H.blocks > 0 ? "до " + h.H.blocks : "нет");
            Row(a, ref y, "Бьёт летунов", h.H.hitsAir ? "да" : "нет");
            if (h.dead) Row(a, ref y, "Воскреснет через", Mathf.CeilToInt(h.respawnT) + " сек");
            y += 4;
            y = Para(a, y, "Тащи героя мышкой на любую точку - он побежит" + (h.H.fly ? " (полетит)" : "") + " туда и встанет насмерть. Качается за убийства рядом с ним. W - " + h.H.abil + ".", 12, MUTED);
        }
        else if (sel != null)
        {
            var t = sel; var st = Stat(t);
            bool canSpec = t.lvl >= Defs.MAXLVL && t.spec == 0 && t.T.specs != null;
            string sub = "ур. " + t.lvl + "/" + Defs.MAXLVL + (t.spec > 0 ? " · " + t.T.specs[t.spec - 1].name : "");
            Title(a, ref y, t.T.id, t.T.name, sub);
            TStat? nt = t.lvl < Defs.MAXLVL ? Stat(t.T, t.lvl + 1, 0) : (TStat?)null;
            if (t.T.mine)
            {
                Row(a, ref y, "Доход за волну", Defs.MINE_INCOME[t.lvl - 1].ToString(), t.lvl < Defs.MAXLVL ? Defs.MINE_INCOME[t.lvl].ToString() : null);
            }
            else if (t.T.barracks)
            {
                Row(a, ref y, "Урон бойца", Mathf.RoundToInt(st.dmg).ToString(), nt.HasValue ? Mathf.RoundToInt(nt.Value.dmg).ToString() : null);
                Row(a, ref y, "HP бойца", Mathf.RoundToInt(st.unitHp).ToString(), nt.HasValue ? Mathf.RoundToInt(nt.Value.unitHp).ToString() : null);
                if (!canSpec) Row(a, ref y, "Удар/сек", (1 / st.cd).ToString("0.00"), nt.HasValue ? (1 / nt.Value.cd).ToString("0.00") : null);
            }
            else
            {
                Row(a, ref y, "Урон (" + (t.T.type == DmgType.Phys ? "физ" : "маг") + ")", Mathf.RoundToInt(st.dmg).ToString(), nt.HasValue ? Mathf.RoundToInt(nt.Value.dmg).ToString() : null);
                Row(a, ref y, "Дальность", st.range.ToString("0.0"), nt.HasValue ? nt.Value.range.ToString("0.0") : null);
                if (!canSpec)
                {
                    Row(a, ref y, "Выстр./сек", (1 / st.cd).ToString("0.00"), nt.HasValue ? (1 / nt.Value.cd).ToString("0.00") : null);
                    if (st.chain > 0) Row(a, ref y, "Цепь", st.chain.ToString(), nt.HasValue ? nt.Value.chain.ToString() : null);
                    if (st.slow > 0) Row(a, ref y, "Замедление", Mathf.RoundToInt(st.slow * 100) + "%", nt.HasValue ? Mathf.RoundToInt(nt.Value.slow * 100) + "%" : null);
                }
            }
            Row(a, ref y, "Прочность", Mathf.CeilToInt(t.hpK * 100) + "%");
            y += 4;
            if (canSpec)
            {
                Txt(new Rect(a.x, y, a.width, 16), "Выбери специализацию (" + t.T.SpecCost + " золота):", 11, GOLD, TextAnchor.MiddleLeft, true);
                y += 18;
                for (int i = 0; i < 2; i++)
                {
                    var sd = t.T.specs[i];
                    var r = new Rect(a.x, y, a.width, 46);
                    bool can = gold >= t.T.SpecCost;
                    var old = GUI.color;
                    if (!can) GUI.color = new Color(1, 1, 1, .5f * old.a);
                    if (Btn(r, i == 0 ? Defs.Hex("#3b4a6b") : Defs.Hex("#5b3b4a"), can)) PickSpec(i + 1);
                    Txt(new Rect(r.x + 8, r.y + 2, r.width - 16, 16), sd.name, 13, Color.white, TextAnchor.MiddleLeft, true);
                    Txt(new Rect(r.x + 8, r.y + 18, r.width - 16, 28), sd.desc, 10, SOFT, TextAnchor.UpperLeft, false, true);
                    GUI.color = old;
                    y += 50;
                }
            }
            else
            {
                int uc = UpgCost(t);
                if (TextBtn(new Rect(a.x, y, hw, 32), uc > 0 ? "▲ " + uc + " (U)" : "Макс.", Defs.Hex("#1565c0"), uc > 0 && gold >= uc, 13)) UpgradeSel();
                if (TextBtn(new Rect(a.x + hw + 6, y, hw, 32), "Продать " + SellVal(t) + " (X)", Defs.Hex("#aa3333"), true, 13)) SellSel();
                y += 36;
            }
            if (t.hpK < .999f || canSpec)
            {
                if (canSpec)
                {
                    if (TextBtn(new Rect(a.x + hw + 6, y, hw, 28), "Продать " + SellVal(t), Defs.Hex("#aa3333"), true, 12)) SellSel();
                }
                if (t.hpK < .999f)
                {
                    int rc = RepairCost(t);
                    if (TextBtn(new Rect(a.x, y, hw, 28), "Починить " + rc, Defs.Hex("#2e7d32"), gold >= rc, 12)) RepairSel();
                }
            }
        }
        else if (place != null)
        {
            Title(a, ref y, place.id, place.name, null);
            Row(a, ref y, "Цена", place.cost.ToString());
            if (place.mine) Row(a, ref y, "Доход за волну", Defs.MINE_INCOME[0].ToString());
            else if (place.barracks) { Row(a, ref y, "Бойцов", "3"); Row(a, ref y, "HP бойца", Mathf.RoundToInt(place.unitHp).ToString()); }
            else { Row(a, ref y, "Урон", Mathf.RoundToInt(place.dmg * dmgMult) + (place.type == DmgType.Phys ? " физ" : " маг")); Row(a, ref y, "Дальность", place.range.ToString("0.0")); }
            y = Para(a, y + 4, place.desc, 12, MUTED);
            Para(a, y, "Кликни на свободную клетку. ПКМ - отмена.", 12, MUTED);
        }
        else if (ability != null)
        {
            Title(a, ref y, ability.icon, ability.name, null);
            y = Para(a, y, ability.desc, 13, TXT);
            Para(a, y, "Кликни по карте для удара. ПКМ - отмена.", 12, MUTED);
        }
        else
        {
            Title(a, ref y, "crown", level.name, null);
            y = Para(a, y, "Строй башни у дороги, качай до 4 уровня и выбирай специализацию. Казарма выпускает бойцов, шахта приносит золото.", 12, MUTED);
            y = Para(a, y, "Рыцари, тролли, големы и боссы ломают башни по пути - чини их. Нетопыри летают над бойцами.", 12, MUTED);
            Para(a, y, "Героя таскай мышкой. После волны капают проценты: " + Mathf.RoundToInt(interest * 100) + "% от золота.", 12, MUTED);
        }
    }

    // ---------- оверлеи ----------
    void DrawOverlay(float vw, float vh)
    {
        if (overlay == Overlay.None) return;
        Box(new Rect(0, 0, vw, vh), new Color(.03f, .04f, .06f, overlay == Overlay.Menu || overlay == Overlay.Shop || overlay == Overlay.Heroes || overlay == Overlay.Story ? .94f : .8f), 0);
        switch (overlay)
        {
            case Overlay.Menu: DrawMenu(vw, vh); break;
            case Overlay.Shop: DrawShop(vw, vh); break;
            case Overlay.GameOver: DrawEnd(vw, vh, false); break;
            case Overlay.Victory: DrawEnd(vw, vh, true); break;
            case Overlay.Heroes: DrawHeroes(vw, vh); break;
            case Overlay.Story: DrawStory(vw, vh); break;
        }
    }

    void CrystalBadge(float rightX, float y)
    {
        string c = Meta.Crystals.ToString();
        float w = 34 + TxtW(c, 20, true) + 14;
        var r = new Rect(rightX - w, y, w, 40);
        Box(r, PANEL, 10);
        Icon(new Rect(r.x + 8, r.y + 6, 28, 28), "crystal");
        Txt(new Rect(r.x + 40, r.y, w, 40), c, 20, CRYST, TextAnchor.MiddleLeft, true);
    }

    void DrawMenu(float vw, float vh)
    {
        float cw = 290, gap = 16, total = 4 * cw + 3 * gap;
        float x0 = (vw - total) / 2, y = Mathf.Max(14, (vh - 680) / 2);
        Txt(new Rect(x0, y, 600, 50), "Оборона Замка", 38, Color.white, TextAnchor.MiddleLeft, true);
        Txt(new Rect(x0, y + 46, 700, 22), "Выбери уровень. За победы - кристаллы, за кристаллы - вечные улучшения и супертовары.", 14, SOFT);
        CrystalBadge(x0 + total, y + 6);
        y += 80;
        int unl = Meta.Unlocked, per = Defs.LEVELS_PER_CHAPTER, pages = Defs.Chapters.Length;
        if (menuPage < 0) menuPage = Mathf.Clamp((unl - 1) / per, 0, pages - 1);
        // вкладки глав
        float tabW = (total - 2 * 52 - (pages - 1) * 10) / pages;
        if (TextBtn(new Rect(x0, y, 44, 40), "<", GREY, menuPage > 0, 18)) menuPage--;
        if (TextBtn(new Rect(x0 + total - 44, y, 44, 40), ">", GREY, menuPage < pages - 1, 18)) menuPage++;
        for (int c = 0; c < pages; c++)
        {
            int st = 0;
            for (int i = c * per; i < Mathf.Min(Defs.Levels.Length, (c + 1) * per); i++) st += Meta.Stars(i);
            bool chOpen = c * per < unl;
            var ch = Defs.Chapters[c];
            string lbl = "Глава " + ch.num + ". " + ch.name + "\n" + (chOpen ? "звёзд " + st + "/" + per * 3 : "закрыто");
            var tr = new Rect(x0 + 52 + c * (tabW + 10), y, tabW, 40);
            if (TextBtn(tr, lbl, c == menuPage ? Defs.Hex("#1565c0") : PANEL, true, 12)) menuPage = c;
        }
        y += 48;
        Txt(new Rect(x0, y, total, 20), "Глава " + Defs.Chapters[menuPage].num + ". " + Defs.Chapters[menuPage].name + " - " + Defs.Chapters[menuPage].desc, 13, SOFT);
        y += 26;
        for (int i = menuPage * per; i < Mathf.Min(Defs.Levels.Length, (menuPage + 1) * per); i++)
        {
            var L = Defs.Levels[i];
            var r = new Rect(x0 + (i - menuPage * per) * (cw + gap), y, cw, 380);
            bool open = i < unl;
            Box(r, PANEL, 12);
            var old = GUI.color;
            if (!open) GUI.color = new Color(.55f, .55f, .55f, 1);
            Tex(new Rect(r.x + 10, r.y + 10, cw - 20, (cw - 20) * ROWS / COLS), LevelBackground(i).texture, 8);
            GUI.color = old;
            float ty = r.y + 10 + (cw - 20) * ROWS / COLS + 8;
            if (!open) Icon(new Rect(r.center.x - 24, r.y + 50, 48, 48), "lock");
            Txt(new Rect(r.x + 12, ty, cw - 24, 24), (i + 1) + ". " + L.name, 17, Color.white, TextAnchor.MiddleLeft, true);
            ty += 26;
            Txt(new Rect(r.x + 12, ty, cw - 24, 40), L.desc, 12, MUTED, TextAnchor.UpperLeft, false, true);
            ty += 42;
            Txt(new Rect(r.x + 12, ty, cw - 24, 18), "Волн: " + L.waves + " · Здоровье врагов x" + L.hpMul.ToString("0.00"), 12, SOFT);
            ty += 20;
            Txt(new Rect(r.x + 12, ty, cw - 24, 18), "Награда: до " + (L.reward + 45) + " кристаллов", 12, CRYST);
            ty += 22;
            Stars(r.x + 12, ty, 22, Meta.Stars(i));
            int bw = Meta.BestWave(i);
            if (bw > 0) Txt(new Rect(r.x + 90, ty, cw - 100, 22), "рекорд: волна " + bw, 12, MUTED, TextAnchor.MiddleRight);
            if (TextBtn(new Rect(r.x + 12, r.yMax - 52, cw - 24, 40), open ? "Играть" : "Закрыто", open ? GREEN : GREY, open, 16)) OpenStory(i);
        }
        y += 396;
        if (TextBtn(new Rect(x0, y, 260, 46), "Магазин кристаллов", Defs.Hex("#00838f"), true, 16)) overlay = Overlay.Shop;
        if (TextBtn(new Rect(x0 + 272, y, 200, 46), "Герои", Defs.Hex("#ef6c00"), true, 16)) { heroesBack = Overlay.Menu; overlay = Overlay.Heroes; }
        if (started && !over && TextBtn(new Rect(x0 + 484, y, 220, 46), "Вернуться в бой", GREEN, true, 16)) overlay = Overlay.None;
        string rl = resetConfirm ? "Точно? Нажми ещё раз" : "Сбросить прогресс";
        if (TextBtn(new Rect(x0 + total - 220, y + 8, 220, 34), rl, resetConfirm ? Defs.Hex("#c62828") : GREY, true, 12))
        {
            if (resetConfirm) { Meta.ResetAll(); resetConfirm = false; }
            else resetConfirm = true;
        }
        Txt(new Rect(x0, y + 54, total, 20), "M - музыка вкл/выкл · N - звуки вкл/выкл", 12, MUTED);
    }

    void DrawShop(float vw, float vh)
    {
        float bw = 1120, bh = 640;
        var box = new Rect((vw - bw) / 2, Mathf.Max(10, (vh - bh) / 2), bw, bh);
        Box(box, PANEL, 14);
        float x0 = box.x + 24, y = box.y + 18;
        Txt(new Rect(x0, y, 400, 40), "Магазин кристаллов", 28, Color.white, TextAnchor.MiddleLeft, true);
        CrystalBadge(box.xMax - 24 - 230, y);
        if (TextBtn(new Rect(box.xMax - 24 - 220, y, 220, 40), "Накрутить +1000", Defs.Hex("#6a1b9a"), true, 14))
        {
            Meta.Crystals += 1000;
            Sfx.Play("coin"); Sfx.Play("levelup", .6f);
        }
        y += 56;

        // вечные улучшения
        float colW = 640;
        Txt(new Rect(x0, y, colW, 20), "ВЕЧНЫЕ УЛУЧШЕНИЯ (действуют на всех уровнях)", 12, MUTED, TextAnchor.MiddleLeft, true);
        float cardW = (colW - 12) / 2, cardH = 132;
        for (int i = 0; i < Defs.Upgrades.Length; i++)
        {
            var u = Defs.Upgrades[i];
            var r = new Rect(x0 + (i % 2) * (cardW + 12), y + 26 + (i / 2) * (cardH + 10), cardW, cardH);
            Box(r, BTN, 10);
            Icon(new Rect(r.x + 10, r.y + 10, 40, 40), u.icon);
            Txt(new Rect(r.x + 58, r.y + 8, cardW - 66, 22), u.name, 15, Color.white, TextAnchor.MiddleLeft, true);
            Txt(new Rect(r.x + 58, r.y + 30, cardW - 66, 36), u.desc, 12, SOFT, TextAnchor.UpperLeft, false, true);
            int rank = Meta.Rank(u.id);
            for (int k = 0; k < u.maxRank; k++) Box(new Rect(r.x + 58 + k * 20, r.y + 72, 16, 8), k < rank ? GOLD : new Color(0, 0, 0, .4f), 3);
            bool max = rank >= u.maxRank;
            int cost = Meta.UpgradeCost(u);
            var br = new Rect(r.x + 10, r.yMax - 42, cardW - 20, 32);
            if (TextBtn(br, max ? "Максимум" : "Купить за " + cost, max ? GREY : Defs.Hex("#00838f"), !max && Meta.Crystals >= cost, 13))
                if (Meta.BuyUpgrade(u)) Sfx.Play("levelup");
        }

        // супертовары
        float rx = x0 + colW + 24, rw = box.xMax - 24 - rx;
        Txt(new Rect(rx, y, rw, 20), "СУПЕРТОВАРЫ (одноразовые, F1-F4 в бою)", 12, MUTED, TextAnchor.MiddleLeft, true);
        for (int i = 0; i < Defs.Items.Length; i++)
        {
            var it = Defs.Items[i];
            var r = new Rect(rx, y + 26 + i * 104, rw, 96);
            Box(r, BTN, 10);
            Icon(new Rect(r.x + 10, r.y + 12, 44, 44), it.icon);
            Txt(new Rect(r.x + 62, r.y + 6, rw - 200, 22), it.name, 15, Color.white, TextAnchor.MiddleLeft, true);
            Txt(new Rect(r.x + 62, r.y + 28, rw - 200, 60), it.desc, 12, SOFT, TextAnchor.UpperLeft, false, true);
            Txt(new Rect(r.xMax - 130, r.y + 8, 120, 20), "в запасе: " + Meta.Items(it.id), 12, GOLD, TextAnchor.MiddleRight, true);
            if (TextBtn(new Rect(r.xMax - 130, r.y + 52, 120, 34), "Купить " + it.cost, Defs.Hex("#00838f"), Meta.Crystals >= it.cost, 13))
                if (Meta.BuyItem(it)) Sfx.Play("coin");
        }

        if (TextBtn(new Rect(x0, box.yMax - 56, 200, 42), "← Назад", GREY, true, 16)) overlay = Overlay.Menu;
    }

    Overlay heroesBack = Overlay.Menu;
    int storyLevel;

    float storyH;
    void OpenStory(int i) { storyLevel = i; storyH = 0; overlay = Overlay.Story; Sfx.Play("click"); }

    void DrawStory(float vw, float vh)
    {
        var L = Defs.Levels[storyLevel];
        int ci = storyLevel / Defs.LEVELS_PER_CHAPTER;
        var ch = Defs.Chapters[ci];
        bool first = storyLevel % Defs.LEVELS_PER_CHAPTER == 0;
        float bw = 820, bh = storyH > 0 ? storyH : (first ? 560 : 480);
        var box = new Rect((vw - bw) / 2, (vh - bh) / 2, bw, bh);
        Box(box, PANEL, 14);
        var a = new Rect(box.x + 30, box.y + 22, box.width - 60, box.height - 44);
        float y = a.y;
        Txt(new Rect(a.x, y, a.width, 20), "ГЛАВА " + ch.num + ". " + ch.name.ToUpper() + " · УРОВЕНЬ " + (storyLevel + 1) + " ИЗ " + Defs.Levels.Length, 12, MUTED, TextAnchor.MiddleLeft, true);
        y += 24;
        if (first)
        {
            y = Para(a, y, ch.intro, 15, SOFT);
            y += 6;
        }
        float th = 150, tw = th * COLS / ROWS;
        Tex(new Rect(a.x, y, tw, th), LevelBackground(storyLevel).texture, 8);
        var ta = new Rect(a.x + tw + 18, y, a.width - tw - 18, th);
        Txt(new Rect(ta.x, ta.y, ta.width, 32), L.name, 24, Color.white, TextAnchor.MiddleLeft, true);
        float ty = Para(ta, ta.y + 36, L.story, 14, TXT);
        y = Mathf.Max(y + th, ty) + 12;
        string waves = "Волн: " + L.waves + " · здоровье врагов x" + L.hpMul.ToString("0.00") + " · стартовое золото +" + L.bonusGold;
        y = Para(a, y, waves, 13, SOFT);
        if (L.favor != null && L.favor.Length > 0)
        {
            var names = L.favor.Select(id => Defs.E[id].name + (Defs.E[id].fly ? " (летает)" : ""));
            y = Para(a, y, "Здесь особенно много: " + string.Join(", ", names), 13, ORANGE);
            if (L.favor.Any(id => Defs.E[id].fly)) y = Para(a, y, "Летуны! Бойцы и пешие герои их не достанут - нужны лучники, маги, тесла и летающий герой.", 12, MUTED);
        }
        // выбранный герой
        var H = Defs.Hero(Meta.SelectedHero);
        y += 6;
        var hr = new Rect(a.x, y, a.width, 56);
        Box(hr, new Color(0, 0, 0, .25f), 10);
        Icon(new Rect(hr.x + 8, hr.y + 4, 48, 48), H.sprite);
        Txt(new Rect(hr.x + 64, hr.y + 6, 400, 22), "Герой: " + H.name, 16, Color.white, TextAnchor.MiddleLeft, true);
        Txt(new Rect(hr.x + 64, hr.y + 28, 460, 20), H.title + " · W - " + H.abil, 12, MUTED);
        if (TextBtn(new Rect(hr.xMax - 170, hr.y + 10, 160, 36), "Сменить героя", Defs.Hex("#ef6c00"), true, 13)) { heroesBack = Overlay.Story; overlay = Overlay.Heroes; }
        float by = hr.yMax + 20;
        storyH = by + 46 + 24 - box.y; // высота по содержимому (применится со следующего кадра)
        if (TextBtn(new Rect(a.x, by, 220, 46), "В бой!", GREEN, true, 18)) StartLevel(storyLevel);
        if (TextBtn(new Rect(a.x + 232, by, 160, 46), "← Назад", GREY, true, 15)) overlay = Overlay.Menu;
    }

    void DrawHeroes(float vw, float vh)
    {
        int n = Defs.Heroes.Length;
        float cw = 236, gap = 12, total = n * cw + (n - 1) * gap, bh = 560;
        var box = new Rect((vw - total) / 2 - 20, Mathf.Max(10, (vh - bh) / 2), total + 40, bh);
        Box(box, PANEL, 14);
        float x0 = box.x + 20, y = box.y + 18;
        Txt(new Rect(x0, y, 400, 40), "Герои", 28, Color.white, TextAnchor.MiddleLeft, true);
        Txt(new Rect(x0 + 110, y + 4, 600, 36), "Один герой на бой. Покупаются за кристаллы навсегда. Уровень героя растёт в бою, «Ветеран» из магазина даёт старт выше.", 12, MUTED, TextAnchor.MiddleLeft, false, true);
        CrystalBadge(box.xMax - 20, y);
        y += 56;
        string selId = Meta.SelectedHero;
        for (int i = 0; i < n; i++)
        {
            var H = Defs.Heroes[i];
            var r = new Rect(x0 + i * (cw + gap), y, cw, 420);
            bool own = Meta.HeroOwned(H), isSel = H.id == selId;
            Box(r, isSel ? Color.Lerp(PANEL, H.col, .18f) : new Color(0, 0, 0, .25f), 12);
            if (isSel) Frame(r, H.col, 2, 12);
            var gc = H.col; gc.a = .35f;
            Box(new Rect(r.x + cw / 2 - 52, r.y + 14, 104, 104), gc, 52);
            Icon(new Rect(r.x + cw / 2 - 46, r.y + 18 - (H.fly ? 6 : 0), 92, 92), H.sprite, own ? 1 : .6f);
            float ty = r.y + 126;
            Txt(new Rect(r.x + 10, ty, cw - 20, 24), H.name, 16, Color.white, TextAnchor.MiddleCenter, true);
            ty += 22;
            Txt(new Rect(r.x + 10, ty, cw - 20, 18), H.title, 12, H.fly ? Defs.Hex("#80d8ff") : SOFT, TextAnchor.MiddleCenter, true);
            ty += 24;
            Txt(new Rect(r.x + 12, ty, cw - 24, 18), "Здоровье " + H.hp + " · урон " + H.dmg, 12, SOFT); ty += 18;
            Txt(new Rect(r.x + 12, ty, cw - 24, 18), (H.range > 0 ? "Дальность " + H.range.ToString("0.#") : "Ближний бой") + " · держит " + (H.blocks > 0 ? H.blocks.ToString() : "-"), 12, SOFT); ty += 18;
            Txt(new Rect(r.x + 12, ty, cw - 24, 18), "Летунов: " + (H.hitsAir ? "бьёт" : "нет") + " · воскрес " + H.respawn + "с", 12, SOFT); ty += 22;
            Txt(new Rect(r.x + 12, ty, cw - 24, 52), H.desc, 12, MUTED, TextAnchor.UpperLeft, false, true); ty += 56;
            Txt(new Rect(r.x + 12, ty, cw - 24, 18), "W: " + H.abil, 12, GOLD, TextAnchor.MiddleLeft, true); ty += 18;
            Txt(new Rect(r.x + 12, ty, cw - 24, 48), H.abilDesc, 11, MUTED, TextAnchor.UpperLeft, false, true);
            var br = new Rect(r.x + 12, r.yMax - 50, cw - 24, 40);
            if (isSel) TextBtn(br, "Выбран", GREY, false, 14);
            else if (own) { if (TextBtn(br, "Выбрать", GREEN, true, 14)) { Meta.SelectedHero = H.id; if (started && !over) Banner("Новый герой выйдет в следующем бою", GOLD); } }
            else if (TextBtn(br, "Купить за " + H.cost, Defs.Hex("#00838f"), Meta.Crystals >= H.cost, 14))
            {
                if (Meta.BuyHero(H)) { Meta.SelectedHero = H.id; Sfx.Play("levelup"); }
            }
        }
        if (TextBtn(new Rect(x0, box.yMax - 56, 200, 42), "← Назад", GREY, true, 16)) overlay = heroesBack;
        if (TextBtn(new Rect(x0 + 212, box.yMax - 56, 220, 42), "Накрутить +1000", Defs.Hex("#6a1b9a"), true, 14)) { Meta.Crystals += 1000; Sfx.Play("coin"); }
    }

    void DrawEnd(float vw, float vh, bool win)
    {
        var chEnd = win && (levelIdx + 1) % Defs.LEVELS_PER_CHAPTER == 0 ? Defs.Chapters[levelIdx / Defs.LEVELS_PER_CHAPTER] : null;
        float bw = 620, bh = chEnd != null ? 450 : 330;
        var box = new Rect((vw - bw) / 2, (vh - bh) / 2, bw, bh);
        Box(box, PANEL, 12);
        var a = new Rect(box.x + 30, box.y + 24, box.width - 60, box.height - 48);
        float y = a.y;
        if (win)
        {
            Txt(new Rect(a.x, y, a.width, 40), "Победа! " + level.name + " отбита", 28, GOLD, TextAnchor.MiddleLeft, true);
            y += 50;
            Stars(a.x, y, 40, lastStars);
            y += 50;
            y = Para(a, y, "Отбиты все " + maxWaves + " волн. Стена: " + lives + " / " + maxLives + " · Убито монстров: " + kills, 15, SOFT);
            if (chEnd != null)
            {
                Txt(new Rect(a.x, y, a.width, 20), "ГЛАВА " + chEnd.num + " ЗАВЕРШЕНА", 13, GOLD, TextAnchor.MiddleLeft, true);
                y = Para(a, y + 22, chEnd.outro, 14, TXT);
            }
            y = Para(a, y, "Награда: уровень " + level.reward + " + звёзды " + lastStars * 15 + " + боссы " + bossKills * 10 + ". Новые уровни открываются победами.", 13, MUTED);
        }
        else
        {
            Txt(new Rect(a.x, y, a.width, 40), "Замок пал!", 30, BAD, TextAnchor.MiddleLeft, true);
            y += 50;
            y = Para(a, y, "Монстры прорвались за красную линию на волне <b>" + wave + "</b>. Убито монстров: " + kills, 15, SOFT);
            y = Para(a, y, "Совет: зайди в магазин - вечные улучшения и супертовары сильно помогают.", 13, MUTED);
        }
        Icon(new Rect(a.x, y + 4, 28, 28), "crystal");
        Txt(new Rect(a.x + 34, y + 2, 400, 32), "+" + lastReward + " кристаллов" + (win ? "" : " (утешительные)"), 18, CRYST, TextAnchor.MiddleLeft, true);
        float by = box.yMax - 66;
        if (win)
        {
            bool hasNext = levelIdx + 1 < Defs.Levels.Length;
            float bx = a.x;
            if (hasNext && TextBtn(new Rect(bx, by, 190, 44), "Следующий уровень", GREEN, true, 14)) OpenStory(levelIdx + 1);
            if (hasNext) bx += 200;
            if (TextBtn(new Rect(bx, by, 190, 44), "Бесконечный режим", Defs.Hex("#6a1b9a"), true, 14)) ContinueEndless();
            bx += 200;
            if (TextBtn(new Rect(bx, by, 150, 44), "В меню", GREY, true, 14)) GoMenu();
        }
        else
        {
            if (TextBtn(new Rect(a.x, by, 180, 44), "Ещё раз", GREEN, true, 16)) Restart();
            if (TextBtn(new Rect(a.x + 190, by, 160, 44), "Магазин", Defs.Hex("#00838f"), true, 16)) overlay = Overlay.Shop;
            if (TextBtn(new Rect(a.x + 360, by, 150, 44), "В меню", GREY, true, 16)) GoMenu();
        }
    }
}
