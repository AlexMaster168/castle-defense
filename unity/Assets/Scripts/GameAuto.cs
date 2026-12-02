using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEngine;

/// <summary>
/// Автотест: запусти билд с ключами  -autotest -shots &lt;папка&gt;
/// Бот проходит магазин, уровень 1 целиком и кусок уровня 4, делает скриншоты и закрывает игру. В обычной игре не активен.
/// </summary>
public partial class Game
{
    bool autotest, forceHover;
    string shotDir;
    int atFrame, atStage, lastLoggedWave = -1, botBuilt;
    float atReal, waitT, castTime = -1, botAbilT, unselT;
    bool stormDone, dragDone, shotBoss, shotBarracks, shotNuke, shotEnd, shotLava;
    List<Vector2Int> botSpots, botMineSpots;
    static readonly string[] BotTypes = { "archer", "sword", "mage", "cannon", "frost", "tesla", "archer", "mage", "sword", "tesla", "cannon", "mage" };

    void AutotestInit()
    {
        var args = System.Environment.GetCommandLineArgs();
        autotest = args.Contains("-autotest");
        if (!autotest) return;
        int i = System.Array.IndexOf(args, "-shots");
        shotDir = i >= 0 && i + 1 < args.Length ? args[i + 1] : Application.persistentDataPath;
        Directory.CreateDirectory(shotDir);
        Application.runInBackground = true;
        Meta.ResetAll();
        Debug.Log("[AT] autotest start, shots -> " + shotDir);
    }

    /// <summary>Проверка карт: дорога в пределах поля, без пересечений, хватает мест под башни.</summary>
    void ValidateLevels()
    {
        for (int li = 0; li < Defs.Levels.Length; li++)
        {
            var L = Defs.Levels[li];
            var p = new PathData(L.wp);
            var visits = new Dictionary<Vector2Int, int>();
            for (int i = 0; i < L.wp.Length - 1; i++)
            {
                var a = L.wp[i]; var b = L.wp[i + 1];
                if (a.x != b.x && a.y != b.y) Debug.Log($"[AT] LEVEL BAD {li}: diagonal segment {a}->{b}");
                int dc = System.Math.Sign(b.x - a.x), dr = System.Math.Sign(b.y - a.y);
                var c = a; if (i > 0) c += new Vector2Int(dc, dr);
                while (true) { visits[c] = visits.TryGetValue(c, out var v) ? v + 1 : 1; if (c == b) break; c += new Vector2Int(dc, dr); }
            }
            int cross = visits.Count(kv => kv.Value > 1 && kv.Key.y >= 0 && kv.Key.y < ROWS);
            bool inside = L.wp.All(w => w.x >= 0 && w.x < COLS && w.y >= -1 && w.y <= ROWS);
            bool ends = L.wp[0].y == -1 && L.wp[L.wp.Length - 1].y == ROWS;
            int spots = 0;
            for (int c = 0; c < COLS; c++)
                for (int r = 0; r < ROWS - 1; r++)
                {
                    if (p.cells.Contains(new Vector2Int(c, r))) continue;
                    bool near = false;
                    foreach (var pc in p.cells) if (Mathf.Max(Mathf.Abs(pc.x - c), Mathf.Abs(pc.y - r)) == 1) { near = true; break; }
                    if (near) spots++;
                }
            bool ok = cross == 0 && inside && ends && spots >= 40;
            Debug.Log($"[AT] level {li} '{L.name}' {L.theme}: {(ok ? "OK" : "BAD")} len {p.total:0} cells {p.cells.Count} cross {cross} inside {inside} ends {ends} roadside spots {spots}");
            LevelBackground(li);
        }
    }

    void Shot(string name)
    {
        string p = Path.Combine(shotDir, name + ".png");
        ScreenCapture.CaptureScreenshot(p);
        Debug.Log("[AT] screenshot " + p);
    }

    void BotPrepare()
    {
        var rnd = new System.Random(42 + levelIdx);
        botSpots = new List<Vector2Int>(); botMineSpots = new List<Vector2Int>();
        for (int c = 0; c < COLS; c++)
            for (int r = 0; r < ROWS - 1; r++)
            {
                if (!CanBuild(c, r)) continue;
                int near = 99;
                foreach (var pc in path.cells) near = Mathf.Min(near, Mathf.Max(Mathf.Abs(pc.x - c), Mathf.Abs(pc.y - r)));
                if (near == 1) botSpots.Add(new Vector2Int(c, r));
                else if (near >= 3) botMineSpots.Add(new Vector2Int(c, r));
            }
        botSpots = botSpots.OrderBy(_ => rnd.Next()).ToList();
        botBuilt = 0;
        Debug.Log($"[AT] level {levelIdx} '{level.name}': spots {botSpots.Count}, mine spots {botMineSpots.Count}");
    }

