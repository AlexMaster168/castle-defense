using System.Collections.Generic;
using UnityEngine;

public enum DmgType { Phys, Magic, True }

public class EnemyDef
{
    public string id, name, note;
    public float hp, spd, arm, mr, size, atk;
    public int gold, dmg;
    public bool ghost, heal, boss, fly, breaker;
    public string summon, split;      // кого призывает / на кого раскалывается
    public float summonCd;
    public int summonN, splitN;
}

public class SpecDef { public string name, desc; }

public class TowerDef
{
    public string id, name, desc;
    public int cost, chain;
    public float range, cd, dmg, splash, slow, slowT, hp, unitHp;
    public DmgType type;
    public Color col;
    public KeyCode key;
    public SpecDef[] specs;
    public bool barracks => id == "sword";
    public bool mine => id == "mine";
    public int SpecCost => Mathf.RoundToInt(cost * 2.6f / 5) * 5;
}

public class AbilityDef
{
    public string id, name, desc, keyLabel, icon;
    public float cd;
    public bool target;
    public KeyCode key;
}

public class LevelDef
{
    public string name, desc, theme;
    public Vector2Int[] wp;
    public int waves, reward, bonusGold;
    public float hpMul;
    /// <summary>Любимые монстры уровня: в волнах их заметно больше.</summary>
    public string[] favor;
    /// <summary>Брифинг перед боем.</summary>
    public string story;
}

public class ChapterDef { public string num, name, desc, intro, outro; }

/// <summary>Супергерой: ближний/дальний бой, летающий или пеший.</summary>
public class HeroDef
{
    public string id, name, title, desc, abil, abilDesc, shot, sprite;
    public int cost, blocks;
    public float hp, dmg, atkCd, range, speed, splash, respawn = 15, abilR = 1.8f, abilMul = 1, abilStun = 1.5f;
    public bool fly, hitsAir, abilAirOnly;
    public Color col;
}

public class UpgradeDef { public string id, name, desc, icon; public int baseCost, maxRank; }

public class ItemDef { public string id, name, desc, icon, keyLabel; public int cost; public KeyCode key; }

/// <summary>Все игровые данные: уровни, монстры, башни, спецсредства, магазин.</summary>
public static class Defs
{
    public const int COLS = 26, ROWS = 15;
    public const int BASE_LIVES = 20, BASE_GOLD = 260, MAXLVL = 4, HERO_MAXLVL = 10;
    public static readonly float[] UPG_MULT = { 0.8f, 1.4f, 2.2f };
    public static readonly int[] MINE_INCOME = { 25, 45, 70, 100 };

    /// <summary>Красная линия (в клетках от верха карты).</summary>
    public const float RED_Y = ROWS - 16f / 46f;

    public static Color Hex(string h, float a = 1f)
    {
        ColorUtility.TryParseHtmlString(h, out var c);
        c.a = a;
        return c;
    }

    static SpecDef S(string n, string d) => new SpecDef { name = n, desc = d };
    static Vector2Int P(int c, int r) => new Vector2Int(c, r);

