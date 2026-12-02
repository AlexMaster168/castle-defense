using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Процедурный звук: чиптюн-музыка (16 тактов, ля минор, 132 BPM) и ~20 эффектов. Всё синтезируется при старте, без файлов.
/// </summary>
public class Sfx : MonoBehaviour
{
    public static Sfx I;
    const int SR = 22050;
    AudioSource music, fx;
    readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
    readonly Dictionary<string, float> last = new Dictionary<string, float>();
    public bool musicOn = true, soundOn = true;
    static readonly System.Random rng = new System.Random(7);

    public static void Init(GameObject host)
    {
        if (I != null) return;
        I = host.AddComponent<Sfx>();
        I.Build();
    }

    public static void Play(string id, float vol = 1f, float minGap = .06f)
    {
        if (I != null) I.PlayI(id, vol, minGap);
    }

    void Build()
    {
        musicOn = PlayerPrefs.GetInt("o_music", 1) == 1;
        soundOn = PlayerPrefs.GetInt("o_sound", 1) == 1;
        music = gameObject.AddComponent<AudioSource>();
        music.loop = true; music.volume = .3f; music.playOnAwake = false;
        fx = gameObject.AddComponent<AudioSource>();
        fx.playOnAwake = false; fx.volume = .8f;
        MakeSfx();
        music.clip = MakeMusic();
        if (musicOn) music.Play();
    }

    public void ToggleMusic()
    {
        musicOn = !musicOn;
        PlayerPrefs.SetInt("o_music", musicOn ? 1 : 0);
        if (musicOn) { if (music.time > 0) music.UnPause(); else music.Play(); } else music.Pause();
    }

    public void ToggleSound()
    {
        soundOn = !soundOn;
        PlayerPrefs.SetInt("o_sound", soundOn ? 1 : 0);
    }

    void PlayI(string id, float vol, float gap)
    {
        if (!soundOn || !clips.TryGetValue(id, out var c)) return;
        float now = Time.unscaledTime;
        if (last.TryGetValue(id, out var t) && now - t < gap) return;
        last[id] = now;
        fx.PlayOneShot(c, vol);
    }

    // ================== СИНТЕЗ ==================
    static float Midi(float m) => 440f * Mathf.Pow(2, (m - 69) / 12f);

    // 0 синус, 1 меандр, 2 пила, 3 треугольник
    static float Osc(int type, float ph)
    {
        ph -= Mathf.Floor(ph);
        switch (type)
        {
            case 0: return Mathf.Sin(ph * 2 * Mathf.PI);
            case 1: return ph < .5f ? 1 : -1;
            case 2: return 2 * ph - 1;
            default: return 1 - 4 * Mathf.Abs(ph - .5f);
        }
    }

    /// <summary>Нота с линейным скольжением частоты. rel &lt; 0 — затухание по всей длине, иначе плато и хвост rel сек.</summary>
    static void Tone(float[] buf, float t0, float dur, float f0, float f1, float vol, int type, float atk = .004f, float rel = -1)
    {
        int s0 = (int)(t0 * SR), n = (int)(dur * SR);
        float ph = 0;
        for (int i = 0; i < n && s0 + i < buf.Length; i++)
        {
            if (s0 + i < 0) continue;
            float k = (float)i / n, t = (float)i / SR;
            ph += (f0 + (f1 - f0) * k) / SR;
            float env = t < atk ? t / atk : 1;
            env *= rel < 0 ? (1 - k) * (1 - k) : (t > dur - rel ? Mathf.Max(0, (dur - t) / rel) : 1);
            buf[s0 + i] += Osc(type, ph) * vol * env;
        }
    }

    /// <summary>Шум с однополюсным НЧ-фильтром (lp 0..1) и, при hp, грубым ВЧ.</summary>
    static void Noise(float[] buf, float t0, float dur, float vol, float lp, bool hp = false, bool fadeIn = false)
    {
        int s0 = (int)(t0 * SR), n = (int)(dur * SR);
        float y = 0, prev = 0;
        for (int i = 0; i < n && s0 + i < buf.Length; i++)
        {
            float x = (float)(rng.NextDouble() * 2 - 1);
            y += lp * (x - y);
            float o = y;
            if (hp) { o = y - prev; prev = y; }
            float k = (float)i / n;
            float env = fadeIn ? Mathf.Sin(k * Mathf.PI) : (1 - k) * (1 - k);
            buf[s0 + i] += o * vol * env;
        }
    }

