using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Rendering;

// ================== СУЩНОСТИ ==================
// Логические координаты: x вправо, y ВНИЗ, в клетках. В мир переводит Game.W().
public class Enemy
{
    public int id; public EnemyDef T;
    public float hp, max, d, x, y, slowT, slowA, stun, flash, healT = 1.5f, atkT, sz, sumT = 3, curseT, rageT;
    public bool dead, rageUsed;
    public Unit blocker; public Tower rageTower;
    public GameObject go; public SortingGroup sg;
    public SpriteRenderer body, flashSr, slowRing, stunStar, hpBg, hpFill;
}

public class Tower
{
    public TowerDef T; public int c, r, lvl = 1, spec, spent;
    public float x, y, cdT, ang, hpK = 1, hitT, rx, ry;
    public readonly List<Unit> units = new List<Unit>();
    public GameObject go; public SpriteRenderer baseSr, frame, icon, badge, hpBg, hpFill;
    public readonly List<SpriteRenderer> pips = new List<SpriteRenderer>();
}

/// <summary>Боец казармы или герой.</summary>
public class Unit
{
    public bool isHero; public Tower owner; public int slot; public HeroDef H;
    public float x, y, hx, hy, hp, max, dmg, atkCd = .9f, atkT, respawnT, hitT, regen, xp;
    public int level = 1;
    public Enemy target; public bool dead, moving;
    public GameObject go; public SortingGroup sg; public SpriteRenderer body, hit, hpBg, hpFill;
}

public class Proj
{
    public float x, y, tx, ty, spd, dmg, splash, slow, slowT, ang, curse, freeze;
    public Enemy tgt; public DmgType type; public string kind; public SpriteRenderer sr;
}

public class Plane { public float x, y, dmg; public List<float> drops = new List<float>(); public int i; public SpriteRenderer sr, shadow; }
public class Bomb { public float x, y, t, T, dmg, r; public SpriteRenderer sr, shadow; }
public class Meteor { public float x, y, t, T, dmg, r; public SpriteRenderer rock, shadow; public LineRenderer target; }
public class Particle { public float x, y, vx, vy, life, max, sz, grav; public Color col; public SpriteRenderer sr; }
public class FText { public float x, y, life, size; public string txt; public Color col; }
public class Bolt { public List<Vector2> pts; public float life, max, w; public Color col; public LineRenderer a, b; }
public class RingFx { public float x, y, r, life, max; public Color col; public LineRenderer lr; }
public class Swing { public float x, y, ang, r, life, max; public Color col; public LineRenderer lr; }
public class Rubble { public SpriteRenderer sr; public float life; }

public struct TStat
{
    public float dmg, range, cd, splash, slow, slowT, stun, jump, unitHp, regen, curse, freeze;
    public int chain, multi;
    public bool strongest, aura;
}

/// <summary>Геометрия дороги уровня.</summary>
public class PathData
{
    public readonly Vector2[] pts;
    readonly float[] segS, segL;
    public readonly float total, dRed;
    public readonly HashSet<Vector2Int> cells = new HashSet<Vector2Int>();

    public PathData(Vector2Int[] wp)
    {
        pts = new Vector2[wp.Length];
        for (int i = 0; i < wp.Length; i++) pts[i] = new Vector2(wp[i].x + .5f, wp[i].y + .5f);
        segS = new float[wp.Length - 1]; segL = new float[wp.Length - 1];
        for (int i = 0; i < wp.Length - 1; i++) { segS[i] = total; segL[i] = Vector2.Distance(pts[i], pts[i + 1]); total += segL[i]; }
        for (int i = 0; i < wp.Length - 1; i++)
        {
            int c = wp[i].x, r = wp[i].y, c2 = wp[i + 1].x, r2 = wp[i + 1].y;
            int dc = System.Math.Sign(c2 - c), dr = System.Math.Sign(r2 - r);
            while (true)
            {
                if (r >= 0 && r < Defs.ROWS && c >= 0 && c < Defs.COLS) cells.Add(new Vector2Int(c, r));
                if (c == c2 && r == r2) break;
                c += dc; r += dr;
            }
        }
        dRed = total - (pts[pts.Length - 1].y - Defs.RED_Y);
    }

    public Vector2 PosAt(float d)
    {
        if (d <= 0) return pts[0];
        for (int i = 0; i < segL.Length; i++)
            if (d <= segS[i] + segL[i]) return Vector2.Lerp(pts[i], pts[i + 1], (d - segS[i]) / segL[i]);
        return pts[pts.Length - 1];
    }

    public Vector2 Nearest(float x, float y, out float bestD)
    {
        float best = float.MaxValue; bestD = 0; Vector2 bp = pts[0];
        for (float d = 0; d <= dRed; d += .05f)
        {
            var p = PosAt(d);
            float dd = (p.x - x) * (p.x - x) + (p.y - y) * (p.y - y);
            if (dd < best) { best = dd; bp = p; bestD = d; }
        }
        return bp;
    }
}

public enum Overlay { None, Menu, Shop, GameOver, Victory, Heroes, Story }

/// <summary>Вся игра. Логика — здесь, отрисовка — GameRender.cs, интерфейс — GameUI.cs, автотест — GameAuto.cs.</summary>
public partial class Game : MonoBehaviour
{
    public static Game I;
    const int COLS = Defs.COLS, ROWS = Defs.ROWS;

    // ---------- уровень ----------
    PathData path;
    public int levelIdx;
    LevelDef level;
    int maxWaves, maxLives;
    float dmgMult = 1, cdMult = 1, interest = .05f;

    // ---------- состояние боя ----------
    public int gold, lives, wave, kills, bossKills, speed = 1, lastReward, lastStars;
    public bool inWave, over, started, paused, endless, autoStart;
    public Overlay overlay = Overlay.Menu;
    float overlayDelay;
    List<string> queue = new List<string>(), nextWave = new List<string>();
    float spawnT, spawnGap = 1, time, shake, autoT, freezeT, shieldT, nukeFlash, timeStopFx;
    readonly List<Enemy> enemies = new List<Enemy>();
    readonly List<Enemy> pending = new List<Enemy>();
    readonly List<Tower> towers = new List<Tower>();
    readonly List<Proj> projs = new List<Proj>();
    readonly List<Particle> parts = new List<Particle>();
    readonly List<FText> texts = new List<FText>();
    readonly List<Bolt> bolts = new List<Bolt>();
    readonly List<RingFx> rings = new List<RingFx>();
    readonly List<Swing> swings = new List<Swing>();
    readonly List<Plane> planes = new List<Plane>();
    readonly List<Bomb> bombs = new List<Bomb>();
    readonly List<Meteor> meteors = new List<Meteor>();
    readonly List<Rubble> rubble = new List<Rubble>();
    readonly List<Enemy> tmpList = new List<Enemy>();
    Unit hero;
    float tombX, tombY;
    readonly Dictionary<string, float> abCd = new Dictionary<string, float>();
    Tower sel; TowerDef place; AbilityDef ability; bool selHero;
    bool dragging, dragMoved; Vector2 dragStart;
    string bannerTxt, bannerSub; Color bannerCol; float bannerLife;
    int nid = 1, towersLost;

