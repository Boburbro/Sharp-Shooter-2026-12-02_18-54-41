using System;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

// Whole menu is built from code: Single Player / Multiplayer (Host, Join, Lobby).
public class MainMenu : MonoBehaviour
{
    // Set when the game returns here, so "-play" does not bounce straight back into a match.
    public static bool SkipAutoPlay;

    NetSession net;

    GameObject pMain, pMulti, pJoin, pLobby, pSettings, loading;
    CanvasGroup fade;
    Text joinStatus, multiStatus, lobbyText, lobbyIp, lobbyHint;
    Transform gameList;
    InputField ipField;
    Button startButton;
    string listSignature = "";
    float listTimer;

    void Start()
    {
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        net = NetSession.EnsureExists();
        // "-play" on the command line skips the menu straight into single player.
        if (!SkipAutoPlay && HasArg("-play")) { enabled = false; net.Leave(); SceneManager.LoadScene(NetSession.GameScene); return; }
        net.Leave();
        net.LobbyChanged += RefreshLobby;

        Sfx.Preload();
        Sfx.Music(true);
        BuildUI();
        if (HasArg("-menushot")) StartCoroutine(DevShots());
        Show(pMain);

        if (!string.IsNullOrEmpty(net.Status))
        {
            multiStatus.text = net.Status;
            net.Status = "";
            Show(pMulti);
        }
    }

    void OnDestroy()
    {
        if (net != null) net.LobbyChanged -= RefreshLobby;
    }

    void Update()
    {
        if (fade && fade.alpha < 1f) fade.alpha += Time.unscaledDeltaTime * 1.6f;
        if (net == null || !pJoin) return;

        // Escape / Android back goes one screen up
        var keys = UnityEngine.InputSystem.Keyboard.current;
        if (keys != null && keys.escapeKey.wasPressedThisFrame)
        {
            if (pSettings.activeSelf || pMulti.activeSelf) Show(pMain);
            else if (pJoin.activeSelf) { net.Leave(); Show(pMulti); }
            else if (pLobby.activeSelf) OnLeaveLobby();
        }

        if (pJoin.activeSelf)
        {
            listTimer -= Time.unscaledDeltaTime;
            if (listTimer <= 0f)
            {
                listTimer = 0.7f;
                RefreshGameList();
            }
            joinStatus.text = net.Status;
            if (net.mode == NetMode.Client && net.Connected) { Show(pLobby); RefreshLobby(); }
        }

        if (pLobby.activeSelf && net.mode == NetMode.Offline)
        {
            multiStatus.text = net.Status;
            Show(pMulti);
        }
    }

    // ------------------------------------------------------------ actions

    static bool HasArg(string name) => Array.IndexOf(Environment.GetCommandLineArgs(), name) >= 0;

    void OnSingle()
    {
        net.Leave();
        loading.SetActive(true);
        SceneManager.LoadSceneAsync(NetSession.GameScene);
    }

    void OnHost()
    {
        net.StartHost();
        if (net.mode != NetMode.Host) { multiStatus.text = net.Status; return; }
        Show(pLobby);
        RefreshLobby();
    }

    void OnOpenJoin()
    {
        net.Status = "";
        net.StartBrowsing();
        listSignature = "";
        listTimer = 0f;
        Show(pJoin);
    }

    void OnConnect(string ip)
    {
        ip = ip.Trim();
        if (ip.Length == 0) return;
        net.Join(ip);
    }

    void OnLeaveLobby()
    {
        net.Leave();
        multiStatus.text = "";
        Show(pMulti);
    }

    void OnStartGame()
    {
        net.StartGame();
    }

    void RefreshGameList()
    {
        List<FoundGame> games = net.GetFoundGames();
        StringBuilder sig = new StringBuilder();
        foreach (FoundGame g in games) sig.Append(g.Ip).Append(g.Info).Append(';');
        if (sig.ToString() == listSignature) return;
        listSignature = sig.ToString();

        foreach (Transform child in gameList) Destroy(child.gameObject);
        int i = 0;
        foreach (FoundGame g in games)
        {
            string ip = g.Ip;
            Ui.Button(gameList, "Game at " + ip + "  (" + g.Info + ")", new Vector2(0, -i * 70f), new Vector2(720, 60), () => OnConnect(ip), Ui.Cyan, false, 28);
            i++;
        }
        if (games.Count == 0)
            Line(gameList, "Searching for games on this network...", 26, 0, new Color(1, 1, 1, 0.6f));
    }

