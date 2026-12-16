using System;
using System.Collections.Generic;
using UnityEngine;

// All game sounds, synthesized in code the first time they are needed (no audio files).
// Sfx.Play("name") for UI / the local player, Sfx.Play("name", position) for sounds in the world.
public class Sfx : MonoBehaviour
{
    const int Rate = 44100;
    static Sfx instance;
    static readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();

    readonly List<AudioSource> pool = new List<AudioSource>();
    AudioSource music;
    int next;

    static Sfx I
    {
        get
        {
            if (!instance)
            {
                var go = new GameObject("Sfx");
                DontDestroyOnLoad(go);
                instance = go.AddComponent<Sfx>();
            }
            return instance;
        }
    }

    public static void Play(string name, float volume = 1f, float pitchJitter = 0.05f) => I.PlayAt(name, null, volume, pitchJitter);
    public static void Play(string name, Vector3 position, float volume = 1f, float pitchJitter = 0.08f) => I.PlayAt(name, position, volume, pitchJitter);

    public static void Music(bool on, float volume = 0.22f)
    {
        Sfx s = I;
        if (!s.music)
        {
            s.music = s.gameObject.AddComponent<AudioSource>();
            s.music.loop = true;
            s.music.spatialBlend = 0f;
        }
        if (!on) { s.music.Stop(); return; }
        s.music.clip = Clip("music");
        s.music.volume = volume;
        if (!s.music.isPlaying) s.music.Play();
    }

    void PlayAt(string name, Vector3? position, float volume, float pitchJitter)
    {
        AudioClip clip = Clip(name);
        if (!clip) return;
        if (pool.Count < 32)
        {
            var go = new GameObject("Voice");
            go.transform.SetParent(transform, false);
            var src = go.AddComponent<AudioSource>();
            src.playOnAwake = false;
            src.rolloffMode = AudioRolloffMode.Linear;
            src.minDistance = 4f;
            src.maxDistance = 70f;
            src.dopplerLevel = 0f;
            pool.Add(src);
        }
        // reuse the oldest voice that is free, else steal round-robin
        AudioSource s = null;
        for (int i = 0; i < pool.Count && !s; i++) if (!pool[(next + i) % pool.Count].isPlaying) s = pool[(next + i) % pool.Count];
        if (!s) s = pool[next % pool.Count];
        next++;

        s.spatialBlend = position.HasValue ? 1f : 0f;
        if (position.HasValue) s.transform.position = position.Value;
        s.clip = clip;
        s.volume = volume;
        s.pitch = 1f + UnityEngine.Random.Range(-pitchJitter, pitchJitter);
        s.Play();
    }

    // ------------------------------------------------------------------ synthesis

    static AudioClip Clip(string name)
    {
        if (clips.TryGetValue(name, out AudioClip c)) return c;
        float[] d = Make(name);
        if (d == null) { Debug.LogWarning("[Sfx] unknown sound " + name); clips[name] = null; return null; }
        Normalize(d, name == "music" ? 0.8f : 0.9f);
        c = AudioClip.Create(name, d.Length, 1, Rate, false);
        c.SetData(d, 0);
        clips[name] = c;
        return c;
    }

    static System.Random rnd = new System.Random(1);
    static float Noise() => (float)(rnd.NextDouble() * 2 - 1);