    // ---------- уровни ----------
    public static readonly LevelDef[] Levels =
    {
        new LevelDef { name = "Зелёная долина", theme = "grass", waves = 15, hpMul = .85f, reward = 60,
            desc = "Спокойное начало. Научись строить и держать дорогу.", story = "Из чащи вышли гоблины - через порталы, которых тут отродясь не было. Король назначил тебя комендантом замка. Первая задача: удержать долину.",
            wp = new[] { P(2,-1), P(2,2), P(22,2), P(22,5), P(4,5), P(4,8), P(21,8), P(21,11), P(11,11), P(11,15) } },
        new LevelDef { name = "Жаркая пустыня", theme = "desert", waves = 20, hpMul = 1.0f, reward = 90,
            desc = "Нетопыри и рыцари. Песок, жара и мало места у поворотов.", story = "Караванные пути перерезаны. Над барханами кружат нетопыри, а с юга идут тёмные рыцари. Кто-то ими командует.",
            wp = new[] { P(23,-1), P(23,3), P(3,3), P(3,7), P(23,7), P(23,11), P(13,11), P(13,15) } },
        new LevelDef { name = "Ледяной перевал", theme = "snow", waves = 25, hpMul = 1.15f, reward = 130,
            desc = "Петляющая дорога через ледник. Некроманты и големы.", story = "Перевал - единственная дорога к северным рудникам. Разведчики видели некромантов: значит, порталы открывает магия смерти.",
            wp = new[] { P(12,-1), P(12,2), P(3,2), P(3,6), P(19,6), P(19,2), P(24,2), P(24,10), P(6,10), P(6,13), P(16,13), P(16,15) } },
        new LevelDef { name = "Огненный вулкан", theme = "lava", waves = 30, hpMul = 1.3f, reward = 200,
            desc = "Финал. Змейка через лаву, 30 волн, Дракон и Лич вместе.", story = "Порталы питаются жаром вулкана. Закроешь здешний - королевство вздохнёт свободно. Но первыми из лавы вылезут Дракон и Лич.",
            wp = new[] { P(1,-1), P(1,12), P(5,12), P(5,1), P(9,1), P(9,12), P(13,12), P(13,1), P(17,1), P(17,12), P(21,12), P(21,1), P(24,1), P(24,15) } },
        // ---- Глава II ----
        new LevelDef { name = "Туманное болото", theme = "swamp", waves = 30, hpMul = 1.35f, reward = 230, bonusGold = 40,
            desc = "Шаманы лечат из тумана, тролли вылезают из трясины.", story = "Следы ведут в болото. Местные шаманы перешли на сторону врага и лечат монстров прямо в тумане.", favor = new[] { "shaman", "troll", "goblin" },
            wp = new[] { P(24,-1), P(24,4), P(14,4), P(14,1), P(4,1), P(4,9), P(18,9), P(18,12), P(8,12), P(8,15) } },
        new LevelDef { name = "Осенний лес", theme = "autumn", waves = 30, hpMul = 1.45f, reward = 260, bonusGold = 40,
            desc = "Волчьи стаи носятся по листве. Ставь замедление.", story = "Волчьи стаи гонят беженцев к замку. Держи дорогу, пока люди проходят за стену.", favor = new[] { "wolf", "orc" },
            wp = new[] { P(6,-1), P(6,3), P(1,3), P(1,8), P(10,8), P(10,3), P(16,3), P(16,10), P(24,10), P(24,13), P(19,13), P(19,15) } },
        new LevelDef { name = "Старое кладбище", theme = "grave", waves = 32, hpMul = 1.5f, reward = 290, bonusGold = 60,
            desc = "Нежить: призраки, скелеты, некроманты. Без магов не выжить.", story = "На старом кладбище поднимается вся нежить края. Здесь прячется некромант Морвен - тот, кто открыл первые порталы.", favor = new[] { "ghost", "skeleton", "necro" },
            wp = new[] { P(13,-1), P(13,2), P(22,2), P(22,6), P(4,6), P(4,10), P(22,10), P(22,13), P(12,13), P(12,15) } },
        new LevelDef { name = "Хрустальная пещера", theme = "crystal", waves = 35, hpMul = 1.6f, reward = 330, bonusGold = 60,
            desc = "Длинный серпантин, зато големы и рыцари идут толпой.", story = "Морвен бежал в хрустальные пещеры. Големы из кристалла охраняют его логово. Пробейся - и узнаешь, кому он служит.", favor = new[] { "golem", "knight" },
            wp = new[] { P(1,-1), P(1,4), P(24,4), P(24,8), P(1,8), P(1,12), P(24,12), P(24,15) } },
        // ---- Глава III ----
        new LevelDef { name = "Пиратская бухта", theme = "beach", waves = 35, hpMul = 1.7f, reward = 370, bonusGold = 80,
            desc = "Орки-абордажники и стаи нетопырей с моря.", story = "Морвен перед смертью назвал имя: Демон Азгар. Его флот уже у берегов - орки и гарпии лезут из бухты.", favor = new[] { "orc", "bat", "knight" },
            wp = new[] { P(20,-1), P(20,5), P(8,5), P(8,1), P(3,1), P(3,10), P(13,10), P(13,7), P(23,7), P(23,12), P(17,12), P(17,15) } },
        new LevelDef { name = "Небесная цитадель", theme = "sky", waves = 38, hpMul = 1.8f, reward = 420, bonusGold = 80,
            desc = "Небо чёрное от крыльев. Лучники и тесла - твои друзья.", story = "Азгар поднял в небо целую крепость. Летуны атакуют со всех сторон - ставь лучников, тесла-башни и бери летающего героя.", favor = new[] { "bat", "ghost" },
            wp = new[] { P(3,-1), P(3,2), P(10,2), P(10,6), P(3,6), P(3,11), P(12,11), P(12,8), P(17,8), P(17,2), P(23,2), P(23,12), P(19,12), P(19,15) } },
        new LevelDef { name = "Тёмная бездна", theme = "abyss", waves = 40, hpMul = 1.9f, reward = 480, bonusGold = 100,
            desc = "Пять витков над пропастью. Всё, что ползает, ползёт сюда.", story = "Под цитаделью - бездна, и из неё лезет всё, что Азгар держал в плену веками.", favor = new[] { "necro", "troll", "shaman" },
            wp = new[] { P(12,-1), P(12,1), P(2,1), P(2,4), P(23,4), P(23,7), P(2,7), P(2,10), P(23,10), P(23,13), P(13,13), P(13,15) } },
        new LevelDef { name = "Трон Демона", theme = "hell", waves = 40, hpMul = 2.0f, reward = 600, bonusGold = 120,
            desc = "Последний бой. Рыцари, големы, Драконы и Личи без передышки.", story = "Тронный зал Азгара. Последний портал горит прямо за его спиной. Победишь - королевство будет спасено. Наверное.", favor = new[] { "knight", "golem", "necro", "troll" },
            wp = new[] { P(22,-1), P(22,2), P(2,2), P(2,13), P(6,13), P(6,5), P(18,5), P(18,8), P(10,8), P(10,11), P(24,11), P(24,13), P(14,13), P(14,15) } },
        // ---- Глава IV ----
        new LevelDef { name = "Облачные острова", theme = "cloud", waves = 36, hpMul = 1.9f, reward = 650, bonusGold = 140,
            desc = "Гарпии и нетопыри тучами. Наземных мало - бойцы скучают.", story = "Азгар пал, но его крылатая армия жива. Королева гарпий собирает стаи над облачными островами.", favor = new[] { "harpy", "bat", "wyvern" },
            wp = new[] { P(4,-1), P(4,3), P(20,3), P(20,6), P(8,6), P(8,10), P(22,10), P(22,13), P(5,13), P(5,15) } },
        new LevelDef { name = "Гнездовья гарпий", theme = "cliff", waves = 38, hpMul = 1.95f, reward = 700, bonusGold = 150,
            desc = "Виверны и гарпии с неба, орки по тропе снизу.", story = "Гнездовья на скалах - отсюда взлетают гарпии и виверны. Разорим гнёзда - не будет новых крыльев.", favor = new[] { "harpy", "wyvern", "orc" },
            wp = new[] { P(21,-1), P(21,3), P(10,3), P(10,1), P(2,1), P(2,12), P(9,12), P(9,7), P(17,7), P(17,12), P(24,12), P(24,15) } },
        new LevelDef { name = "Буревой пик", theme = "storm", waves = 38, hpMul = 2.0f, reward = 750, bonusGold = 160,
            desc = "Горгульи ломают башни с воздуха. Держи деньги на ремонт.", story = "На буревом пике горгульи оживают от молний. Каменные летуны пикируют прямо на башни - чини и ставь их подальше.", favor = new[] { "gargoyle", "wyvern", "knight" },
            wp = new[] { P(13,-1), P(13,1), P(24,1), P(24,5), P(1,5), P(1,9), P(18,9), P(18,12), P(4,12), P(4,15) } },
        new LevelDef { name = "Летающий город", theme = "gold", waves = 40, hpMul = 2.05f, reward = 820, bonusGold = 180,
            desc = "Жар-птицы и костяной дракон над золотыми крышами.", story = "Летающий город гномов захвачен. Его золотые улицы - последний рубеж перед Расколом. Бей жар-птиц, пока не разлетелись искрами.", favor = new[] { "firebird", "gargoyle", "harpy" },
            wp = new[] { P(2,-1), P(2,13), P(8,13), P(8,2), P(14,2), P(14,13), P(20,13), P(20,2), P(24,2), P(24,15) } },
        // ---- Глава V ----
        new LevelDef { name = "Пепельная пустошь", theme = "ash", waves = 40, hpMul = 2.1f, reward = 880, bonusGold = 200,
            desc = "Тролли и големы бредут сквозь пепел, сверху - жар-птицы.", story = "Королева гарпий успела сказать одно: порталы открывает не Азгар, а Раскол - трещина между мирами. Путь к нему лежит через пепел.", favor = new[] { "troll", "golem", "firebird" },
            wp = new[] { P(23,-1), P(23,2), P(4,2), P(4,5), P(20,5), P(20,8), P(4,8), P(4,11), P(16,11), P(16,15) } },
        new LevelDef { name = "Разлом миров", theme = "rift", waves = 40, hpMul = 2.2f, reward = 950, bonusGold = 220,
            desc = "Все виды летунов и некроманты. Костяные драконы чаще обычного.", story = "Раскол миров. Здесь падают метеоры и бродят твари из чужих земель. Костяные драконы кружат над трещиной.", favor = new[] { "wyvern", "necro", "gargoyle", "ghost" },
            wp = new[] { P(1,-1), P(1,3), P(11,3), P(11,0), P(18,0), P(18,4), P(24,4), P(24,9), P(14,9), P(14,6), P(5,6), P(5,12), P(20,12), P(20,15) } },
        new LevelDef { name = "Звёздная обсерватория", theme = "star", waves = 42, hpMul = 2.3f, reward = 1050, bonusGold = 240,
            desc = "Призраки и рыцари идут под звёздами. Нужны маги.", story = "Древняя обсерватория умеет закрыть Раскол звёздным светом. Её нужно удержать, пока маги готовят ритуал.", favor = new[] { "ghost", "knight", "firebird", "shaman" },
            wp = new[] { P(12,-1), P(12,2), P(5,2), P(5,5), P(19,5), P(19,2), P(24,2), P(24,8), P(2,8), P(2,12), P(22,12), P(22,15) } },
        new LevelDef { name = "Сердце Тьмы", theme = "void", waves = 45, hpMul = 2.4f, reward = 1300, bonusGold = 260,
            desc = "Финал сюжета. Все боссы, все летуны, вся тьма разом.", story = "Сердце Тьмы - то, что питает Раскол. Всё, что осталось у врага, бросится на тебя разом. Выстоишь - и порталы закроются навсегда.", favor = new[] { "golem", "gargoyle", "wyvern", "necro", "knight" },
            wp = new[] { P(24,-1), P(24,12), P(20,12), P(20,1), P(16,1), P(16,12), P(12,12), P(12,1), P(8,1), P(8,12), P(4,12), P(4,1), P(1,1), P(1,15) } },
    };