    void BotTick(float dt)
    {
        for (int g = 0; g < 10; g++)
        {
            bool wantMine = botBuilt % 7 == 3 && botMineSpots.Count > 0;
            var T = wantMine ? Defs.Towers.First(x => x.mine) : Defs.Towers.First(x => x.id == BotTypes[botBuilt % BotTypes.Length]);
            if (botBuilt < 26 && gold >= T.cost)
            {
                var list = wantMine ? botMineSpots : botSpots;
                var spot = list.FirstOrDefault(p => CanBuild(p.x, p.y));
                if (spot == default || !Build(T, spot.x, spot.y)) { botBuilt++; continue; }
                list.Remove(spot);
                botBuilt++;
                continue;
            }
            // ремонт
            var hurt = towers.FirstOrDefault(t => t.hpK < .5f && gold >= RepairCost(t));
            if (hurt != null) { var k = sel; sel = hurt; RepairSel(); sel = k; continue; }
            // специализация
            var sp4 = towers.FirstOrDefault(t => t.lvl >= Defs.MAXLVL && t.spec == 0 && t.T.specs != null && gold >= t.T.SpecCost);
            if (sp4 != null) { var k = sel; sel = sp4; PickSpec(1 + towers.IndexOf(sp4) % 2); sel = k; continue; }
            // прокачка
            var up = towers.Where(t => t.lvl < Defs.MAXLVL).OrderBy(t => t.lvl).FirstOrDefault();
            if (up != null && gold >= UpgCost(up) && (botBuilt >= 26 || gold > 320)) { var k = sel; sel = up; UpgradeSel(); sel = k; continue; }
            break;
        }
        if (!inWave && autoT <= 0) StartWave();
        if (castTime >= 0)
        {
            botAbilT -= dt * speed;
            if (botAbilT <= 0 && enemies.Count > 0)
            {
                botAbilT = 6;
                var e = enemies[0];
                foreach (var a in Defs.Abilities) UseAbility(a, e.x, e.y);
            }
        }
    }

