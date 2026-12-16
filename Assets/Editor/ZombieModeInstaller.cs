#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class ZombieModeInstaller
{
    const string MainScenePath = "Assets/Scenes/Main.unity";
    const string ZombiePrefabPath = "Assets/Prefabs/Enemies/Zombie.prefab";
    const string AllyPrefabPath = "Assets/Prefabs/Player/AllyBot.prefab";

    const string ZombieDir = "Assets/Models/Characters/Zombie";
    const string SoldierDir = "Assets/Models/Characters/Soldier";

    [MenuItem("Sharp Shooter/Install 5v5 Zombie Mode")]
    public static void Install()
    {
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Configure normal maps & humanoid FBX rigs + looping clips
            SetNormalMap($"{ZombieDir}/Textures/Zombie_nm.png");
            SetNormalMap($"{SoldierDir}/Textures/EthanNormals.png");

            ConfigureHumanoidModel($"{ZombieDir}/Zombie.FBX", null, false);
            ConfigureHumanoidModel($"{ZombieDir}/Zombie@walk.FBX", $"{ZombieDir}/Zombie.FBX", true);
            ConfigureHumanoidModel($"{ZombieDir}/Zombie@idle.FBX", $"{ZombieDir}/Zombie.FBX", true);
            ConfigureHumanoidModel($"{ZombieDir}/Zombie@attack.FBX", $"{ZombieDir}/Zombie.FBX", false);
            ConfigureHumanoidModel($"{ZombieDir}/Zombie@fallingback.FBX", $"{ZombieDir}/Zombie.FBX", false);

            ConfigureHumanoidModel($"{SoldierDir}/Ethan.fbx", null, false);
            // The takes are long motion-capture recordings; cut one clean loop out of each.
            ConfigureSoldierClip($"{SoldierDir}/HumanoidIdle.fbx", "SoldierIdle", 152, 242);
            ConfigureSoldierClip($"{SoldierDir}/HumanoidWalk.fbx", "SoldierWalk", 190, 220);
            ConfigureSoldierClip($"{SoldierDir}/HumanoidRun.fbx", "SoldierRun", 336, 356);

            int layerPlayer = LayerMask.NameToLayer("Player");
            int layerEnemy = LayerMask.NameToLayer("Enemy");
            int layerWeapon = LayerMask.NameToLayer("Weapon");

            // 2. Materials
            Texture2D zDiff = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ZombieDir}/Textures/Zombie.tga");
            Texture2D zNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ZombieDir}/Textures/Zombie_nm.png");
            Texture2D zAo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{ZombieDir}/Textures/Zombie_ao.png");
            Material zombieMat = MakeURPMaterial("Assets/Materials/ZombieReal.mat", Color.white, zDiff, zNorm, zAo);

            Texture2D sNorm = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SoldierDir}/Textures/EthanNormals.png");
            Texture2D sAo = AssetDatabase.LoadAssetAtPath<Texture2D>($"{SoldierDir}/Textures/EthanOcclusion.png");
            Material soldierMat = MakeURPMaterial("Assets/Materials/SoldierReal.mat", new Color(0.24f, 0.36f, 0.50f), null, sNorm, sAo);

            // 3. Animators
            AnimatorController zombieCtrl = BuildZombieAnimator();
            AnimatorController soldierCtrl = BuildSoldierAnimator();

            GameObject hitVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/HitVFX.prefab");
            GameObject explosionVfx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Prefabs/VFX/ExplosionVFX.prefab");

            // 4. Build Zombie.prefab from real Zombie.FBX
            GameObject zombieFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{ZombieDir}/Zombie.FBX");
            if (zombieFbx == null) throw new Exception("Missing Zombie.FBX");

            GameObject zRoot = new GameObject("Zombie");
            GameObject zModel = (GameObject)PrefabUtility.InstantiatePrefab(zombieFbx, zRoot.transform);
            zModel.name = "Model";
            zModel.transform.localPosition = Vector3.zero;
            zModel.transform.localRotation = Quaternion.identity;
            zModel.transform.localScale = Vector3.one * 0.01f; // model is authored in centimetres

            foreach (Renderer r in zModel.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = zombieMat;
                r.sharedMaterials = mats;
            }

            Animator zAnim = zModel.GetComponent<Animator>();
            if (zAnim == null) zAnim = zModel.AddComponent<Animator>();
            zAnim.runtimeAnimatorController = zombieCtrl;
            zAnim.applyRootMotion = false;

            CapsuleCollider zCol = zRoot.AddComponent<CapsuleCollider>();
            zCol.height = 1.9f;
            zCol.radius = 0.42f;
            zCol.center = new Vector3(0f, 0.95f, 0f);

            NavMeshAgent zAgent = zRoot.AddComponent<NavMeshAgent>();
            zAgent.speed = 4.2f;
            zAgent.angularSpeed = 360f;
            zAgent.acceleration = 12f;
            zAgent.stoppingDistance = 1.5f;
            zAgent.radius = 0.42f;
            zAgent.height = 1.9f;

            EnemyHealth zHealth = zRoot.AddComponent<EnemyHealth>();
            SetField(zHealth, "startingHealth", 5);
            SetField(zHealth, "robotExplosionVFX", explosionVfx);

            zRoot.AddComponent<ZombieBot>();
            SetLayerRecursive(zRoot, layerEnemy);

            System.IO.Directory.CreateDirectory("Assets/Prefabs/Enemies");
            GameObject zombiePrefab = PrefabUtility.SaveAsPrefabAsset(zRoot, ZombiePrefabPath);
            UnityEngine.Object.DestroyImmediate(zRoot);

            // 5. Build AllyBot.prefab from real Ethan.fbx + Gun_Rifle.fbx
            GameObject soldierFbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{SoldierDir}/Ethan.fbx");
            if (soldierFbx == null) throw new Exception("Missing Ethan.fbx");

            GameObject aRoot = new GameObject("AllyBot");
            GameObject aModel = (GameObject)PrefabUtility.InstantiatePrefab(soldierFbx, aRoot.transform);
            aModel.name = "Model";
            aModel.transform.localPosition = Vector3.zero;
            aModel.transform.localRotation = Quaternion.identity;
            aModel.transform.localScale = Vector3.one;

            foreach (Renderer r in aModel.GetComponentsInChildren<Renderer>(true))
            {
                Material[] mats = new Material[Mathf.Max(1, r.sharedMaterials.Length)];
                for (int i = 0; i < mats.Length; i++) mats[i] = soldierMat;
                r.sharedMaterials = mats;
            }

            Animator aAnim = aModel.GetComponent<Animator>();
            if (aAnim == null) aAnim = aModel.AddComponent<Animator>();
            aAnim.runtimeAnimatorController = soldierCtrl;
            aAnim.applyRootMotion = false;

            // Rifle hangs off the root; RifleHold aims it and brings the hands to it.
            GameObject rifle = new GameObject("Rifle");
            rifle.transform.SetParent(aRoot.transform, false);
            rifle.transform.localPosition = new Vector3(0.12f, 1.25f, 0.3f);
            if (QuatModels.Has("Gun_Rifle"))
            {
                // Quaternius guns point along +X, turn them to +Z
                GameObject gun = QuatModels.Spawn("Gun_Rifle", rifle.transform, Vector3.zero, -90f);
                Bounds b = LocalBounds(gun);
                gun.transform.localScale *= 0.75f / Mathf.Max(b.size.z, 0.001f);
                gun.transform.position -= LocalBounds(gun).center - rifle.transform.position;
            }
            RifleHold hold = aModel.AddComponent<RifleHold>();
            SetField(hold, "rifle", rifle.transform);

            CapsuleCollider aCol = aRoot.AddComponent<CapsuleCollider>();
            aCol.height = 1.9f;
            aCol.radius = 0.4f;
            aCol.center = new Vector3(0f, 0.95f, 0f);

            NavMeshAgent aAgent = aRoot.AddComponent<NavMeshAgent>();
            aAgent.speed = 4.8f;
            aAgent.angularSpeed = 360f;
            aAgent.acceleration = 14f;
            aAgent.stoppingDistance = 1.5f;
            aAgent.radius = 0.4f;
            aAgent.height = 1.9f;

            AllyBot allyComp = aRoot.AddComponent<AllyBot>();
            int shootMask = ~((1 << layerPlayer) | (1 << layerWeapon));
            SetIntField(allyComp, "shootMask", shootMask);
            SetField(allyComp, "hitVfxPrefab", hitVfx);
            SetLayerRecursive(aRoot, layerPlayer);

            System.IO.Directory.CreateDirectory("Assets/Prefabs/Player");
            GameObject allyPrefab = PrefabUtility.SaveAsPrefabAsset(aRoot, AllyPrefabPath);
            UnityEngine.Object.DestroyImmediate(aRoot);

            // 6. Update Main.unity: remove Robots, Turrets, Spawn Gates; configure ZombieMatchManager
            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            foreach (SpawnGate sg in UnityEngine.Object.FindObjectsByType<SpawnGate>(FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(sg.gameObject);
            foreach (Turret t in UnityEngine.Object.FindObjectsByType<Turret>(FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(t.gameObject);
            foreach (Robot r in UnityEngine.Object.FindObjectsByType<Robot>(FindObjectsSortMode.None))
                UnityEngine.Object.DestroyImmediate(r.gameObject);

            NetPrefabs np = UnityEngine.Object.FindFirstObjectByType<NetPrefabs>();
            if (np != null)
            {
                np.robotPrefab = zombiePrefab;
                EditorUtility.SetDirty(np);
            }

            ZombieMatchManager zmm = UnityEngine.Object.FindFirstObjectByType<ZombieMatchManager>();
            if (zmm == null)
            {
                GameObject zmmGO = new GameObject("ZombieMatchManager");
                zmm = zmmGO.AddComponent<ZombieMatchManager>();
            }
            SetField(zmm, "allyBotPrefab", allyPrefab);
            SetField(zmm, "zombiePrefab", zombiePrefab);

            GameObject player = GameObject.FindWithTag("Player");
            Vector3 playerPos = player ? player.transform.position : Vector3.zero;
            Vector3[] candidates =
            {
                new Vector3(0f, playerPos.y, 24f),
                new Vector3(-12f, playerPos.y, 22f),
                new Vector3(12f, playerPos.y, 22f),
                new Vector3(-20f, playerPos.y, 16f),
                new Vector3(20f, playerPos.y, 16f)
            };
            for (int i = 0; i < candidates.Length; i++)
            {
                if (NavMesh.SamplePosition(candidates[i], out NavMeshHit hit, 15f, NavMesh.AllAreas))
                    candidates[i] = hit.position;
            }
            SerializedObject zmmSo = new SerializedObject(zmm);
            SerializedProperty sp = zmmSo.FindProperty("zombieSpawnPoints");
            sp.arraySize = candidates.Length;
            for (int i = 0; i < candidates.Length; i++)
                sp.GetArrayElementAtIndex(i).vector3Value = candidates[i];
            zmmSo.ApplyModifiedPropertiesWithoutUndo();
            EditorUtility.SetDirty(zmm);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[ZombieModeInstaller] SUCCESS: Real 3D Zombie & Soldier 5v5 mode installed!");
        }
        catch (Exception e)
        {
            Debug.LogError("[ZombieModeInstaller] FAILED: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }

    static Bounds LocalBounds(GameObject go)
    {
        Renderer[] renderers = go.GetComponentsInChildren<Renderer>();
        Bounds bounds = renderers[0].bounds;
        foreach (Renderer r in renderers) bounds.Encapsulate(r.bounds);
        return bounds;
    }

    static void SetNormalMap(string path)
    {
        TextureImporter ti = AssetImporter.GetAtPath(path) as TextureImporter;
        if (ti != null && ti.textureType != TextureImporterType.NormalMap)
        {
            ti.textureType = TextureImporterType.NormalMap;
            ti.SaveAndReimport();
        }
    }

    static void ConfigureHumanoidModel(string path, string avatarSourcePath, bool loopClips)
    {
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) return;

        bool changed = false;
        if (mi.animationType != ModelImporterAnimationType.Human)
        {
            mi.animationType = ModelImporterAnimationType.Human;
            changed = true;
        }

        if (string.IsNullOrEmpty(avatarSourcePath) && mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
            mi.sourceAvatar = null;
            changed = true;
        }

        if (!string.IsNullOrEmpty(avatarSourcePath))
        {
            Avatar srcAvatar = AssetDatabase.LoadAssetAtPath<Avatar>(avatarSourcePath);
            if (srcAvatar != null && mi.sourceAvatar != srcAvatar)
            {
                mi.avatarSetup = ModelImporterAvatarSetup.CopyFromOther;
                mi.sourceAvatar = srcAvatar;
                changed = true;
            }
        }

        if (loopClips)
        {
            ModelImporterClipAnimation[] clips = mi.clipAnimations;
            if (clips == null || clips.Length == 0) clips = mi.defaultClipAnimations;
            if (clips != null && clips.Length > 0)
            {
                for (int i = 0; i < clips.Length; i++)
                {
                    if (!clips[i].loopTime || !clips[i].lockRootHeightY || !clips[i].heightFromFeet)
                    {
                        clips[i].loopTime = true;
                        // Root motion is off, so bake height into the pose to keep feet on the ground.
                        clips[i].lockRootHeightY = true;
                        clips[i].keepOriginalPositionY = false;
                        clips[i].heightFromFeet = true;
                        changed = true;
                    }
                }
                mi.clipAnimations = clips;
            }
        }

        if (changed) mi.SaveAndReimport();
    }

    static void ConfigureSoldierClip(string path, string clipName, int firstFrame, int lastFrame)
    {
        ModelImporter mi = AssetImporter.GetAtPath(path) as ModelImporter;
        if (mi == null) throw new Exception("Missing " + path);

        // A rig first copied from Ethan keeps an empty bone map; passing through Generic rebuilds it.
        Avatar avatar = AssetDatabase.LoadAssetAtPath<Avatar>(path);
        if (avatar == null || !avatar.isHuman || mi.avatarSetup != ModelImporterAvatarSetup.CreateFromThisModel)
        {
            mi.animationType = ModelImporterAnimationType.Generic;
            mi.SaveAndReimport();
            mi.animationType = ModelImporterAnimationType.Human;
            mi.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        }

        ModelImporterClipAnimation clip = mi.defaultClipAnimations[0];
        clip.name = clipName;
        clip.firstFrame = firstFrame;
        clip.lastFrame = lastFrame;
        clip.loopTime = true;
        clip.loopPose = true;
        // Face forward and stay on the ground; the NavMeshAgent does the actual moving.
        clip.lockRootRotation = true;
        clip.keepOriginalOrientation = false;
        clip.lockRootHeightY = true;
        clip.keepOriginalPositionY = false;
        clip.heightFromFeet = true;
        mi.clipAnimations = new[] { clip };
        mi.SaveAndReimport();
    }

    static AnimationClip LoadFirstClip(string fbxPath)
    {
        foreach (UnityEngine.Object obj in AssetDatabase.LoadAllAssetsAtPath(fbxPath))
        {
            if (obj is AnimationClip clip && !clip.name.StartsWith("__preview__"))
                return clip;
        }
        return null;
    }

    static AnimationClip RequireHumanClip(string fbxPath)
    {
        AnimationClip clip = LoadFirstClip(fbxPath);
        if (clip == null || !clip.humanMotion) throw new Exception("No humanoid clip in " + fbxPath);
        return clip;
    }

    static AnimatorController BuildZombieAnimator()
    {
        string path = $"{ZombieDir}/ZombieAnimator.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);
        ctrl.AddParameter("Attack", AnimatorControllerParameterType.Trigger);

        var sm = ctrl.layers[0].stateMachine;
        var idle = sm.AddState("Idle");
        idle.motion = LoadFirstClip($"{ZombieDir}/Zombie@idle.FBX");

        var walk = sm.AddState("Walk");
        walk.motion = LoadFirstClip($"{ZombieDir}/Zombie@walk.FBX");

        var attack = sm.AddState("Attack");
        attack.motion = LoadFirstClip($"{ZombieDir}/Zombie@attack.FBX");

        sm.defaultState = walk;

        var toWalk = idle.AddTransition(walk);
        toWalk.AddCondition(AnimatorConditionMode.Greater, 0.1f, "Speed");
        toWalk.hasExitTime = false;
        toWalk.duration = 0.15f;

        var toIdle = walk.AddTransition(idle);
        toIdle.AddCondition(AnimatorConditionMode.Less, 0.1f, "Speed");
        toIdle.hasExitTime = false;
        toIdle.duration = 0.15f;

        var anyAttack = sm.AddAnyStateTransition(attack);
        anyAttack.AddCondition(AnimatorConditionMode.If, 0f, "Attack");
        anyAttack.hasExitTime = false;
        anyAttack.duration = 0.1f;

        var afterAttack = attack.AddTransition(walk);
        afterAttack.hasExitTime = true;
        afterAttack.exitTime = 0.9f;
        afterAttack.duration = 0.15f;

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static AnimatorController BuildSoldierAnimator()
    {
        string path = $"{SoldierDir}/SoldierAnimator.controller";
        AssetDatabase.DeleteAsset(path);
        AnimatorController ctrl = AnimatorController.CreateAnimatorControllerAtPath(path);
        ctrl.AddParameter("Speed", AnimatorControllerParameterType.Float);

        ctrl.CreateBlendTreeInController("Move", out BlendTree tree, 0);
        tree.blendParameter = "Speed";
        tree.useAutomaticThresholds = false;
        tree.AddChild(RequireHumanClip($"{SoldierDir}/HumanoidIdle.fbx"), 0f);
        tree.AddChild(RequireHumanClip($"{SoldierDir}/HumanoidWalk.fbx"), 1.4f);
        tree.AddChild(RequireHumanClip($"{SoldierDir}/HumanoidRun.fbx"), 4.8f);

        AnimatorControllerLayer[] layers = ctrl.layers;
        layers[0].iKPass = true; // RifleHold needs OnAnimatorIK
        ctrl.layers = layers;

        EditorUtility.SetDirty(ctrl);
        return ctrl;
    }

    static Material MakeURPMaterial(string path, Color baseColor, Texture2D diff, Texture2D norm, Texture2D ao)
    {
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            AssetDatabase.CreateAsset(m, path);
        }
        m.SetColor("_BaseColor", baseColor);
        m.SetFloat("_Smoothness", 0.25f);
        if (diff) m.SetTexture("_BaseMap", diff);
        if (norm)
        {
            m.EnableKeyword("_NORMALMAP");
            m.SetTexture("_BumpMap", norm);
        }
        if (ao) m.SetTexture("_OcclusionMap", ao);
        EditorUtility.SetDirty(m);
        return m;
    }

    static void SetField(UnityEngine.Object target, string field, object value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
        {
            if (value is int iv) p.intValue = iv;
            else if (value is float fv) p.floatValue = fv;
            else if (value is UnityEngine.Object ov) p.objectReferenceValue = ov;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void SetIntField(UnityEngine.Object target, string field, int value)
    {
        SerializedObject so = new SerializedObject(target);
        SerializedProperty p = so.FindProperty(field);
        if (p != null)
        {
            p.intValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (layer < 0) return;
        go.layer = layer;
        foreach (Transform child in go.transform)
            SetLayerRecursive(child.gameObject, layer);
    }
}
#endif