    public const int LEVELS_PER_CHAPTER = 4;
    public static readonly ChapterDef[] Chapters =
    {
        new ChapterDef { num = "I", name = "Земли королевства", desc = "Долины, пустыни, ледники и вулкан - учимся держать оборону.",
            intro = "Королевство Ардения жило спокойно сто лет. Но однажды ночью в лесах открылись багровые порталы, и из них хлынули монстры. Король вручает тебе ключи от пограничного замка: никто не должен пересечь красную линию.",
            outro = "Вулканический портал схлопнулся. Но в пепле нашли печать некроманта - порталы кто-то открывает нарочно." },
        new ChapterDef { num = "II", name = "Тёмные края", desc = "Болота, леса и подземелья. Враги крепче, награды жирнее.",
            intro = "По следам печати ты уходишь в тёмные края: болота, мёртвые леса, старые кладбища. Где-то там прячется некромант Морвен.",
            outro = "Морвен повержен в хрустальной пещере. Умирая, он прохрипел имя хозяина: Демон Азгар." },
        new ChapterDef { num = "III", name = "За гранью", desc = "Бухта, небо, бездна и сам Демон. Тут без прокачки делать нечего.",
            intro = "Азгар правит землями за гранью мира. Его флот, его летающая цитадель и его бездна - всё пойдёт на тебя.",
            outro = "Трон Демона пуст. Но порталы не закрылись... а в небе потемнело от крыльев." },
        new ChapterDef { num = "IV", name = "Небесная война", desc = "Гарпии, виверны, горгульи, жар-птицы. Бери летающих героев.",
            intro = "Крылатая армия Азгара осталась без хозяина и выбрала новую - Королеву гарпий. Теперь враг атакует с неба. Мечники тут бессильны: строй лучников, теслу и зови Валькирию, Грифона или Феникса.",
            outro = "Королева гарпий пала над летающим городом. Перед смертью она открыла правду: порталы рождает Раскол - трещина между мирами." },
        new ChapterDef { num = "V", name = "Последний рассвет", desc = "Путь к Расколу. Самые жирные враги и самые жирные награды.",
            intro = "Раскол растёт с каждым днём. Маги обсерватории знают ритуал, который его закроет, но им нужно время. Дай им это время.",
            outro = "Звёздный свет залил Сердце Тьмы, и Раскол закрылся. Над Арденией - первый за много лет спокойный рассвет. Спасибо, комендант. (Бесконечный режим ждёт, если руки чешутся.)" },
    };

