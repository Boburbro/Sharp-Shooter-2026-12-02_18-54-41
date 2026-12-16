#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

// The arena's looks: generated textures, low-poly meshes (trees, rocks, crystals), lamps, landmarks,
// a city skyline beyond the walls and dusk lighting. Gameplay geometry lives in ArenaInstaller.cs.
public static partial class ArenaInstaller
{
    const string TexDir = MatDir + "/Textures";
    const string MeshPath = MatDir + "/Meshes.asset";

    static Texture2D texPanel, texPanelN, texWall, texWallN, texBrick, texBrickN, texGrass, texHazard, texRib, texRibN,
        texWindows, texWindowsE, texDot;
    static Material grass, floorNE, floorNW, floorSE, hazard, facade, outside, rock, bark, leaves, leaves2, bush,
        crystalCyan, crystalPink, lamp, beacon, neonPink, craneYellow, cable, roof, motes;
    static Mesh meshRoot, rockA, rockB, bushMesh, pineMesh, roundTreeMesh, crystalMesh;
    static readonly Dictionary<string, Mesh> boxMeshes = new Dictionary<string, Mesh>();

    // ------------------------------------------------------------------ textures

    static void MakeTextures()
    {
        Directory.CreateDirectory(TexDir);
        const int n = 256;

        // Metal floor panel (one panel per tile of texture): seams, bevels, corner bolts.
        var h = new float[n * n];
        var c = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int d = Mathf.Min(Mathf.Min(x, y), Mathf.Min(n - 1 - x, n - 1 - y));
                float hv = d < 4 ? 0f : d < 10 ? (d - 4) / 6f : 1f;
                foreach (Vector2 b in new[] { new Vector2(18, 18), new Vector2(n - 19, 18), new Vector2(18, n - 19), new Vector2(n - 19, n - 19) })
                {
                    float dist = Vector2.Distance(b, new Vector2(x, y));
                    if (dist < 5f) hv = 1.1f + 0.4f * (1f - dist / 5f);
                }
                float v = d < 4 ? 0.42f : 0.84f + 0.14f * (Fbm(x, y, n, 1) - 0.5f);
                if (d >= 4 && d < 7) v += 0.07f;
                v *= 0.9f + 0.1f * Fbm(x, y, n, 9);
                h[y * n + x] = hv;
                c[y * n + x] = Gray(v);
            }
        texPanel = SaveTex("Panel", n, c, false);
        texPanelN = SaveTex("Panel_N", n, NormalFrom(h, n, 2.5f), true);

