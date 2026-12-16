#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using Unity.AI.Navigation;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.AI;

public static class DustMapInstaller
{
    const string DustDir = "Assets/Models/DustII";
    const string MatPath = "Assets/Materials/DustII_Atlas.mat";
    const string PrefabPath = "Assets/Prefabs/DustII_Map.prefab";
    const string MainScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Sharp Shooter/Install Dust II Map")]
    public static void Install()
    {
        try
        {
            AssetDatabase.Refresh(ImportAssetOptions.ForceUpdate);

            // 1. Load Atlas texture
            Texture2D atlas = AssetDatabase.LoadAssetAtPath<Texture2D>($"{DustDir}/Atlas.bmp");
            if (atlas == null)
            {
                throw new Exception($"Could not load {DustDir}/Atlas.bmp");
            }

            // 2. Create/update URP Lit material
            Shader urpLit = Shader.Find("Universal Render Pipeline/Lit");
            if (urpLit == null)
            {
                throw new Exception("Could not find Universal Render Pipeline/Lit shader");
            }

            Material mat = AssetDatabase.LoadAssetAtPath<Material>(MatPath);
            if (mat == null)
            {
                mat = new Material(urpLit);
                AssetDatabase.CreateAsset(mat, MatPath);
            }
            else
            {
                mat.shader = urpLit;
            }
            mat.SetTexture("_BaseMap", atlas);
            mat.SetColor("_BaseColor", Color.white);
            mat.SetFloat("_Smoothness", 0.1f);
            mat.SetFloat("_Metallic", 0f);
            EditorUtility.SetDirty(mat);

            // 3. Build DustII_Map prefab from 256DustParts0..6
            GameObject root = new GameObject("DustII_Map");
            Bounds totalBounds = new Bounds();
            bool hasBounds = false;

            for (int i = 0; i <= 6; i++)
            {
                string fbxPath = $"{DustDir}/256DustParts{i}.fbx";
                GameObject fbx = AssetDatabase.LoadAssetAtPath<GameObject>(fbxPath);
                if (fbx == null)
                {
                    Debug.LogWarning($"[DustMapInstaller] Missing {fbxPath}");
                    continue;
                }

                GameObject part = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
                part.name = $"DustPart_{i}";
                part.transform.SetParent(root.transform, false);

                foreach (MeshFilter mf in part.GetComponentsInChildren<MeshFilter>(true))
                {
                    GameObject go = mf.gameObject;
                    go.isStatic = true;

                    MeshRenderer mr = go.GetComponent<MeshRenderer>();
                    if (mr != null)
                    {
                        int count = mr.sharedMaterials != null && mr.sharedMaterials.Length > 0 ? mr.sharedMaterials.Length : 1;
                        Material[] mats = new Material[count];
                        for (int m = 0; m < count; m++) mats[m] = mat;
                        mr.sharedMaterials = mats;

                        if (!hasBounds)
                        {
                            totalBounds = mr.bounds;
                            hasBounds = true;
                        }
                        else
                        {
                            totalBounds.Encapsulate(mr.bounds);
                        }
                    }

                    if (mf.sharedMesh != null && go.GetComponent<MeshCollider>() == null)
                    {
                        MeshCollider mc = go.AddComponent<MeshCollider>();
                        mc.sharedMesh = mf.sharedMesh;
                    }
                }
            }

            Debug.Log($"[DustMapInstaller] Raw Bounds center={totalBounds.center}, size={totalBounds.size}, min={totalBounds.min}, max={totalBounds.max}");

            // Save prefab
            GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
            UnityEngine.Object.DestroyImmediate(root);

            // 4. Update Main.unity
            var scene = EditorSceneManager.OpenScene(MainScenePath, OpenSceneMode.Single);

            GameObject env = GameObject.Find("Environment");
            if (env != null)
            {
                // Remove old arena children, keep Environment object & NavMeshSurface
                for (int i = env.transform.childCount - 1; i >= 0; i--)
                {
                    UnityEngine.Object.DestroyImmediate(env.transform.GetChild(i).gameObject);
                }
            }
            else
            {
                env = new GameObject("Environment");
            }

            GameObject mapInstance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, env.transform);
            mapInstance.name = "DustII_Map";

            // Center horizontally around X=0, Z=0 and put min.y near Y=0, with appropriate scale
            // Target ~80-100m across if raw size is much smaller or larger
            float maxHoriz = Mathf.Max(totalBounds.size.x, totalBounds.size.z);
            float scale = (maxHoriz > 0.01f) ? (90f / maxHoriz) : 1f;
            // If already in a reasonable FPS range (50..130m), keep 1.0
            if (maxHoriz >= 50f && maxHoriz <= 130f) scale = 1f;

            mapInstance.transform.localScale = Vector3.one * scale;
            mapInstance.transform.localPosition = new Vector3(
                -totalBounds.center.x * scale,
                -totalBounds.min.y * scale,
                -totalBounds.center.z * scale
            );
            Physics.SyncTransforms();

            // Recompute scaled bounds
            Bounds scaledBounds = new Bounds();
            bool sbInit = false;
            foreach (MeshRenderer mr in mapInstance.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (!sbInit) { scaledBounds = mr.bounds; sbInit = true; }
                else scaledBounds.Encapsulate(mr.bounds);
            }
            Debug.Log($"[DustMapInstaller] Scaled (scale={scale:F3}) Bounds center={scaledBounds.center}, size={scaledBounds.size}, min={scaledBounds.min}, max={scaledBounds.max}");

            // Rebuild NavMesh
            NavMeshSurface surface = env.GetComponent<NavMeshSurface>();
            if (surface == null) surface = env.AddComponent<NavMeshSurface>();
            surface.collectObjects = CollectObjects.Children;
            surface.BuildNavMesh();
            if (surface.navMeshData != null)
            {
                string navPath = "Assets/Scenes/Main_NavMesh.asset";
                AssetDatabase.DeleteAsset(navPath);
                AssetDatabase.CreateAsset(surface.navMeshData, navPath);
            }

            // Helper to snap objects onto walkable Dust II ground
            Vector3 SnapToGround(float x, float z, float yOffset = 0f)
            {
                float topY = scaledBounds.max.y + 5f;
                if (Physics.Raycast(new Vector3(x, topY, z), Vector3.down, out RaycastHit hit, scaledBounds.size.y + 20f))
                {
                    if (NavMesh.SamplePosition(hit.point, out NavMeshHit navHit, 4f, NavMesh.AllAreas))
                    {
                        return navHit.position + Vector3.up * yOffset;
                    }
                    return hit.point + Vector3.up * yOffset;
                }
                if (NavMesh.SamplePosition(new Vector3(x, scaledBounds.center.y, z), out NavMeshHit navFallback, 15f, NavMesh.AllAreas))
                {
                    return navFallback.position + Vector3.up * yOffset;
                }
                return new Vector3(x, scaledBounds.min.y + 1f + yOffset, z);
            }

            // Reposition Player, Spawn Gates, Turrets, Pickups onto valid walkable positions
            GameObject player = GameObject.FindWithTag("Player");
            if (player != null)
            {
                Vector3 pPos = SnapToGround(0f, 0f, 0.1f);
                player.transform.position = pPos;
                Debug.Log($"[DustMapInstaller] Player placed at {pPos}");
            }

            string[] gateNames = { "Spawn Gate 1", "Spawn Gate 2", "Spawn Gate 3" };
            Vector2[] gateXZ = { new Vector2(0f, 22f), new Vector2(22f, -18f), new Vector2(-22f, -18f) };
            for (int i = 0; i < gateNames.Length; i++)
            {
                GameObject g = GameObject.Find(gateNames[i]);
                if (g != null)
                {
                    g.transform.position = SnapToGround(gateXZ[i].x, gateXZ[i].y, 0f);
                }
            }

            string[] turretNames = { "Turret 1", "Turret 2", "Turret 3", "Turret 4" };
            Vector2[] turretXZ = { new Vector2(-14f, 18f), new Vector2(14f, 18f), new Vector2(-10f, -20f), new Vector2(10f, -20f) };
            for (int i = 0; i < turretNames.Length; i++)
            {
                GameObject t = GameObject.Find(turretNames[i]);
                if (t != null)
                {
                    t.transform.position = SnapToGround(turretXZ[i].x, turretXZ[i].y, 0f);
                }
            }

            GameObject pickups = GameObject.Find("Pickups");
            if (pickups != null)
            {
                for (int i = 0; i < pickups.transform.childCount; i++)
                {
                    Transform child = pickups.transform.GetChild(i);
                    Vector3 p = child.position;
                    child.position = SnapToGround(
                        Mathf.Clamp(p.x, scaledBounds.min.x * 0.7f, scaledBounds.max.x * 0.7f),
                        Mathf.Clamp(p.z, scaledBounds.min.z * 0.7f, scaledBounds.max.z * 0.7f),
                        0.5f
                    );
                }
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene, MainScenePath);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();
            Debug.Log("[DustMapInstaller] SUCCESS: Dust II installed into Main.unity!");
        }
        catch (Exception e)
        {
            Debug.LogError("[DustMapInstaller] FAILED: " + e);
            if (Application.isBatchMode) EditorApplication.Exit(1);
        }
    }
}
#endif