    public static readonly HeroDef[] Heroes =
    {
        new HeroDef { id = "knight", name = "Рыцарь Артур", title = "пеший, ближний бой", cost = 0, sprite = "hero", col = Hex("#ffd54a"),
            hp = 700, dmg = 45, atkCd = .5f, speed = 3.2f, blocks = 3,
            abil = "Ярость героя", abilDesc = "Удар кулаком в землю: урон и оглушение всем вокруг героя.", abilR = 1.8f, abilMul = 1, abilStun = 1.5f,
            desc = "Держит до 3 врагов, бьёт по 3 целям сразу. Летунов не достаёт." },
        new HeroDef { id = "archer", name = "Лучница Лира", title = "пешая, дальний бой", cost = 150, sprite = "hero_archer", col = Hex("#9ccc65"),
            hp = 430, dmg = 30, atkCd = .42f, range = 3.3f, speed = 3.6f, hitsAir = true, shot = "arrow",
            abil = "Град стрел", abilDesc = "Ливень стрел вокруг Лиры: урон и короткое оглушение всем, включая летунов.", abilR = 2.7f, abilMul = .85f, abilStun = .6f,
            desc = "Стреляет издалека, бьёт летунов. Не держит врагов - ставь за спинами бойцов." },
        new HeroDef { id = "valk", name = "Валькирия Сигрун", title = "ЛЕТАЕТ, копьё", cost = 250, sprite = "hero_valk", col = Hex("#80d8ff"),
            hp = 640, dmg = 42, atkCd = .5f, speed = 4.4f, blocks = 2, fly = true, hitsAir = true, respawn = 12,
            abil = "Небесное копьё", abilDesc = "Молнии бьют ВСЕХ летунов на карте и врагов рядом с Валькирией.", abilR = 1.5f, abilMul = 1.4f, abilStun = 1.2f, abilAirOnly = true,
            desc = "Летает и рубит летунов. Держит до 2 наземных. Быстрая." },
        new HeroDef { id = "griffin", name = "Грифон Буревестник", title = "ЛЕТАЕТ, когти по площади", cost = 300, sprite = "hero_griffin", col = Hex("#ffb74d"),
            hp = 720, dmg = 50, atkCd = .75f, speed = 5f, splash = 1f, fly = true, hitsAir = true, respawn = 12,
            abil = "Пикирование", abilDesc = "Грифон падает камнем: огромный урон и долгое оглушение по площади.", abilR = 2.2f, abilMul = 1.5f, abilStun = 2.2f,
            desc = "Самый быстрый. Когтями бьёт всех вокруг цели, летунов тоже. Врагов не держит." },
        new HeroDef { id = "phoenix", name = "Феникс Игнис", title = "ЛЕТАЕТ, огненные шары", cost = 400, sprite = "hero_phoenix", col = Hex("#ff7043"),
            hp = 520, dmg = 36, atkCd = .7f, range = 2.8f, speed = 4.2f, splash = .85f, fly = true, hitsAir = true, shot = "fire", respawn = 6,
            abil = "Огненная буря", abilDesc = "Огненный вихрь вокруг Феникса жжёт всех - и наземных, и летунов.", abilR = 3f, abilMul = 1.3f, abilStun = .4f,
            desc = "Огненные шары по площади, бьёт летунов. Возрождается из пепла за 6 сек." },
    };

