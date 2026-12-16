#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using System.Linq;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;

// Replaces the Main scene's map and match mode with a low-poly robot arena:
// a 56 x 56 m arena, four spawn portals and ten waves of robots (see WaveManager).
public static partial class ArenaInstaller
{
    const string MainScenePath = "Assets/Scenes/Main.unity";
    const string MatDir = "Assets/Materials/Arena";
    const string NavMeshPath = "Assets/Scenes/Main_NavMesh.asset";
    const float Half = 50f; // arena half size

    static int layerEnemy;
    static Material floorA, floorB, wall, wallDark, deck, cover, coverDark, trim, portal, pylon,
        crateRed, crateBlue, crateYellow, stone, stoneDark, terrace, terraceDark;

    [MenuItem("Sharp Shooter/Install Low-Poly Arena")]
    public static void Install()
    {
        try
        {
            layerEnemy = LayerMask.NameToLayer("Enemy");
            MakeTextures();
            MakeMaterials();
            MakeArtMaterials();

            GameObject explosionVfx = Load("Assets/Prefabs/VFX/ExplosionVFX.prefab");
            GameObject projectile = Load("Assets/Prefabs/Enemies/Projectile.prefab");
            GameObject ammo = Load("Assets/Prefabs/Pickups/AmmoPickup.prefab");
            GameObject health = MakeHealthPickup();
            GameObject[] drops = { ammo, ammo, health };

            GameObject runner = Load("Assets/Prefabs/Enemies/Robot.prefab");
            SetDrops(runner, drops, 0.2f);
            GameObject drone = MakeDrone(explosionVfx, projectile, drops);
            GameObject brute = MakeBrute(explosionVfx, drops);

            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);
            foreach (GameObject root in scene.GetRootGameObjects())
            {
                if (new[] { "Environment", "DustII_Map", "ZombieMatchManager", "Pickups", "Arena", "Arena Props", "Arena Scenery", "WaveManager", "ArenaHud" }.Contains(root.name))
                    UnityEngine.Object.DestroyImmediate(root);
            }

            ResetMeshes();
            MakeMeshes();
            SetupLighting();
            GameObject arena = BuildArena();
            Decorate(arena.transform);
            BuildScenery();
            BuildProps();
            SetupPost();
            PlacePickups(ammo, health);
            BakeNavMesh(arena);

            Vector3[] spawns = Enumerable.Range(0, 8).Select(i => Quaternion.Euler(0, (i / 2) * 90f, 0) * new Vector3(i % 2 == 0 ? -20f : 20f, 0, Half - 3f)).ToArray();
            WaveManager waves = new GameObject("WaveManager").AddComponent<WaveManager>();
            Set(waves, "runnerPrefab", runner);
            Set(waves, "dronePrefab", drone);
            Set(waves, "brutePrefab", brute);
            var so = new SerializedObject(waves);
            var sp = so.FindProperty("spawnPoints");
            sp.arraySize = spawns.Length;
            for (int i = 0; i < spawns.Length; i++) sp.GetArrayElementAtIndex(i).vector3Value = spawns[i];
            so.ApplyModifiedPropertiesWithoutUndo();

            new GameObject("ArenaHud").AddComponent<ArenaHud>();

            GameObject player = GameObject.FindWithTag("Player");
            player.transform.SetPositionAndRotation(new Vector3(0f, 1.25f, 0f), Quaternion.identity);
            GameObject deathCam = scene.GetRootGameObjects().FirstOrDefault(g => g.name == "Death Camera");
            if (deathCam) deathCam.transform.SetPositionAndRotation(new Vector3(0, 70, -70), Quaternion.Euler(45, 0, 0));

            NetPrefabs np = UnityEngine.Object.FindAnyObjectByType<NetPrefabs>();
            if (np) { np.robotPrefab = runner; EditorUtility.SetDirty(np); }

            RenameQuitButtons();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainScenePath);
            BuildMenuScene();
            AssetDatabase.SaveAssets();
            Debug.Log("[ArenaInstaller] SUCCESS");
        }
        catch (Exception e)
        {
            Debug.LogError("[ArenaInstaller] FAILED: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    // ------------------------------------------------------------------ look

    static void MakeMaterials()
    {
        System.IO.Directory.CreateDirectory(MatDir);
        floorA = Mat("FloorA", Hex("474F66"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
        floorB = Mat("FloorB", Hex("525B74"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
        wall = Mat("Wall", Hex("E4DED2"), 0f, texWall, texWallN, 0.5f, 0.2f);
        wallDark = Mat("WallDark", Hex("A9A297"), 0f, texPanel, texPanelN, 1f, 0.2f);
        deck = Mat("Deck", Hex("E8743B"), 0f, texPanel, texPanelN, 0.5f, 0.25f);
        cover = Mat("Cover", Hex("2AA39A"), 0f, texPanel, texPanelN, 1f, 0.25f);
        coverDark = Mat("CoverDark", Hex("1E7A73"), 0f, texPanel, texPanelN, 1f, 0.25f);
        trim = Mat("Trim", Hex("19C8E6"), 1.4f);
        portal = Mat("Portal", Hex("E0206E"), 1.5f);
        pylon = Mat("Pylon", Hex("F0A020"), 1.3f);
        crateRed = Mat("CrateRed", Hex("C8443A"), 0f, texRib, texRibN, 1f, 0.3f);
        crateBlue = Mat("CrateBlue", Hex("3A6EC8"), 0f, texRib, texRibN, 1f, 0.3f);
        crateYellow = Mat("CrateYellow", Hex("E0B030"), 0f, texRib, texRibN, 1f, 0.3f);
        stone = Mat("Stone", Hex("B0A694"), 0f, texBrick, texBrickN, 0.5f, 0.05f);
        stoneDark = Mat("StoneDark", Hex("8A8072"), 0f, texBrick, texBrickN, 0.5f, 0.05f);
        terrace = Mat("Terrace", Hex("8C5BC4"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
        terraceDark = Mat("TerraceDark", Hex("6E44A3"), 0f, texPanel, texPanelN, 0.5f, 0.3f);
    }

    static Material Mat(string name, Color c, float glow = 0f, Texture2D tex = null, Texture2D normal = null, float tiling = 1f,
        float smooth = 0.12f, Texture2D emitMap = null, float emitStrength = 1f)
    {
        string path = $"{MatDir}/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", smooth);
        m.SetFloat("_Metallic", 0f);
        m.SetTexture("_BaseMap", tex);
        m.SetTextureScale("_BaseMap", Vector2.one * tiling);
        m.SetTexture("_BumpMap", normal);
        if (normal) m.EnableKeyword("_NORMALMAP"); else m.DisableKeyword("_NORMALMAP");
        m.SetTexture("_EmissionMap", emitMap);
        if (glow > 0f || emitMap)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", emitMap ? Color.white * emitStrength : c * glow);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        else
        {
            m.DisableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", Color.black);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static Color Hex(string h) { ColorUtility.TryParseHtmlString("#" + h, out Color c); return c; }

    static void SetupLighting()
    {
        Light sun = UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).FirstOrDefault(l => l.type == LightType.Directional);
        if (!sun) sun = new GameObject("Directional Light").AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = Hex("FFC48A");
        sun.intensity = 1.6f;
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.8f;
        sun.transform.rotation = Quaternion.Euler(28f, -40f, 0f);
        RenderSettings.sun = sun;

        string skyPath = $"{MatDir}/Sky.mat";
        Material sky = AssetDatabase.LoadAssetAtPath<Material>(skyPath);
        if (!sky) { sky = new Material(Shader.Find("Skybox/Procedural")); AssetDatabase.CreateAsset(sky, skyPath); }
        sky.SetColor("_SkyTint", Hex("6A6FC4"));
        sky.SetColor("_GroundColor", Hex("3B3550"));
        sky.SetFloat("_AtmosphereThickness", 1.35f);
        sky.SetFloat("_Exposure", 1.15f);
        sky.SetFloat("_SunSize", 0.05f);
        EditorUtility.SetDirty(sky);
        RenderSettings.skybox = sky;

        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = Hex("8E95D6");
        RenderSettings.ambientEquatorColor = Hex("B08C98");
        RenderSettings.ambientGroundColor = Hex("3E3550");
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogColor = Hex("B98FA0");
        RenderSettings.fogDensity = 0.0055f;
    }

    // ------------------------------------------------------------------ arena

    static GameObject BuildArena()
    {
        GameObject arena = new GameObject("Arena");
        Transform t = arena.transform;

        // One invisible floor collider; checkered tiles on top, tinted per zone.
        GameObject floor = Box(t, "Floor Collider", new Vector3(0, -0.5f, 0), new Vector3(Half * 2 + 2, 1, Half * 2 + 2), floorA);
        floor.GetComponent<MeshRenderer>().enabled = false;
        Transform tiles = Group(t, "Tiles");
        for (int x = 0; x < 10; x++)
            for (int z = 0; z < 10; z++)
            {
                float cx = -45 + x * 10, cz = -45 + z * 10;
                Material m = (x + z) % 2 == 0 ? floorA : floorB;
                // roads to the portals and the middle stay neutral; each corner zone has its own floor
                if (Mathf.Abs(cx) > 5 && Mathf.Abs(cz) > 5 && (Mathf.Abs(cx) > 15 || Mathf.Abs(cz) > 15))
                    m = cx > 0 ? (cz > 0 ? floorNE : floorSE) : (cz > 0 ? floorNW : grass);
                Box(tiles, "Tile", new Vector3(cx, -0.5f, cz), new Vector3(10, 1, 10), m, false);
            }

        // Outer walls with a glowing strip, buttresses and two portals per side.
        for (int side = 0; side < 4; side++)
        {
            Quaternion r = Quaternion.Euler(0, side * 90f, 0);
            Box(t, "Wall", r * new Vector3(0, 3.5f, Half + 0.5f), r * new Vector3(Half * 2 + 2, 7f, 1f), wall);
            Box(t, "Wall Base", r * new Vector3(0, 0.3f, Half - 0.15f), r * new Vector3(Half * 2, 0.6f, 0.3f), wallDark);
            Box(t, "Wall Trim", r * new Vector3(0, 5.4f, Half - 0.05f), r * new Vector3(Half * 2, 0.2f, 0.12f), trim, false);
            Box(t, "Wall Cap", r * new Vector3(0, 7.2f, Half + 0.5f), r * new Vector3(Half * 2 + 3, 0.4f, 1.8f), wallDark, false);
            for (float a = -42f; a <= 42f; a += 12f)
                if (Mathf.Abs(Mathf.Abs(a) - 20f) > 4f)
                    Box(t, "Buttress", r * new Vector3(a, 3.5f, Half - 0.4f), r * new Vector3(1.2f, 7f, 0.8f), wallDark);
            BuildPortal(t, r, -20f);
            BuildPortal(t, r, 20f);
        }

        BuildPlaza(Group(t, "Plaza"));
        BuildTowers(Group(t, "Zone Towers"));       // north-east
        BuildContainers(Group(t, "Zone Containers")); // north-west
        BuildRuins(Group(t, "Zone Ruins"));         // south-west
        BuildTerraces(Group(t, "Zone Terraces"));   // south-east
        return arena;
    }

    // Centre: raised plaza with four ramps and a ring of cover.
    static void BuildPlaza(Transform t)
    {
        Box(t, "Plaza", new Vector3(0, 0.6f, 0), new Vector3(14, 1.2f, 14), deck);
        Box(t, "Spawn Pad", new Vector3(0, 1.22f, 0), new Vector3(3f, 0.04f, 3f), pylon, false);
        foreach (Vector3 d in Dirs) Ramp(t, d * 7f, d, 4.5f, 1.2f, 5f, wallDark);
        foreach (Vector3 d in Dirs)
        {
            Vector3 side = new Vector3(d.z, 0, -d.x);
            Box(t, "Cover", d * 15f + side * 5f + Vector3.up * 0.65f, Abs(side * 4.5f + d * 1f) + Vector3.up * 1.3f, cover);
            Box(t, "Cover", d * 15f - side * 5f + Vector3.up * 0.65f, Abs(side * 4.5f + d * 1f) + Vector3.up * 1.3f, cover);
        }
        foreach (Vector3 p in new[] { new Vector3(11, 0, 11), new Vector3(-11, 0, 11), new Vector3(11, 0, -11), new Vector3(-11, 0, -11) })
            Pillar(t, p, 5f);
    }

    // North-east: three 3 m decks joined by bridges, ramps down toward the centre.
    static void BuildTowers(Transform t)
    {
        Vector3 a = new Vector3(22, 0, 38), b = new Vector3(38, 0, 22), c = new Vector3(38, 0, 38);
        foreach (Vector3 p in new[] { a, b, c })
        {
            Box(t, "Deck", p + Vector3.up * 1.5f, new Vector3(8, 3f, 8), deck);
            Box(t, "Deck Trim", p + Vector3.up * 2.9f, new Vector3(8.06f, 0.12f, 8.06f), trim, false);
        }
        Box(t, "Bridge", new Vector3(30, 2.8f, 38), new Vector3(8.2f, 0.4f, 3f), wallDark);
        Box(t, "Bridge", new Vector3(38, 2.8f, 30), new Vector3(3f, 0.4f, 8.2f), wallDark);
        foreach (float s in new[] { -1.4f, 1.4f })
        {
            Box(t, "Bridge Rail", new Vector3(30, 3.4f, 38 + s), new Vector3(8.2f, 0.8f, 0.2f), coverDark);
            Box(t, "Bridge Rail", new Vector3(38 + s, 3.4f, 30), new Vector3(0.2f, 0.8f, 8.2f), coverDark);
        }
        // support legs under the bridges, with room to walk below
        foreach (Vector3 p in new[] { new Vector3(28, 0, 36.2f), new Vector3(32, 0, 36.2f), new Vector3(36.2f, 0, 28), new Vector3(36.2f, 0, 32) })
            Box(t, "Leg", p + Vector3.up * 1.3f, new Vector3(0.5f, 2.6f, 0.5f), coverDark);
        Ramp(t, new Vector3(18, 0, 38), Vector3.left, 8f, 3f, 3f, wallDark);
        Ramp(t, new Vector3(38, 0, 18), Vector3.back, 8f, 3f, 3f, wallDark);
        Box(t, "Block", new Vector3(24, 1f, 24), new Vector3(3f, 2f, 3f), coverDark);
        Box(t, "Block", new Vector3(28, 0.65f, 18), new Vector3(4.5f, 1.3f, 1f), cover);
        Box(t, "Block", new Vector3(18, 0.65f, 28), new Vector3(1f, 1.3f, 4.5f), cover);
    }

    // North-west: a yard of shipping containers, some stacked, with alleys between them.
    static void BuildContainers(Transform t)
    {
        Material[] colors = { crateRed, crateBlue, crateYellow, cover };
        var rnd = new System.Random(7);
        int n = 0;
        for (int row = 0; row < 3; row++)
            for (int col = 0; col < 3; col++)
            {
                float x = -40 + col * 10f + (row % 2) * 3f, z = 20 + row * 9.5f;
                bool alongX = (row + col) % 2 == 0;
                Vector3 size = alongX ? new Vector3(6.2f, 2.6f, 2.5f) : new Vector3(2.5f, 2.6f, 6.2f);
                Container(t, new Vector3(x, 0, z), size, colors[n++ % colors.Length]);
                if (rnd.NextDouble() < 0.4) Container(t, new Vector3(x, 2.6f, z), size, colors[n++ % colors.Length]);
            }
        // stair of crates to climb the stacks
        Box(t, "Step", new Vector3(-27f, 0.65f, 24.5f), new Vector3(2f, 1.3f, 2f), coverDark);
    }

    static void Container(Transform t, Vector3 basePos, Vector3 size, Material m)
    {
        Box(t, "Container", basePos + Vector3.up * size.y * 0.5f, size, m);
        bool alongX = size.x > size.z;
        for (int i = -2; i <= 2; i++)
        {
            Vector3 off = alongX ? new Vector3(i * 1.35f, 0, 0) : new Vector3(0, 0, i * 1.35f);
            Vector3 rib = alongX ? new Vector3(0.12f, size.y - 0.1f, size.z + 0.08f) : new Vector3(size.x + 0.08f, size.y - 0.1f, 0.12f);
            Box(t, "Rib", basePos + off + Vector3.up * size.y * 0.5f, rib, wallDark, false);
        }
    }

    // South-west: broken walls and a roofless room.
    static void BuildRuins(Transform t)
    {
        Vector3 room = new Vector3(-34, 0, -34);
        Box(t, "Room Wall", room + new Vector3(0, 1.75f, 6), new Vector3(12, 3.5f, 0.8f), stone);
        Box(t, "Room Wall", room + new Vector3(-6, 1.75f, 0), new Vector3(0.8f, 3.5f, 12), stone);
        Box(t, "Room Wall", room + new Vector3(-3.5f, 1.25f, -6), new Vector3(5, 2.5f, 0.8f), stone);
        Box(t, "Room Wall", room + new Vector3(4.5f, 1f, -6), new Vector3(3, 2f, 0.8f), stone);
        Box(t, "Room Wall", room + new Vector3(6, 1.75f, 2.5f), new Vector3(0.8f, 3.5f, 7), stone);
        var walls = new (Vector3 pos, Vector3 size)[]
        {
            (new Vector3(-18, 0, -22), new Vector3(7, 2.2f, 0.8f)), (new Vector3(-24, 0, -16), new Vector3(0.8f, 3.2f, 6)),
            (new Vector3(-40, 0, -18), new Vector3(6, 1.4f, 0.8f)), (new Vector3(-18, 0, -38), new Vector3(0.8f, 2.6f, 8)),
            (new Vector3(-26, 0, -42), new Vector3(5, 1.2f, 0.8f)), (new Vector3(-14, 0, -30), new Vector3(4, 3.6f, 0.8f)),
        };
        foreach (var (pos, size) in walls) Box(t, "Ruin", pos + Vector3.up * size.y * 0.5f, size, stone);
        foreach (Vector3 p in new[] { new Vector3(-30, 0, -22), new Vector3(-22, 0, -30), new Vector3(-42, 0, -26) })
            Box(t, "Broken Pillar", p + Vector3.up * 1.4f, new Vector3(1.3f, 2.8f, 1.3f), stoneDark);
    }

    // South-east: three stepped terraces with ramps, a lookout on top.
    static void BuildTerraces(Transform t)
    {
        Vector3 c = new Vector3(32, 0, -32);
        float[] sizes = { 18f, 12f, 6f };
        for (int i = 0; i < 3; i++)
        {
            float h = 1f * (i + 1);
            Box(t, "Terrace", c + Vector3.up * (h - 0.5f), new Vector3(sizes[i], 1f, sizes[i]), i % 2 == 0 ? terrace : terraceDark);
            Box(t, "Terrace Trim", c + Vector3.up * (h - 0.06f), new Vector3(sizes[i] + 0.06f, 0.1f, sizes[i] + 0.06f), trim, false);
            // each tier is reached by a ramp from the tier below, on alternating sides
            Vector3 d = i % 2 == 0 ? Vector3.left : Vector3.forward;
            Ramp(t, c + d * (sizes[i] * 0.5f), d, 3f, 1f, 3f, wallDark, Vector3.up * i);
        }
        Box(t, "Cover", c + new Vector3(-12, 0.65f, 12), new Vector3(4.5f, 1.3f, 1f), cover);
        Box(t, "Cover", c + new Vector3(12, 0.65f, 12), new Vector3(1f, 1.3f, 4.5f), cover);
        Pillar(t, new Vector3(20, 0, -16), 4f);
    }

    static readonly Vector3[] Dirs = { Vector3.forward, Vector3.right, Vector3.back, Vector3.left };
    static Vector3 Abs(Vector3 v) => new Vector3(Mathf.Abs(v.x), Mathf.Abs(v.y), Mathf.Abs(v.z));
    static Transform Group(Transform parent, string name) { var g = new GameObject(name).transform; g.SetParent(parent, false); return g; }

    static void Pillar(Transform t, Vector3 p, float h)
    {
        Box(t, "Pillar", p + Vector3.up * h * 0.5f, new Vector3(1.4f, h, 1.4f), wall);
        Box(t, "Pillar Cap", p + Vector3.up * (h + 0.1f), new Vector3(1.7f, 0.25f, 1.7f), coverDark);
        Box(t, "Pillar Trim", p + Vector3.up * 1.2f, new Vector3(1.46f, 0.12f, 1.46f), trim, false);
    }

    static void BuildPortal(Transform parent, Quaternion r, float along)
    {
        Transform p = Group(parent, "Spawn Portal");
        Box(p, "Post", r * new Vector3(along - 2.4f, 2f, Half - 0.4f), r * new Vector3(0.6f, 4f, 0.8f), wallDark);
        Box(p, "Post", r * new Vector3(along + 2.4f, 2f, Half - 0.4f), r * new Vector3(0.6f, 4f, 0.8f), wallDark);
        Box(p, "Lintel", r * new Vector3(along, 4.2f, Half - 0.4f), r * new Vector3(5.4f, 0.6f, 0.8f), wallDark);
        Box(p, "Glow", r * new Vector3(along, 1.95f, Half - 0.06f), r * new Vector3(4.2f, 3.9f, 0.1f), portal, false);
        Box(p, "Pad", r * new Vector3(along, 0.03f, Half - 2.2f), r * new Vector3(4.2f, 0.06f, 3.4f), portal, false);
    }

    // A ramp whose top edge sits at `topEdge` (at `height` above `baseOffset`) and that runs down `length`
    // along `down` to the ground (or to `baseOffset`).
    static void Ramp(Transform parent, Vector3 topEdge, Vector3 down, float length, float height, float width, Material m, Vector3 baseOffset = default)
    {
        float angle = Mathf.Atan2(height, length) * Mathf.Rad2Deg;
        float slope = Mathf.Sqrt(length * length + height * height);
        const float thick = 0.4f;
        Quaternion tilt = Quaternion.LookRotation(down) * Quaternion.Euler(angle, 0, 0);
        Vector3 topMid = new Vector3(topEdge.x, 0, topEdge.z) + baseOffset + down * (length * 0.5f) + Vector3.up * (height * 0.5f);
        GameObject g = Box(parent, "Ramp", topMid - tilt * Vector3.up * (thick * 0.5f), new Vector3(width, thick, slope + 0.3f), m);
        g.transform.rotation = tilt;
    }

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Material m, bool collider = true)
    {
        GameObject g = GameObject.CreatePrimitive(PrimitiveType.Cube);
        g.name = name;
        g.transform.SetParent(parent, false);
        g.transform.position = pos;
        g.transform.localScale = Abs(size);
        g.GetComponent<MeshFilter>().sharedMesh = BoxMesh(size);
        g.GetComponent<MeshRenderer>().sharedMaterial = m;
        if (!collider) UnityEngine.Object.DestroyImmediate(g.GetComponent<Collider>());
        GameObjectUtility.SetStaticEditorFlags(g, StaticEditorFlags.BatchingStatic | StaticEditorFlags.NavigationStatic);
        return g;
    }

    static void BuildProps()
    {
        Transform props = new GameObject("Arena Props").transform;
        Vector3[] barrels = {
            new Vector3(16, 0, 9), new Vector3(-16, 0, -9), new Vector3(9, 0, 16), new Vector3(-9, 0, -16), new Vector3(30, 0, 8),
            new Vector3(-30, 0, -6), new Vector3(6, 0, 30), new Vector3(-6, 0, -30), new Vector3(-20, 0, 44), new Vector3(44, 0, -14),
            new Vector3(-44, 0, 8), new Vector3(14, 0, -44), new Vector3(-31, 0, -31), new Vector3(23, 0, 26) };
        for (int i = 0; i < barrels.Length; i++)
        {
            GameObject b = new GameObject("Barrel");
            b.transform.SetParent(props, false);
            b.transform.position = barrels[i];
            QuatModels.Spawn(i % 2 == 0 ? "Prop_Barrel2_Closed" : "Prop_Barrel1", b.transform, Vector3.zero, i * 53f, 1.15f);
            CapsuleCollider col = b.AddComponent<CapsuleCollider>();
            col.radius = 0.4f; col.height = 1.27f; col.center = new Vector3(0, 0.64f, 0);
            Rigidbody rb = b.AddComponent<Rigidbody>();
            rb.mass = 12f; rb.angularDamping = 0.6f; rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        Vector3[] crates = {
            new Vector3(-16, 0, 8.5f), new Vector3(16, 0, -8.5f), new Vector3(-8.5f, 0, 16), new Vector3(8.5f, 0, -16),
            new Vector3(40, 3f, 40), new Vector3(-36, 0, -36), new Vector3(-34.5f, 0, -36), new Vector3(30, 3f, -30), new Vector3(-12, 0, 42) };
        foreach (Vector3 c in crates)
        {
            GameObject g = new GameObject("Crate");
            g.transform.SetParent(props, false);
            g.transform.position = c + Vector3.up * 0.6f;
            GameObject m = QuatModels.Spawn("Prop_Crate", g.transform, Vector3.zero);
            Bounds b = Bounds(m);
            m.transform.localScale *= 1.2f / Mathf.Max(b.size.y, 0.01f);
            m.transform.position -= Bounds(m).center - g.transform.position;
            g.AddComponent<BoxCollider>().size = Bounds(m).size;
            Rigidbody rb = g.AddComponent<Rigidbody>();
            rb.mass = 15f; rb.angularDamping = 0.8f; rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
        foreach (var (model, pos, yaw) in new[] {
            ("Prop_Crate_Tarp_Large", new Vector3(8, 0, 46), 0f), ("Prop_Crate_Large", new Vector3(-8, 0, -46), 180f),
            ("Prop_Crate_Large", new Vector3(46, 0, 6), 90f), ("Prop_Crate_Tarp_Large", new Vector3(-46, 0, -8), -90f),
            ("Prop_SatelliteDish", new Vector3(40, 3f, 37), -135f), ("Prop_SatelliteDish", new Vector3(32, 3f, -34), 45f) })
        {
            GameObject g = new GameObject(model);
            g.transform.SetParent(props, false);
            g.transform.position = pos;
            QuatModels.Spawn(model, g.transform, Vector3.zero, 0f, 1.2f);
            Bounds b = Bounds(g);
            BoxCollider col = g.AddComponent<BoxCollider>();
            col.center = b.center - pos; col.size = b.size;
            g.transform.rotation = Quaternion.Euler(0, yaw, 0);
        }
    }

    static void PlacePickups(GameObject ammo, GameObject health)
    {
        Transform pk = new GameObject("Pickups").transform;
        void Put(GameObject prefab, Vector3 pos)
        {
            if (!prefab) return;
            var g = (GameObject)PrefabUtility.InstantiatePrefab(prefab, pk);
            g.transform.position = pos;
        }
        Put(Load("Assets/Prefabs/Pickups/MachineGunPickup.prefab"), new Vector3(22, 3f, 38));
        Put(Load("Assets/Prefabs/Pickups/SniperPickup.prefab"), new Vector3(32, 3f, -32));
        Put(health, new Vector3(38, 3f, 38));
        Put(health, new Vector3(-34, 0, -34));
        Put(health, new Vector3(-30, 2.6f, 29.5f));
        foreach (Vector3 p in new[] { new Vector3(20, 0, 0), new Vector3(-20, 0, 0), new Vector3(0, 0, 20), new Vector3(0, 0, -20), new Vector3(38, 3f, 22), new Vector3(-40, 0, -24), new Vector3(-44, 0, 30), new Vector3(26, 1f, -20) })
            Put(ammo, p);
    }

    static void BakeNavMesh(GameObject arena)
    {
        NavMeshSurface surface = arena.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.useGeometry = NavMeshCollectGeometry.PhysicsColliders;
        surface.BuildNavMesh();
        AssetDatabase.DeleteAsset(NavMeshPath);
        AssetDatabase.CreateAsset(surface.navMeshData, NavMeshPath);
        var tri = NavMesh.CalculateTriangulation();
        Debug.Log($"[ArenaInstaller] navmesh triangles: {tri.indices.Length / 3}");
    }

    // ------------------------------------------------------------------ enemies & pickups

    static GameObject MakeDrone(GameObject explosionVfx, GameObject projectile, GameObject[] drops)
    {
        GameObject root = new GameObject("Drone");
        GameObject model = QuatModels.Spawn("Enemy_EyeDrone", root.transform, Vector3.zero);
        Fit(model, root.transform, 1.3f);
        root.AddComponent<SphereCollider>().radius = 0.7f;
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.baseOffset = 2.4f;
        agent.speed = 4.5f;
        agent.acceleration = 10f;
        agent.radius = 0.5f;
        agent.height = 1f;
        agent.stoppingDistance = 0.5f;
        agent.obstacleAvoidanceType = ObstacleAvoidanceType.LowQualityObstacleAvoidance;
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        EnemyHealth eh = root.AddComponent<EnemyHealth>();
        Set(eh, "robotExplosionVFX", explosionVfx);
        Set(eh, "startingHealth", 3);
        DroneBot bot = root.AddComponent<DroneBot>();
        Set(bot, "projectilePrefab", projectile);
        Set(bot, "model", model.transform);
        SetDrops(eh, drops, 0.35f);
        return Save(root, "Assets/Prefabs/Enemies/Drone.prefab");
    }

    static GameObject MakeBrute(GameObject explosionVfx, GameObject[] drops)
    {
        GameObject root = new GameObject("Brute");
        GameObject model = QuatModels.Spawn("Enemy_Trilobite", root.transform, Vector3.zero);
        Fit(model, root.transform, 2.6f);
        Bounds b = Bounds(model);
        model.transform.position += Vector3.up * (root.transform.position.y - b.min.y);
        b = Bounds(model);
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = b.center - root.transform.position;
        col.size = b.size;
        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.speed = 3.2f;
        agent.acceleration = 8f;
        agent.angularSpeed = 240f;
        agent.radius = 0.9f;
        agent.height = b.size.y;
        agent.stoppingDistance = 1.8f;
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        EnemyHealth eh = root.AddComponent<EnemyHealth>();
        Set(eh, "robotExplosionVFX", explosionVfx);
        Set(eh, "startingHealth", 14);
        BruteBot bot = root.AddComponent<BruteBot>();
        Set(bot, "model", model.transform);
        SetDrops(eh, drops, 0.8f);
        return Save(root, "Assets/Prefabs/Enemies/Brute.prefab");
    }

    static GameObject MakeHealthPickup()
    {
        GameObject root = new GameObject("HealthPickup");
        GameObject m = QuatModels.Spawn("Prop_HealthPack", root.transform, Vector3.zero);
        Bounds b = Bounds(m);
        m.transform.localScale *= 0.7f / Mathf.Max(b.size.x, b.size.z, 0.01f);
        m.transform.position += new Vector3(0, 0.7f, 0) - Bounds(m).center;
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.9f;
        col.center = new Vector3(0, 0.7f, 0);
        Set(root.AddComponent<HealthPickup>(), "healAmount", 3);
        return Save(root, "Assets/Prefabs/Pickups/HealthPickup.prefab");
    }

    // Scale a model so its largest side is `size`, centred on the root horizontally.
    static void Fit(GameObject model, Transform root, float size)
    {
        Bounds b = Bounds(model);
        model.transform.localScale *= size / Mathf.Max(b.size.x, b.size.y, b.size.z, 0.01f);
        b = Bounds(model);
        model.transform.position -= new Vector3(b.center.x, b.center.y, b.center.z) - root.position;
    }

    static void SetDrops(GameObject prefab, GameObject[] drops, float chance)
    {
        string path = AssetDatabase.GetAssetPath(prefab);
        GameObject contents = PrefabUtility.LoadPrefabContents(path);
        SetDrops(contents.GetComponent<EnemyHealth>(), drops, chance);
        PrefabUtility.SaveAsPrefabAsset(contents, path);
        PrefabUtility.UnloadPrefabContents(contents);
    }

    static void SetDrops(EnemyHealth eh, GameObject[] drops, float chance)
    {
        var so = new SerializedObject(eh);
        var arr = so.FindProperty("drops");
        arr.arraySize = drops.Length;
        for (int i = 0; i < drops.Length; i++) arr.GetArrayElementAtIndex(i).objectReferenceValue = drops[i];
        so.FindProperty("dropChance").floatValue = chance;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    // ------------------------------------------------------------------ helpers

    static GameObject Load(string path) => AssetDatabase.LoadAssetAtPath<GameObject>(path);

    static GameObject Save(GameObject root, string path)
    {
        if (layerEnemy >= 0 && root.GetComponent<EnemyHealth>())
            foreach (Transform t in root.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layerEnemy;
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        UnityEngine.Object.DestroyImmediate(root);
        return prefab;
    }

    static Bounds Bounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static void Set(UnityEngine.Object target, string field, object value)
    {
        var so = new SerializedObject(target);
        var p = so.FindProperty(field) ?? throw new Exception($"{target.GetType().Name}.{field} not found");
        switch (value)
        {
            case int i: p.intValue = i; break;
            case float f: p.floatValue = f; break;
            case UnityEngine.Object o: p.objectReferenceValue = o; break;
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }
}
#endif
