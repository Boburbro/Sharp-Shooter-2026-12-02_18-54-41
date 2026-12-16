using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;

// Helpers for the Quaternius "Sci-Fi Essentials Kit" (CC0) models in Assets/Models/Quaternius.
public static class QuatModels
{
    const string Dir = "Assets/Models/Quaternius";

    public static bool Has(string name) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/{name}.fbx");

    static Texture2D Tex(string name, bool normal)
    {
        string path = $"{Dir}/Textures/{name}.png";
        var imp = AssetImporter.GetAtPath(path) as TextureImporter;
        if (!imp) return null;
        if (imp.maxTextureSize != 1024 || (normal && imp.textureType != TextureImporterType.NormalMap))
        {
            imp.maxTextureSize = 1024;
            if (normal) imp.textureType = TextureImporterType.NormalMap;
            imp.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Texture2D>(path);
    }

    static Material MaterialFor(string fbxMaterial)
    {
        string key = fbxMaterial.Replace("MI_", "").Replace(" (Instance)", "");
        string path = $"{Dir}/{key}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m) return m;
        Texture2D baseTex = Tex($"T_{key}_BaseColor", false) ?? Tex($"T_{key}", false);
        m = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        m.SetFloat("_Smoothness", 0.3f);
        if (baseTex) m.SetTexture("_BaseMap", baseTex);
        else { Debug.LogWarning("[QuatModels] no texture for " + fbxMaterial); m.SetColor("_BaseColor", new Color(0.35f, 0.37f, 0.4f)); }
        Texture2D n = Tex($"T_{key}_Normal", true);
        if (n) { m.SetTexture("_BumpMap", n); m.EnableKeyword("_NORMALMAP"); }
        Texture2D e = Tex($"T_{key}_Emissive", false);
        if (e)
        {
            m.SetTexture("_EmissionMap", e);
            m.SetColor("_EmissionColor", Color.white * 2f);
            m.EnableKeyword("_EMISSION");
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        AssetDatabase.CreateAsset(m, path);
        return m;
    }

    public static GameObject Spawn(string name, Transform parent, Vector3 localPos, float yRot = 0f, float scale = 1f)
    {
        var fbx = AssetDatabase.LoadAssetAtPath<GameObject>($"{Dir}/{name}.fbx");
        var go = (GameObject)PrefabUtility.InstantiatePrefab(fbx);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = Quaternion.Euler(0, yRot, 0) * go.transform.localRotation;
        go.transform.localScale *= scale;
        foreach (Renderer r in go.GetComponentsInChildren<Renderer>())
            r.sharedMaterials = r.sharedMaterials.Select(m => m ? MaterialFor(m.name) : m).ToArray();
        return go;
    }

    // Gives the model an Animator that loops the clip whose name ends with clipName.
    public static void Loop(GameObject model, string fbxName, string clipName)
    {
        string path = $"{Dir}/{fbxName}.fbx";
        var imp = (ModelImporter)AssetImporter.GetAtPath(path);
        var clips = imp.defaultClipAnimations;
        foreach (var c in clips) c.loopTime = c.name.EndsWith("Run") || c.name.EndsWith("Walk") || c.name.EndsWith("Idle");
        imp.clipAnimations = clips;
        imp.SaveAndReimport();

        AnimationClip clip = AssetDatabase.LoadAllAssetsAtPath(path).OfType<AnimationClip>()
            .FirstOrDefault(c => !c.name.StartsWith("__") && c.name.EndsWith(clipName));
        if (!clip) { Debug.LogWarning($"[QuatModels] clip {clipName} not found in {fbxName}"); return; }
        string ctrlPath = $"{Dir}/{fbxName}_{clipName}.controller";
        AssetDatabase.DeleteAsset(ctrlPath);
        var ctrl = AnimatorController.CreateAnimatorControllerAtPath(ctrlPath);
        ctrl.layers[0].stateMachine.AddState(clipName).motion = clip;
        Animator a = model.GetComponent<Animator>();
        if (!a) a = model.AddComponent<Animator>();
        a.runtimeAnimatorController = ctrl;
        a.applyRootMotion = false;
    }
}