    void RefreshLobby()
    {
        if (lobbyText == null) return;

        StringBuilder sb = new StringBuilder();
        sb.AppendLine("Players " + net.PlayerIds.Count + "/" + NetSession.MaxPlayers);
        foreach (int id in net.PlayerIds)
        {
            sb.Append("  Player ").Append(id + 1);
            if (id == 0) sb.Append(" (host)");
            if (id == net.MyId) sb.Append(" (you)");
            sb.AppendLine();
        }
        lobbyText.text = sb.ToString();

        bool host = net.mode == NetMode.Host;
        lobbyIp.text = host ? "Your IP: " + net.LocalIP + "   (friends on the same Wi-Fi can type it)" : "Connected to host";
        startButton.gameObject.SetActive(host);
        lobbyHint.text = host ? "Press Start when everyone has joined." : "Waiting for the host to start...";
    }

    // ------------------------------------------------------------ UI building

    void Show(GameObject panel)
    {
        foreach (GameObject p in new[] { pMain, pMulti, pJoin, pLobby, pSettings }) p.SetActive(p == panel);
        if (panel != pJoin) net.StopBrowsing();
    }

    void BuildUI()
    {
        GameObject canvasGO = new GameObject("Menu Canvas", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster), typeof(CanvasGroup));
        Canvas canvas = canvasGO.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGO.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        fade = canvasGO.GetComponent<CanvasGroup>();
        fade.alpha = 0f;
        Ui.EnsureEventSystem();
        Transform cv = canvasGO.transform;

        // darken the left side so the buttons read well over the arena
        Image shade = Ui.Box(cv, "Shade", Color.white);
        Ui.Stretch(shade);
        shade.sprite = Gradient();

        // the column of screens, anchored to the left edge
        var column = new GameObject("Column", typeof(RectTransform)).transform;
        column.SetParent(cv, false);
        Ui.Place(column, new Vector2(0, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(480, 0), new Vector2(760, 1080));

        Text sharp = Title(column, "SHARP", 150, 385, Color.white);
        Text shooter = Title(column, "SHOOTER", 150, 250, Ui.Cyan);
        Image rule = Ui.Box(column, "Rule", Ui.Orange);
        Ui.Place(rule, new Vector2(0.5f, 0.5f), new Vector2(0, 0.5f), new Vector2(-376, 165), new Vector2(160, 8));
        Line(column, "ROBOT ARENA  -  SURVIVE 10 WAVES", 30, 125, new Color(1f, 1f, 1f, 0.8f));

        pMain = Screen_(column, "Main");
        Ui.Button(pMain.transform, "PLAY", new Vector2(-96, 10), new Vector2(560, 118), OnSingle, Ui.Orange, true, 58);
        Ui.Button(pMain.transform, "MULTIPLAYER", new Vector2(-96, -120), new Vector2(560, 92), () => { multiStatus.text = ""; Show(pMulti); }, Ui.Cyan);
        Ui.Button(pMain.transform, "SETTINGS", new Vector2(-96, -225), new Vector2(560, 92), () => Show(pSettings), Ui.Cyan);
        Ui.Button(pMain.transform, "QUIT", new Vector2(-96, -330), new Vector2(560, 92), () => Application.Quit(), new Color(1f, 0.35f, 0.45f));
        int best = GameSettings.BestWave;
        Line(pMain.transform, best > 0 ? "BEST RUN:  WAVE " + best + " / 10" : "No runs yet - how far can you get?", 28, -440, new Color(1f, 0.82f, 0.3f));

        pSettings = Screen_(column, "Settings");
        Line(pSettings.transform, "SETTINGS", 46, 50, Ui.Cyan);
        Ui.Slider(pSettings.transform, "Sound volume", new Vector2(-116, -90), 520, 0f, 1f, GameSettings.Volume, v => GameSettings.Volume = v);
        Ui.Slider(pSettings.transform, "Look sensitivity", new Vector2(-116, -220), 520, 0.3f, 2.5f, GameSettings.Sensitivity, v => GameSettings.Sensitivity = v);
        Ui.Button(pSettings.transform, "BACK", new Vector2(-96, -360), new Vector2(560, 92), () => { PlayerPrefs.Save(); Show(pMain); }, Ui.Cyan);

        pMulti = Screen_(column, "Multiplayer");
        Line(pMulti.transform, "Same Wi-Fi / network, up to 3 players", 30, 50, Color.white);
        Ui.Button(pMulti.transform, "HOST GAME", new Vector2(-96, -60), new Vector2(560, 100), OnHost, Ui.Orange, true);
        Ui.Button(pMulti.transform, "JOIN GAME", new Vector2(-96, -180), new Vector2(560, 92), OnOpenJoin, Ui.Cyan);
        Ui.Button(pMulti.transform, "BACK", new Vector2(-96, -290), new Vector2(560, 92), () => Show(pMain), Ui.Cyan);
        multiStatus = Line(pMulti.transform, "", 28, -390, new Color(1f, 0.6f, 0.4f));

        pJoin = Screen_(column, "Join");
        Line(pJoin.transform, "Games found on this network", 34, 60, Color.white);
        GameObject listGO = new GameObject("Game List", typeof(RectTransform));
        listGO.transform.SetParent(pJoin.transform, false);
        gameList = listGO.transform;
        Ui.Place(gameList, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(-16, 0), new Vector2(760, 200));
        Line(pJoin.transform, "...or type the host's IP address:", 28, -180, new Color(1, 1, 1, 0.8f));
        ipField = MakeInput(pJoin.transform, "127.0.0.1", new Vector2(-166, -250), new Vector2(420, 70));
        Ui.Button(pJoin.transform, "CONNECT", new Vector2(204, -250), new Vector2(300, 70), () => OnConnect(ipField.text), Ui.Orange, true, 34);
        joinStatus = Line(pJoin.transform, "", 28, -325, new Color(1f, 0.85f, 0.4f));
        Ui.Button(pJoin.transform, "BACK", new Vector2(-196, -410), new Vector2(360, 80), () => { net.Leave(); Show(pMulti); }, Ui.Cyan);

        pLobby = Screen_(column, "Lobby");
        Line(pLobby.transform, "LOBBY", 50, 60, Ui.Cyan);
        lobbyText = Line(pLobby.transform, "", 40, -50, Color.white);
        lobbyText.alignment = TextAnchor.UpperLeft;
        lobbyIp = Line(pLobby.transform, "", 26, -240, new Color(0.6f, 0.9f, 1f));
        lobbyHint = Line(pLobby.transform, "", 28, -285, new Color(1, 1, 1, 0.7f));
        startButton = Ui.Button(pLobby.transform, "START GAME", new Vector2(-96, -370), new Vector2(560, 100), OnStartGame, Ui.Orange, true);
        Ui.Button(pLobby.transform, "LEAVE", new Vector2(-196, -480), new Vector2(360, 80), OnLeaveLobby, Ui.Cyan);

        Image cover = Ui.Box(cv, "Loading", new Color(0.04f, 0.05f, 0.1f, 1f), true);
        Ui.Stretch(cover);
        Text wait = Ui.Label(cover.transform, "LOADING...", 70, TextAnchor.MiddleCenter, Ui.Cyan);
        Ui.Stretch(wait);
        loading = cover.gameObject;
        loading.SetActive(false);
    }