    static float[] Make(string name)
    {
        switch (name)
        {
            case "pistol": return Gun(0.22f, 900f, 140f, 0.55f);
            case "mg": return Gun(0.12f, 1400f, 170f, 0.4f);
            case "sniper": return Mix(Gun(0.7f, 600f, 90f, 0.8f), Delay(Tone(0.25f, t => 2400f - 1800f * t, Square, 0.15f, 30f), 0f));
            case "hit": return Tone(0.05f, t => 1900f, Square, 0.5f, 70f);
            case "kill": return Mix(Tone(0.09f, t => 1300f, Square, 0.4f, 35f), Delay(Tone(0.12f, t => 2000f, Square, 0.35f, 30f), 0.06f));
            case "explosion": return Boom(1.1f, 55f);
            case "zap": return Tone(0.22f, t => 1100f - 850f * t, Saw, 0.6f, 14f);
            case "pop": return Mix(Filtered(0.14f, 2500f, 0.6f, 28f), Tone(0.1f, t => 420f - 200f * t, Sine, 0.5f, 30f));
            case "slam": return Mix(Tone(0.45f, t => 95f - 55f * t, Sine, 1f, 7f), Filtered(0.3f, 500f, 0.7f, 14f));
            case "pickup": return Notes(new[] { 784f, 1175f, 1568f }, 0.07f, Sine, 0.6f);
            case "hurt": return Mix(Tone(0.28f, t => 230f - 120f * t, Square, 0.5f, 10f), Filtered(0.2f, 1200f, 0.5f, 18f));
            case "portal": return Mix(Tone(0.7f, t => 180f + 520f * t, Sine, 0.35f, 3f, true), Filtered(0.7f, 1800f, 0.35f, 3f, true));
            case "horn": return Chord(new[] { 220f, 277f, 330f }, 1.0f, Saw, 0.35f);
            case "boss": return Chord(new[] { 98f, 104f, 147f }, 1.8f, Saw, 0.45f);
            case "cleared": return Notes(new[] { 523f, 659f, 784f, 1047f }, 0.11f, Square, 0.35f);
            case "upgrade": return Notes(new[] { 659f, 988f, 1319f }, 0.09f, Sine, 0.6f);
            case "click": return Tone(0.03f, t => 1500f, Square, 0.3f, 120f);
            case "empty": return Mix(Tone(0.04f, t => 600f, Square, 0.3f, 90f), Filtered(0.03f, 4000f, 0.3f, 100f));
            case "switch": return Mix(Filtered(0.08f, 3000f, 0.4f, 40f), Delay(Tone(0.04f, t => 900f, Square, 0.3f, 80f), 0.05f));
            case "win": return Notes(new[] { 523f, 659f, 784f, 1047f, 1319f, 1568f }, 0.14f, Square, 0.35f);
            case "lose": return Notes(new[] { 392f, 330f, 262f, 196f }, 0.28f, Saw, 0.35f);
            case "music": return Music();
        }
        return null;
    }

    // ---- building blocks

    static float Sine(float ph) => Mathf.Sin(ph * 2f * Mathf.PI);
    static float Square(float ph) => (ph % 1f) < 0.5f ? 1f : -1f;
    static float Saw(float ph) => (ph % 1f) * 2f - 1f;