    static float[] Buf(float sec) => new float[(int)(sec * SR)];

    AudioClip Clip(string name, float[] buf, float peak = .85f)
    {
        float m = .0001f;
        foreach (var v in buf) m = Mathf.Max(m, Mathf.Abs(v));
        float k = peak / m;
        for (int i = 0; i < buf.Length; i++) buf[i] *= k;
        var c = AudioClip.Create(name, buf.Length, 1, SR, false);
        c.SetData(buf, 0);
        return c;
    }

    void Add(string id, float sec, System.Action<float[]> f, float peak = .85f)
    {
        var b = Buf(sec);
        f(b);
        clips[id] = Clip(id, b, peak);
    }

    void MakeSfx()
    {
        Add("arrow", .08f, b => { Noise(b, 0, .06f, .5f, .9f, true); Tone(b, 0, .05f, 1800, 700, .25f, 1); }, .35f);
        Add("sword", .16f, b => { Tone(b, 0, .14f, 950, 900, .3f, 1); Tone(b, 0, .12f, 1420, 1400, .2f, 1); Noise(b, 0, .05f, .4f, .8f); }, .4f);
        Add("magic", .25f, b => { Tone(b, 0, .24f, 400, 1100, .5f, 0); Tone(b, 0, .22f, 800, 2200, .2f, 3); }, .45f);
        Add("cannon", .35f, b => { Tone(b, 0, .32f, 110, 35, .9f, 0); Noise(b, 0, .3f, .7f, .15f); }, .7f);
        Add("zap", .22f, b => { Tone(b, 0, .2f, 95, 70, .4f, 2); Noise(b, 0, .2f, .5f, .6f); }, .45f);
        Add("ice", .2f, b => { Tone(b, 0, .18f, 2100, 1600, .3f, 0); Noise(b, 0, .08f, .3f, .9f, true); }, .4f);
        Add("explode", .8f, b => { Noise(b, 0, .75f, 1f, .07f); Tone(b, 0, .5f, 70, 28, .8f, 0); }, .85f);
        Add("coin", .24f, b => { Tone(b, 0, .07f, 988, 988, .3f, 1, .002f, .02f); Tone(b, .07f, .16f, 1319, 1319, .3f, 1); }, .35f);
        Add("die", .14f, b => { Noise(b, 0, .1f, .5f, .3f); Tone(b, 0, .12f, 300, 110, .3f, 1); }, .35f);
        Add("hit", .06f, b => Noise(b, 0, .05f, .5f, .5f), .3f);
        Add("leak", .5f, b => Tone(b, 0, .48f, 220, 80, .6f, 2), .6f);
        Add("wave", 1.1f, b => { foreach (var f in new[] { 220f, 277f, 330f, 440f }) Tone(b, 0, 1f, f, f, .2f, 2, .06f, .35f); }, .6f);
        Add("build", .2f, b => { Tone(b, 0, .16f, 170, 60, .8f, 0); Noise(b, 0, .1f, .5f, .2f); }, .55f);
        Add("levelup", .45f, b => { float[] fs = { 523, 659, 784, 1047 }; for (int i = 0; i < 4; i++) Tone(b, i * .07f, .16f, fs[i], fs[i], .3f, 1, .002f, .05f); }, .45f);
        Add("slam", .7f, b => { Tone(b, 0, .6f, 95, 25, 1f, 0); Noise(b, 0, .55f, .9f, .1f); Noise(b, 0, .06f, .6f, .9f); }, .85f);
        Add("thunder", 1.1f, b => { Noise(b, 0, .12f, 1f, .95f); Noise(b, .03f, 1f, .9f, .1f); }, .85f);
        Add("freeze", .7f, b => { for (int i = 0; i < 7; i++) { float f = 1500 + (float)rng.NextDouble() * 1100; Tone(b, i * .07f, .2f, f, f, .2f, 0); } }, .45f);
        Add("plane", 1.5f, b => { Noise(b, 0, 1.45f, .9f, .05f, false, true); Tone(b, 0, 1.45f, 92, 78, .2f, 2, .3f, .5f); }, .6f);
        Add("destroy", .9f, b => { Noise(b, 0, .85f, 1f, .1f); Tone(b, 0, .4f, 120, 40, .7f, 0); for (int i = 0; i < 5; i++) Noise(b, .1f + i * .1f, .06f, .5f, .7f); }, .8f);
        Add("click", .05f, b => Tone(b, 0, .03f, 1200, 1000, .3f, 1), .25f);
        Add("victory", 1.6f, b => { float[] fs = { 523, 659, 784, 1047, 784, 1047 }; for (int i = 0; i < 6; i++) Tone(b, i * .14f, i == 5 ? .8f : .2f, fs[i], fs[i], .3f, 1, .005f, .1f); }, .6f);
        Add("defeat", 1.6f, b => { float[] fs = { 440, 415, 392, 330 }; for (int i = 0; i < 4; i++) Tone(b, i * .3f, i == 3 ? .9f : .3f, fs[i], fs[i], .3f, 2, .01f, .15f); }, .6f);
        Add("nuke", 2.2f, b => { Noise(b, 0, 2.1f, 1f, .04f); Tone(b, 0, 1.5f, 60, 20, 1f, 0); Noise(b, 0, .2f, .8f, .9f); }, .9f);
        Add("summon", .4f, b => { Tone(b, 0, .35f, 200, 120, .3f, 3); Tone(b, 0, .35f, 303, 180, .2f, 3); }, .4f);
    }