    static readonly Color GOLD = Defs.Hex("#ffd54a"), BAD = Defs.Hex("#ff6b6b"), ORANGE = Defs.Hex("#ff7043"), GOOD = Defs.Hex("#69f0ae");

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindFirstObjectByType<Game>() == null) new GameObject("Game").AddComponent<Game>();
    }

    void Awake()
    {
        I = this;
        Application.targetFrameRate = 60;
        Sfx.Init(gameObject);
        SetupScene();
        LoadLevel(0);
        ResetGame();
        overlay = Overlay.Menu;
        started = false;
        menuPage = -1;
        AutotestInit();
    }

    void Update()
    {
        float dt = Mathf.Min(.05f, Time.unscaledDeltaTime);
        AutotestUpdate(dt);
        if (started && !paused && !over && overlay == Overlay.None)
            for (int i = 0; i < speed && !over; i++) Step(dt);
        if (overlayDelay > 0) { overlayDelay -= dt; if (overlayDelay <= 0) overlay = Overlay.GameOver; }
        Render();
    }

    Vector2 PosAt(float d) => path.PosAt(d);

    // ================== УРОВНИ ==================
    readonly Dictionary<int, Sprite> bgCache = new Dictionary<int, Sprite>();

    public Sprite LevelBackground(int i)
    {
        if (!bgCache.TryGetValue(i, out var s))
        {
            var p = new PathData(Defs.Levels[i].wp);
            s = Art.Background(Defs.Levels[i].theme, p.pts, p.PosAt, p.total);
            bgCache[i] = s;
        }
        return s;
    }

    void LoadLevel(int i)
    {
        ClearAll();
        levelIdx = i;
        level = Defs.Levels[i];
        path = new PathData(level.wp);
        bgSr.sprite = LevelBackground(i);
        portalGlow.transform.position = W(path.pts[1].x, .1f);
        portalCore.transform.position = W(path.pts[1].x, .02f);
    }

    public void StartLevel(int i)
    {
        LoadLevel(i);
        ResetGame();
        started = true;
        overlay = Overlay.None;
        Sfx.Play("click");
    }

    public void GoMenu()
    {
        overlay = Overlay.Menu;
        started = false;
        menuPage = -1;
        overlayDelay = 0;
        Cancel();
    }

    // ================== ВОЛНЫ ==================
    float HpMult(int w) { float k = w - 1; return level.hpMul * (1 + .24f * k + .024f * k * k); }
    static float GoldMult(int w) => 1 + .015f * (w - 1);
    float AbilScale() => 1 + Mathf.Max(0, wave) * .15f;

    List<string> MakeWave(int w)
    {
        var pool = new (string id, int from, float cost)[]
        {
            ("goblin", 1, 1f), ("orc", 2, 2.2f), ("wolf", 3, 1.2f), ("bat", 4, 1.8f), ("ghost", 6, 2.8f), ("skeleton", 7, 1.3f),
            ("shaman", 8, 4f), ("knight", 9, 6f), ("troll", 10, 7f), ("necro", 11, 8f), ("golem", 13, 14f),
            ("harpy", 5, 1.5f), ("wyvern", 12, 5.5f), ("gargoyle", 14, 6f), ("firebird", 16, 7f),
        };
        var fav = level.favor ?? new string[0];
        // новые летуны приходят только с поздних уровней (или если уровень их любит)
        var minLvl = new Dictionary<string, int> { ["harpy"] = 1, ["wyvern"] = 5, ["gargoyle"] = 6, ["firebird"] = 8 };
        pool = pool.Where(p => !minLvl.ContainsKey(p.id) || levelIdx >= minLvl[p.id] || fav.Contains(p.id)).ToArray();
        // любимцы уровня появляются на 3 волны раньше и идут чаще
        var av = pool.Where(p => w >= (fav.Contains(p.id) ? Mathf.Max(1, p.from - 3) : p.from)).ToArray();
        var avFav = av.Where(p => fav.Contains(p.id)).ToArray();
        float budget = 12 + w * 6 + w * w * .38f;
        var list = new List<string>();
        while (budget > 0)
        {
            var p = avFav.Length > 0 && Random.value < .45f ? avFav[Random.Range(0, avFav.Length)] : av[Random.Range(0, av.Length)];
            int n = 2 + Random.Range(0, 4);
            for (int i = 0; i < n && budget > 0; i++) { list.Add(p.id); budget -= p.cost; }
        }
        bool sky = levelIdx >= 12; // главы IV-V: Дракон через раз костяной
        if (w % 10 == 5) list.Add(sky && w % 20 == 15 ? "bonedrake" : "boss");
        if (levelIdx >= 8 && w >= 20 && w % 10 == 8) list.Add(sky ? "bonedrake" : "boss"); // глава III+: лишний дракон
        if (w % 10 == 0) list.Add("lich");
        if (w == maxWaves && !endless)
        {
            if (!list.Contains("boss")) list.Add("boss");
            if (!list.Contains("lich")) list.Add("lich");
            if (sky && !list.Contains("bonedrake")) list.Add("bonedrake");
        }
        return list;
    }

    public void StartWave()
    {
        if (inWave || over || !started) return;
        wave++;
        queue = nextWave;
        nextWave = MakeWave(wave + 1);
        inWave = true; spawnT = 0; autoT = 0;
        spawnGap = Mathf.Max(.33f, .95f - wave * .02f);
        bool boss = queue.Any(id => Defs.E[id].boss);
        Banner("Волна " + wave + (boss ? " - БОСС!" : ""), boss ? ORANGE : Color.white);
        Sfx.Play("wave");
    }

    void WaveDone()
    {
        inWave = false;
        int bonus = 25 + wave * 5;
        int inter = Mathf.Min(150, Mathf.RoundToInt(gold * interest));
        int mines = 0;
        foreach (var t in towers)
            if (t.T.mine)
            {
                int g = Defs.MINE_INCOME[t.lvl - 1];
                mines += g;
                AddText(t.x, t.y - .5f, "+" + g, GOLD, 16);
                Burst(t.x, t.y, 10, GOLD, 90);
            }
        gold += bonus + inter + mines;
        // передышка: башни и бойцы подлечиваются
        foreach (var t in towers)
        {
            t.hpK = Mathf.Min(1, t.hpK + .5f);
            foreach (var u in t.units) if (!u.dead) u.hp = u.max;
        }
        if (hero != null && !hero.dead) hero.hp = hero.max;
        if (wave >= maxWaves && !endless) { Victory(); return; }
        Banner("Волна отбита! +" + (bonus + inter + mines) + " золота", GOLD);
        bannerSub = "бонус " + bonus + " · проценты " + inter + (mines > 0 ? " · шахты " + mines : "");
        Sfx.Play("coin");
        if (autoStart) autoT = 3;
    }

    void ResetGame()
    {
        ClearAll();
        maxWaves = level.waves;
        maxLives = Defs.BASE_LIVES + 2 * Meta.Rank("walls");
        lives = maxLives;
        gold = Defs.BASE_GOLD + level.bonusGold + 40 * Meta.Rank("gold");
        dmgMult = 1 + .08f * Meta.Rank("dmg");
        cdMult = 1 - .08f * Meta.Rank("cd");
        interest = .05f + .02f * Meta.Rank("bank");
        wave = 0; kills = 0; bossKills = 0; speed = 1; towersLost = 0;
        inWave = false; over = false; paused = false; endless = false;
        queue = new List<string>(); nextWave = MakeWave(1);
        spawnT = 0; time = 0; shake = 0; autoT = 0; freezeT = 0; shieldT = 0; overlayDelay = 0; nukeFlash = 0; timeStopFx = 0;
        sel = null; place = null; ability = null; selHero = false; dragging = false; bannerLife = 0;
        foreach (var a in Defs.Abilities) abCd[a.id] = 0;
        CreateHero(1 + Meta.Rank("hero"));
    }

    public void Restart() => StartLevel(levelIdx);

    void GameOver()
    {
        over = true;
        Meta.SetBestWave(levelIdx, wave);
        lastReward = (endless ? Mathf.Max(0, wave - maxWaves) * 3 : wave * 2) + bossKills * 10;
        Meta.Crystals += lastReward;
        overlayDelay = .6f;
        Sfx.Play("defeat");
    }

    void Victory()
    {
        over = true;
        lastStars = lives >= maxLives * .9f ? 3 : lives >= maxLives * .5f ? 2 : 1;
        lastReward = level.reward + lastStars * 15 + bossKills * 10;
        Meta.Crystals += lastReward;
        Meta.SetStars(levelIdx, lastStars);
        Meta.Unlocked = levelIdx + 2;
        Meta.SetBestWave(levelIdx, wave);
        overlay = Overlay.Victory;
        Sfx.Play("victory");
    }

    public void ContinueEndless()
    {
        endless = true; over = false; bossKills = 0;
        overlay = Overlay.None;
    }

    // ================== ШАГ СИМУЛЯЦИИ ==================
    void Step(float dt)
    {
        time += dt;
        FlushSpawns();
        if (inWave)
        {
            spawnT -= dt;
            if (spawnT <= 0 && queue.Count > 0) { Spawn(queue[0], -Random.value * .17f); queue.RemoveAt(0); spawnT = spawnGap; }
            if (queue.Count == 0 && enemies.Count == 0 && pending.Count == 0) WaveDone();
        }
        else if (autoT > 0) { autoT -= dt; if (autoT <= 0) StartWave(); }
        if (shieldT > 0) shieldT -= dt;
        UpdateSpecials(dt);
        UpdateUnits(dt);
        UpdateEnemies(dt);
        UpdateTowers(dt);
        UpdateProj(dt);
        UpdateFx(dt);
        FlushSpawns();
    }

    // ================== ХЕЛПЕРЫ ==================
    static float Dist(float ax, float ay, float bx, float by) { float dx = ax - bx, dy = ay - by; return Mathf.Sqrt(dx * dx + dy * dy); }

    void AddText(float x, float y, string txt, Color col, float size = 14) =>
        texts.Add(new FText { x = x, y = y, txt = txt, col = col, size = size, life = 1 });

    void Burst(float x, float y, int n, Color col, float spd = 120, float grav = 0)
    {
        spd /= 46f;
        for (int i = 0; i < n && parts.Count < 800; i++)
        {
            float a = Random.value * 6.28f, v = spd * (.3f + Random.value);
            var p = new Particle { x = x, y = y, vx = Mathf.Cos(a) * v, vy = Mathf.Sin(a) * v, life = .4f + Random.value * .4f, max = .8f, col = col, sz = (2 + Random.value * 3) / 46f, grav = grav };
            p.sr = sp.Get(Art.Get("px"), 2100, col);
            parts.Add(p);
        }
    }

    void AddRing(float x, float y, float r, Color col, float life = .35f) =>
        rings.Add(new RingFx { x = x, y = y, r = r, col = col, life = life, max = life, lr = lp.Get(2050) });

    void AddSwing(float x, float y, float ang, float r, float life, Color col) =>
        swings.Add(new Swing { x = x, y = y, ang = ang, r = r, life = life, max = life, col = col, lr = lp.Get(2040) });

    void AddBolt(List<Vector2> pts, float life, Color col, float w) =>
        bolts.Add(new Bolt { pts = pts, life = life, max = life, col = col, w = w, a = lp.Get(2060), b = lp.Get(2061) });

    void Banner(string txt, Color col) { bannerTxt = txt; bannerSub = null; bannerCol = col; bannerLife = 2.4f; }

    void Hurt(Enemy e, float dmg, DmgType type)
    {
        if (e.dead) return;
        float r = type == DmgType.Phys ? e.T.arm : type == DmgType.Magic ? e.T.mr : 0;
        if (e.curseT > 0) dmg *= 1.35f;
        e.hp -= dmg * (1 - r);
        e.flash = .08f;
        if (e.hp <= 0) Kill(e);
    }

    void Kill(Enemy e)
    {
        if (e.dead) return;
        e.dead = true;
        int g = Mathf.RoundToInt(e.T.gold * GoldMult(wave));
        gold += g; kills++;
        AddText(e.x, e.y - .26f, "+" + g, GOLD);
        Burst(e.x, e.y, e.T.boss ? 50 : 10, e.T.boss ? ORANGE : (e.T.ghost ? Defs.Hex("#e0f7fa") : Defs.Hex("#b71c1c")));
        Sfx.Play("die", .5f, .07f);
        if (e.T.boss) { bossKills++; shake = .6f; AddRing(e.x, e.y, 3, ORANGE, .7f); Sfx.Play("explode"); }
        if (e.T.split != null)
            for (int i = 0; i < e.T.splitN; i++) Spawn(e.T.split, Mathf.Max(0, e.d - .25f * i));
        if (hero != null && !hero.dead && Dist(hero.x, hero.y, e.x, e.y) < Mathf.Max(2.6f, hero.H.range + 1)) HeroXp(e.T.gold);
    }

    static void SlowE(Enemy e, float amt, float t)
    {
        e.slowA = e.slowT > 0 ? Mathf.Max(e.slowA, amt) : amt;
        e.slowT = Mathf.Max(e.slowT, t);
    }

    List<Vector2> Chain(Enemy first, int n, float jump, float dmg, DmgType type, float stun)
    {
        var hit = new List<Enemy> { first };
        var cur = first;
        for (int i = 1; i < n; i++)
        {
            Enemy best = null; float bd = jump;
            foreach (var e in enemies)
            {
                if (e.dead || hit.Contains(e)) continue;
                float d = Dist(e.x, e.y, cur.x, cur.y);
                if (d < bd) { bd = d; best = e; }
            }
            if (best == null) break;
            hit.Add(best); cur = best;
        }
        var pts = hit.Select(e => new Vector2(e.x, e.y)).ToList();
        foreach (var e in hit) { if (stun > 0) e.stun = Mathf.Max(e.stun, stun); Hurt(e, dmg, type); }
        return pts;
    }

    // ================== БАШНИ ==================
    public TStat Stat(TowerDef T, int lvl, int spec)
    {
        int l = lvl - 1;
        var s = new TStat
        {
            dmg = T.dmg * Mathf.Pow(1.6f, l) * dmgMult, range = T.range * (1 + .12f * l), cd = T.cd * Mathf.Pow(.87f, l),
            splash = T.splash * (1 + .1f * l), slow = T.slow > 0 ? Mathf.Min(.7f, T.slow + .07f * l) : 0, slowT = T.slowT,
            chain = T.chain > 0 ? T.chain + l : 0, jump = 1.9f, stun = T.id == "tesla" ? .25f : 0,
            unitHp = T.unitHp * Mathf.Pow(1.6f, l), multi = 1,
        };
        switch (T.id + spec)
        {
            case "archer1": s.range *= 1.6f; s.dmg *= 2.6f; s.cd *= 1.6f; s.strongest = true; break;
            case "archer2": s.multi = 3; break;
            case "sword1": s.unitHp *= 2; s.regen = .03f; break;
            case "sword2": s.dmg *= 2.2f; s.cd *= .7f; break;
            case "mage1": s.dmg *= 2.2f; s.splash *= 1.5f; break;
            case "mage2": s.curse = 3; s.dmg *= 1.3f; break;
            case "cannon1": s.range *= 1.6f; s.splash *= 1.6f; s.dmg *= 1.6f; s.cd *= 1.3f; break;
            case "cannon2": s.cd *= .33f; s.dmg *= .45f; s.splash *= .7f; break;
            case "frost1": s.freeze = .25f; s.slow = Mathf.Min(.8f, s.slow + .1f); break;
            case "frost2": s.aura = true; s.dmg *= 3f; s.cd = .5f; break;
            case "tesla1": s.chain += 4; s.jump *= 1.4f; break;
            case "tesla2": s.dmg *= 1.9f; s.stun = .9f; break;
        }
        return s;
    }

    TStat Stat(Tower t) => Stat(t.T, t.lvl, t.spec);

    static int UpgCost(Tower t) => t.lvl >= Defs.MAXLVL ? 0 : Mathf.RoundToInt(t.T.cost * Defs.UPG_MULT[t.lvl - 1]);
    static int SellVal(Tower t) => Mathf.RoundToInt(t.spent * .7f);
    static int RepairCost(Tower t) => Mathf.CeilToInt((1 - t.hpK) * t.spent * .35f);
    float TowerMaxHp(Tower t) => t.T.hp * (1 + .5f * (t.lvl - 1)) * (t.spec > 0 ? 1.3f : 1) * (1 + .08f * wave);

    Tower TowerAt(int c, int r)
    {
        foreach (var t in towers) if (t.c == c && t.r == r) return t;
        return null;
    }

    bool CanBuild(int c, int r) => c >= 0 && r >= 0 && c < COLS && r < ROWS && !path.cells.Contains(new Vector2Int(c, r)) && TowerAt(c, r) == null;

    public bool Build(TowerDef T, int c, int r)
    {
        if (!CanBuild(c, r)) return false;
        if (gold < T.cost) { AddText(c + .5f, r, "Мало золота!", BAD); return false; }
        gold -= T.cost;
        var t = new Tower { T = T, c = c, r = r, x = c + .5f, y = r + .5f, spent = T.cost, ang = -Mathf.PI / 2 };
        MakeTowerGO(t);
        towers.Add(t);
        if (T.barracks)
        {
            var rp = path.Nearest(t.x, t.y, out _);
            t.rx = rp.x; t.ry = rp.y;
            for (int i = 0; i < 3; i++)
            {
                var u = new Unit { owner = t, slot = i, x = t.x, y = t.y, moving = true };
                SetPost(u);
                MakeUnitGO(u);
                t.units.Add(u);
            }
            SoldierStats(t, true);
        }
        AddRing(t.x, t.y, .7f, Color.white);
        Sfx.Play("build");
        return true;
    }

    static readonly Vector2[] PostOff = { new Vector2(-.32f, -.15f), new Vector2(.32f, -.15f), new Vector2(0, .28f) };
    static void SetPost(Unit u) { u.hx = u.owner.rx + PostOff[u.slot].x; u.hy = u.owner.ry + PostOff[u.slot].y; }

    void SoldierStats(Tower t, bool full = false)
    {
        var st = Stat(t);
        foreach (var u in t.units)
        {
            float k = full || u.max <= 0 ? 1 : u.hp / u.max;
            u.max = st.unitHp; u.hp = u.max * k;
            u.dmg = st.dmg; u.atkCd = st.cd; u.regen = st.regen;
        }
    }

    public void UpgradeSel()
    {
        var t = sel;
        if (t == null || t.lvl >= Defs.MAXLVL) return;
        int c = UpgCost(t);
        if (gold < c) { AddText(t.x, t.y - .45f, "Мало золота!", BAD); return; }
        gold -= c; t.spent += c; t.lvl++;
        RefreshTowerVisual(t);
        if (t.T.barracks) SoldierStats(t);
        AddRing(t.x, t.y, 1, GOLD, .5f); Burst(t.x, t.y, 14, GOLD, 90);
        AddText(t.x, t.y - .5f, "Уровень " + t.lvl + "!", GOLD);
        Sfx.Play("levelup");
    }

    public void PickSpec(int s)
    {
        var t = sel;
        if (t == null || t.lvl < Defs.MAXLVL || t.spec != 0 || t.T.specs == null) return;
        int c = t.T.SpecCost;
        if (gold < c) { AddText(t.x, t.y - .45f, "Мало золота!", BAD); return; }
        gold -= c; t.spent += c; t.spec = s;
        RefreshTowerVisual(t);
        if (t.T.barracks) SoldierStats(t);
        AddRing(t.x, t.y, 1.3f, GOLD, .7f); Burst(t.x, t.y, 30, GOLD, 140);
        AddText(t.x, t.y - .55f, t.T.specs[s - 1].name + "!", GOLD, 18);
        Sfx.Play("levelup");
    }

    public void SellSel()
    {
        var t = sel;
        if (t == null) return;
        int v = SellVal(t);
        gold += v;
        RemoveTower(t);
        AddText(t.x, t.y - .2f, "+" + v, GOLD); Burst(t.x, t.y, 12, Color.gray);
        Sfx.Play("coin");
        sel = null;
    }

    public void RepairSel()
    {
        var t = sel;
        if (t == null || t.hpK >= 1) return;
        int c = RepairCost(t);
        if (gold < c) { AddText(t.x, t.y - .45f, "Мало золота!", BAD); return; }
        gold -= c; t.hpK = 1;
        AddRing(t.x, t.y, .8f, GOOD, .5f);
        Sfx.Play("build");
    }

    void RemoveTower(Tower t)
    {
        towers.Remove(t);
        foreach (var u in t.units) { Release(u); Destroy(u.go); }
        t.units.Clear();
        Destroy(t.go);
        if (sel == t) sel = null;
    }

    void DamageTower(Tower t, float dmg)
    {
        t.hpK -= dmg / TowerMaxHp(t);
        t.hitT = .12f;
        if (t.hpK <= 0)
        {
            RemoveTower(t);
            towersLost++;
            var sr = sp.Get(Art.Get("rubble"), 18, Color.white);
            sr.transform.position = W(t.x, t.y);
            sr.transform.localScale = Vector3.one * .9f;
            rubble.Add(new Rubble { sr = sr, life = 8 });
            Burst(t.x, t.y, 30, Defs.Hex("#8d6e63"), 160);
            AddText(t.x, t.y - .5f, "Башня разрушена!", BAD, 16);
            shake = Mathf.Max(shake, .35f);
            Sfx.Play("destroy");
        }
    }

    void UpdateTowers(float dt)
    {
        foreach (var t in towers)
        {
            if (t.hitT > 0) t.hitT -= dt;
            if (t.T.mine || t.T.barracks) continue;
            t.cdT -= dt;
            if (t.cdT > 0) continue;
            var st = Stat(t);
            Enemy tg = null;
            tmpList.Clear();
            foreach (var e in enemies)
            {
                if (e.dead || e.d < 0) continue;
                if (Dist(e.x, e.y, t.x, t.y) <= st.range)
                {
                    tmpList.Add(e);
                    if (tg == null || (st.strongest ? e.hp > tg.hp : e.d > tg.d)) tg = e;
                }
            }
            if (tg == null) continue;
            t.cdT = st.cd;
            t.ang = Mathf.Atan2(tg.y - t.y, tg.x - t.x);
            float ox = t.x, oy = t.y - .22f;
            switch (t.T.id)
            {
                case "archer":
                    if (st.multi > 1)
                    {
                        tmpList.Sort((a, b) => b.d.CompareTo(a.d));
                        for (int i = 0; i < Mathf.Min(st.multi, tmpList.Count); i++) Fire(t, st, tmpList[i], ox, oy, 13.9f, "arrow");
                    }
                    else Fire(t, st, tg, ox, oy, st.strongest ? 20f : 13.9f, "arrow");
                    Sfx.Play("arrow", .5f);
                    break;
                case "mage": Fire(t, st, tg, ox, oy, 8.3f, "orb"); Sfx.Play("magic", .45f, .1f); break;
                case "cannon": Fire(t, st, tg, ox, oy, st.range > 4 ? 8f : 6.5f, "ball"); Sfx.Play("cannon", .5f, .1f); break;
                case "frost":
                    if (st.aura)
                    {
                        foreach (var e in tmpList) { SlowE(e, st.slow, st.slowT); Hurt(e, st.dmg, DmgType.Magic); }
                        AddRing(t.x, t.y, st.range, Defs.Hex("#b3e5fc"), .5f);
                        Sfx.Play("ice", .35f, .2f);
                    }
                    else { Fire(t, st, tg, ox, oy, 9.1f, "ice"); Sfx.Play("ice", .3f, .12f); }
                    break;
                case "tesla":
                {
                    var pts = Chain(tg, st.chain, st.jump, st.dmg, DmgType.Magic, st.stun);
                    pts.Insert(0, new Vector2(ox, oy - .13f));
                    AddBolt(pts, .16f, Defs.Hex("#fff59d"), t.spec == 2 ? 3.5f : 2.5f);
                    Sfx.Play("zap", .45f, .1f);
                    break;
                }
            }
        }
    }

    void Fire(Tower t, TStat st, Enemy tg, float ox, float oy, float spd, string kind)
    {
        projs.Add(new Proj
        {
            x = ox, y = oy, tgt = tg, tx = tg.x, ty = tg.y, dmg = st.dmg, type = t.T.type, splash = st.splash,
            slow = st.slow, slowT = st.slowT, curse = st.curse, freeze = st.freeze, spd = spd, kind = kind,
            sr = sp.Get(Art.Get(kind), 2000, Color.white),
        });
    }

    void UpdateProj(float dt)
    {
        for (int i = projs.Count - 1; i >= 0; i--)
        {
            var p = projs[i];
            if (p.tgt != null && !p.tgt.dead) { p.tx = p.tgt.x; p.ty = p.tgt.y; }
            float dx = p.tx - p.x, dy = p.ty - p.y, dd = Mathf.Sqrt(dx * dx + dy * dy), step = p.spd * dt;
            p.ang = Mathf.Atan2(dy, dx);
            if (dd <= step) { Impact(p); sp.Put(p.sr); projs.RemoveAt(i); }
            else { p.x += dx / dd * step; p.y += dy / dd * step; }
        }
    }

    void ApplyOnHit(Proj p, Enemy e)
    {
        if (p.slow > 0) SlowE(e, p.slow, p.slowT);
        if (p.curse > 0) e.curseT = Mathf.Max(e.curseT, p.curse);
        if (p.freeze > 0 && Random.value < p.freeze) e.stun = Mathf.Max(e.stun, 1.2f);
    }

    void Impact(Proj p)
    {
        if (p.splash > 0)
        {
            foreach (var e in enemies)
                if (!e.dead && Dist(e.x, e.y, p.tx, p.ty) <= p.splash) { ApplyOnHit(p, e); Hurt(e, p.dmg, p.type); }
            Color col = p.kind == "ice" ? Defs.Hex("#b3e5fc") : p.kind == "orb" ? (p.curse > 0 ? Defs.Hex("#76ff03") : Defs.Hex("#e1bee7")) : Defs.Hex("#ffab40");
            AddRing(p.tx, p.ty, p.splash, col, .3f);
            Burst(p.tx, p.ty, p.kind == "ball" ? 12 : 6, col, 100);
        }
        else if (p.tgt != null && !p.tgt.dead) { ApplyOnHit(p, p.tgt); Hurt(p.tgt, p.dmg, p.type); }
    }

    // ================== ВРАГИ ==================
    void Spawn(string id, float d)
    {
        var T = Defs.E[id];
        float m = HpMult(Mathf.Max(1, wave));
        var pos = PosAt(d);
        var e = new Enemy { id = nid++, T = T, hp = T.hp * m, max = T.hp * m, d = d, x = pos.x, y = pos.y };
        if (T.fly) flySpawned++;
        MakeEnemyGO(e);
        pending.Add(e);
    }

    void FlushSpawns()
    {
        if (pending.Count == 0) return;
        enemies.AddRange(pending);
        pending.Clear();
    }

    void UpdateEnemies(float dt)
    {
        float atkMul = 1 + wave * .08f;
        foreach (var e in enemies)
        {
            if (e.dead) continue;
            e.flash -= dt;
            if (e.slowT > 0) e.slowT -= dt;
            if (e.curseT > 0) e.curseT -= dt;
            float spd = e.T.spd;
            float sl = e.slowT > 0 ? e.slowA : 0;
            if (freezeT > 0) sl = Mathf.Max(sl, .7f);
            if (e.T.boss) sl *= .5f;
            spd *= 1 - sl;
            if (e.stun > 0) { e.stun -= dt; spd = 0; }
            else
            {
                // драка с бойцом / героем
                var b = e.blocker;
                if (b != null && (b.dead || b.moving)) { e.blocker = null; b = null; }
                bool fighting = false;
                if (!e.T.fly && b != null && Dist(e.x, e.y, b.x, b.y) < .62f)
                {
                    spd = 0; fighting = true;
                    e.atkT -= dt;
                    if (e.atkT <= 0 && e.T.atk > 0) { e.atkT = 1; DamageUnit(b, e.T.atk * atkMul); Sfx.Play("hit", .4f, .08f); }
                }
                // ломатели башен
                if (!fighting && e.T.breaker && e.d > 0)
                {
                    if (e.rageTower == null && !e.rageUsed)
                        foreach (var t in towers)
                            if (Dist(e.x, e.y, t.x, t.y) < 1.2f) { e.rageTower = t; e.rageT = e.T.boss ? 6 : 4; e.rageUsed = true; break; }
                    if (e.rageTower != null)
                    {
                        var t = e.rageTower;
                        e.rageT -= dt;
                        if (!towers.Contains(t) || e.rageT <= 0) e.rageTower = null;
                        else
                        {
                            spd = 0;
                            e.atkT -= dt;
                            if (e.atkT <= 0)
                            {
                                e.atkT = 1;
                                AddSwing(e.x, e.y, Mathf.Atan2(t.y - e.y, t.x - e.x), .55f, .18f, Defs.Hex("#ff5252"));
                                DamageTower(t, e.T.atk * atkMul);
                                Sfx.Play("hit", .5f, .08f);
                            }
                        }
                    }
                }
            }
            e.d += spd * dt;
            var p = PosAt(e.d); e.x = p.x; e.y = p.y;
            if (e.T.heal)
            {
                e.healT -= dt;
                if (e.healT <= 0)
                {
                    e.healT = 1.5f;
                    bool any = false;
                    foreach (var o in enemies)
                        if (!o.dead && o != e && o.hp < o.max && Dist(o.x, o.y, e.x, e.y) < 1.6f) { o.hp = Mathf.Min(o.max, o.hp + o.max * .08f); any = true; }
                    if (any) AddRing(e.x, e.y, 1.6f, GOOD, .5f);
                }
            }
            if (e.T.summon != null && e.d > .5f && e.stun <= 0)
            {
                e.sumT -= dt;
                if (e.sumT <= 0)
                {
                    e.sumT = e.T.summonCd;
                    for (int i = 0; i < e.T.summonN; i++) Spawn(e.T.summon, Mathf.Max(0, e.d - .4f - .3f * i));
                    AddRing(e.x, e.y, 1.2f, Defs.Hex("#d500f9"), .5f);
                    Sfx.Play("summon", .5f, .2f);
                }
            }
            if (e.y >= Defs.RED_Y)
            {
                e.dead = true;
                if (shieldT > 0)
                {
                    AddText(e.x, Defs.RED_Y - .35f, "Щит!", Defs.Hex("#90caf9"), 16);
                    Burst(e.x, Defs.RED_Y, 12, Defs.Hex("#90caf9"));
                }
                else
                {
                    lives -= e.T.dmg;
                    shake = Mathf.Max(shake, e.T.boss ? .8f : .3f);
                    AddText(e.x, Defs.RED_Y - .35f, "-" + e.T.dmg + " жизн.", Defs.Hex("#ff5252"), 18);
                    Burst(e.x, Defs.RED_Y, 16, Defs.Hex("#ff5252"));
                    Sfx.Play("leak", .7f, .15f);
                    if (lives <= 0 && !over) { lives = 0; GameOver(); }
                }
            }
        }
        for (int i = enemies.Count - 1; i >= 0; i--)
            if (enemies[i].dead) { Destroy(enemies[i].go); enemies.RemoveAt(i); }
    }

    // ================== БОЙЦЫ И ГЕРОЙ ==================
    static float HeroMax(HeroDef H, int lv) => H.hp * (1 + .2f * (lv - 1));
    static float HeroDmg(HeroDef H, int lv) => H.dmg * (1 + .22f * (lv - 1));
    int heroHits, flySpawned;
    static int XpNeed(int lv) => Mathf.RoundToInt(30 * Mathf.Pow(lv, 1.6f));

    void CreateHero(int lv)
    {
        var home = PosAt(path.dRed - 1.2f);
        var H = Defs.Hero(Meta.SelectedHero);
        hero = new Unit { isHero = true, H = H, level = Mathf.Min(lv, Defs.HERO_MAXLVL), x = home.x, y = home.y, hx = home.x, hy = home.y, atkCd = H.atkCd };
        hero.max = HeroMax(H, hero.level); hero.hp = hero.max; hero.dmg = HeroDmg(H, hero.level);
        heroHits = 0;
        // кнопка W называется по способности выбранного героя
        Defs.Abilities[1].name = H.abil; Defs.Abilities[1].desc = H.abilDesc;
        MakeUnitGO(hero);
    }

    void HeroXp(float xp)
    {
        var h = hero;
        if (h == null || h.level >= Defs.HERO_MAXLVL) return;
        h.xp += xp;
        while (h.level < Defs.HERO_MAXLVL && h.xp >= XpNeed(h.level))
        {
            h.xp -= XpNeed(h.level);
            h.level++;
            h.max = HeroMax(h.H, h.level);
            h.hp = Mathf.Min(h.max, h.hp + h.max * .4f);
            h.dmg = HeroDmg(h.H, h.level);
            AddText(h.x, h.y - .8f, h.H.name + ": уровень " + h.level + "!", GOLD, 16);
            AddRing(h.x, h.y, 1.2f, GOLD, .6f);
            Sfx.Play("levelup");
        }
    }

    bool MoveTo(Unit u, float tx, float ty, float step, float stop)
    {
        float dx = tx - u.x, dy = ty - u.y, d = Mathf.Sqrt(dx * dx + dy * dy);
        if (d <= stop + step)
        {
            if (d > stop) { float k = (d - stop) / d; u.x += dx * k; u.y += dy * k; }
            return true;
        }
        u.x += dx / d * step; u.y += dy / d * step;
        return false;
    }

    void Release(Unit u)
    {
        foreach (var e in enemies) if (e.blocker == u) e.blocker = null;
        foreach (var e in pending) if (e.blocker == u) e.blocker = null;
        u.target = null;
    }

    Enemy FindTarget(Unit u, float radius)
    {
        Enemy best = null; float bd = radius;
        foreach (var e in enemies)
        {
            if (e.dead || e.T.fly || e.d <= 0) continue;
            if (e.blocker != null && e.blocker != u) continue;
            float d = Dist(e.x, e.y, u.hx, u.hy);
            if (d < bd) { bd = d; best = e; }
        }
        return best;
    }

    void DamageUnit(Unit u, float dmg)
    {
        if (u.dead) return;
        u.hp -= dmg; u.hitT = .12f;
        if (u.hp <= 0) KillUnit(u);
    }

    void KillUnit(Unit u)
    {
        u.dead = true; u.hp = 0;
        Release(u);
        u.respawnT = u.isHero ? u.H.respawn : 10;
        u.go.SetActive(false);
        Burst(u.x, u.y, u.isHero ? 30 : 10, u.isHero ? GOLD : Defs.Hex("#90caf9"));
        if (u.isHero)
        {
            tombX = u.x; tombY = u.y;
            if (dragging) dragging = false;
            Banner(u.H.name + " пал(а)! Вернётся через " + Mathf.RoundToInt(u.H.respawn) + " сек", BAD);
            Sfx.Play("defeat", .5f);
        }
    }

    void Revive(Unit u)
    {
        u.dead = false; u.hp = u.max; u.target = null;
        u.go.SetActive(true);
        if (u.isHero)
        {
            var g = PosAt(path.dRed - .3f);
            u.x = g.x; u.y = g.y;
            AddText(u.x, u.y - .8f, u.H.name + " вернулся!", GOLD, 16);
        }
        else { u.x = u.owner.x; u.y = u.owner.y; }
        u.moving = true;
    }

    void UpdateUnits(float dt)
    {
        foreach (var t in towers)
            if (t.T.barracks)
            {
                float engage = Stat(t).range;
                foreach (var u in t.units) UpdateUnit(u, dt, engage);
            }
        if (hero != null) UpdateHero(hero, dt);
    }

    /// <summary>Герой: пеший или летающий, ближний бой или стрельба.</summary>
    void UpdateHero(Unit u, float dt)
    {
        var H = u.H;
        if (u.dead) { u.respawnT -= dt; if (u.respawnT <= 0) Revive(u); return; }
        u.hitT -= dt; u.atkT -= dt;
        if (u.target == null) u.hp = Mathf.Min(u.max, u.hp + u.max * .02f * dt);
        float spd = H.speed;
        if (u.target != null && (u.target.dead || (u.target.T.fly && !H.hitsAir))) Release(u);
        if (u.moving)
        {
            if (u.target != null) Release(u);
            if (MoveTo(u, u.hx, u.hy, spd * dt, .02f)) u.moving = false;
            return;
        }
        if (H.range > 0)
        {
            // стрелок стоит на точке и бьёт всё в радиусе
            MoveTo(u, u.hx, u.hy, spd * dt, .02f);
            if (u.atkT > 0) return;
            Enemy tg = null;
            foreach (var e in enemies)
            {
                if (e.dead || e.d <= 0 || (e.T.fly && !H.hitsAir) || Dist(e.x, e.y, u.x, u.y) > H.range) continue;
                if (tg == null || e.d > tg.d) tg = e;
            }
            if (tg == null) return;
            u.atkT = H.atkCd;
            heroHits++;
            projs.Add(new Proj
            {
                x = u.x, y = u.y - .3f, tgt = tg, tx = tg.x, ty = tg.y, dmg = u.dmg, type = DmgType.True, splash = H.splash,
                spd = H.shot == "arrow" ? 15f : 9f, kind = H.shot, sr = sp.Get(Art.Get(H.shot), 2000, Color.white),
            });
            Sfx.Play(H.shot == "arrow" ? "arrow" : "magic", .45f, .1f);
            return;
        }
        float engage = 1.9f;
        if (u.target != null && Dist(u.target.x, u.target.y, u.hx, u.hy) > engage + .8f) Release(u);
        if (u.target == null)
        {
            Enemy best = null; float bd = engage;
            foreach (var e in enemies)
            {
                if (e.dead || e.d <= 0 || (e.T.fly && !H.hitsAir)) continue;
                if (e.blocker != null && e.blocker != u) continue;
                float d = Dist(e.x, e.y, u.hx, u.hy);
                if (d < bd) { bd = d; best = e; }
            }
            if (best != null) { u.target = best; if (H.blocks > 0 && !best.T.fly) best.blocker = u; }
        }
        if (u.target != null)
        {
            var e = u.target;
            if (Dist(u.x, u.y, e.x, e.y) > .45f) MoveTo(u, e.x, e.y, spd * dt, .4f);
            else if (u.atkT <= 0)
            {
                u.atkT = H.atkCd;
                heroHits++;
                int blocked = 0;
                foreach (var o in enemies) if (o.blocker == u) blocked++;
                float reach = H.splash > 0 ? H.splash : .85f;
                int hits = 0, maxHits = H.splash > 0 ? 99 : 3;
                foreach (var o in enemies)
                {
                    if (o.dead || (o.T.fly && !H.hitsAir) || Dist(o.x, o.y, e.x, e.y) > reach) continue;
                    if (!o.T.fly && o.blocker == null && blocked < H.blocks) { o.blocker = u; blocked++; }
                    Hurt(o, u.dmg, DmgType.True);
                    if (++hits >= maxHits) break;
                }
                if (H.splash > 0) AddRing(e.x, e.y, H.splash, H.col, .25f);
                AddSwing(u.x, u.y, Mathf.Atan2(e.y - u.y, e.x - u.x), .8f, .15f, H.col);
                Sfx.Play("sword", .45f, .08f);
            }
        }
        else MoveTo(u, u.hx, u.hy, spd * dt, .02f);
    }

    void UpdateUnit(Unit u, float dt, float engage)
    {
        if (u.dead) { u.respawnT -= dt; if (u.respawnT <= 0) Revive(u); return; }
        u.hitT -= dt; u.atkT -= dt;
        if (u.regen > 0) u.hp = Mathf.Min(u.max, u.hp + u.max * u.regen * dt);
        if (u.isHero && u.target == null) u.hp = Mathf.Min(u.max, u.hp + u.max * .02f * dt);
        float spd = u.isHero ? 3.2f : 2.2f;
        if (u.target != null && (u.target.dead || u.target.T.fly)) Release(u);
        if (u.moving)
        {
            if (u.target != null) Release(u);
            if (MoveTo(u, u.hx, u.hy, spd * dt, .02f)) u.moving = false;
            return;
        }
        if (u.target != null && Dist(u.target.x, u.target.y, u.hx, u.hy) > engage + .8f) Release(u);
        if (u.target == null)
        {
            var e = FindTarget(u, engage);
            if (e != null) { u.target = e; e.blocker = u; }
        }
        if (u.target != null)
        {
            var e = u.target;
            if (Dist(u.x, u.y, e.x, e.y) > .45f) MoveTo(u, e.x, e.y, spd * dt, .4f);
            else if (u.atkT <= 0)
            {
                u.atkT = u.atkCd;
                if (u.isHero)
                {
                    int blocked = 0;
                    foreach (var o in enemies) if (o.blocker == u) blocked++;
                    int hits = 0;
                    foreach (var o in enemies)
                    {
                        if (o.dead || o.T.fly || Dist(o.x, o.y, u.x, u.y) > .85f) continue;
                        if (o.blocker == null && blocked < 3) { o.blocker = u; blocked++; }
                        Hurt(o, u.dmg, DmgType.True);
                        if (++hits >= 3) break;
                    }
                }
                else Hurt(e, u.dmg, DmgType.Phys);
                AddSwing(u.x, u.y, Mathf.Atan2(e.y - u.y, e.x - u.x), u.isHero ? .8f : .5f, .15f, u.isHero ? GOLD : Color.white);
                Sfx.Play("sword", .45f, .08f);
            }
        }
        else MoveTo(u, u.hx, u.hy, spd * dt, .02f);
    }

    // ---------- перетаскивание героя ----------
    bool TryGrabHero(float lx, float ly)
    {
        if (hero == null || hero.dead || Dist(lx, ly, hero.x, hero.y) > .65f) return false;
        dragging = true; dragMoved = false; dragStart = new Vector2(lx, ly);
        return true;
    }

    void DragHero(float lx, float ly)
    {
        if (dragging && Dist(lx, ly, dragStart.x, dragStart.y) > .25f) dragMoved = true;
    }

    void ReleaseHero(float lx, float ly)
    {
        if (!dragging) return;
        dragging = false;
        if (hero == null || hero.dead) return;
        if (!dragMoved) { selHero = true; sel = null; place = null; ability = null; return; }
        SendHero(lx, ly);
    }

    void SendHero(float x, float y)
    {
        x = Mathf.Clamp(x, .3f, COLS - .3f); y = Mathf.Clamp(y, .3f, Defs.RED_Y - .25f);
        hero.hx = x; hero.hy = y;
        Release(hero);
        hero.moving = true;
        AddRing(x, y, .5f, GOLD, .5f);
        Sfx.Play("click");
    }

    // ================== СПЕЦСРЕДСТВА ==================
    public bool UseAbility(AbilityDef a, float x, float y)
    {
        if (abCd[a.id] > 0 || over) return false;
        float sc = AbilScale();
        switch (a.id)
        {
            case "tesla":
            {
                Enemy first = null; float bd = 2.5f;
                foreach (var e in enemies) { float d = Dist(e.x, e.y, x, y); if (!e.dead && d < bd) { bd = d; first = e; } }
                if (first == null) { AddText(x, y, "Нет цели", BAD); return false; }
                var pts = Chain(first, 10, 2.6f, 160 * sc, DmgType.True, 1.5f);
                pts.Insert(0, new Vector2(pts[0].x + .65f, -.5f));
                AddBolt(pts, .45f, Defs.Hex("#80d8ff"), 5);
                for (int i = 1; i < pts.Count; i++) Burst(pts[i].x, pts[i].y, 8, Defs.Hex("#80d8ff"), 140);
                shake = .25f;
                Sfx.Play("thunder");
                break;
            }
            case "slam":
            {
                if (hero == null || hero.dead) { AddText(COLS / 2f, ROWS / 2f, "Герой ещё не вернулся", BAD); return false; }
                var HD = hero.H;
                float pw = (120 + 20 * hero.level) * sc * HD.abilMul;
                foreach (var e in enemies)
                {
                    if (e.dead) continue;
                    bool inR = Dist(e.x, e.y, hero.x, hero.y) <= HD.abilR && (!e.T.fly || HD.hitsAir);
                    bool air = HD.abilAirOnly && e.T.fly;
                    if (!inR && !air) continue;
                    e.stun = Mathf.Max(e.stun, HD.abilStun);
                    Hurt(e, pw, DmgType.True);
                    if (air) { AddBolt(new List<Vector2> { new Vector2(e.x + .3f, -.5f), new Vector2(e.x, e.y) }, .35f, HD.col, 3.5f); Burst(e.x, e.y, 8, HD.col, 120); }
                }
                AddRing(hero.x, hero.y, HD.abilR, HD.col, .5f); AddRing(hero.x, hero.y, HD.abilR * .6f, GOLD, .35f);
                Burst(hero.x, hero.y, 40, HD.col, 220); Burst(hero.x, hero.y, 15, HD.fly ? Color.white : Defs.Hex("#6d4c41"), 120);
                shake = .4f;
                Sfx.Play("slam");
                break;
            }
            case "freeze":
                freezeT = 6;
                foreach (var e in enemies) Burst(e.x, e.y, 4, Defs.Hex("#e1f5fe"), 60);
                Banner("Заморозка!", Defs.Hex("#b3e5fc"));
                Sfx.Play("freeze");
                break;
            case "air":
            {
                var pl = new Plane { x = -2.6f, y = y, dmg = 120 * sc };
                for (float dx = -4; dx <= 4.001f; dx += .8f) pl.drops.Add(x + dx);
                pl.shadow = sp.Get(Art.Get("dot"), 2190, new Color(0, 0, 0, .25f));
                pl.sr = sp.Get(Art.Get("plane"), 2200, Color.white);
                planes.Add(pl);
                Banner("Авиаудар!", Defs.Hex("#ffcc80"));
                Sfx.Play("plane");
                break;
            }
            case "meteor":
            {
                var m = new Meteor { x = x, y = y, t = 1.4f, T = 1.4f, dmg = 700 * sc, r = 1.9f };
                m.shadow = sp.Get(Art.Get("dot"), 2180, new Color(0, 0, 0, .2f));
                m.rock = sp.Get(Art.Get("meteor"), 2210, Color.white);
                m.target = lp.Get(2185);
                meteors.Add(m);
                break;
            }
            case "repair":
            {
                bool any = lives < maxLives || towers.Any(t => t.hpK < 1);
                if (!any) { AddText(COLS / 2f, Defs.RED_Y - .65f, "Всё и так целое", Color.gray); return false; }
                lives = Mathf.Min(maxLives, lives + 5);
                foreach (var t in towers) { if (t.hpK < 1) AddRing(t.x, t.y, .7f, GOOD, .5f); t.hpK = 1; }
                AddText(COLS / 2f, Defs.RED_Y - .65f, "+5 жизней, башни починены", GOOD, 20);
                Burst(COLS / 2f, Defs.RED_Y, 40, GOOD, 200);
                Sfx.Play("levelup");
                break;
            }
        }
        abCd[a.id] = a.cd * cdMult;
        return true;
    }

    // ================== СУПЕРТОВАРЫ ==================
    public void UseItem(ItemDef it)
    {
        if (!started || over || Meta.Items(it.id) <= 0) return;
        switch (it.id)
        {
            case "nuke":
                foreach (var e in enemies)
                {
                    if (e.dead) continue;
                    if (e.T.boss) { e.hp = Mathf.Max(1, e.hp - e.max * .4f); e.flash = .3f; }
                    else Kill(e);
                }
                nukeFlash = 1; shake = 1;
                Banner("ЯДЕРНЫЙ УДАР!", ORANGE);
                Sfx.Play("nuke");
                break;
            case "goldrain":
            {
                int g = 300 + 30 * wave;
                gold += g;
                for (int i = 0; i < 60; i++) Burst(Random.value * COLS, Random.value * ROWS * .7f, 1, GOLD, 30, 4);
                Banner("Золотой дождь! +" + g, GOLD);
                Sfx.Play("coin"); Sfx.Play("victory", .5f);
                break;
            }
            case "shield":
                shieldT = 25;
                Banner("Божественный щит на 25 сек!", Defs.Hex("#90caf9"));
                Sfx.Play("levelup");
                break;
            case "timestop":
                foreach (var e in enemies) e.stun = Mathf.Max(e.stun, e.T.boss ? 4 : 8);
                timeStopFx = 1;
                Banner("Время остановлено!", Defs.Hex("#b388ff"));
                Sfx.Play("freeze");
                break;
        }
        Meta.AddItem(it.id, -1);
    }

    void Explode(float x, float y, float r, float dmg, float stun)
    {
        foreach (var e in enemies)
            if (!e.dead && Dist(e.x, e.y, x, y) <= r) { if (stun > 0) e.stun = Mathf.Max(e.stun, stun); Hurt(e, dmg, DmgType.True); }
        AddRing(x, y, r, Defs.Hex("#ff9100"), .45f); AddRing(x, y, r * .6f, Defs.Hex("#ffee58"), .3f);
        Burst(x, y, Mathf.RoundToInt(r * 46 / 3), Defs.Hex("#ff6d00"), 200); Burst(x, y, 8, Defs.Hex("#424242"), 80);
        Sfx.Play("explode", .6f, .1f);
    }

    void UpdateSpecials(float dt)
    {
        for (int i = planes.Count - 1; i >= 0; i--)
        {
            var p = planes[i];
            p.x += 16.5f * dt;
            while (p.i < p.drops.Count && p.x >= p.drops[p.i])
            {
                var b = new Bomb { x = p.drops[p.i], y = p.y, t = .35f, T = .35f, dmg = p.dmg, r = 1.1f };
                b.shadow = sp.Get(Art.Get("dot"), 2170, new Color(0, 0, 0, .3f));
                b.sr = sp.Get(Art.Get("bomb"), 2175, Color.white);
                bombs.Add(b);
                p.i++;
            }
            if (p.x > COLS + 3) { sp.Put(p.sr); sp.Put(p.shadow); planes.RemoveAt(i); }
        }
        for (int i = bombs.Count - 1; i >= 0; i--)
        {
            var b = bombs[i];
            b.t -= dt;
            if (b.t <= 0)
            {
                Explode(b.x, b.y, b.r, b.dmg, 0);
                shake = Mathf.Max(shake, .15f);
                sp.Put(b.sr); sp.Put(b.shadow); bombs.RemoveAt(i);
            }
        }
        for (int i = meteors.Count - 1; i >= 0; i--)
        {
            var m = meteors[i];
            m.t -= dt;
            if (m.t <= 0)
            {
                Explode(m.x, m.y, m.r, m.dmg, 1.2f);
                Burst(m.x, m.y, 50, Defs.Hex("#ff3d00"), 300);
                shake = .7f;
                Sfx.Play("explode");
                sp.Put(m.rock); sp.Put(m.shadow); lp.Put(m.target); meteors.RemoveAt(i);
            }
        }
        if (freezeT > 0) freezeT -= dt;
        foreach (var k in abCd.Keys.ToList()) if (abCd[k] > 0) abCd[k] = Mathf.Max(0, abCd[k] - dt);
    }

    // ================== ЭФФЕКТЫ ==================
    void UpdateFx(float dt)
    {
        float damp = Mathf.Pow(.92f, dt * 60);
        for (int i = parts.Count - 1; i >= 0; i--)
        {
            var p = parts[i];
            p.vy += p.grav * dt;
            p.x += p.vx * dt; p.y += p.vy * dt; p.vx *= damp; if (p.grav == 0) p.vy *= damp; p.life -= dt;
            if (p.life <= 0) { sp.Put(p.sr); parts.RemoveAt(i); }
        }
        for (int i = texts.Count - 1; i >= 0; i--)
        {
            texts[i].y -= 30f / 46f * dt; texts[i].life -= dt;
            if (texts[i].life <= 0) texts.RemoveAt(i);
        }
        for (int i = bolts.Count - 1; i >= 0; i--)
        {
            bolts[i].life -= dt;
            if (bolts[i].life <= 0) { lp.Put(bolts[i].a); lp.Put(bolts[i].b); bolts.RemoveAt(i); }
        }
        for (int i = rings.Count - 1; i >= 0; i--)
        {
            rings[i].life -= dt;
            if (rings[i].life <= 0) { lp.Put(rings[i].lr); rings.RemoveAt(i); }
        }
        for (int i = swings.Count - 1; i >= 0; i--)
        {
            swings[i].life -= dt;
            if (swings[i].life <= 0) { lp.Put(swings[i].lr); swings.RemoveAt(i); }
        }
        for (int i = rubble.Count - 1; i >= 0; i--)
        {
            rubble[i].life -= dt;
            if (rubble[i].life <= 0) { sp.Put(rubble[i].sr); rubble.RemoveAt(i); }
        }
        if (shake > 0) shake -= dt;
        if (bannerLife > 0) bannerLife -= dt;
        if (nukeFlash > 0) nukeFlash -= dt * .8f;
        if (timeStopFx > 0) timeStopFx -= dt * .15f;
    }

    void ClearAll()
    {
        foreach (var e in enemies) Destroy(e.go);
        enemies.Clear();
        foreach (var e in pending) Destroy(e.go);
        pending.Clear();
        foreach (var t in towers) { foreach (var u in t.units) Destroy(u.go); Destroy(t.go); }
        towers.Clear();
        if (hero != null) { Destroy(hero.go); hero = null; }
        if (sp == null) return;
        foreach (var p in projs) sp.Put(p.sr);
        projs.Clear();
        foreach (var p in parts) sp.Put(p.sr);
        parts.Clear();
        texts.Clear();
        foreach (var b in bolts) { lp.Put(b.a); lp.Put(b.b); }
        bolts.Clear();
        foreach (var r in rings) lp.Put(r.lr);
        rings.Clear();
        foreach (var s in swings) lp.Put(s.lr);
        swings.Clear();
        foreach (var p in planes) { sp.Put(p.sr); sp.Put(p.shadow); }
        planes.Clear();
        foreach (var b in bombs) { sp.Put(b.sr); sp.Put(b.shadow); }
        bombs.Clear();
        foreach (var m in meteors) { sp.Put(m.rock); sp.Put(m.shadow); lp.Put(m.target); }
        meteors.Clear();
        foreach (var r in rubble) sp.Put(r.sr);
        rubble.Clear();
    }

    // ================== ВВОД (вызывается из OnGUI) ==================
    void ClickMap(float lx, float ly)
    {
        if (!started || over) return;
        if (ability != null) { if (UseAbility(ability, lx, ly)) ability = null; return; }
        int c = Mathf.FloorToInt(lx), r = Mathf.FloorToInt(ly);
        var t = TowerAt(c, r);
        if (t != null) { sel = t; place = null; selHero = false; Sfx.Play("click"); return; }
        if (place != null) { Build(place, c, r); return; }
        sel = null; selHero = false;
    }

    void Cancel() { place = null; ability = null; sel = null; selHero = false; }

    void SelectTowerType(TowerDef T)
    {
        ability = null; sel = null; selHero = false;
        place = place == T ? null : T;
        Sfx.Play("click");
    }

    void PressAbility(AbilityDef a)
    {
        if (!started || over || abCd[a.id] > 0) return;
        place = null; sel = null; selHero = false;
        if (a.target) ability = ability == a ? null : a;
        else { ability = null; UseAbility(a, 0, 0); }
    }

    bool HandleKey(KeyCode k)
    {
        if (k == KeyCode.M) { Sfx.I?.ToggleMusic(); return true; }
        if (k == KeyCode.N) { Sfx.I?.ToggleSound(); return true; }
        if (overlay != Overlay.None || !started || over) return false;
        foreach (var T in Defs.Towers) if (T.key == k) { SelectTowerType(T); return true; }
        foreach (var a in Defs.Abilities) if (a.key == k) { PressAbility(a); return true; }
        foreach (var it in Defs.Items) if (it.key == k) { UseItem(it); return true; }
        switch (k)
        {
            case KeyCode.Space: StartWave(); return true;
            case KeyCode.Escape: Cancel(); return true;
            case KeyCode.U: UpgradeSel(); return true;
            case KeyCode.X: SellSel(); return true;
            case KeyCode.P: paused = !paused; return true;
        }
        return false;
    }
}