    static GameObject Screen_(Transform parent, string name)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        Ui.Stretch(go.transform);
        return go;
    }

    // One line of text, left-aligned in the column at height y.
    static Text Line(Transform parent, string content, int size, float y, Color color)
    {
        Text t = Ui.Label(parent, content, size, TextAnchor.MiddleLeft, color);
        Ui.Place(t, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), new Vector2(0, y), new Vector2(752, size + 16));
        return t;
    }

    static Text Title(Transform parent, string content, int size, float y, Color color)
    {
        Text t = Line(parent, content, size, y, color);
        t.fontStyle = FontStyle.BoldAndItalic;
        t.GetComponent<Outline>().effectDistance = new Vector2(5, -5);
        return t;
    }

    static Sprite Gradient()
    {
        const int n = 256;
        var t = new Texture2D(n, 1, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int x = 0; x < n; x++)
        {
            float k = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.25f, 0.7f, x / (n - 1f)));
            t.SetPixel(x, 0, new Color(0.03f, 0.04f, 0.09f, Mathf.Lerp(0.9f, 0f, k)));
        }
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, 1), new Vector2(0.5f, 0.5f));
    }

    InputField MakeInput(Transform parent, string defaultText, Vector2 pos, Vector2 dim)
    {
        Image box = Ui.Box(parent, "IP Input", new Color(1, 1, 1, 0.95f), true);
        Ui.Place(box, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, dim);
        Text Inner(string content, Color c)
        {
            Text t = Ui.Label(box.transform, content, 34, TextAnchor.MiddleLeft, c);
            t.GetComponent<Outline>().enabled = false;
            var rt = Ui.Stretch(t);
            rt.offsetMin = new Vector2(14, 4); rt.offsetMax = new Vector2(-14, -4);
            return t;
        }
        Text text = Inner("", Color.black);
        text.supportRichText = false;
        Text ph = Inner("192.168.x.x", new Color(0, 0, 0, 0.4f));

        InputField input = box.gameObject.AddComponent<InputField>();
        input.textComponent = text;
        input.placeholder = ph;
        input.text = defaultText;
        return input;
    }

    // "-menushot": saves a picture of the menu, then quits.
    System.Collections.IEnumerator DevShots()
    {
        Application.runInBackground = true;
        yield return new WaitForSecondsRealtime(3f);
        ScreenCapture.CaptureScreenshot(Application.persistentDataPath + "/menu.png");
        yield return new WaitForSecondsRealtime(1f);
        Application.Quit();
    }
}
