#if UNITY_EDITOR
using System;
using System.IO;
using Unity.AI.Navigation;
using StarterAssets;
using UnityEditor;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.UI;

// Builds the whole Sharp Shooter game (layers, materials, prefabs, weapons, arena, UI, scene).
// Run from the menu "Sharp Shooter > Build Game" or in batch mode with -executeMethod GameBuilder.Build
public static class GameBuilder
{
    const string Root = "Assets";
    static Material litGray, litDark, litCover, litRobot, litEye, litTurret, litGate, litGold, litProj, litPlayerWeapon, litWeaponDark, litSniper, litMG, litPistol, litPickupMG, litPickupSniper;
    static Material particleMat;
    static Material litSand, litSandDark, litCrate, litFloor;
    static Font font;

    static int LayerPlayer, LayerEnemy, LayerWeapon;

    [MenuItem("Sharp Shooter/Build Game")]
    public static void Build()
    {
        try
        {
            SetupLayers();
            EnsureDirs();
            CreateMaterials();
            font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

            GameObject hitVfx = MakeHitVFX("HitVFX", new Color(1f, 0.85f, 0.4f), 14, 0.08f);
            GameObject projHitVfx = MakeHitVFX("ProjectileHitVFX", new Color(1f, 0.3f, 0.2f), 20, 0.12f);
            GameObject explosionVfx = MakeExplosionVFX();

            WeaponSO pistol = MakeWeapon("Pistol", new Vector3(0.1f, 0.14f, 0.3f), litPistol, new Vector3(0.2f, -0.2f, 0.5f), 2, 0.2f, false, false, 12, hitVfx, "Gun_Pistol");
            WeaponSO machineGun = MakeWeapon("Machine Gun", new Vector3(0.12f, 0.16f, 0.65f), litMG, new Vector3(0.22f, -0.22f, 0.6f), 1, 0.07f, true, false, 48, hitVfx, "Gun_Rifle");
            WeaponSO sniper = MakeWeapon("Sniper Rifle", new Vector3(0.08f, 0.1f, 0.95f), litSniper, new Vector3(0.22f, -0.21f, 0.72f), 5, 1f, false, true, 8, hitVfx, "Gun_Sniper");

            GameObject robotPrefab = MakeRobot(explosionVfx);
            GameObject projectilePrefab = MakeProjectile(projHitVfx);
            GameObject ammoPickup = MakePickup("AmmoPickup", litGold, null, null);
            GameObject mgPickup = MakePickup("MachineGunPickup", litPickupMG, machineGun, null);
            GameObject sniperPickup = MakePickup("SniperPickup", litPickupSniper, sniper, null);

            BuildScene(pistol, robotPrefab, projectilePrefab, explosionVfx, ammoPickup, mgPickup, sniperPickup);
            BuildMenuScene();
            EditorBuildSettings.scenes = new[]
            {
                new EditorBuildSettingsScene($"{Root}/Scenes/MainMenu.unity", true),
                new EditorBuildSettingsScene($"{Root}/Scenes/Main.unity", true)
            };

            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[GameBuilder] DONE. Scene: Assets/Scenes/Main.unity");
        }
        catch (Exception e)
        {
            Debug.LogError("[GameBuilder] FAILED: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    // ------------------------------------------------------------------ setup

    static void SetupLayers()
    {
        SerializedObject tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        SerializedProperty layers = tagManager.FindProperty("layers");
        string[] names = { "Player", "Enemy", "Weapon" };
        int[] slots = { 6, 7, 8 };
        for (int i = 0; i < names.Length; i++)
        {
            SerializedProperty sp = layers.GetArrayElementAtIndex(slots[i]);
            if (string.IsNullOrEmpty(sp.stringValue)) sp.stringValue = names[i];
        }
        tagManager.ApplyModifiedProperties();
        LayerPlayer = LayerMask.NameToLayer("Player");
        LayerEnemy = LayerMask.NameToLayer("Enemy");
        LayerWeapon = LayerMask.NameToLayer("Weapon");
    }

    static void EnsureDirs()
    {
        foreach (string d in new[] { "Materials", "Prefabs", "Prefabs/VFX", "Prefabs/Weapons", "Prefabs/Pickups", "Prefabs/Enemies", "ScriptableObjects", "Scenes" })
            Directory.CreateDirectory(Path.Combine(Root, d));
        AssetDatabase.Refresh();
    }

    static Material Mat(string name, Color c, bool emissive = false)
    {
        string path = $"{Root}/Materials/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (!m)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", c);
        m.SetFloat("_Smoothness", 0.25f);
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", c * 1.5f);
        }
        EditorUtility.SetDirty(m);
        return m;
    }

    static void CreateMaterials()
    {
        litGray = Mat("Floor", new Color(0.32f, 0.34f, 0.38f));
        litDark = Mat("Wall", new Color(0.18f, 0.2f, 0.24f));
        litCover = Mat("Cover", new Color(0.55f, 0.45f, 0.3f));
        litSand = Mat("Sand", new Color(0.78f, 0.66f, 0.45f));
        litSandDark = Mat("SandDark", new Color(0.58f, 0.46f, 0.3f));
        litCrate = Mat("Crate", new Color(0.5f, 0.33f, 0.16f));
        litFloor = Mat("SandFloor", new Color(0.85f, 0.75f, 0.58f));
        ApplyTextures();
        litRobot = Mat("Robot", new Color(0.75f, 0.2f, 0.2f));
        litEye = Mat("RobotEye", new Color(1f, 0.9f, 0.2f), true);
        litTurret = Mat("Turret", new Color(0.3f, 0.5f, 0.35f));
        litGate = Mat("Gate", new Color(0.5f, 0.25f, 0.7f));
        litGold = Mat("AmmoBox", new Color(0.95f, 0.75f, 0.1f), true);
        litProj = Mat("Projectile", new Color(1f, 0.25f, 0.15f), true);
        litWeaponDark = Mat("WeaponDark", new Color(0.12f, 0.12f, 0.14f));
        litPistol = Mat("Pistol", new Color(0.2f, 0.2f, 0.24f));
        litMG = Mat("MachineGun", new Color(0.25f, 0.3f, 0.2f));
        litSniper = Mat("SniperRifle", new Color(0.15f, 0.2f, 0.3f));
        litPickupMG = Mat("PickupMG", new Color(0.3f, 0.9f, 0.3f), true);
        litPickupSniper = Mat("PickupSniper", new Color(0.3f, 0.6f, 1f), true);

        string pp = $"{Root}/Materials/ParticleUnlit.mat";
        particleMat = AssetDatabase.LoadAssetAtPath<Material>(pp);
        if (!particleMat)
        {
            particleMat = new Material(Shader.Find("Universal Render Pipeline/Particles/Unlit"));
            AssetDatabase.CreateAsset(particleMat, pp);
        }
        particleMat.SetColor("_BaseColor", Color.white);
        EditorUtility.SetDirty(particleMat);
    }

    // ------------------------------------------------------------------ helpers

    static void SetField(UnityEngine.Object target, string field, object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p == null) throw new Exception($"Field '{field}' not found on {target.GetType().Name}");
        switch (value)
        {
            case UnityEngine.Object o: p.objectReferenceValue = o; break;
            case int i: p.intValue = i; break;
            case float f: p.floatValue = f; break;
            case bool b: p.boolValue = b; break;
            case UnityEngine.Object[] arr:
                p.arraySize = arr.Length;
                for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
                break;
            default: throw new Exception("Unsupported type for " + field);
        }
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void SetObjectArray<T>(UnityEngine.Object target, string field, T[] arr) where T : UnityEngine.Object
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        p.arraySize = arr.Length;
        for (int k = 0; k < arr.Length; k++) p.GetArrayElementAtIndex(k).objectReferenceValue = arr[k];
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static GameObject Prim(string name, PrimitiveType type, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = true)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) UnityEngine.Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        go.layer = layer;
        foreach (Transform t in go.transform) SetLayerRecursive(t.gameObject, layer);
    }

    static ParticleSystem MakePS(string name, Transform parent, Color color, int count, float life, float speed, float size, bool destroyOnEnd, float radius, float gravity = 0f)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.duration = life;
        main.loop = false;
        main.playOnAwake = destroyOnEnd;
        main.startLifetime = life;
        main.startSpeed = speed;
        main.startSize = size;
        main.startColor = color;
        main.gravityModifier = gravity;
        main.stopAction = destroyOnEnd ? ParticleSystemStopAction.Destroy : ParticleSystemStopAction.None;

        var emission = ps.emission;
        emission.rateOverTime = 0;
        emission.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)count) });

        var shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Sphere;
        shape.radius = radius;

        var sizeOverLife = ps.sizeOverLifetime;
        sizeOverLife.enabled = true;
        sizeOverLife.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0, 1), new Keyframe(1, 0)));

        ps.GetComponent<ParticleSystemRenderer>().sharedMaterial = particleMat;
        return ps;
    }

    static GameObject SavePrefab(GameObject go, string path)
    {
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(go, path);
        UnityEngine.Object.DestroyImmediate(go);
        return prefab;
    }

    // ------------------------------------------------------------------ prefabs

    static GameObject MakeHitVFX(string name, Color c, int count, float size)
    {
        GameObject tmp = new GameObject("tmp");
        ParticleSystem ps = MakePS("tmp2", tmp.transform, c, count, 0.35f, 3.5f, size, true, 0.05f, 0.6f);
        GameObject g = CollapsePS(tmp, ps);
        g.name = name;
        return SavePrefab(g, $"{Root}/Prefabs/VFX/{name}.prefab");
    }

    // Moves a child ParticleSystem onto the root GameObject (copying via a fresh component is not possible),
    // so instead we just return a root that is the particle object itself.
    static GameObject CollapsePS(GameObject wrapper, ParticleSystem ps)
    {
        GameObject g = ps.gameObject;
        g.transform.SetParent(null);
        g.name = wrapper.name;
        UnityEngine.Object.DestroyImmediate(wrapper);
        return g;
    }

    static GameObject MakeExplosionVFX()
    {
        GameObject tmp = new GameObject("tmp");
        ParticleSystem ps = MakePS("tmp2", tmp.transform, new Color(1f, 0.55f, 0.1f), 50, 0.6f, 6f, 0.45f, true, 0.3f);
        GameObject g = CollapsePS(tmp, ps);
        g.name = "ExplosionVFX";
        Explosion ex = g.AddComponent<Explosion>();
        SetField(ex, "radius", 1.8f);
        SetField(ex, "damage", 2);
        return SavePrefab(g, $"{Root}/Prefabs/VFX/ExplosionVFX.prefab");
    }

    static Bounds ModelBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>();
        Bounds b = rs[0].bounds;
        foreach (Renderer r in rs) b.Encapsulate(r.bounds);
        return b;
    }

    static WeaponSO MakeWeapon(string name, Vector3 size, Material mat, Vector3 localPos, int damage, float fireRate, bool automatic, bool canZoom, int magazine, GameObject hitVfx, string model = null)
    {
        string clean = name.Replace(" ", "");
        GameObject root = new GameObject(clean);
        root.transform.localPosition = localPos;
        bool fbx = model != null && QuatModels.Has(model);
        if (fbx)
        {
            // Quaternius guns point along +X, turn them to +Z
            GameObject m = QuatModels.Spawn(model, root.transform, Vector3.zero, -90f);
            Bounds b = ModelBounds(m);
            m.transform.localScale *= size.z / Mathf.Max(b.size.z, 0.001f);
            b = ModelBounds(m);
            m.transform.localPosition = -(b.center - root.transform.position);
        }
        else
        {
        Prim("Body", PrimitiveType.Cube, root.transform, Vector3.zero, size, mat, false);
        Prim("Grip", PrimitiveType.Cube, root.transform, new Vector3(0, -size.y * 0.9f, -size.z * 0.3f), new Vector3(size.x * 0.9f, size.y * 1.1f, size.x * 1.4f), litWeaponDark, false);
        }
        if (canZoom && !fbx) Prim("Scope", PrimitiveType.Cylinder, root.transform, new Vector3(0, size.y * 0.8f, 0), new Vector3(0.07f, 0.18f, 0.07f), litWeaponDark, false).transform.localRotation = Quaternion.Euler(90, 0, 0);

        ParticleSystem flash = MakePS("MuzzleFlash", root.transform, new Color(1f, 0.85f, 0.3f), 10, 0.1f, 3f, 0.14f, false, 0.02f);
        flash.transform.localPosition = new Vector3(0, 0, size.z * 0.5f + 0.05f);

        Weapon w = root.AddComponent<Weapon>();
        SetField(w, "muzzleFlash", flash);
        SerializedObject so = new SerializedObject(w);
        so.FindProperty("interactionLayers").intValue = ~((1 << LayerPlayer) | (1 << LayerWeapon));
        so.ApplyModifiedPropertiesWithoutUndo();

        GameObject prefab = SavePrefab(root, $"{Root}/Prefabs/Weapons/{clean}.prefab");

        WeaponSO so2 = ScriptableObject.CreateInstance<WeaponSO>();
        so2.weaponPrefab = prefab;
        so2.Damage = damage;
        so2.FireRate = fireRate;
        so2.HitVFXPrefab = hitVfx;
        so2.isAutomatic = automatic;
        so2.CanZoom = canZoom;
        so2.ZoomAmount = 10f;
        so2.ZoomRotationSpeed = 0.3f;
        so2.MagazineSize = magazine;
        string soPath = $"{Root}/ScriptableObjects/{clean}.asset";
        AssetDatabase.CreateAsset(so2, soPath);
        AssetDatabase.SaveAssets();
        return AssetDatabase.LoadAssetAtPath<WeaponSO>(soPath);
    }

    static GameObject MakeRobot(GameObject explosionVfx)
    {
        GameObject root = new GameObject("Robot");
        GameObject model = QuatModels.Spawn("Enemy_QuadShell", root.transform, Vector3.zero, 0f, 0.85f);
        QuatModels.Loop(model, "Enemy_QuadShell", "Run");
        CapsuleCollider body = root.AddComponent<CapsuleCollider>();
        body.height = 1.5f; body.radius = 0.6f; body.center = new Vector3(0, 0.75f, 0);

        NavMeshAgent agent = root.AddComponent<NavMeshAgent>();
        agent.speed = 4f;
        agent.acceleration = 16f;
        agent.angularSpeed = 540f;
        agent.stoppingDistance = 0.2f;
        agent.radius = 0.4f;
        agent.height = 1.8f;

        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        SphereCollider trigger = root.AddComponent<SphereCollider>();
        trigger.isTrigger = true;
        trigger.radius = 1.1f;
        trigger.center = new Vector3(0, 1f, 0);

        EnemyHealth eh = root.AddComponent<EnemyHealth>();
        SetField(eh, "robotExplosionVFX", explosionVfx);
        SetField(eh, "startingHealth", 3);
        root.AddComponent<Robot>();

        SetLayerRecursive(root, LayerEnemy);
        return SavePrefab(root, $"{Root}/Prefabs/Enemies/Robot.prefab");
    }

    static GameObject MakeProjectile(GameObject hitVfx)
    {
        GameObject root = Prim("Projectile", PrimitiveType.Sphere, null, Vector3.zero, Vector3.one * 0.35f, litProj);
        root.GetComponent<SphereCollider>().isTrigger = true;
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.useGravity = false;
        rb.collisionDetectionMode = CollisionDetectionMode.Continuous;
        Projectile p = root.AddComponent<Projectile>();
        SetField(p, "projectileHitVFX", hitVfx);
        return SavePrefab(root, $"{Root}/Prefabs/Enemies/Projectile.prefab");
    }

    static GameObject MakePickup(string name, Material mat, WeaponSO weapon, object unused)
    {
        GameObject root = new GameObject(name);
        if (!weapon) QuatModels.Spawn("Prop_Ammo", root.transform, new Vector3(0, 0.45f, 0), 0f, 1.5f);
        else if (name.StartsWith("MachineGun")) QuatModels.Spawn("Gun_Rifle", root.transform, new Vector3(-0.2f, 0.7f, 0), 0f, 1.1f);
        else QuatModels.Spawn("Gun_Sniper", root.transform, new Vector3(-0.35f, 0.7f, 0), 0f, 0.85f);
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 0.9f;
        col.center = new Vector3(0, 0.7f, 0);
        if (weapon)
        {
            WeaponPickup wp = root.AddComponent<WeaponPickup>();
            SetField(wp, "weaponSO", weapon);
        }
        else
        {
            AmmoPickup ap = root.AddComponent<AmmoPickup>();
            SetField(ap, "ammoAmount", 100);
        }
        return SavePrefab(root, $"{Root}/Prefabs/Pickups/{name}.prefab");
    }

    // ------------------------------------------------------------------ scene

    static void BuildScene(WeaponSO pistol, GameObject robotPrefab, GameObject projectilePrefab, GameObject explosionVfx, GameObject ammoPickup, GameObject mgPickup, GameObject sniperPickup)
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        pistol = AssetDatabase.LoadAssetAtPath<WeaponSO>($"{Root}/ScriptableObjects/Pistol.asset");

        // Light + sky
        GameObject lightGO = new GameObject("Directional Light");
        Light light = lightGO.AddComponent<Light>();
        light.type = LightType.Directional;
        light.intensity = 1.5f;
        light.color = new Color(1f, 0.95f, 0.82f);
        light.shadows = LightShadows.Soft;
        lightGO.transform.rotation = Quaternion.Euler(50, -30, 0);
        RenderSettings.sun = light;
        Material sky = AssetDatabase.GetBuiltinExtraResource<Material>("Default-Skybox.mat");
        if (sky) RenderSettings.skybox = sky;
        RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Skybox;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogColor = new Color(0.75f, 0.7f, 0.6f);
        RenderSettings.fogStartDistance = 40f;
        RenderSettings.fogEndDistance = 140f;
        MakePostProcessing();

        // Environment
        GameObject env = new GameObject("Environment");
        BuildMap(env.transform);

        // NavMesh
        NavMeshSurface surface = env.AddComponent<NavMeshSurface>();
        surface.collectObjects = CollectObjects.Children;
        surface.BuildNavMesh();
        if (surface.navMeshData)
        {
            AssetDatabase.CreateAsset(surface.navMeshData, $"{Root}/Scenes/Main_NavMesh.asset");
        }

        // Game Manager + UI
        GameObject gmGO = new GameObject("GameManager");
        GameManager gm = gmGO.AddComponent<GameManager>();

        GameObject canvasGO = new GameObject("Overlay Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);

        GameObject es = new GameObject("EventSystem", typeof(EventSystem), typeof(InputSystemUIInputModule));
        es.GetComponent<InputSystemUIInputModule>().AssignDefaultActions();

        Transform cv = canvasGO.transform;

        // zoom vignette (full screen)
        GameObject vignette = UIImage("Zoom Vignette", cv, new Color(0, 0, 0, 0.45f));
        Stretch(vignette);
        vignette.GetComponent<Image>().raycastTarget = false;
        vignette.SetActive(false);

        // crosshair
        GameObject cross = UIImage("Crosshair", cv, new Color(1, 1, 1, 0.9f));
        Anchor(cross, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(8, 8));
        cross.GetComponent<Image>().raycastTarget = false;

        Text ammoText = UIText("Ammo Text", cv, "12", 70, TextAnchor.LowerRight, Color.white);
        Anchor(ammoText.gameObject, new Vector2(1, 0), new Vector2(1, 0), new Vector2(-40, 30), new Vector2(300, 100));

        Text enemiesText = UIText("Enemies Left Text", cv, "Enemies Left: 0", 40, TextAnchor.UpperRight, Color.white);
        Anchor(enemiesText.gameObject, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-40, -30), new Vector2(700, 60));

        Text help = UIText("Help Text", cv, "WASD move | Mouse look | LMB shoot | RMB zoom (sniper) | Space jump | Shift sprint | Ctrl/C crouch | 1-3/Q switch weapon", 24, TextAnchor.LowerLeft, new Color(1, 1, 1, 0.7f));
        Anchor(help.gameObject, new Vector2(0, 0), new Vector2(0, 0), new Vector2(30, 25), new Vector2(1100, 40));

        GameObject shieldContainer = new GameObject("Shield Container", typeof(RectTransform), typeof(HorizontalLayoutGroup));
        shieldContainer.transform.SetParent(cv, false);
        Anchor(shieldContainer, new Vector2(0, 1), new Vector2(0, 1), new Vector2(30, -30), new Vector2(600, 50));
        HorizontalLayoutGroup hlg = shieldContainer.GetComponent<HorizontalLayoutGroup>();
        hlg.spacing = 8;
        hlg.childAlignment = TextAnchor.UpperLeft;
        hlg.childControlWidth = false;
        hlg.childControlHeight = false;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;
        Image[] shieldBars = new Image[10];
        for (int i = 0; i < 10; i++)
        {
            GameObject bar = UIImage("Shield Bar " + (i + 1), shieldContainer.transform, new Color(0.3f, 0.85f, 1f, 1f));
            bar.GetComponent<RectTransform>().sizeDelta = new Vector2(40, 40);
            shieldBars[i] = bar.GetComponent<Image>();
        }

        GameObject gameOver = MakeEndPanel("Game Over Container", cv, "GAME OVER", new Color(0.8f, 0.1f, 0.1f), gm);
        GameObject youWin = MakeEndPanel("You Win Container", cv, "YOU WIN!", new Color(0.2f, 0.9f, 0.3f), gm);
        gameOver.SetActive(false);
        youWin.SetActive(false);

        SetField(gm, "enemiesLeftText", enemiesText);
        SetField(gm, "youWinText", youWin);

        // Death camera
        GameObject deathCamGO = new GameObject("Death Camera", typeof(Camera), typeof(AudioListener));
        deathCamGO.transform.position = new Vector3(0, 85, -50);
        deathCamGO.transform.rotation = Quaternion.Euler(60, 0, 0);
        Camera deathCam = deathCamGO.GetComponent<Camera>();
        deathCamGO.SetActive(false);

        // Player
        GameObject player = new GameObject("Player");
        player.tag = "Player";
        player.transform.position = new Vector3(0, 0.1f, 0);
        CharacterController cc = player.AddComponent<CharacterController>();
        cc.height = 2f;
        cc.radius = 0.4f;
        cc.center = new Vector3(0, 1f, 0);
        cc.stepOffset = 0.3f;

        GameObject camRoot = new GameObject("PlayerCameraRoot");
        camRoot.transform.SetParent(player.transform, false);
        camRoot.transform.localPosition = new Vector3(0, 1.6f, 0);

        GameObject camGO = new GameObject("MainCamera", typeof(Camera), typeof(AudioListener));
        camGO.tag = "MainCamera";
        camGO.transform.SetParent(camRoot.transform, false);
        Camera cam = camGO.GetComponent<Camera>();
        cam.fieldOfView = 60f;
        camGO.AddComponent<UniversalAdditionalCameraData>().renderPostProcessing = true;
        cam.nearClipPlane = 0.05f;
        cam.farClipPlane = 200f;

        GameObject activeWeaponGO = new GameObject("Active Weapon");
        activeWeaponGO.transform.SetParent(camRoot.transform, false);

        GameObject targetPoint = new GameObject("Turret Target Point");
        targetPoint.transform.SetParent(player.transform, false);
        targetPoint.transform.localPosition = new Vector3(0, 1.2f, 0);

        player.AddComponent<StarterAssetsInputs>();
        FirstPersonController fpc = player.AddComponent<FirstPersonController>();
        fpc.CameraRoot = camRoot.transform;
        PlayerHealth ph = player.AddComponent<PlayerHealth>();
        SetField(ph, "deathCamera", deathCam);
        SetField(ph, "startingHealth", 10);
        SetObjectArray(ph, "shieldBars", shieldBars);
        SetField(ph, "gameOverContainer", gameOver);
        SetLayerRecursive(player, LayerPlayer);

        ActiveWeapon aw = activeWeaponGO.AddComponent<ActiveWeapon>();
        SetField(aw, "startingWeapon", pistol);
        SetField(aw, "playerCamera", cam);
        SetField(aw, "zoomVignette", vignette);
        SetField(aw, "ammoText", ammoText);

        // Spawn gates
        MakeGate("Spawn Gate 1", S(new Vector3(0, 0, 28f)), 180f, robotPrefab);
        MakeGate("Spawn Gate 2", S(new Vector3(28f, 0, -22f)), -90f, robotPrefab);
        MakeGate("Spawn Gate 3", S(new Vector3(-28f, 0, -22f)), 90f, robotPrefab);

        // Turrets
        MakeTurret("Turret 1", S(new Vector3(-14, 0, 26)), projectilePrefab, explosionVfx, targetPoint.transform);
        MakeTurret("Turret 2", S(new Vector3(14, 0, 26)), projectilePrefab, explosionVfx, targetPoint.transform);
        MakeTurret("Turret 3", S(new Vector3(-6, 0, -30)), projectilePrefab, explosionVfx, targetPoint.transform);
        MakeTurret("Turret 4", S(new Vector3(6, 0, -30)), projectilePrefab, explosionVfx, targetPoint.transform);

        // Pickups
        Transform pk = new GameObject("Pickups").transform;
        Vector3[] ammoPos = { new Vector3(3, 0, -8), new Vector3(-3, 0, 5), new Vector3(17, 0, 20), new Vector3(-17, 0, 20), new Vector3(-24, 0, -12), new Vector3(24, 0, -12) };
        foreach (Vector3 p in ammoPos) PlacePrefab(ammoPickup, S(p), pk);
        PlacePrefab(mgPickup, S(new Vector3(-14, 3.1f, -24)), pk);
        PlacePrefab(sniperPickup, S(new Vector3(14, 3.1f, -24)), pk);

        // Prefabs the multiplayer code needs to create copies on clients
        GameObject netGO = new GameObject("Net Prefabs");
        NetPrefabs np = netGO.AddComponent<NetPrefabs>();
        np.robotPrefab = robotPrefab;
        np.projectilePrefab = projectilePrefab;
        np.projectileHitVfx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/VFX/ProjectileHitVFX.prefab");

        EditorSceneManager.SaveScene(scene, $"{Root}/Scenes/Main.unity");
    }

    // ---- procedural textures
    static Texture2D MakeTex(string name, int kind)
    {
        string path = $"{Root}/Materials/{name}.png";
        const int N = 256;
        Texture2D t = new Texture2D(N, N, TextureFormat.RGBA32, false);
        System.Random rnd = new System.Random(kind * 97 + 3);
        float[,] cell = new float[16, 16];
        for (int i = 0; i < 16; i++) for (int j = 0; j < 16; j++) cell[i, j] = (float)rnd.NextDouble();
        for (int y = 0; y < N; y++)
            for (int x = 0; x < N; x++)
            {
                float noise = (float)rnd.NextDouble();
                float v;
                if (kind == 0) // bricks
                {
                    int row = y / 32; int xx = (x + (row % 2) * 32) % 64;
                    bool mortar = (y % 32) < 3 || xx < 3;
                    float b = cell[(xx + row * 7) / 64 % 16, row % 16];
                    v = mortar ? 0.45f : 0.78f + b * 0.2f;
                }
                else if (kind == 1) // floor stones
                {
                    bool line = (x % 64) < 2 || (y % 64) < 2;
                    float b = cell[x / 64 % 16, y / 64 % 16];
                    v = line ? 0.55f : 0.8f + b * 0.15f;
                }
                else // crate planks + frame
                {
                    bool frame = x < 14 || x > N - 15 || y < 14 || y > N - 15;
                    bool plank = (y % 64) < 2;
                    bool diag = !frame && Mathf.Abs(x - y) < 6;
                    v = frame ? 0.95f : (plank ? 0.5f : (diag ? 0.7f : 0.82f + cell[0, y / 64] * 0.12f));
                }
                v = Mathf.Clamp01(v * (0.9f + noise * 0.1f));
                t.SetPixel(x, y, new Color(v, v, v, 1));
            }
        t.Apply();
        File.WriteAllBytes(path, t.EncodeToPNG());
        UnityEngine.Object.DestroyImmediate(t);
        AssetDatabase.ImportAsset(path);
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static void ApplyTextures()
    {
        Texture2D brick = MakeTex("TexBrick", 0), floor = MakeTex("TexFloor", 1), crate = MakeTex("TexCrate", 2);
        foreach (var pair in new[] { (litSand, brick), (litSandDark, brick), (litFloor, floor), (litCrate, crate), (litCover, crate) })
        {
            pair.Item1.SetTexture("_BaseMap", pair.Item2);
            pair.Item1.SetFloat("_Smoothness", 0.08f);
            EditorUtility.SetDirty(pair.Item1);
        }
    }

    // Give a cube UVs proportional to its world size so textures keep a constant scale.
    static void TileUV(GameObject go, float tile)
    {
        MeshFilter mf = go.GetComponent<MeshFilter>();
        if (!mf) return;
        Mesh m = UnityEngine.Object.Instantiate(mf.sharedMesh);
        m.name = "TiledCube";
        Vector3[] v = m.vertices, n = m.normals;
        Vector2[] uv = new Vector2[v.Length];
        Vector3 sc = go.transform.localScale;
        for (int i = 0; i < v.Length; i++)
        {
            Vector3 w = Vector3.Scale(v[i], sc);
            Vector3 a = new Vector3(Mathf.Abs(n[i].x), Mathf.Abs(n[i].y), Mathf.Abs(n[i].z));
            if (a.x > 0.5f) uv[i] = new Vector2(w.z, w.y) / tile;
            else if (a.y > 0.5f) uv[i] = new Vector2(w.x, w.z) / tile;
            else uv[i] = new Vector2(w.x, w.y) / tile;
        }
        m.uv = uv;
        mf.sharedMesh = m;
    }

    static void MakePostProcessing()
    {
        string path = $"{Root}/Settings/GameVolume.asset";
        AssetDatabase.DeleteAsset(path);
        VolumeProfile prof = ScriptableObject.CreateInstance<VolumeProfile>();
        AssetDatabase.CreateAsset(prof, path);
        var tm = prof.Add<Tonemapping>(true); tm.mode.Override(TonemappingMode.ACES);
        var bl = prof.Add<Bloom>(true); bl.threshold.Override(1f); bl.intensity.Override(0.5f);
        var vg = prof.Add<Vignette>(true); vg.intensity.Override(0.28f);
        var ca = prof.Add<ColorAdjustments>(true);
        ca.postExposure.Override(0.2f); ca.contrast.Override(12f); ca.saturation.Override(8f);
        ca.colorFilter.Override(new Color(1f, 0.96f, 0.88f));
        foreach (VolumeComponent c in new VolumeComponent[] { tm, bl, vg, ca }) AssetDatabase.AddObjectToAsset(c, prof);
        AssetDatabase.SaveAssets();
        GameObject vgo = new GameObject("Post Processing");
        Volume vol = vgo.AddComponent<Volume>();
        vol.isGlobal = true;
        vol.sharedProfile = prof;
    }

    const float F = 1.7f; // map scale (x,z)
    static Vector3 S(Vector3 v) { return new Vector3(v.x * F, v.y, v.z * F); }

    // Square platform (3 m high) with a staircase; dir = +1 stairs go toward +x, -1 toward -x... (stairs start at the platform edge facing the centre)
    static void Tower(Transform parent, string name, float cx, float cz, int dir)
    {
        Crate(parent, name + " Platform", new Vector3(cx, 0, cz), new Vector3(6, 3f, 6), false);
        for (int i = 0; i < 10; i++)
        {
            float h = 3f - 0.3f * i;
            float x = cx + dir * (3.5f + i); // dir=1: stairs run east of the platform
            Crate(parent, name + " Step " + i, new Vector3(x, 0, cz), new Vector3(1f, h, 3f), false);
        }
    }

    // Barrels (loose physics), lockers and covered cargo around the map. Positions are in unscaled map units.
    static void AddProps(Transform env)
    {
        Transform props = new GameObject("Props").transform;
        props.SetParent(env, false);

        Vector2[] barrels = {
            new Vector2(-4.6f, -3), new Vector2(-4.6f, -2.2f), new Vector2(4.6f, 4), new Vector2(11, 9), new Vector2(11.8f, 9.4f),
            new Vector2(-11, 9), new Vector2(28, 8), new Vector2(28, 9), new Vector2(-28, 8), new Vector2(-28, -12),
            new Vector2(20, -12), new Vector2(-20, -16), new Vector2(26, 15), new Vector2(-26, 15), new Vector2(7.5f, 28), new Vector2(-7.5f, 28) };
        for (int i = 0; i < barrels.Length; i++)
        {
            GameObject b = new GameObject("Barrel " + (i + 1));
            b.transform.SetParent(props, false);
            b.transform.position = S(new Vector3(barrels[i].x, 0.01f, barrels[i].y));
            QuatModels.Spawn(i % 3 == 0 ? "Prop_Barrel2_Closed" : "Prop_Barrel1", b.transform, Vector3.zero, i * 47f, 1.15f);
            CapsuleCollider col = b.AddComponent<CapsuleCollider>();
            col.radius = 0.4f; col.height = 1.27f; col.center = new Vector3(0, 0.64f, 0);
            Rigidbody rb = b.AddComponent<Rigidbody>();
            rb.mass = 12f; rb.angularDamping = 0.6f; rb.interpolation = RigidbodyInterpolation.Interpolate;
        }

        // x, z, rotation
        Vector3[] cargo = { new Vector3(-28.5f, 2, 90), new Vector3(28.5f, -12, 90), new Vector3(-12, 28.5f, 0), new Vector3(12, 28.5f, 0), new Vector3(0, -19, 0), new Vector3(-12, 8, 0), new Vector3(12, 8, 0) };
        for (int i = 0; i < cargo.Length; i++)
            Solid(props, i % 2 == 0 ? "Prop_Crate_Tarp_Large" : "Prop_Crate_Large", S(new Vector3(cargo[i].x, 0, cargo[i].y)), cargo[i].z, 1.2f);

        foreach (float x in new[] { -22f, -20.8f, -19.6f, 19.6f, 20.8f, 22f })
            Solid(props, "Prop_Locker", S(new Vector3(x, 0, 29.6f)), 180f, 1.2f);
        Solid(props, "Prop_SatelliteDish", S(new Vector3(-27, 0, 27.5f)), 130f, 1.5f);
        Solid(props, "Prop_SatelliteDish", S(new Vector3(27, 0, -28)), -40f, 1.5f);
    }

    // A prop that never moves, with a box collider fitted to the model.
    static void Solid(Transform parent, string model, Vector3 pos, float yRot, float scale)
    {
        GameObject root = new GameObject(model);
        root.transform.position = pos;
        QuatModels.Spawn(model, root.transform, Vector3.zero, 0f, scale);
        Bounds b = ModelBounds(root);
        BoxCollider c = root.AddComponent<BoxCollider>();
        c.center = b.center - pos;
        c.size = b.size;
        root.transform.rotation = Quaternion.Euler(0, yRot, 0);
        root.transform.SetParent(parent, true);
    }

    static void Wall(Transform parent, string name, float x, float z, float sx, float sz, float h = 6f, Material m = null)
    {
        GameObject w = Prim(name, PrimitiveType.Cube, parent, new Vector3(x * F, h * 0.5f, z * F), new Vector3(sx * F, h, sz * F), m ? m : litSand);
        TileUV(w, 4f);
    }

    static void Crate(Transform parent, string name, Vector3 pos, Vector3 size, bool loose)
    {
        if (!loose) size = new Vector3(size.x * F, size.y, size.z * F);
        GameObject c = Prim(name, PrimitiveType.Cube, parent, new Vector3(pos.x * F, pos.y + size.y * 0.5f, pos.z * F), size, loose ? litCrate : litSandDark);
        TileUV(c, loose ? 1.5f : 4f);
        if (loose)
        {
            c.GetComponent<MeshRenderer>().enabled = false;
            GameObject m = QuatModels.Spawn("Prop_Crate", c.transform, new Vector3(0, -0.5f, 0));
            m.transform.localScale = Vector3.Scale(m.transform.localScale, new Vector3(1f / 1.57f, 1f / 1.5f, 1f / 1.5f)); // fill the 1x1x1 cube
            Rigidbody rb = c.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(5f, size.x * size.y * size.z * 12f);
            rb.linearDamping = 0.3f;
            rb.angularDamping = 0.8f;
            rb.interpolation = RigidbodyInterpolation.Interpolate;
        }
    }

    // Dust2-style layout: spawn in the middle, long lane east, tunnels west, two bomb sites in the north.
    static void BuildMap(Transform env)
    {
        TileUV(Prim("Floor", PrimitiveType.Cube, env, new Vector3(0, -0.5f, 0), new Vector3(60 * F + 2, 1, 60 * F + 2), litFloor), 6f);
        // outer walls
        Wall(env, "Wall N", 0, 30.5f, 62, 1);
        Wall(env, "Wall S", 0, -30.5f, 62, 1);
        Wall(env, "Wall E", 30.5f, 0, 1, 62);
        Wall(env, "Wall W", -30.5f, 0, 1, 62);
        // mid corridor walls with a door gap
        Wall(env, "Mid Wall W1", -6, -9, 1, 18);
        Wall(env, "Mid Wall W2", -6, 6, 1, 8);
        Wall(env, "Mid Wall E1", 6, -9, 1, 18);
        Wall(env, "Mid Wall E2", 6, 6, 1, 8);
        // long lane (east) and tunnels (west) are closed off in the south, open in the north
        Wall(env, "Lane Wall E", 18, -19, 1, 22);
        Wall(env, "Tunnel Wall W", -18, -19, 1, 22);
        // wall between the sites and mid, leaving a wide opening in the middle
        Wall(env, "Site Wall W", -20, 12, 20, 1);
        Wall(env, "Site Wall E", 20, 12, 20, 1);
        // short doors in the south part of the lanes
        Wall(env, "Door W", -27, -4, 6, 1, 3f);
        Wall(env, "Door E", 27, -4, 6, 1, 3f);

        // fixed cover
        Crate(env, "Wall Block 1", new Vector3(0, 0, -14), new Vector3(8, 2.5f, 1.5f), false);
        Crate(env, "Wall Block 2", new Vector3(-12, 0, 0), new Vector3(2, 2.5f, 6), false);
        Crate(env, "Wall Block 3", new Vector3(12, 0, 0), new Vector3(2, 2.5f, 6), false);
        Crate(env, "Platform A", new Vector3(24, 0, 25), new Vector3(8, 1, 6), false);
        Crate(env, "Platform B", new Vector3(-24, 0, 25), new Vector3(8, 1, 6), false);
        Crate(env, "Step A", new Vector3(24, 0, 20.5f), new Vector3(6, 0.5f, 2), false);
        Crate(env, "Step B", new Vector3(-24, 0, 20.5f), new Vector3(6, 0.5f, 2), false);

        // towers with stairs (weapons wait on top)
        Tower(env, "Tower W", -14, -24, 1);
        Tower(env, "Tower E", 14, -24, -1);
        // pillars in the north hall
        foreach (float px in new[] { -5f, 5f }) foreach (float pz in new[] { 16f, 21f })
            Wall(env, "Pillar", px, pz, 1.2f, 1.2f, 5f, litSandDark);

        // loose physics crates (shoot them, push them, blow them up)
        Vector3[] crates = {
            new Vector3(0, 0, -6), new Vector3(2.2f, 0, -6), new Vector3(1, 1.5f, -6),
            new Vector3(20, 0, 17), new Vector3(22.5f, 0, 17), new Vector3(21, 1.5f, 17),
            new Vector3(-20, 0, 17), new Vector3(-22.5f, 0, 17), new Vector3(-21, 1.5f, 17),
            new Vector3(-24, 0, -20), new Vector3(24, 0, -20), new Vector3(-26, 0, -10), new Vector3(26, 0, -10),
            new Vector3(8, 0, 20), new Vector3(-8, 0, 20), new Vector3(0, 0, 6),
            new Vector3(4, 0, -22), new Vector3(-4, 0, -29), new Vector3(10, 0, -22), new Vector3(-10, 0, -29), new Vector3(3, 0, 16), new Vector3(-3, 0, 24), new Vector3(14, 0, 18), new Vector3(-14, 0, 17) };
        Transform cr = new GameObject("Crates").transform;
        cr.SetParent(env, false);
        for (int i = 0; i < crates.Length; i++)
            Crate(cr, "Crate " + (i + 1), crates[i], new Vector3(1.5f, 1.5f, 1.5f), true);
        AddProps(env);
    }

    static void BuildMenuScene()
    {
        var scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject camGO = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener));
        camGO.tag = "MainCamera";
        Camera cam = camGO.GetComponent<Camera>();
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.07f, 0.09f, 0.13f);
        new GameObject("Main Menu").AddComponent<MainMenu>();
        EditorSceneManager.SaveScene(scene, $"{Root}/Scenes/MainMenu.unity");
    }

    static void PlacePrefab(GameObject prefab, Vector3 pos, Transform parent)
    {
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        go.transform.SetParent(parent, false);
        go.transform.position = pos;
    }

    static void MakeGate(string name, Vector3 pos, float yRot, GameObject robotPrefab)
    {
        GameObject root = new GameObject(name);
        root.transform.position = pos;
        root.transform.rotation = Quaternion.Euler(0, yRot, 0);
        Prim("Gate Body", PrimitiveType.Cube, root.transform, new Vector3(0, 1.75f, 0), new Vector3(4, 3.5f, 1f), litGate);
        Prim("Gate Core", PrimitiveType.Cube, root.transform, new Vector3(0, 1.4f, 0.55f), new Vector3(2.2f, 2.4f, 0.2f), litEye, false);
        GameObject sp = new GameObject("Spawn Point");
        sp.transform.SetParent(root.transform, false);
        sp.transform.localPosition = new Vector3(0, 0, 3f);

        EnemyHealth eh = root.AddComponent<EnemyHealth>();
        SetField(eh, "robotExplosionVFX", AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Prefabs/VFX/ExplosionVFX.prefab"));
        SetField(eh, "startingHealth", 8);
        SpawnGate sg = root.AddComponent<SpawnGate>();
        SetField(sg, "robotPrefab", robotPrefab);
        SetField(sg, "spawnPoint", sp.transform);
        SetField(sg, "spawnTime", 5f);
        SetLayerRecursive(root, LayerEnemy);
    }

    static void MakeTurret(string name, Vector3 pos, GameObject projectilePrefab, GameObject explosionVfx, Transform target)
    {
        GameObject root = new GameObject(name);
        root.transform.position = pos;
        Prim("Base", PrimitiveType.Cylinder, root.transform, new Vector3(0, 0.75f, 0), new Vector3(1.4f, 0.75f, 1.4f), litTurret);

        GameObject head = new GameObject("Turret Head");
        head.transform.SetParent(root.transform, false);
        head.transform.localPosition = new Vector3(0, 1.8f, 0);
        QuatModels.Spawn("Enemy_EyeDrone", head.transform, Vector3.zero, 0f, 1.2f);
        BoxCollider hc = head.AddComponent<BoxCollider>();
        hc.size = new Vector3(1.1f, 1.1f, 1.1f);
        GameObject muzzle = new GameObject("Projectile Spawn Point");
        muzzle.transform.SetParent(head.transform, false);
        muzzle.transform.localPosition = new Vector3(0, 0, 1.5f);

        EnemyHealth eh = root.AddComponent<EnemyHealth>();
        SetField(eh, "robotExplosionVFX", explosionVfx);
        SetField(eh, "startingHealth", 5);
        Turret t = root.AddComponent<Turret>();
        SetField(t, "projectilePrefab", projectilePrefab);
        SetField(t, "turretHead", head.transform);
        SetField(t, "playerTargetPoint", target);
        SetField(t, "projectileSpawnPoint", muzzle.transform);
        SetField(t, "fireRate", 3f);
        SetField(t, "damage", 1);
        SetLayerRecursive(root, LayerEnemy);
    }

    // ------------------------------------------------------------------ UI helpers

    static GameObject UIImage(string name, Transform parent, Color c)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        go.GetComponent<Image>().color = c;
        return go;
    }

    static Text UIText(string name, Transform parent, string content, int size, TextAnchor align, Color c)
    {
        GameObject go = new GameObject(name, typeof(RectTransform), typeof(Text));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.text = content;
        t.fontSize = size;
        t.alignment = align;
        t.color = c;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        return t;
    }

    static void Anchor(GameObject go, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void Stretch(GameObject go)
    {
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    static GameObject MakeEndPanel(string name, Transform parent, string title, Color titleColor, GameManager gm)
    {
        GameObject panel = UIImage(name, parent, new Color(0, 0, 0, 0.35f));
        Stretch(panel);

        Text t = UIText("Title", panel.transform, title, 130, TextAnchor.MiddleCenter, titleColor);
        Anchor(t.gameObject, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 120), new Vector2(1200, 200));

        MakeButton("Restart", panel.transform, new Vector2(0, -60), gm, true);
        MakeButton("Quit", panel.transform, new Vector2(0, -170), gm, false);
        return panel;
    }

    static void MakeButton(string label, Transform parent, Vector2 pos, GameManager gm, bool restart)
    {
        GameObject go = UIImage(label + " Button", parent, new Color(0.15f, 0.15f, 0.2f, 0.95f));
        Anchor(go, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(320, 80));
        Button b = go.AddComponent<Button>();
        UnityEventTools.AddPersistentListener(b.onClick, restart
            ? new UnityEngine.Events.UnityAction(gm.RestartLevelButton)
            : new UnityEngine.Events.UnityAction(gm.QuitButton));
        Text t = UIText("Label", go.transform, label, 44, TextAnchor.MiddleCenter, Color.white);
        Stretch(t.gameObject);
    }
}
#endif
