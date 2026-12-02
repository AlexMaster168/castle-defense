using UnityEngine;

/// <summary>Прогресс между боями (PlayerPrefs): кристаллы, открытые уровни, звёзды, улучшения, супертовары.</summary>
public static class Meta
{
    static int Get(string k, int def = 0) => PlayerPrefs.GetInt(k, def);
    static void Set(string k, int v) { PlayerPrefs.SetInt(k, v); PlayerPrefs.Save(); }

    public static int Crystals { get => Get("m_cr"); set => Set("m_cr", Mathf.Max(0, value)); }
    public static int Unlocked { get => Mathf.Clamp(Get("m_unl", 1), 1, Defs.Levels.Length); set => Set("m_unl", Mathf.Max(Unlocked, value)); }

    public static int Stars(int lvl) => Get("m_st" + lvl);
    public static void SetStars(int lvl, int s) { if (s > Stars(lvl)) Set("m_st" + lvl, s); }

    public static int BestWave(int lvl) => Get("m_bw" + lvl);
    public static void SetBestWave(int lvl, int w) { if (w > BestWave(lvl)) Set("m_bw" + lvl, w); }

    public static int Rank(string id) => Get("m_up_" + id);
    public static int Items(string id) => Get("m_it_" + id);
    public static void AddItem(string id, int n) => Set("m_it_" + id, Mathf.Max(0, Items(id) + n));

    public static int UpgradeCost(UpgradeDef u) => u.baseCost * (Rank(u.id) + 1);

    public static bool BuyUpgrade(UpgradeDef u)
    {
        int r = Rank(u.id);
        if (r >= u.maxRank || Crystals < UpgradeCost(u)) return false;
        Crystals -= UpgradeCost(u);
        Set("m_up_" + u.id, r + 1);
        return true;
    }

    public static bool BuyItem(ItemDef it)
    {
        if (Crystals < it.cost) return false;
        Crystals -= it.cost;
        AddItem(it.id, 1);
        return true;
    }

    // ---------- герои ----------
    public static bool HeroOwned(HeroDef h) => h.cost == 0 || Get("m_h_" + h.id) == 1;
    public static string SelectedHero
    {
        get { var id = PlayerPrefs.GetString("m_hsel", "knight"); var h = Defs.Hero(id); return HeroOwned(h) ? h.id : "knight"; }
        set { PlayerPrefs.SetString("m_hsel", value); PlayerPrefs.Save(); }
    }
    public static bool BuyHero(HeroDef h)
    {
        if (HeroOwned(h) || Crystals < h.cost) return false;
        Crystals -= h.cost;
        Set("m_h_" + h.id, 1);
        return true;
    }

    public static void ResetAll()
    {
        PlayerPrefs.DeleteAll();
        PlayerPrefs.Save();
    }
}