    public static readonly EnemyDef[] Enemies =
    {
        new EnemyDef { id = "goblin",   name = "Гоблин",        hp = 40,   spd = 1.7f,  arm = 0,    mr = 0,    gold = 5,   dmg = 1,  size = .75f, atk = 8,  note = "быстрый и хлипкий" },
        new EnemyDef { id = "wolf",     name = "Волк",          hp = 55,   spd = 2.6f,  arm = 0,    mr = 0,    gold = 6,   dmg = 1,  size = .75f, atk = 12, note = "очень быстрый, ходит стаей" },
        new EnemyDef { id = "orc",      name = "Орк",           hp = 120,  spd = 1.05f, arm = .3f,  mr = 0,    gold = 9,   dmg = 1,  size = .85f, atk = 18, note = "броня 30%, крепко бьёт" },
        new EnemyDef { id = "bat",      name = "Нетопырь",      hp = 70,   spd = 2.1f,  arm = 0,    mr = .2f,  gold = 7,   dmg = 1,  size = .72f, atk = 0,  fly = true, note = "летает: мечники и герой не достанут" },
        new EnemyDef { id = "ghost",    name = "Призрак",       hp = 110,  spd = 1.3f,  arm = .75f, mr = 0,    gold = 11,  dmg = 1,  size = .8f,  atk = 10, ghost = true, note = "физ. урон почти не берёт - бей магией" },
        new EnemyDef { id = "skeleton", name = "Скелет",        hp = 70,   spd = 1.25f, arm = .25f, mr = 0,    gold = 3,   dmg = 1,  size = .72f, atk = 12, note = "встаёт по зову некромантов и Лича" },
        new EnemyDef { id = "shaman",   name = "Шаман",         hp = 150,  spd = .9f,   arm = .1f,  mr = .5f,  gold = 14,  dmg = 2,  size = .85f, atk = 10, heal = true, note = "лечит соседей, маг. защита" },
        new EnemyDef { id = "knight",   name = "Тёмный рыцарь", hp = 380,  spd = 1.0f,  arm = .6f,  mr = .2f,  gold = 20,  dmg = 2,  size = .9f,  atk = 38, breaker = true, note = "броня 60%, ломает башни по пути" },
        new EnemyDef { id = "troll",    name = "Тролль",        hp = 480,  spd = .65f,  arm = .5f,  mr = .1f,  gold = 24,  dmg = 3,  size = 1.05f, atk = 34, breaker = true, note = "толстый, крушит башни" },
        new EnemyDef { id = "necro",    name = "Некромант",     hp = 260,  spd = .85f,  arm = .1f,  mr = .45f, gold = 24,  dmg = 2,  size = .85f, atk = 12, summon = "skeleton", summonCd = 6, summonN = 2, note = "поднимает скелетов" },
        new EnemyDef { id = "golem",    name = "Голем",         hp = 1100, spd = .5f,   arm = .65f, mr = .2f,  gold = 40,  dmg = 4,  size = 1.15f, atk = 55, breaker = true, split = "stone", splitN = 2, note = "каменный, раскалывается на 2 осколка" },
        new EnemyDef { id = "stone",    name = "Осколок",       hp = 220,  spd = .8f,   arm = .5f,  mr = .1f,  gold = 6,   dmg = 1,  size = .72f, atk = 18, note = "кусок голема" },
        new EnemyDef { id = "boss",     name = "Дракон",        hp = 3000, spd = .5f,   arm = .4f,  mr = .35f, gold = 150, dmg = 10, size = 1.5f, atk = 95, boss = true, breaker = true, note = "БОСС волн 5, 15, 25..." },
        new EnemyDef { id = "harpy",    name = "Гарпия",        hp = 85,   spd = 2.3f,  arm = 0,    mr = .1f,  gold = 7,   dmg = 1,  size = .74f, atk = 0,  fly = true, note = "быстрая летунья, стаями" },
        new EnemyDef { id = "wyvern",   name = "Виверна",       hp = 420,  spd = 1.15f, arm = .45f, mr = .2f,  gold = 22,  dmg = 2,  size = .95f, atk = 0,  fly = true, note = "бронированный летун" },
        new EnemyDef { id = "gargoyle", name = "Горгулья",      hp = 360,  spd = 1.0f,  arm = .6f,  mr = .35f, gold = 22,  dmg = 2,  size = .86f, atk = 30, fly = true, breaker = true, note = "каменный летун, пикирует на башни" },
        new EnemyDef { id = "firebird", name = "Жар-птица",     hp = 300,  spd = 1.6f,  arm = .1f,  mr = .5f,  gold = 18,  dmg = 2,  size = .86f, atk = 0,  fly = true, split = "spark", splitN = 3, note = "умирая, рассыпается на 3 искры" },
        new EnemyDef { id = "spark",    name = "Искра",         hp = 60,   spd = 2.7f,  arm = 0,    mr = .3f,  gold = 2,   dmg = 1,  size = .55f, atk = 0,  fly = true, note = "осколок жар-птицы" },
        new EnemyDef { id = "bonedrake",name = "Костяной дракон",hp = 3600, spd = .6f,  arm = .35f, mr = .4f,  gold = 220, dmg = 12, size = 1.5f, atk = 80, boss = true, fly = true, breaker = true, summon = "harpy", summonCd = 5, summonN = 2, note = "ЛЕТАЮЩИЙ БОСС, зовёт гарпий" },
        new EnemyDef { id = "lich",     name = "Лич",           hp = 4200, spd = .45f,  arm = .2f,  mr = .6f,  gold = 200, dmg = 10, size = 1.4f, atk = 70, boss = true, summon = "skeleton", summonCd = 4, summonN = 3, note = "БОСС волн 10, 20, 30 - армия скелетов" },
    };