    void AutotestUpdate(float dt)
    {
        if (!autotest) return;
        atFrame++;
        atReal += dt;
        if (atReal > 900) { Debug.Log("[AT] TIMEOUT"); Application.Quit(1); return; }
        if (unselT > 0) { unselT -= dt; if (unselT <= 0) { sel = null; forceHover = false; } }

        switch (atStage)
        {
            case 0:
                // состояние меняем за кадр до снимка, иначе скрин ловит следующий экран
                if (atFrame == 50) { ValidateLevels(); Shot("01_menu"); }
                if (atFrame == 52) { Meta.Unlocked = 99; menuPage = 3; }
                if (atFrame == 62) Shot("01b_chapter4");
                if (atFrame == 64) menuPage = 4;
                if (atFrame == 74) Shot("01c_chapter5");
                if (atFrame == 76) { Meta.Crystals += 600; Meta.BuyHero(Defs.Hero("archer")); Meta.BuyHero(Defs.Hero("valk")); Meta.SelectedHero = "valk"; heroesBack = Overlay.Menu; overlay = Overlay.Heroes; }
                if (atFrame == 86) Shot("01d_heroes");
                if (atFrame == 88) OpenStory(12);
                if (atFrame == 98) Shot("01e_story");
                if (atFrame == 100) { Meta.ResetAll(); menuPage = -1; overlay = Overlay.Shop; atStage = 1; waitT = .5f; }
                return;
            case 1:
                waitT -= dt;
                if (waitT > 0) return;
                Meta.Crystals += 1000;
                foreach (var u in Defs.Upgrades) Meta.BuyUpgrade(u);
                foreach (var it in Defs.Items) { Meta.BuyItem(it); Meta.BuyItem(it); }
                Meta.Crystals += 1200;
                foreach (var h in Defs.Heroes) Meta.BuyHero(h);
                Meta.SelectedHero = "valk";
                Debug.Log("[AT] heroes owned: " + string.Join(",", Defs.Heroes.Where(Meta.HeroOwned).Select(h => h.id)) + " selected " + Meta.SelectedHero);
                Debug.Log($"[AT] shop: crystals left {Meta.Crystals}, ranks {string.Join(",", Defs.Upgrades.Select(u => u.id + "=" + Meta.Rank(u.id)))}, items {string.Join(",", Defs.Items.Select(x => x.id + "=" + Meta.Items(x.id)))}");
                Shot("02_shop");
                atStage = 2; waitT = .4f;
                return;
            case 2:
                waitT -= dt;
                if (waitT > 0) return;
                StartLevel(0); speed = 3; BotPrepare();
                Debug.Log($"[AT] level start: gold {gold}, lives {lives}, hero lvl {hero.level}");
                atStage = 3;
                return;
            case 5:
                waitT -= dt;
                if (waitT <= 0) { Debug.Log("[AT] DONE ok"); Application.Quit(0); }
                return;
        }

        if (wave != lastLoggedWave && !inWave && started)
        {
            lastLoggedWave = wave;
            Debug.Log($"[AT] L{levelIdx} wave {wave} done: lives {lives}/{maxLives} gold {gold} towers {towers.Count} lost {towersLost} kills {kills} hero {hero?.H.id} lvl {hero?.level} hits {heroHits} flyers {flySpawned} crystals {Meta.Crystals}");
        }

        if (atStage == 3)
        {
            if (over)
            {
                if (!shotEnd && (overlay == Overlay.Victory || overlay == Overlay.GameOver))
                {
                    shotEnd = true;
                    Debug.Log($"[AT] END L0: {overlay} wave {wave} stars {lastStars} reward {lastReward} crystals {Meta.Crystals} unlocked {Meta.Unlocked}");
                    Shot("07_end");
                    waitT = .5f;
                }
                else if (shotEnd) { waitT -= dt; if (waitT <= 0) { Meta.SelectedHero = "phoenix"; StartLevel(12); speed = 3; BotPrepare(); lastLoggedWave = -1; atStage = 4; flySpawned = 0; Debug.Log($"[AT] sky level start: gold {gold} hero {hero.H.id} W={Defs.Abilities[1].name}"); } }
                return;
            }
            BotTick(dt);
            // перетаскивание героя
            if (!dragDone && wave == 2 && inWave && hero != null && !hero.dead)
            {
                if (!dragging)
                {
                    bool ok = TryGrabHero(hero.x, hero.y);
                    DragHero(12.5f, 5.5f);
                    forceHover = true; hasHover = true; hover = new Vector2(12.5f, 5.5f);
                    Debug.Log("[AT] grab hero: " + ok + " dragMoved " + dragMoved);
                    Shot("03_drag");
                    waitT = .15f;
                }
                else
                {
                    waitT -= dt;
                    if (waitT <= 0)
                    {
                        ReleaseHero(12.5f, 5.5f);
                        forceHover = false;
                        dragDone = true;
                        Debug.Log($"[AT] hero released: moving {hero.moving} home ({hero.hx:0.0},{hero.hy:0.0})");
                    }
                }
            }
            if (!shotBarracks && wave >= 3 && inWave && enemies.Count >= 6)
            {
                var b = towers.FirstOrDefault(t => t.T.barracks && t.units.Any(u => u.target != null));
                if (b != null) { sel = b; shotBarracks = true; unselT = .2f; Shot("04_barracks"); Debug.Log("[AT] barracks fighting: " + b.units.Count(u => u.target != null)); }
            }
            var boss = enemies.FirstOrDefault(x => x.T.boss);
            if (castTime < 0 && wave == 5 && boss != null && boss.d > 12)
            {
                foreach (var k in abCd.Keys.ToList()) abCd[k] = 0;
                UseAbility(Defs.Abilities[2], 0, 0);
                UseAbility(Defs.Abilities[4], boss.x, boss.y);
                UseAbility(Defs.Abilities[3], boss.x, boss.y);
                UseItem(Defs.Items[2]);
                castTime = time;
                Debug.Log("[AT] abilities cast at boss d=" + boss.d.ToString("0.0"));
            }
            if (castTime >= 0 && !shotBoss && time - castTime > .5f)
            {
                var e = enemies.FirstOrDefault();
                if (e != null) UseAbility(Defs.Abilities[0], e.x, e.y);
                Shot("05_boss_abilities");
                shotBoss = true;
            }
            if (!shotNuke && wave >= 9 && inWave && enemies.Count >= 15)
            {
                int before = enemies.Count;
                UseItem(Defs.Items[0]);
                shotNuke = true;
                Debug.Log("[AT] nuke: enemies " + before + " -> alive " + enemies.Count(x => !x.dead));
                Shot("06_nuke");
            }
            if (wave >= 9 && speed < 10) speed = 10;
        }
        else if (atStage == 4)
        {
            if (over) { Debug.Log("[AT] lava game over at wave " + wave); }
            if (!over) BotTick(dt);
            if (!stormDone && wave >= 3 && inWave && hero != null && !hero.dead && enemies.Count(x => x.T.fly && !x.dead && Dist(x.x, x.y, hero.x, hero.y) < 3) >= 2)
            {
                stormDone = true; abCd["slam"] = 0;
                int fl = enemies.Count(x => x.T.fly && !x.dead);
                Shot("08b_phoenix");
                UseAbility(Defs.Abilities[1], 0, 0);
                Debug.Log($"[AT] phoenix storm: flyers alive {fl} -> {enemies.Count(x => x.T.fly && !x.dead)}, hero hits {heroHits}");
            }
            if (!shotLava && ((wave >= 4 && inWave && enemies.Count >= 10) || over))
            {
                shotLava = true;
                Shot("08_last_level");
                waitT = .5f;
            }
            else if (shotLava)
            {
                waitT -= dt;
                if (waitT <= 0 && overlay != Overlay.Menu) { Cancel(); overlay = Overlay.Menu; waitT = .4f; Debug.Log($"[AT] menu mid-battle: started {started} over {over} wave {wave}"); }
                else if (waitT <= 0 && overlay == Overlay.Menu) { Shot("09_menu_after"); atStage = 5; waitT = 1f; }
            }
        }
    }
}
