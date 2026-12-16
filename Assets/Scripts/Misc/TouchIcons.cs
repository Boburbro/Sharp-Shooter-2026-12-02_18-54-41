using System;
using System.Collections.Generic;
using UnityEngine;

// White button icons for the touch controls, drawn from shapes in code (coordinates run -1..1, y up).
public static class TouchIcons
{
    static readonly Dictionary<string, Sprite> cache = new Dictionary<string, Sprite>();

    public static Sprite Fire => Get("fire", p =>
    {
        // three cartridges side by side
        foreach (float cx in new[] { -0.46f, 0f, 0.46f })
        {
            float x = Mathf.Abs(p.x - cx);
            if (p.y >= -0.48f && p.y <= 0.18f && x <= 0.15f) return true;
            float t = (p.y - 0.18f) / 0.62f;
            if (t > 0f && t <= 1f && x <= 0.15f * Mathf.Sqrt(1f - t * t)) return true;
            if (p.y >= -0.74f && p.y <= -0.57f && x <= 0.17f) return true;
        }
        return false;
    });

    public static Sprite Jump => Get("jump", p =>
    {
        float x = Mathf.Abs(p.x);
        if (x <= 0.62f)
        {
            if (Mathf.Abs(p.y - (0.62f - x * 0.85f)) <= 0.13f) return true;
            if (Mathf.Abs(p.y - (0.1f - x * 0.85f)) <= 0.13f) return true;
        }
        return x <= 0.55f && Mathf.Abs(p.y + 0.72f) <= 0.09f; // the ground
    });

    public static Sprite Aim => Get("aim", p =>
    {
        float r = p.magnitude, x = Mathf.Abs(p.x), y = Mathf.Abs(p.y);
        if (r >= 0.54f && r <= 0.68f) return true;
        if ((x <= 0.065f && y >= 0.3f && y <= 0.92f) || (y <= 0.065f && x >= 0.3f && x <= 0.92f)) return true;
        return r <= 0.11f;
    });

    public static Sprite Swap => Get("swap", p =>
    {
        // two arrows chasing each other round a circle
        float r = p.magnitude, a = Mathf.Repeat(Mathf.Atan2(p.y, p.x) * Mathf.Rad2Deg, 180f);
        if (r >= 0.5f && r <= 0.68f && a >= 25f && a <= 140f) return true;
        foreach (float end in new[] { 140f, 320f })
        {
            float c = Mathf.Cos(end * Mathf.Deg2Rad), s = Mathf.Sin(end * Mathf.Deg2Rad);
            Vector2 outward = new Vector2(c, s), along = new Vector2(-s, c);
            if (InTriangle(p, outward * 0.3f, outward * 0.88f, outward * 0.59f + along * 0.42f)) return true;
        }
        return false;
    });

    public static Sprite Pause => Get("pause", p => Mathf.Abs(Mathf.Abs(p.x) - 0.28f) <= 0.14f && Mathf.Abs(p.y) <= 0.55f);

    // Thin circle used as the rim of every button.
    public static Sprite Ring => Get("ring", p => p.magnitude >= 0.92f && p.magnitude <= 0.995f);

    static bool InTriangle(Vector2 p, Vector2 a, Vector2 b, Vector2 c)
    {
        float Side(Vector2 u, Vector2 v) => (v.x - u.x) * (p.y - u.y) - (v.y - u.y) * (p.x - u.x);
        float d1 = Side(a, b), d2 = Side(b, c), d3 = Side(c, a);
        return (d1 >= 0f && d2 >= 0f && d3 >= 0f) || (d1 <= 0f && d2 <= 0f && d3 <= 0f);
    }

    static Sprite Get(string name, Func<Vector2, bool> inside)
    {
        if (cache.TryGetValue(name, out Sprite s) && s) return s;
        const int n = 192, ss = 3; // supersampled for smooth edges
        var pixels = new Color32[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int hits = 0;
                for (int j = 0; j < ss; j++)
                    for (int i = 0; i < ss; i++)
                        if (inside(new Vector2((x + (i + 0.5f) / ss) / n * 2f - 1f, (y + (j + 0.5f) / ss) / n * 2f - 1f))) hits++;
                pixels[y * n + x] = new Color32(255, 255, 255, (byte)(255 * hits / (ss * ss)));
            }
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        t.SetPixels32(pixels);
        t.Apply();
        return cache[name] = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