    public static readonly TowerDef[] Towers =
    {
        new TowerDef { id = "archer", name = "Лучники", cost = 60, range = 3.3f, cd = .55f, dmg = 11, hp = 250, type = DmgType.Phys, col = Hex("#7cb342"), key = KeyCode.Alpha1,
            desc = "Быстро стреляют по одной цели. Достают летающих.",
            specs = new[] { S("Снайперы", "Дальность +60%, урон x2.6, целятся в самого толстого."), S("Залп", "Стреляют сразу по 3 целям.") } },
        new TowerDef { id = "sword", name = "Казарма", cost = 90, range = 1.8f, cd = .9f, dmg = 14, unitHp = 140, hp = 320, type = DmgType.Phys, col = Hex("#b0bec5"), key = KeyCode.Alpha2,
            desc = "Выпускает 3 мечников на дорогу. Они блокируют монстров и рубятся врукопашную. Павшие встают через 10 сек.",
            specs = new[] { S("Паладины", "Бойцы x2 HP и лечатся прямо в бою."), S("Берсерки", "Урон x2.2, бьют на 30% быстрее.") } },
        new TowerDef { id = "mage", name = "Маги", cost = 110, range = 2.9f, cd = 1.1f, dmg = 30, hp = 220, splash = .9f, type = DmgType.Magic, col = Hex("#ab47bc"), key = KeyCode.Alpha3,
            desc = "Магические сферы по площади. Броня не спасает - идеально против призраков и рыцарей.",
            specs = new[] { S("Архимаг", "Урон x2.2, взрыв сферы в 1.5 раза шире."), S("Проклятие", "Проклятые враги 3 сек получают +35% урона от всего.") } },
        new TowerDef { id = "cannon", name = "Пушка", cost = 130, range = 3.2f, cd = 1.7f, dmg = 48, hp = 350, splash = 1.2f, type = DmgType.Phys, col = Hex("#8d6e63"), key = KeyCode.Alpha4,
            desc = "Медленно, но мощный взрыв по толпе.",
            specs = new[] { S("Мортира", "Дальность и радиус взрыва x1.6, урон x1.6."), S("Картечь", "Стреляет в 3 раза чаще, но слабее.") } },
        new TowerDef { id = "frost", name = "Ледяная", cost = 90, range = 2.6f, cd = 1.0f, dmg = 6, hp = 250, splash = .9f, slow = .45f, slowT = 1.6f, type = DmgType.Magic, col = Hex("#4fc3f7"), key = KeyCode.Alpha5,
            desc = "Замедляет врагов по площади. Ставь перед мощными башнями.",
            specs = new[] { S("Вечная мерзлота", "25% шанс заморозить цель намертво на 1.2 сек."), S("Буран", "Ледяная аура: замедляет и ранит всех вокруг.") } },
        new TowerDef { id = "tesla", name = "Тесла-башня", cost = 160, range = 2.7f, cd = 1.3f, dmg = 22, hp = 280, chain = 4, type = DmgType.Magic, col = Hex("#fdd835"), key = KeyCode.Alpha6,
            desc = "Молния перескакивает между врагами и коротко оглушает.",
            specs = new[] { S("Шторм", "Молния бьёт по +4 целям и прыгает дальше."), S("Генератор", "Урон x1.9, оглушение почти на секунду.") } },
        new TowerDef { id = "mine", name = "Золотая шахта", cost = 120, range = 0, cd = 0, dmg = 0, hp = 300, type = DmgType.Phys, col = Hex("#ffca28"), key = KeyCode.Alpha7,
            desc = "Не стреляет, но после каждой волны приносит золото: 25 / 45 / 70 / 100 по уровням. Ставь подальше от дороги - монстры её ломают." },
    };