        // Wall panel (2 x 2 m): side seams, a groove across the middle, vent slits below.
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int dx = Mathf.Min(x, n - 1 - x);
                float hv = 1f, v = 0.86f + 0.1f * (Fbm(x, y, n, 4) - 0.5f);
                if (Mathf.Abs(y - 128) < 7) { hv = 0.35f; v = 0.72f; }
                if (x >= 72 && x < 184 && y >= 36 && y < 92 && (y - 36) % 14 < 5) { hv = 0.1f; v = 0.3f; }
                if (dx < 3) { hv = 0f; v = 0.5f; }
                v *= 0.88f + 0.12f * Noise(x * 16f / n, y * 2f / n, 16, 2, 5);
                h[y * n + x] = hv;
                c[y * n + x] = Gray(v);
            }
        texWall = SaveTex("Wall", n, c, false);
        texWallN = SaveTex("Wall_N", n, NormalFrom(h, n, 2f), true);

        // Stone blocks (2 x 2 m, four courses).
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int row = y / 64, off = (row % 2) * 64, bx = (x + off) % 128, by = y % 64, id = ((x + off) / 128) % 2;
                bool mortar = by < 5 || bx < 5;
                int edge = Mathf.Min(Mathf.Min(by - 5, 63 - by), Mathf.Min(bx - 5, 127 - bx));
                float f = Fbm(x, y, n, 12);
                h[y * n + x] = mortar ? 0f : Mathf.Clamp01(edge / 6f) * (0.8f + 0.2f * f);
                c[y * n + x] = Gray(mortar ? 0.5f : 0.8f + 0.2f * (Hash(id, row, 3) - 0.5f) + 0.16f * (f - 0.5f));
            }
        texBrick = SaveTex("Brick", n, c, false);
        texBrickN = SaveTex("Brick_N", n, NormalFrom(h, n, 3f), true);

        // Corrugated metal (1 m).
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float s = 0.5f + 0.5f * Mathf.Sin(x * Mathf.PI * 2f * 6f / n);
                h[y * n + x] = s;
                c[y * n + x] = Gray((0.74f + 0.2f * s) * (0.88f + 0.12f * Fbm(x, y, n, 17)));
            }
        texRib = SaveTex("Rib", n, c, false);
        texRibN = SaveTex("Rib_N", n, NormalFrom(h, n, 1.5f), true);

        // Grass with dirt patches (4 m), already coloured.
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color col = Color.Lerp(Hex("3F6B32"), Hex("78A24B"), Fbm(x, y, n, 21));
                float g = Fbm(x, y, n, 33);
                if (g > 0.6f) col = Color.Lerp(col, Hex("7D6A4A"), Mathf.Clamp01((g - 0.6f) * 6f));
                col *= 0.92f + 0.16f * Hash(x, y, 5);
                col.a = 1f;
                c[y * n + x] = col;
            }
        texGrass = SaveTex("Grass", n, c, false);

        // Hazard stripes (1 m).
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                Color col = ((x + y) / 64) % 2 == 0 ? Hex("E8B923") : Hex("232323");
                col *= 0.9f + 0.1f * Fbm(x, y, n, 40);
                col.a = 1f;
                c[y * n + x] = col;
            }
        texHazard = SaveTex("Hazard", n, c, false);

        // City facade (16 x 16 m): 8 x 8 windows, some lit (emission map).
        const int w = 512;
        var fc = new Color[w * w];
        var fe = new Color[w * w];
        for (int y = 0; y < w; y++)
            for (int x = 0; x < w; x++)
            {
                int cx = x / 64, cy = y / 64, lx = x % 64, ly = y % 64;
                bool window = lx >= 10 && lx < 54 && ly >= 14 && ly < 50 && Mathf.Abs(lx - 32) > 1;
                float v = ly < 6 ? 0.34f : 0.22f + 0.06f * Fbm(x, y, w, 50);
                Color e = Color.black;
                if (window)
                {
                    v = 0.1f + 0.05f * ly / 64f;
                    if (Hash(cx, cy, 7) > 0.6f)
                        e = (Hash(cx, cy, 8) > 0.45f ? new Color(1f, 0.8f, 0.55f) : new Color(0.55f, 0.85f, 1f)) * (0.55f + 0.45f * Hash(cx, cy, 9));
                }
                e.a = 1f;
                fc[y * w + x] = Gray(v);
                fe[y * w + x] = e;
            }
        texWindows = SaveTex("Windows", w, fc, false);
        texWindowsE = SaveTex("Windows_E", w, fe, false);

        // Soft dot for floating particles.
        const int dn = 64;
        var dc = new Color[dn * dn];
        for (int y = 0; y < dn; y++)
            for (int x = 0; x < dn; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(dn / 2f, dn / 2f)) / (dn / 2f);
                float a = Mathf.Clamp01(1f - d);
                dc[y * dn + x] = new Color(1f, 1f, 1f, a * a);
            }
        texDot = SaveTex("Dot", dn, dc, false, true);
    }

    static Color Gray(float v) => new Color(v, v, v, 1f);

    static Texture2D SaveTex(string name, int n, Color[] pixels, bool normal, bool clamp = false)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.SetPixels(pixels);
        string path = $"{TexDir}/{name}.png";
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path, ImportAssetOptions.ForceUpdate);
        var imp = (TextureImporter)AssetImporter.GetAtPath(path);
        imp.textureType = normal ? TextureImporterType.NormalMap : TextureImporterType.Default;
        imp.wrapMode = clamp ? TextureWrapMode.Clamp : TextureWrapMode.Repeat;
        imp.alphaIsTransparency = clamp;
        imp.mipmapEnabled = true;
        imp.anisoLevel = 8;
        imp.filterMode = FilterMode.Trilinear;
        imp.SaveAndReimport();
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Color[] NormalFrom(float[] h, int n, float strength)
    {
        var c = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float dx = h[y * n + (x + n - 1) % n] - h[y * n + (x + 1) % n];
                float dy = h[((y + n - 1) % n) * n + x] - h[((y + 1) % n) * n + x];
                Vector3 nn = new Vector3(dx * strength, dy * strength, 1f).normalized;
                c[y * n + x] = new Color(nn.x * 0.5f + 0.5f, nn.y * 0.5f + 0.5f, nn.z * 0.5f + 0.5f, 1f);
            }
        return c;
    }

    static float Hash(int x, int y, int s)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + s * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0xFFFFFF) / 16777215f;
        }
    }

    // Tileable value noise; x and y are in cells, the pattern repeats every px / py cells.
    static float Noise(float x, float y, int px, int py, int seed)
    {
        int x0 = Mathf.FloorToInt(x), y0 = Mathf.FloorToInt(y);
        float fx = x - x0, fy = y - y0;
        fx = fx * fx * (3f - 2f * fx);
        fy = fy * fy * (3f - 2f * fy);
        int W(int v, int p) => ((v % p) + p) % p;
        float a = Hash(W(x0, px), W(y0, py), seed), b = Hash(W(x0 + 1, px), W(y0, py), seed);
        float c = Hash(W(x0, px), W(y0 + 1, py), seed), d = Hash(W(x0 + 1, px), W(y0 + 1, py), seed);
        return Mathf.Lerp(Mathf.Lerp(a, b, fx), Mathf.Lerp(c, d, fx), fy);
    }

    static float Fbm(int x, int y, int n, int seed)
    {
        float v = 0f, amp = 0.5f, total = 0f;
        for (int o = 0, p = 4; o < 4; o++, p *= 2)
        {
            v += amp * Noise(x * (float)p / n, y * (float)p / n, p, p, seed + o);
            total += amp;
            amp *= 0.5f;
        }
        return v / total;
    }

    // ------------------------------------------------------------------ materials

    static void MakeArtMaterials()
    {
        grass = Mat("Grass", Color.white, 0f, texGrass, null, 0.25f, 0.05f);
        floorNE = Mat("FloorNE", Hex("5B4B44"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
        floorNW = Mat("FloorNW", Hex("3E5566"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
        floorSE = Mat("FloorSE", Hex("4B3F68"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
        hazard = Mat("Hazard", Color.white, 0f, texHazard, null, 1f, 0.2f);
        facade = Mat("Facade", Hex("7C86AC"), 0f, texWindows, null, 1f / 16f, 0.4f, texWindowsE, 1.6f);
        outside = Mat("Outside", Hex("2B2A3A"), 0f, texPanel, texPanelN, 0.25f, 0.1f);
        rock = Mat("Rock", Hex("8E8697"), 0f, null, null, 1f, 0.05f);
        bark = Mat("Bark", Hex("6B4A33"), 0f, null, null, 1f, 0.05f);
        leaves = Mat("Leaves", Hex("3E8C4A"), 0f, null, null, 1f, 0.1f);
        leaves2 = Mat("Leaves2", Hex("7FAE3C"), 0f, null, null, 1f, 0.1f);
        bush = Mat("Bush", Hex("4E9A46"), 0f, null, null, 1f, 0.1f);
        crystalCyan = Mat("CrystalCyan", Hex("3FE6FF"), 2.2f, null, null, 1f, 0.8f);
        crystalPink = Mat("CrystalPink", Hex("FF4FD0"), 2.2f, null, null, 1f, 0.8f);
        lamp = Mat("Lamp", Hex("FFE2A8"), 3f);
        beacon = Mat("Beacon", Hex("FF3030"), 3f);
        neonPink = Mat("NeonPink", Hex("FF3FA8"), 2f);
        craneYellow = Mat("CraneYellow", Hex("E8B923"), 0f, texPanel, texPanelN, 1f, 0.3f);
        cable = Mat("Cable", Hex("222228"));
        roof = Mat("Roof", Hex("3A3F55"), 0f, texPanel, texPanelN, 0.25f, 0.2f);

        string path = $"{MatDir}/Motes.mat";
        motes = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!motes) { motes = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit")); AssetDatabase.CreateAsset(motes, path); }
        motes.SetTexture("_BaseMap", texDot);
        motes.SetColor("_BaseColor", new Color(1f, 0.85f, 0.6f, 0.9f));
        motes.SetFloat("_Surface", 1f);
        motes.SetFloat("_Blend", 2f); // additive
        motes.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        motes.SetFloat("_DstBlend", (float)BlendMode.One);
        motes.SetFloat("_SrcBlendAlpha", (float)BlendMode.One);
        motes.SetFloat("_DstBlendAlpha", (float)BlendMode.One);
        motes.SetFloat("_ZWrite", 0f);
        motes.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        motes.SetOverrideTag("RenderType", "Transparent");
        motes.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(motes);
    }

    // ------------------------------------------------------------------ meshes

    static void ResetMeshes()
    {
        AssetDatabase.DeleteAsset(MeshPath);
        boxMeshes.Clear();
        meshRoot = null;
    }

    static void AddMesh(Mesh m)
    {
        if (!meshRoot) { AssetDatabase.CreateAsset(m, MeshPath); meshRoot = m; }
        else AssetDatabase.AddObjectToAsset(m, meshRoot);
    }

    // Cube whose UVs are in metres, so textures keep the same scale on boxes of any size.
    static Mesh BoxMesh(Vector3 size)
    {
        size = Abs(size);
        string key = $"{size.x:F2}x{size.y:F2}x{size.z:F2}";
        if (boxMeshes.TryGetValue(key, out Mesh cached) && cached) return cached;
        var verts = new List<Vector3>();
        var norms = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        foreach (Vector3 n in new[] { Vector3.right, Vector3.left, Vector3.up, Vector3.down, Vector3.forward, Vector3.back })
        {
            Vector3 v = Mathf.Abs(n.y) > 0.5f ? Vector3.forward : Vector3.up;
            Vector3 u = Vector3.Cross(n, v);
            float su = Mathf.Abs(Vector3.Dot(size, u)), sv = Mathf.Abs(Vector3.Dot(size, v));
            int start = verts.Count;
            for (int i = 0; i < 4; i++)
            {
                float a = i < 2 ? -1f : 1f, b = i == 1 || i == 2 ? 1f : -1f;
                verts.Add(0.5f * (n + a * u + b * v));
                norms.Add(n);
                uvs.Add(new Vector2((a * 0.5f + 0.5f) * su, (b * 0.5f + 0.5f) * sv));
            }
            tris.AddRange(new[] { start, start + 1, start + 2, start, start + 2, start + 3 });
        }
        var m = new Mesh { name = "Box " + key };
        m.SetVertices(verts);
        m.SetNormals(norms);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateTangents();
        m.RecalculateBounds();
        AddMesh(m);
        boxMeshes[key] = m;
        return m;
    }

    // Flat-shaded mesh built from loose triangles; each triangle is turned to face away from `inside`.
    class FlatMesh
    {
        readonly List<Vector3> v = new List<Vector3>();
        readonly List<int>[] subs;
        public FlatMesh(int submeshes) { subs = new List<int>[submeshes]; for (int i = 0; i < submeshes; i++) subs[i] = new List<int>(); }

        public void Tri(Vector3 a, Vector3 b, Vector3 c, Vector3 inside, int sub = 0)
        {
            if (Vector3.Dot(Vector3.Cross(b - a, c - a), (a + b + c) / 3f - inside) < 0f) (b, c) = (c, b);
            int i = v.Count;
            v.Add(a); v.Add(b); v.Add(c);
            subs[sub].AddRange(new[] { i, i + 1, i + 2 });
        }

        public void Blob(List<Vector3[]> tris, Vector3 centre, Vector3 scale, int sub)
        {
            foreach (Vector3[] t in tris)
                Tri(centre + Vector3.Scale(t[0], scale), centre + Vector3.Scale(t[1], scale), centre + Vector3.Scale(t[2], scale), centre, sub);
        }

        public Mesh Build(string name)
        {
            var m = new Mesh { name = name };
            m.SetVertices(v);
            m.subMeshCount = subs.Length;
            for (int i = 0; i < subs.Length; i++) m.SetTriangles(subs[i], i);
            m.RecalculateNormals();
            m.RecalculateBounds();
            AddMesh(m);
            return m;
        }
    }

    // Icosphere of radius ~1 with its vertices pushed in and out a little.
    static List<Vector3[]> Ico(int subdivisions, int seed, float jitter)
    {
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var p = new List<Vector3> {
            new Vector3(-1, t, 0), new Vector3(1, t, 0), new Vector3(-1, -t, 0), new Vector3(1, -t, 0),
            new Vector3(0, -1, t), new Vector3(0, 1, t), new Vector3(0, -1, -t), new Vector3(0, 1, -t),
            new Vector3(t, 0, -1), new Vector3(t, 0, 1), new Vector3(-t, 0, -1), new Vector3(-t, 0, 1) };
        for (int i = 0; i < p.Count; i++) p[i] = p[i].normalized;
        var f = new List<int> { 0,11,5, 0,5,1, 0,1,7, 0,7,10, 0,10,11, 1,5,9, 5,11,4, 11,10,2, 10,7,6, 7,1,8,
            3,9,4, 3,4,2, 3,2,6, 3,6,8, 3,8,9, 4,9,5, 2,4,11, 6,2,10, 8,6,7, 9,8,1 };
        for (int s = 0; s < subdivisions; s++)
        {
            var mids = new Dictionary<long, int>();
            int Mid(int a, int b)
            {
                long key = ((long)Mathf.Min(a, b) << 32) | (uint)Mathf.Max(a, b);
                if (!mids.TryGetValue(key, out int idx)) { idx = p.Count; p.Add(((p[a] + p[b]) * 0.5f).normalized); mids[key] = idx; }
                return idx;
            }
            var nf = new List<int>();
            for (int i = 0; i < f.Count; i += 3)
            {
                int a = f[i], b = f[i + 1], c = f[i + 2], ab = Mid(a, b), bc = Mid(b, c), ca = Mid(c, a);
                nf.AddRange(new[] { a, ab, ca, b, bc, ab, c, ca, bc, ab, bc, ca });
            }
            f = nf;
        }
        var rnd = new System.Random(seed);
        for (int i = 0; i < p.Count; i++) p[i] *= 1f + jitter * ((float)rnd.NextDouble() * 2f - 1f);
        var tris = new List<Vector3[]>();
        for (int i = 0; i < f.Count; i += 3) tris.Add(new[] { p[f[i]], p[f[i + 1]], p[f[i + 2]] });
        return tris;
    }

    static void Cone(FlatMesh m, float baseY, float height, float radius, int sides, System.Random rnd, int sub)
    {
        var ring = new Vector3[sides];
        for (int i = 0; i < sides; i++)
        {
            float a = (i + (float)rnd.NextDouble() * 0.3f) / sides * Mathf.PI * 2f;
            float r = radius * (0.88f + 0.24f * (float)rnd.NextDouble());
            ring[i] = new Vector3(Mathf.Cos(a) * r, baseY + ((float)rnd.NextDouble() - 0.5f) * 0.15f, Mathf.Sin(a) * r);
        }
        Vector3 apex = new Vector3(((float)rnd.NextDouble() - 0.5f) * 0.15f, baseY + height, ((float)rnd.NextDouble() - 0.5f) * 0.15f);
        Vector3 bottom = new Vector3(0, baseY, 0);
        Vector3 inside = new Vector3(0, baseY + height * 0.3f, 0);
        for (int i = 0; i < sides; i++)
        {
            Vector3 a = ring[i], b = ring[(i + 1) % sides];
            m.Tri(a, b, apex, inside, sub);
            m.Tri(a, b, bottom, bottom + Vector3.up, sub);
        }
    }

    static void Prism(FlatMesh m, float y0, float y1, float radius, int sides, int sub)
    {
        for (int i = 0; i < sides; i++)
        {
            float a0 = i * Mathf.PI * 2f / sides, a1 = (i + 1) * Mathf.PI * 2f / sides;
            Vector3 p0 = new Vector3(Mathf.Cos(a0) * radius, 0, Mathf.Sin(a0) * radius), p1 = new Vector3(Mathf.Cos(a1) * radius, 0, Mathf.Sin(a1) * radius);
            Vector3 inside = new Vector3(0, (y0 + y1) * 0.5f, 0);
            m.Tri(p0 + Vector3.up * y0, p1 + Vector3.up * y0, p1 + Vector3.up * y1, inside, sub);
            m.Tri(p0 + Vector3.up * y0, p1 + Vector3.up * y1, p0 + Vector3.up * y1, inside, sub);
        }
    }

    static void MakeMeshes()
    {
        var m = new FlatMesh(1);
        m.Blob(Ico(1, 3, 0.22f), new Vector3(0, 0.45f, 0), new Vector3(1f, 0.65f, 1.1f), 0);
        rockA = m.Build("Rock A");
        m = new FlatMesh(1);
        m.Blob(Ico(0, 8, 0.25f), new Vector3(0, 0.5f, 0), new Vector3(1.1f, 0.8f, 0.9f), 0);
        rockB = m.Build("Rock B");
        m = new FlatMesh(1);
        m.Blob(Ico(1, 5, 0.15f), new Vector3(0, 0.4f, 0), new Vector3(1f, 0.7f, 1f), 0);
        bushMesh = m.Build("Bush");

        var rnd = new System.Random(11);
        m = new FlatMesh(2);
        Prism(m, 0f, 1.1f, 0.2f, 6, 0);
        Cone(m, 0.8f, 1.9f, 1.5f, 7, rnd, 1);
        Cone(m, 1.8f, 1.7f, 1.15f, 7, rnd, 1);
        Cone(m, 2.8f, 1.5f, 0.8f, 7, rnd, 1);
        pineMesh = m.Build("Pine");

        m = new FlatMesh(2);
        Prism(m, 0f, 2.2f, 0.2f, 6, 0);
        m.Blob(Ico(1, 21, 0.2f), new Vector3(0, 3.1f, 0), Vector3.one * 1.6f, 1);
        m.Blob(Ico(1, 22, 0.2f), new Vector3(0.9f, 2.5f, 0.4f), Vector3.one * 1.0f, 1);
        roundTreeMesh = m.Build("Round Tree");

        // long hexagonal crystal with pointed ends
        m = new FlatMesh(1);
        var low = new Vector3[6];
        var high = new Vector3[6];
        for (int i = 0; i < 6; i++)
        {
            float a = i * Mathf.PI / 3f;
            low[i] = new Vector3(Mathf.Cos(a) * 0.3f, 0.3f, Mathf.Sin(a) * 0.3f);
            high[i] = new Vector3(Mathf.Cos(a) * 0.3f, 1.6f, Mathf.Sin(a) * 0.3f);
        }
        Vector3 bottomTip = Vector3.zero, topTip = new Vector3(0, 2.2f, 0), mid = new Vector3(0, 1f, 0);
        for (int i = 0; i < 6; i++)
        {
            int j = (i + 1) % 6;
            m.Tri(low[i], low[j], bottomTip, mid);
            m.Tri(low[i], low[j], high[j], mid);
            m.Tri(low[i], high[j], high[i], mid);
            m.Tri(high[i], high[j], topTip, mid);
        }
        crystalMesh = m.Build("Crystal");
    }

    static GameObject Piece(Transform parent, string name, Mesh mesh, Material[] mats, Vector3 pos, float yaw, Vector3 scale)
    {
        var g = new GameObject(name, typeof(MeshFilter), typeof(MeshRenderer));
        g.transform.SetParent(parent, false);
        g.transform.SetPositionAndRotation(pos, Quaternion.Euler(0, yaw, 0));
        g.transform.localScale = scale;
        g.GetComponent<MeshFilter>().sharedMesh = mesh;
        g.GetComponent<MeshRenderer>().sharedMaterials = mats;
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic);
        return g;
    }

    static Light PointLight(Transform parent, Vector3 pos, Color color, float intensity, float range)
    {
        var g = new GameObject("Light");
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        Light l = g.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = color;
        l.intensity = intensity;
        l.range = range;
        l.shadows = LightShadows.None;
        return l;
    }

    // Moving pieces must not be marked static or they would be batched in place.
    static void Dynamic(GameObject g)
    {
        foreach (Transform t in g.GetComponentsInChildren<Transform>(true))
            GameObjectUtility.SetStaticEditorFlags(t.gameObject, 0);
    }

    // ------------------------------------------------------------------ decoration

    static void Decorate(Transform arena)
    {
        Transform d = Group(arena, "Decor");
        DecorPlaza(Group(d, "Plaza Decor"));
        DecorRoads(Group(d, "Road Decor"));
        DecorTowers(Group(d, "Towers Decor"));
        DecorContainers(Group(d, "Containers Decor"));
        DecorRuins(Group(d, "Ruins Decor"));
        DecorTerraces(Group(d, "Terraces Decor"));
        DecorPortals(Group(d, "Portal Lights"));
    }

    static void DecorPlaza(Transform t)
    {
        // hazard band along the plaza's top edge
        foreach (Vector3 dir in Dirs)
        {
            Vector3 side = new Vector3(dir.z, 0, -dir.x);
            Box(t, "Hazard", dir * 7.03f + Vector3.up * 1.0f, Abs(side * 14.1f) + Abs(dir) * 0.04f + Vector3.up * 0.3f, hazard, false);
        }
        // lamps on the four pillars
        foreach (Vector3 p in new[] { new Vector3(11, 0, 11), new Vector3(-11, 0, 11), new Vector3(11, 0, -11), new Vector3(-11, 0, -11) })
        {
            Box(t, "Lamp", p + Vector3.up * 5.45f, new Vector3(0.9f, 0.45f, 0.9f), lamp, false);
            PointLight(t, p + Vector3.up * 6.2f, Hex("FFD9A0"), 2.5f, 16f);
        }

        // hologram above the spawn pad: two counter-rotating rings around a bobbing crystal
        var holo = new GameObject("Hologram").transform;
        holo.SetParent(t, false);
        holo.position = new Vector3(0, 6.5f, 0);
        for (int ring = 0; ring < 2; ring++)
        {
            var r = new GameObject("Ring").transform;
            r.SetParent(holo, false);
            r.localRotation = Quaternion.Euler(ring == 0 ? 0f : 18f, 0, 0);
            var spin = r.gameObject.AddComponent<Spinner>();
            spin.degreesPerSecond = ring == 0 ? 35f : -55f;
            float radius = ring == 0 ? 2.6f : 1.9f;
            for (int i = 0; i < 18; i++)
            {
                float a = i * 20f;
                Vector3 local = Quaternion.Euler(0, a, 0) * Vector3.forward * radius;
                GameObject seg = Box(r, "Segment", Vector3.zero, new Vector3(0.6f, 0.08f, 0.12f), ring == 0 ? trim : neonPink, false);
                seg.transform.localPosition = local;
                seg.transform.localRotation = Quaternion.Euler(0, a + 90f, 0);
            }
        }
        GameObject core = Piece(holo, "Core", crystalMesh, new[] { crystalCyan }, holo.position + Vector3.down * 1.1f, 0f, Vector3.one * 1f);
        var coreSpin = core.AddComponent<Spinner>();
        coreSpin.degreesPerSecond = 60f;
        coreSpin.bobHeight = 0.35f;
        coreSpin.bobSpeed = 1.6f;
        Light l = PointLight(holo, holo.position + Vector3.down * 1.5f, Hex("4FE0FF"), 3f, 14f);
        coreSpin.pulseLight = l;
        Dynamic(holo.gameObject);
    }

    // Glowing lines along the four roads and lamp posts beside them.
    static void DecorRoads(Transform t)
    {
        foreach (Vector3 dir in Dirs)
        {
            Vector3 side = new Vector3(dir.z, 0, -dir.x);
            foreach (float s in new[] { -5.1f, 5.1f })
                Box(t, "Road Line", dir * 32.5f + side * s + Vector3.up * 0.015f, Abs(dir * 32f) + Abs(side) * 0.16f + Vector3.up * 0.03f, trim, false);
            // dashed centre line
            for (float a = 18f; a < 47f; a += 4f)
                Box(t, "Road Dash", dir * a + Vector3.up * 0.012f, Abs(dir * 1.8f) + Abs(side) * 0.25f + Vector3.up * 0.024f, wall, false);
        }
        LampPost(t, new Vector3(6.6f, 0, 34f), Vector3.left);
        LampPost(t, new Vector3(-6.6f, 0, -34f), Vector3.right);
        LampPost(t, new Vector3(34f, 0, -6.6f), Vector3.forward);
        LampPost(t, new Vector3(-34f, 0, 6.6f), Vector3.back);
    }

    static void LampPost(Transform t, Vector3 p, Vector3 dir)
    {
        Box(t, "Lamp Base", p + Vector3.up * 0.2f, new Vector3(0.6f, 0.4f, 0.6f), wallDark);
        Box(t, "Lamp Pole", p + Vector3.up * 2.8f, new Vector3(0.22f, 5.6f, 0.22f), coverDark);
        Box(t, "Lamp Arm", p + Vector3.up * 5.5f + dir * 0.65f, Abs(dir) * 1.3f + (Vector3.one - Abs(dir)) * 0.14f, coverDark, false);
        Box(t, "Lamp Head", p + Vector3.up * 5.35f + dir * 1.2f, new Vector3(0.55f, 0.16f, 0.55f), lamp, false);
        PointLight(t, p + Vector3.up * 4.8f + dir * 1.2f, Hex("FFD08A"), 2.5f, 15f);
    }

    static void DecorTowers(Transform t)
    {
        Vector3[] decks = { new Vector3(22, 0, 38), new Vector3(38, 0, 22), new Vector3(38, 0, 38) };
        foreach (Vector3 p in decks)
        {
            Box(t, "Hazard", p + Vector3.up * 0.3f, new Vector3(8.08f, 0.5f, 8.08f), hazard, false);
            foreach (Vector3 corner in new[] { new Vector3(3.7f, 0, 3.7f), new Vector3(-3.7f, 0, 3.7f), new Vector3(3.7f, 0, -3.7f), new Vector3(-3.7f, 0, -3.7f) })
            {
                Box(t, "Post", p + corner + Vector3.up * 3.6f, new Vector3(0.18f, 1.2f, 0.18f), coverDark, false);
                Box(t, "Post Light", p + corner + Vector3.up * 4.25f, new Vector3(0.3f, 0.12f, 0.3f), pylon, false);
            }
            PointLight(t, p + Vector3.up * 5.5f, Hex("FFA040"), 2.5f, 13f);
        }
        // radio mast with a blinking beacon
        Vector3 m = new Vector3(41.5f, 3f, 41.5f);
        Box(t, "Mast", m + Vector3.up * 5f, new Vector3(0.35f, 10f, 0.35f), wallDark);
        for (int i = 1; i <= 4; i++)
            Box(t, "Mast Rung", m + Vector3.up * (i * 2f), new Vector3(1.2f, 0.12f, 0.12f), wallDark, false);
        Box(t, "Beacon", m + Vector3.up * 10.2f, new Vector3(0.5f, 0.4f, 0.5f), beacon, false);
        var blink = PointLight(t, m + Vector3.up * 10.8f, Hex("FF3030"), 3f, 10f);
        var s = blink.gameObject.AddComponent<Spinner>();
        s.degreesPerSecond = 0f;
        s.bobSpeed = 3f;
        s.pulseLight = blink;
        s.pulseAmount = 0.9f;
    }

    static void DecorContainers(Transform t)
    {
        // painted parking lines on the yard floor
        for (int i = 0; i < 4; i++)
            Box(t, "Yard Line", new Vector3(-45f + i * 10f, 0.012f, 16.5f), new Vector3(0.2f, 0.024f, 3f), crateYellow, false);
        Box(t, "Yard Line", new Vector3(-30f, 0.012f, 15f), new Vector3(30f, 0.024f, 0.2f), crateYellow, false);
        LampPost(t, new Vector3(-36f, 0, 46.5f), Vector3.back);
        LampPost(t, new Vector3(-46.5f, 0, 34f), Vector3.right);

        // tower crane in the corner whose arm slowly turns over the yard, a container hanging from it
        Vector3 b = new Vector3(-45.5f, 0, 45.5f);
        Box(t, "Crane Foot", b + Vector3.up * 0.4f, new Vector3(3f, 0.8f, 3f), wallDark);
        Box(t, "Crane Mast", b + Vector3.up * 11f, new Vector3(1.4f, 22f, 1.4f), craneYellow);
        for (float y = 2f; y < 22f; y += 2.5f)
            Box(t, "Crane Brace", b + Vector3.up * y, new Vector3(1.55f, 0.15f, 1.55f), coverDark, false);
        var top = new GameObject("Crane Top").transform;
        top.SetParent(t, false);
        top.position = b + Vector3.up * 22f;
        top.rotation = Quaternion.Euler(0, 135f, 0);
        Box(top, "Cab", top.position + Vector3.up * 0.9f, new Vector3(2f, 1.8f, 2f), craneYellow, false);
        GameObject jib = Box(top, "Jib", Vector3.zero, new Vector3(1f, 0.9f, 30f), craneYellow, false);
        jib.transform.localPosition = new Vector3(0, 2.2f, 11f);
        GameObject counter = Box(top, "Counter Jib", Vector3.zero, new Vector3(1f, 0.9f, 8f), craneYellow, false);
        counter.transform.localPosition = new Vector3(0, 2.2f, -5.5f);
        GameObject weight = Box(top, "Counterweight", Vector3.zero, new Vector3(1.8f, 1.6f, 2.5f), wallDark, false);
        weight.transform.localPosition = new Vector3(0, 1.4f, -8f);
        GameObject tip = Box(top, "Tip Light", Vector3.zero, new Vector3(0.4f, 0.4f, 0.4f), beacon, false);
        tip.transform.localPosition = new Vector3(0, 2.9f, 25.8f);
        GameObject rope = Box(top, "Cable", Vector3.zero, new Vector3(0.08f, 9f, 0.08f), cable, false);
        rope.transform.localPosition = new Vector3(0, -2.6f, 18f);
        GameObject load = Box(top, "Hanging Container", Vector3.zero, new Vector3(2.5f, 2.6f, 6.2f), crateBlue, false);
        load.transform.localPosition = new Vector3(0, -8.4f, 18f);
        top.gameObject.AddComponent<Spinner>().degreesPerSecond = 5f;
        Dynamic(top.gameObject);
    }

    static void DecorRuins(Transform t)
    {
        var rnd = new System.Random(5);
        float R() => (float)rnd.NextDouble();

        foreach (Vector3 p in new[] { new Vector3(-45, 0, -45), new Vector3(-46, 0, -31), new Vector3(-33, 0, -46), new Vector3(-12, 0, -44),
                                      new Vector3(-24.5f, 0, -24.5f), new Vector3(-11, 0, -17), new Vector3(-38, 0, -11), new Vector3(-22, 0, -36.5f) })
        {
            bool pine = R() < 0.55f;
            float sc = 1.1f + R() * 0.6f;
            GameObject tree = Piece(t, pine ? "Pine" : "Tree", pine ? pineMesh : roundTreeMesh,
                new[] { bark, R() < 0.5f ? leaves : leaves2 }, p, R() * 360f, Vector3.one * sc);
            CapsuleCollider col = tree.AddComponent<CapsuleCollider>();
            col.radius = 0.3f; col.height = 3f; col.center = new Vector3(0, 1.5f, 0);
            GameObjectUtility.SetStaticEditorFlags(tree, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
            for (int i = 0; i < 2; i++)
            {
                Vector3 off = Quaternion.Euler(0, R() * 360f, 0) * Vector3.forward * (1.6f + R());
                Piece(t, "Bush", bushMesh, new[] { bush }, p + off, R() * 360f, new Vector3(0.7f, 0.6f, 0.7f) * (0.7f + R() * 0.6f));
            }
        }
        foreach (Vector3 p in new[] { new Vector3(-43, 0, -40), new Vector3(-28, 0, -46.5f), new Vector3(-14, 0, -26), new Vector3(-36, 0, -20.5f),
                                      new Vector3(-26, 0, -12), new Vector3(-14, 0, -40), new Vector3(-44, 0, -15) })
        {
            float sc = 0.8f + R() * 0.8f;
            GameObject r = Piece(t, "Rock", R() < 0.5f ? rockA : rockB, new[] { rock }, p, R() * 360f, Vector3.one * sc);
            BoxCollider col = r.AddComponent<BoxCollider>();
            Bounds b = r.GetComponent<MeshFilter>().sharedMesh.bounds;
            col.center = b.center; col.size = b.size * 0.8f;
            GameObjectUtility.SetStaticEditorFlags(r, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
        }
        // small pebbles and a fallen column
        for (int i = 0; i < 14; i++)
        {
            Vector3 p = new Vector3(-46 + R() * 34f, 0, -46 + R() * 34f);
            Piece(t, "Pebble", rockB, new[] { rock }, p, R() * 360f, Vector3.one * (0.2f + R() * 0.25f));
        }
        GameObject column = Box(t, "Fallen Column", new Vector3(-20f, 0.55f, -29f), new Vector3(1.1f, 1.1f, 5f), stoneDark);
        column.transform.rotation = Quaternion.Euler(0, 25f, 6f);
        // vines: green caps on top of the ruined walls
        foreach (var (pos, size) in new[] { (new Vector3(-18, 2.2f, -22), new Vector3(7, 0.12f, 0.9f)), (new Vector3(-24, 3.2f, -16), new Vector3(0.9f, 0.12f, 6)),
                                            (new Vector3(-34, 3.5f, -28), new Vector3(12, 0.12f, 0.9f)), (new Vector3(-40, 3.5f, -34), new Vector3(0.9f, 0.12f, 12)) })
            Box(t, "Moss", pos + Vector3.up * 0.06f, size, bush, false);
        PointLight(t, new Vector3(-34, 4.5f, -34), Hex("FFC070"), 2f, 12f);
    }

    static void DecorTerraces(Transform t)
    {
        var rnd = new System.Random(9);
        float R() => (float)rnd.NextDouble();
        foreach (var (p, pink) in new[] { (new Vector3(44, 0, -44), false), (new Vector3(12, 0, -43), true), (new Vector3(45, 0, -28.5f), true),
                                          (new Vector3(36, 0, -45), false), (new Vector3(24.5f, 1f, -24.5f), false), (new Vector3(39.5f, 1f, -39.5f), true) })
        {
            Transform cluster = Group(t, "Crystals");
            int count = 3 + rnd.Next(3);
            for (int i = 0; i < count; i++)
            {
                Vector3 off = i == 0 ? Vector3.zero : Quaternion.Euler(0, R() * 360f, 0) * Vector3.forward * (0.4f + R() * 0.5f);
                GameObject c = Piece(cluster, "Crystal", crystalMesh, new[] { pink ? crystalPink : crystalCyan }, p + off, R() * 360f,
                    Vector3.one * (i == 0 ? 1.2f : 0.5f + R() * 0.5f));
                c.transform.rotation = Quaternion.Euler(i == 0 ? 0 : (R() - 0.5f) * 50f, R() * 360f, i == 0 ? 0 : (R() - 0.5f) * 50f);
            }
            Piece(cluster, "Rock", rockB, new[] { rock }, p, R() * 360f, Vector3.one * 0.6f);
            BoxCollider col = cluster.gameObject.AddComponent<BoxCollider>();
            col.center = p + Vector3.up * 1f; col.size = new Vector3(1.6f, 2f, 1.6f);
            GameObjectUtility.SetStaticEditorFlags(cluster.gameObject, StaticEditorFlags.NavigationStatic);
            PointLight(cluster, p + Vector3.up * 1.8f, pink ? Hex("FF4FD0") : Hex("3FE6FF"), 2f, 8f);
        }
        // big floating crystal over the lookout
        GameObject big = Piece(t, "Floating Crystal", crystalMesh, new[] { crystalPink }, new Vector3(32, 7.5f, -32), 0f, Vector3.one * 2.2f);
        var s = big.AddComponent<Spinner>();
        s.degreesPerSecond = 25f;
        s.bobHeight = 0.6f;
        s.bobSpeed = 0.9f;
        s.pulseLight = PointLight(big.transform, new Vector3(32, 8f, -32), Hex("D070FF"), 3f, 16f);
        Dynamic(big);
    }

    static void DecorPortals(Transform t)
    {
        for (int side = 0; side < 4; side++)
        {
            Quaternion r = Quaternion.Euler(0, side * 90f, 0);
            foreach (float along in new[] { -20f, 20f })
            {
                Light l = PointLight(t, r * new Vector3(along, 2.2f, Half - 2f), Hex("FF2E88"), 2.5f, 9f);
                var s = l.gameObject.AddComponent<Spinner>();
                s.degreesPerSecond = 0f;
                s.bobSpeed = 2f;
                s.pulseLight = l;
                s.pulseAmount = 0.35f;
                Box(t, "Portal Frame Glow", r * new Vector3(along, 4.55f, Half - 0.4f), r * new Vector3(5.4f, 0.12f, 0.9f), neonPink, false);
            }
        }
    }

    // ------------------------------------------------------------------ beyond the walls

    static void BuildScenery()
    {
        Transform t = new GameObject("Arena Scenery").transform;
        GameObject ground = Box(t, "Ground", new Vector3(0, -0.6f, 0), new Vector3(800f, 1f, 800f), outside, false);
        GameObjectUtility.SetStaticEditorFlags(ground, StaticEditorFlags.BatchingStatic);

        var rnd = new System.Random(42);
        float R() => (float)rnd.NextDouble();
        // city skyline in a ring around the arena
        for (float a = 0f; a < 360f; a += 7.5f + R() * 4f)
        {
            float dist = 85f + R() * 60f, width = 10f + R() * 12f, depth = 10f + R() * 12f, height = 22f + R() * R() * 75f;
            Vector3 p = Quaternion.Euler(0, a, 0) * Vector3.forward * dist;
            GameObject b = Box(t, "Building", p + Vector3.up * height * 0.5f, new Vector3(width, height, depth), facade, false);
            b.transform.rotation = Quaternion.Euler(0, Mathf.Round(R() * 4f) * 22.5f, 0);
            GameObject roofBox = Box(t, "Roof", Vector3.zero, new Vector3(width * 0.6f, 2.5f, depth * 0.6f), roof, false);
            roofBox.transform.SetPositionAndRotation(p + Vector3.up * (height + 1.25f), b.transform.rotation);
            if (R() < 0.45f)
            {
                GameObject band = Box(t, "Neon Band", Vector3.zero, new Vector3(width + 0.3f, 0.5f, depth + 0.3f), R() < 0.5f ? neonPink : trim, false);
                band.transform.SetPositionAndRotation(p + Vector3.up * (height * (0.55f + R() * 0.3f)), b.transform.rotation);
            }
            if (height > 55f)
            {
                Box(t, "Antenna", p + Vector3.up * (height + 6f), new Vector3(0.4f, 9f, 0.4f), wallDark, false);
                Box(t, "Antenna Light", p + Vector3.up * (height + 10.7f), new Vector3(0.8f, 0.8f, 0.8f), beacon, false);
            }
        }
        // distant hills, mostly lost in the haze
        for (float a = 0f; a < 360f; a += 14f + R() * 8f)
        {
            float dist = 200f + R() * 60f, s = 35f + R() * 45f;
            Vector3 p = Quaternion.Euler(0, a, 0) * Vector3.forward * dist + Vector3.down * s * 0.25f;
            Piece(t, "Hill", R() < 0.5f ? rockA : rockB, new[] { rock }, p, R() * 360f, new Vector3(s * 1.6f, s * (0.6f + R() * 0.5f), s * 1.6f));
        }

        // floating dust motes over the arena
        var mp = new GameObject("Motes");
        mp.transform.SetParent(t, false);
        mp.transform.position = new Vector3(0, 4f, 0);
        ParticleSystem ps = mp.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var main = ps.main;
        main.duration = 10f;
        main.loop = true;
        main.prewarm = true;
        main.startLifetime = 14f;
        main.startSpeed = 0.15f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.8f, 0.5f, 0.8f), new Color(0.5f, 0.9f, 1f, 0.8f));
        main.maxParticles = 600;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        var em = ps.emission;
        em.rateOverTime = 40f;
        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(96f, 7f, 96f);
        var noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.3f;
        noise.frequency = 0.2f;
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var grad = new Gradient();
        grad.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
                     new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(1f, 0.8f), new GradientAlphaKey(0f, 1f) });
        col.color = grad;
        var pr = mp.GetComponent<ParticleSystemRenderer>();
        pr.sharedMaterial = motes;
        pr.shadowCastingMode = ShadowCastingMode.Off;
        pr.receiveShadows = false;
    }

    // ------------------------------------------------------------------ post processing

    static void SetupPost()
    {
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/GameVolume.asset");
        if (!profile) return;
        if (profile.TryGet(out Bloom bloom))
        {
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.9f);
            bloom.scatter.Override(0.72f);
        }
        if (profile.TryGet(out ColorAdjustments ca))
        {
            ca.postExposure.Override(0.15f);
            ca.contrast.Override(14f);
            ca.saturation.Override(12f);
        }
        if (profile.TryGet(out Vignette v)) v.intensity.Override(0.3f);
        EditorUtility.SetDirty(profile);

        foreach (Camera c in UnityEngine.Object.FindObjectsByType<Camera>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (c.CompareTag("MainCamera") || c.name.Contains("Death")) { c.farClipPlane = 700f; EditorUtility.SetDirty(c); }
    }
}
#endif
