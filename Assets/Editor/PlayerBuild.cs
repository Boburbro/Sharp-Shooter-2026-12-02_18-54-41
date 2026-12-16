#if UNITY_EDITOR
using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Build.Reporting;
using UnityEngine;

public static class PlayerBuild
{
    static readonly string[] Scenes = { "Assets/Scenes/MainMenu.unity", "Assets/Scenes/Main.unity" };

    // APK for phones. This editor has no x86 Android libraries, so PC emulators need ARM translation (Android 11+).
    [MenuItem("Sharp Shooter/Build Android APK")]
    public static void BuildAndroid()
    {
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.sharpshooter.arena");
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetIl2CppCodeGeneration(NamedBuildTarget.Android, Il2CppCodeGeneration.OptimizeSize);
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        EditorUserBuildSettings.buildAppBundle = false;
        Run(BuildTarget.Android, "Builds/Android/SharpShooter.apk");
    }

    static void Run(BuildTarget target, string path)
    {
        BuildReport r = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = Scenes, locationPathName = path, target = target, options = BuildOptions.None });
        Debug.Log("[PlayerBuild] " + r.summary.result + " " + r.summary.totalSize / 1048576 + "MB");
        if (Application.isBatchMode) EditorApplication.Exit(r.summary.result == BuildResult.Succeeded ? 0 : 1);
    }

    [MenuItem("Sharp Shooter/Build Linux Player")]
    public static void BuildLinux()
    {
        Run(BuildTarget.StandaloneLinux64, "Builds/Linux/SharpShooter.x86_64");
    }
}
#endif