    public static readonly AbilityDef[] Abilities =
    {
        new AbilityDef { id = "tesla",  name = "Тесла-разряд",  icon = "strike", cd = 25, target = true,  key = KeyCode.Q, keyLabel = "Q", desc = "Удар молнии с неба: цепь по 10 врагам, огромный урон и оглушение 1.5 сек." },
        new AbilityDef { id = "slam",   name = "Ярость героя",  icon = "slam",   cd = 20, target = false, key = KeyCode.W, keyLabel = "W", desc = "Герой бьёт кулаком в землю: урон и оглушение всем вокруг него." },
        new AbilityDef { id = "freeze", name = "Заморозка",     icon = "freeze", cd = 35, target = false, key = KeyCode.E, keyLabel = "E", desc = "Все враги на карте замедлены на 70% на 6 сек." },
        new AbilityDef { id = "air",    name = "Авиаудар",      icon = "plane",  cd = 40, target = true,  key = KeyCode.R, keyLabel = "R", desc = "Бомбардировщик накрывает горизонтальную полосу ковром бомб." },
        new AbilityDef { id = "meteor", name = "Метеорит",      icon = "meteor", cd = 50, target = true,  key = KeyCode.T, keyLabel = "T", desc = "Через 1.4 сек в точку падает метеорит. Колоссальный урон + оглушение." },
        new AbilityDef { id = "repair", name = "Ремонт",        icon = "repair", cd = 90, target = false, key = KeyCode.Y, keyLabel = "Y", desc = "Чиним всё: +5 жизней стене и полностью восстанавливаем все башни." },
    };

