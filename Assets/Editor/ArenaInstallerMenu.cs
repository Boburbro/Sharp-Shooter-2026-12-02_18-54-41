#if UNITY_EDITOR
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// The main menu's backdrop: the same arena, a few robots on show and an orbiting camera.
public static partial class ArenaInstaller
{
    const string MenuScenePath = "Assets/Scenes/MainMenu.unity";

    // Runs after the match scene is saved, reusing the meshes and materials it was built with.
    static void BuildMenuScene()
    {
        var scene = EditorSceneManager.OpenScene(MenuScenePath, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
            if (root.name == "Menu Backdrop" || root.name == "Arena" || root.name == "Arena Props" || root.name == "Arena Scenery" || root.GetComponent<Light>())
                Object.DestroyImmediate(root);

        SetupLighting();
        GameObject arena = BuildArena();
        Decorate(arena.transform);
        BuildScenery();
        BuildProps();
        // nothing should fall or move in the backdrop
        foreach (Rigidbody rb in Object.FindObjectsByType<Rigidbody>(FindObjectsSortMode.None)) Object.DestroyImmediate(rb);

        Transform show = new GameObject("Menu Backdrop").transform;
        var line = new (string model, Vector3 pos, float yaw, float scale, string clip)[]
        {
            ("Enemy_Trilobite", new Vector3(0f, 1.22f, 0f), 180f, 4.2f, "Idle"),
            ("Enemy_QuadShell", new Vector3(-4.6f, 1.22f, -2.5f), 225f, 2.8f, "Idle"),
            ("Enemy_QuadShell", new Vector3(4.6f, 1.22f, 2.5f), 45f, 2.8f, "Idle"),
            ("Enemy_EyeDrone", new Vector3(-3.5f, 4.4f, 3.5f), 310f, 2f, "Idle"),
            ("Enemy_EyeDrone", new Vector3(3.8f, 3.8f, -3.5f), 140f, 2f, "Idle"),
        };
        foreach (var (model, pos, yaw, scale, clip) in line)
        {
            var holder = new GameObject(model).transform;
            holder.SetParent(show, false);
            holder.position = pos;
            GameObject g = QuatModels.Spawn(model, holder, Vector3.zero);
            QuatModels.Loop(g, model, clip);
            Fit(g, holder, scale); // `scale` is the largest side in metres
            if (pos.y < 2f) g.transform.position += Vector3.up * (pos.y - Bounds(g).min.y); // feet on the plaza
            holder.rotation = Quaternion.Euler(0f, yaw, 0f);
        }

        Camera cam = Object.FindAnyObjectByType<Camera>();
        if (!cam) cam = new GameObject("Main Camera", typeof(Camera), typeof(AudioListener)) { tag = "MainCamera" }.GetComponent<Camera>();
        if (!cam.GetComponent<AudioListener>()) cam.gameObject.AddComponent<AudioListener>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.fieldOfView = 55f;
        cam.farClipPlane = 700f;
        var data = cam.GetUniversalAdditionalCameraData();
        data.renderPostProcessing = true;
        if (cam.TryGetComponent(out MenuCamera old)) Object.DestroyImmediate(old);
        cam.gameObject.AddComponent<MenuCamera>();

        // the same post-processing volume as in the match
        if (!Object.FindAnyObjectByType<UnityEngine.Rendering.Volume>())
        {
            var volume = new GameObject("Post Processing").AddComponent<UnityEngine.Rendering.Volume>();
            volume.transform.SetParent(show, false);
            volume.isGlobal = true;
            volume.sharedProfile = AssetDatabase.LoadAssetAtPath<UnityEngine.Rendering.VolumeProfile>("Assets/Settings/GameVolume.asset");
        }

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene, MenuScenePath);
    }

    // The end screens' second button now returns to the menu.
    static void RenameQuitButtons()
    {
        foreach (Button b in Object.FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b.name != "Quit Button") continue;
            foreach (Text t in b.GetComponentsInChildren<Text>(true)) { t.text = "Main Menu"; EditorUtility.SetDirty(t); }
        }
    }
}
#endif