    AudioClip MakeMusic()
    {
        const float bpm = 132f;
        float beat = 60f / bpm, e8 = beat / 2, e16 = beat / 4;
        int bars = 16;
        float total = bars * 4 * beat;
        var main = Buf(total);
        var pad = Buf(total);
        // (корень бас-ноты в MIDI, минор?)
        var prog = new (int root, bool minor)[]
        {
            (45, true), (41, false), (48, false), (43, false), (45, true), (41, false), (48, false), (40, false),
            (41, false), (43, false), (45, true), (45, true), (41, false), (43, false), (40, false), (40, false),
        };
        int[] bassPat = { 0, 0, 12, 0, 0, 0, 12, 7 };
        int[] arpA = { 0, 1, 2, 1, 0, 1, 2, 3, 2, 1, 0, 1, 2, 3, 2, 1 };
        int[] melB = { 3, 2, 1, 2, 0, 1, 2, 4 };
        for (int b = 0; b < bars; b++)
        {
            float t0 = b * 4 * beat;
            var (root, minor) = prog[b];
            int third = minor ? 3 : 4;
            int[] tones = { 0, third, 7, 12, 12 + third };
            // бас
            for (int i = 0; i < 8; i++)
            {
                float f = Midi(root + bassPat[i]);
                Tone(main, t0 + i * e8, e8 * .85f, f, f, .32f, 3, .005f, .03f);
            }
            // подушка (потом сгладим фильтром)
            foreach (int iv in new[] { 0, third, 7 })
            {
                float f = Midi(root + 12 + iv);
                Tone(pad, t0, 4 * beat, f, f, .09f, 2, .25f, .4f);
                Tone(pad, t0, 4 * beat, f * 1.006f, f * 1.006f, .06f, 2, .25f, .4f);
            }
            // мелодия
            if (b < 8)
            {
                for (int i = 0; i < 16; i++)
                {
                    int idx = b >= 4 ? arpA[15 - i] : arpA[i];
                    float f = Midi(root + 24 + tones[idx]);
                    Tone(main, t0 + i * e16, e16 * .7f, f, f, .07f, 1, .003f, .02f);
                }
            }
            else
            {
                for (int i = 0; i < 8; i++)
                {
                    float f = Midi(root + 24 + tones[melB[i]]);
                    Tone(main, t0 + i * e8, e8 * .9f, f, f * (i == 7 ? .97f : 1), .1f, 1, .004f, .04f);
                    Tone(main, t0 + i * e8, e8 * .9f, f * 2, f * 2, .025f, 0, .004f, .04f);
                }
            }
            // ударные
            for (int q = 0; q < 4; q++)
            {
                float tq = t0 + q * beat;
                if (q == 0 || q == 2) Tone(main, tq, .18f, 150, 45, .7f, 0);
                if (q == 1 || q == 3) { Noise(main, tq, .14f, .3f, .5f); Tone(main, tq, .08f, 200, 160, .15f, 3); }
                Noise(main, tq, .03f, .18f, .95f, true);
                Noise(main, tq + e8, q == 3 ? .1f : .03f, .14f, .95f, true);
            }
            if (b >= 8) Tone(main, t0 + 2.5f * beat, .16f, 150, 45, .55f, 0);
        }
        float y = 0;
        for (int i = 0; i < pad.Length; i++) { y += .08f * (pad[i] - y); main[i] += y; }
        return Clip("music", main, .8f);
    }
}
