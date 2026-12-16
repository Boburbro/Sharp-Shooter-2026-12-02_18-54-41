using StarterAssets;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Escape (the back button on Android) or the on-screen pause button: resume, settings, main menu.
public class PauseMenu : MonoBehaviour
{
    public static PauseMenu I { get; private set; }
    public bool Open => panel;

    RectTransform canvas;
    GameObject panel;
    StarterAssetsInputs inputs;
    FirstPersonController controller;
    ActiveWeapon weapon;

    void Awake() { I = this; }

    public void Build(RectTransform hud) { canvas = hud; }

    void Update()
    {
        Keyboard k = Keyboard.current;
        if (k != null && k.escapeKey.wasPressedThisFrame) Toggle();
    }

    // Leaving the app on a phone pauses the game.
    void OnApplicationPause(bool paused)
    {
        if (paused && Application.isMobilePlatform && !panel) Toggle();
    }

    public void Toggle()
    {
        if (panel) { Resume(); return; }
        if (!canvas) return;
        inputs = FindAnyObjectByType<StarterAssetsInputs>();
        controller = FindAnyObjectByType<FirstPersonController>();
        weapon = FindAnyObjectByType<ActiveWeapon>();
        // not over the upgrade picker or the game over screen
        if (!controller || !controller.enabled || Time.timeScale == 0f) return;

        controller.enabled = false;
        if (weapon) weapon.enabled = false;
        if (inputs) { inputs.ShootInput(false); inputs.ZoomInput(false); inputs.SetCursorState(false); }
        if (!NetSession.IsOnline) Time.timeScale = 0f; // a multiplayer match keeps running

        Image dim = Ui.Box(canvas, "Pause Panel", new Color(0.02f, 0.03f, 0.07f, 0.82f), true);
        Ui.Stretch(dim);
        panel = dim.gameObject;

        Text title = Ui.Label(dim.transform, "PAUSED", 100, TextAnchor.MiddleCenter, Ui.Cyan);
        title.fontStyle = FontStyle.Bold;
        Ui.Place(title, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, 360), new Vector2(900, 130));
        Ui.Slider(dim.transform, "Sound volume", new Vector2(0, 170), 520, 0f, 1f, GameSettings.Volume, v => GameSettings.Volume = v);
        Ui.Slider(dim.transform, "Look sensitivity", new Vector2(0, 40), 520, 0.3f, 2.5f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
        Ui.Button(dim.transform, "RESUME", new Vector2(0, -120), new Vector2(520, 100), Resume, Ui.Orange, true);
        Ui.Button(dim.transform, "MAIN MENU", new Vector2(0, -240), new Vector2(520, 100), ToMenu, Ui.Cyan);
    }

    void Resume()
    {
        if (!panel) return;
        Destroy(panel);
        panel = null;
        PlayerPrefs.Save();
        Time.timeScale = 1f;
        if (controller) controller.enabled = true;
        if (weapon) weapon.enabled = true;
        if (inputs && controller) inputs.SetCursorState(true);
    }

    void ToMenu()
    {
        Time.timeScale = 1f;
        PlayerPrefs.Save();
        if (NetSession.IsOnline) NetSession.I.Leave();
        MainMenu.SkipAutoPlay = true;
        SceneManager.LoadScene(NetSession.MenuScene);
    }
}
