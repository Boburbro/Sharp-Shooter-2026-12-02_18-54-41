using System;
using UnityEngine;

// Player preferences shared by the menu and the pause screen, and the touch-device switch.
public static class GameSettings
{
    // "-touch" on the command line shows the phone controls on a desktop, for testing.
    public static readonly bool Touch = Application.isMobilePlatform || Array.IndexOf(Environment.GetCommandLineArgs(), "-touch") >= 0;

    public static float Volume
    {
        get => PlayerPrefs.GetFloat("volume", 1f);
        set { PlayerPrefs.SetFloat("volume", value); AudioListener.volume = value; }
    }

    static float sensitivity = -1f;
    public static float Sensitivity
    {
        get { if (sensitivity < 0f) sensitivity = PlayerPrefs.GetFloat("sensitivity", 1f); return sensitivity; }
        set { sensitivity = value; PlayerPrefs.SetFloat("sensitivity", value); }
    }

    public static int BestWave
    {
        get => PlayerPrefs.GetInt("bestWave", 0);
        set { if (value > BestWave) { PlayerPrefs.SetInt("bestWave", value); PlayerPrefs.Save(); } }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Apply()
    {
        AudioListener.volume = Volume;
        if (Application.isMobilePlatform)
        {
            Application.targetFrameRate = 60; // Android defaults to 30
            Screen.sleepTimeout = SleepTimeout.NeverSleep;
        }
    }
}