    // ---------- магазин за кристаллы ----------
    public static readonly UpgradeDef[] Upgrades =
    {
        new UpgradeDef { id = "gold",  name = "Казна",          icon = "coin",   baseCost = 30, maxRank = 5, desc = "+40 стартового золота на каждом уровне" },
        new UpgradeDef { id = "walls", name = "Крепкие стены",  icon = "heart",  baseCost = 30, maxRank = 5, desc = "+2 жизни стены" },
        new UpgradeDef { id = "dmg",   name = "Острые клинки",  icon = "sword",  baseCost = 50, maxRank = 5, desc = "+8% урона всех башен и бойцов" },
        new UpgradeDef { id = "hero",  name = "Ветеран",        icon = "hero",   baseCost = 40, maxRank = 5, desc = "Герой начинает бой на 1 уровень выше" },
        new UpgradeDef { id = "cd",    name = "Штаб",           icon = "strike", baseCost = 50, maxRank = 5, desc = "Спецсредства перезаряжаются на 8% быстрее" },
        new UpgradeDef { id = "bank",  name = "Банкир",         icon = "chest",  baseCost = 40, maxRank = 5, desc = "+2% процентов на золото после волны (база 5%)" },
    };

    public static readonly ItemDef[] Items =
    {
        new ItemDef { id = "nuke",     name = "Ядерный удар",      icon = "nuke",      cost = 80, key = KeyCode.F1, keyLabel = "F1", desc = "Все обычные враги на карте сгорают, боссы теряют 40% здоровья." },
        new ItemDef { id = "goldrain", name = "Золотой дождь",     icon = "goldbag",   cost = 40, key = KeyCode.F2, keyLabel = "F2", desc = "+300 золота (+30 за каждую пройденную волну)." },
        new ItemDef { id = "shield",   name = "Божественный щит",  icon = "shield",    cost = 50, key = KeyCode.F3, keyLabel = "F3", desc = "25 сек стена не теряет жизни, сколько бы ни прорвалось." },
        new ItemDef { id = "timestop", name = "Остановка времени", icon = "hourglass", cost = 60, key = KeyCode.F4, keyLabel = "F4", desc = "Все враги на карте замирают на 8 сек (боссы на 4)." },
    };

    public static readonly Dictionary<string, EnemyDef> E = new Dictionary<string, EnemyDef>();

    public static HeroDef Hero(string id) { foreach (var h in Heroes) if (h.id == id) return h; return Heroes[0]; }

    static Defs()
    {
        foreach (var e in Enemies) E[e.id] = e;
    }
}