    // A tone whose frequency follows freq(t in 0..1), with an exponential decay (or a swell when `rise`).
    static float[] Tone(float seconds, Func<float, float> freq, Func<float, float> wave, float amp, float decay, bool rise = false)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            ph += freq(t) / Rate;
            float env = rise ? Mathf.Sin(t * Mathf.PI) : Mathf.Exp(-decay * t * seconds) * Mathf.Clamp01(i / 60f);
            d[i] = wave(ph) * amp * env;
        }
        return d;
    }

    // White noise through a one-pole low-pass at `cutoff` Hz.
    static float[] Filtered(float seconds, float cutoff, float amp, float decay, bool rise = false)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float y = 0f, a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / n;
            y += a * (Noise() - y);
            float env = rise ? Mathf.Sin(t * Mathf.PI) : Mathf.Exp(-decay * t * seconds);
            d[i] = y * amp * env * 2f;
        }
        return d;
    }

    // Gunshot: a bright noise crack, a body that darkens quickly, and a low thump.
    static float[] Gun(float seconds, float body, float thump, float tail)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float y = 0f, ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float cutoff = body * Mathf.Exp(-t * 18f) + 150f;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            float nz = Noise();
            y += a * (nz - y);
            float crack = nz * Mathf.Exp(-t * 160f) * 0.6f;
            ph += (thump * Mathf.Exp(-t * 12f) + 40f) / Rate;
            float low = Sine(ph) * Mathf.Exp(-t * 22f);
            d[i] = crack + y * 2.2f * Mathf.Exp(-t / (seconds * tail) * 2.5f) + low * 0.9f;
        }
        return d;
    }

    static float[] Boom(float seconds, float low)
    {
        int n = (int)(seconds * Rate);
        var d = new float[n];
        float y = 0f, y2 = 0f, ph = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            float cutoff = 2200f * Mathf.Exp(-t * 6f) + 80f;
            float a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
            y += a * (Noise() - y);
            y2 += a * (y - y2);
            ph += (low * Mathf.Exp(-t * 2f) + 25f) / Rate;
            d[i] = (y2 * 3f + Sine(ph) * 0.8f) * Mathf.Exp(-t * 3.2f) * Mathf.Clamp01(i / 80f);
        }
        return d;
    }

    static float[] Notes(float[] freqs, float each, Func<float, float> wave, float amp)
    {
        float[] d = new float[0];
        for (int i = 0; i < freqs.Length; i++)
        {
            float f = freqs[i];
            d = Mix(d, Delay(Tone(each * 2.2f, t => f, wave, amp, 9f), each * i));
        }
        return d;
    }

    static float[] Chord(float[] freqs, float seconds, Func<float, float> wave, float amp)
    {
        float[] d = new float[0];
        foreach (float f in freqs)
        {
            float ff = f;
            float[] tone = Tone(seconds, t => ff * (1f + 0.004f * Mathf.Sin(t * 30f)), wave, amp, 1.5f);
            for (int i = 0; i < tone.Length; i++) tone[i] *= Mathf.Clamp01(i / (0.06f * Rate));
            d = Mix(d, tone);
        }
        return LowPass(d, 2200f);
    }

    // 16 s loop at 120 bpm: pulsing bass, an arpeggio and a soft hi-hat, in A minor.
    static float[] Music()
    {
        const float bpm = 120f, beat = 60f / bpm;
        int bars = 8;
        int n = (int)(bars * 4 * beat * Rate);
        var d = new float[n];
        float[] roots = { 110f, 110f, 87.31f, 87.31f, 130.81f, 130.81f, 98f, 98f }; // A A F F C C G G
        int[][] arps = { new[] { 0, 3, 7, 12 }, new[] { 0, 4, 7, 12 }, new[] { 0, 4, 7, 12 }, new[] { 0, 4, 7, 11 } };
        float bassPh = 0f, arpPh = 0f, hat = 0f;
        for (int i = 0; i < n; i++)
        {
            float t = (float)i / Rate;
            int bar = (int)(t / (4 * beat)) % bars;
            float root = roots[bar];
            int[] arp = arps[bar / 2];

            float eighth = beat / 2f;
            float inEighth = t % eighth;
            bassPh += root / Rate;
            float bass = (Saw(bassPh) * 0.6f + Sine(bassPh * 0.5f) * 0.5f) * Mathf.Exp(-inEighth * 9f);

            float sixteenth = beat / 4f;
            int step = (int)(t / sixteenth);
            float inSix = t % sixteenth;
            float note = root * 4f * Mathf.Pow(2f, arp[step % 4] / 12f);
            arpPh += note / Rate;
            float lead = Square(arpPh) * 0.18f * Mathf.Exp(-inSix * 14f);

            float inBeat = t % beat;
            bool off = ((int)(t / eighth)) % 2 == 1;
            hat = Noise() - hat * 0.2f;
            float hh = off ? hat * 0.07f * Mathf.Exp(-inEighth * 60f) : 0f;
            float kick = Sine(55f * inBeat * (1f + 2f * Mathf.Exp(-inBeat * 30f))) * 0.5f * Mathf.Exp(-inBeat * 14f);

            d[i] = bass * 0.5f + lead + hh + kick;
        }
        return LowPass(d, 3500f);
    }

    static float[] LowPass(float[] d, float cutoff)
    {
        float y = 0f, a = 1f - Mathf.Exp(-2f * Mathf.PI * cutoff / Rate);
        for (int i = 0; i < d.Length; i++) { y += a * (d[i] - y); d[i] = y; }
        return d;
    }

    static float[] Delay(float[] d, float seconds)
    {
        int off = (int)(seconds * Rate);
        var r = new float[d.Length + off];
        Array.Copy(d, 0, r, off, d.Length);
        return r;
    }

    static float[] Mix(float[] a, float[] b)
    {
        var r = new float[Mathf.Max(a.Length, b.Length)];
        for (int i = 0; i < a.Length; i++) r[i] += a[i];
        for (int i = 0; i < b.Length; i++) r[i] += b[i];
        return r;
    }

    static void Normalize(float[] d, float peak)
    {
        float m = 0.0001f;
        foreach (float v in d) m = Mathf.Max(m, Mathf.Abs(v));
        float g = peak / m;
        for (int i = 0; i < d.Length; i++) d[i] *= g;
        // tiny fade-out so no clip ends in a click
        int fade = Mathf.Min(400, d.Length);
        for (int i = 0; i < fade; i++) d[d.Length - 1 - i] *= (float)i / fade;
    }

    // ------------------------------------------------------------------ preload

    public static AudioClip Get(string name) => Clip(name);

    // Build every clip up front so the first shot does not hitch.
    public static void Preload()
    {
        foreach (string n in new[] { "pistol", "mg", "sniper", "hit", "kill", "explosion", "zap", "pop", "slam", "pickup", "hurt",
                     "portal", "horn", "boss", "cleared", "upgrade", "click", "empty", "switch", "win", "lose", "music" })
            Clip(n);
    }
}
