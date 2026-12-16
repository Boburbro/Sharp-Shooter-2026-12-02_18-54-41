using System;
using System.Collections;
using System.Collections.Generic;
using StarterAssets;
using UnityEngine;
using UnityEngine.UI;

// Arena HUD, built at runtime on the scene's overlay canvas: health bar, wave and enemy count,
// banners, hit marker, damage flash, markers for the last enemies and the upgrade picker.
public class ArenaHud : MonoBehaviour
{
    public static ArenaHud I { get; private set; }

    static readonly Color Gold = new Color(1f, 0.82f, 0.3f);
    static readonly Color Red = new Color(1f, 0.28f, 0.3f);

    Font font;
    RectTransform canvas;
    Text waveText, countText, bannerText, subText, hintText, ammoLabel, healthText, killsText;
    Image healthFill, damageFlash;
    GameObject hitMarker;
    float hitMarkerUntil, flashAlpha;
    readonly List<RectTransform> markers = new List<RectTransform>();
    PlayerHealth player;
    ActiveWeapon weapon;
    WaveManager waves;

    void Awake() { I = this; }

    void Start()
    {
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        canvas = (RectTransform)FindAnyObjectByType<Canvas>().transform;
        // fit both wide phones and ordinary screens
        var scaler = canvas.GetComponent<CanvasScaler>();
        if (scaler) scaler.matchWidthOrHeight = 0.5f;
        Ui.EnsureEventSystem();
        player = FindAnyObjectByType<PlayerHealth>();
        weapon = FindAnyObjectByType<ActiveWeapon>();
        waves = FindAnyObjectByType<WaveManager>();

        // The old HUD pieces this one replaces.
        foreach (string n in new[] { "Shield Container", "Enemies Left Text", "Help Text" })
        {
            Transform old = canvas.Find(n);
            if (old) old.gameObject.SetActive(false);
        }

        damageFlash = Panel("Damage Flash", canvas, new Color(1f, 0f, 0f, 0f));
        Stretch(damageFlash.rectTransform);
        damageFlash.transform.SetAsFirstSibling();

        // health, bottom left
        Image back = Panel("Health Back", canvas, new Color(0f, 0f, 0f, 0.45f));
        Place(back.rectTransform, new Vector2(0, 0), new Vector2(40, 40), new Vector2(420, 34));
        healthFill = Panel("Health Fill", back.transform, new Color(0.35f, 0.9f, 0.45f));
        healthFill.rectTransform.anchorMin = Vector2.zero;
        healthFill.rectTransform.anchorMax = new Vector2(1, 1);
        healthFill.rectTransform.pivot = new Vector2(0, 0.5f);
        healthFill.rectTransform.offsetMin = new Vector2(3, 3);
        healthFill.rectTransform.offsetMax = new Vector2(-3, -3);
        healthText = Label(canvas, "", 30, TextAnchor.LowerLeft, new Vector2(0, 0), new Vector2(42, 80), new Vector2(420, 40), Color.white);

        // ammo label above the existing ammo number, bottom right
        ammoLabel = Label(canvas, "", 28, TextAnchor.LowerRight, new Vector2(1, 0), new Vector2(-44, 125), new Vector2(500, 40), new Color(1, 1, 1, 0.75f));

        // wave and enemies, top centre
        waveText = Label(canvas, "", 44, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -24), new Vector2(900, 56), Gold);
        countText = Label(canvas, "", 30, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -80), new Vector2(900, 44), Color.white);
        killsText = Label(canvas, "", 28, TextAnchor.UpperLeft, new Vector2(0, 1), new Vector2(40, -30), new Vector2(400, 40), new Color(1, 1, 1, 0.8f));

        bannerText = Label(canvas, "", 120, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.68f), Vector2.zero, new Vector2(1600, 170), Color.clear);
        bannerText.fontStyle = FontStyle.Bold;
        subText = Label(canvas, "", 38, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.68f), new Vector2(0, -100), new Vector2(1600, 60), Color.clear);

        hintText = Label(canvas, "WASD move   Shift sprint   Space jump   LMB shoot   RMB zoom   1-3 / Q weapons   Esc pause", 26,
            TextAnchor.LowerCenter, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(1400, 40), new Color(1, 1, 1, 0.7f));

        hitMarker = new GameObject("Hit Marker", typeof(RectTransform));
        hitMarker.transform.SetParent(canvas, false);
        for (int i = 0; i < 4; i++)
        {
            Image line = Panel("Line", hitMarker.transform, Color.white);
            line.rectTransform.sizeDelta = new Vector2(4, 16);
            line.rectTransform.localRotation = Quaternion.Euler(0, 0, 45 + i * 90);
            line.rectTransform.anchoredPosition = Quaternion.Euler(0, 0, 45 + i * 90) * new Vector2(0, 14);
        }
        hitMarker.SetActive(false);

        gameObject.AddComponent<Minimap>().Build(canvas);
        gameObject.AddComponent<PauseMenu>().Build(canvas);
        if (GameSettings.Touch) UseTouchLayout(back.rectTransform);

        Sfx.Music(true);
        Weapon.EnemyHit += OnEnemyHit;
        PlayerHealth.Damaged += OnDamaged;
        StartCoroutine(FadeHint());
        if (Array.IndexOf(Environment.GetCommandLineArgs(), "-shot") >= 0) StartCoroutine(DevShots());
    }

    // On a phone the bottom corners belong to the thumbs, so health and ammo move out of the way.
    void UseTouchLayout(RectTransform healthBack)
    {
        Place(healthBack, new Vector2(0, 1), new Vector2(40, -118), new Vector2(380, 30));
        Place(healthText.rectTransform, new Vector2(0, 1), new Vector2(42, -74), new Vector2(380, 40));
        healthText.alignment = TextAnchor.UpperLeft;
        hintText.text = "";
        Place(ammoLabel.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 112), new Vector2(500, 40));
        ammoLabel.alignment = TextAnchor.LowerCenter;
        if (weapon && weapon.AmmoText)
        {
            Place(weapon.AmmoText.rectTransform, new Vector2(0.5f, 0), new Vector2(0, 26), new Vector2(400, 90));
            weapon.AmmoText.alignment = TextAnchor.MiddleCenter;
        }
        gameObject.AddComponent<TouchControls>().Build(canvas);
    }

    void OnDestroy()
    {
        Weapon.EnemyHit -= OnEnemyHit;
        PlayerHealth.Damaged -= OnDamaged;
    }

    void OnEnemyHit() { hitMarkerUntil = Time.unscaledTime + 0.12f; }
    void OnDamaged() { flashAlpha = 0.35f; }

    IEnumerator FadeHint()
    {
        yield return new WaitForSeconds(20f);
        for (float a = 0.7f; a > 0f; a -= Time.deltaTime * 0.5f) { hintText.color = new Color(1, 1, 1, a); yield return null; }
        hintText.text = "";
    }

    void Update()
    {
        if (player)
        {
            float f = (float)Mathf.Max(0, player.CurrentHealth) / player.MaxHealth;
            healthFill.rectTransform.anchorMax = new Vector2(Mathf.Lerp(healthFill.rectTransform.anchorMax.x, f, 12f * Time.unscaledDeltaTime), 1);
            healthFill.color = f > 0.5f ? new Color(0.35f, 0.9f, 0.45f) : f > 0.25f ? Gold : Red;
            healthText.text = $"HEALTH  {player.CurrentHealth} / {player.MaxHealth}";
        }
        if (weapon) ammoLabel.text = Pretty(weapon.WeaponName).ToUpper() + "   AMMO";

        if (waves && waves.Wave > 0)
        {
            GameSettings.BestWave = waves.Wave;
            waveText.text = waves.IsBossWave ? $"WAVE {waves.Wave} / {waves.TotalWaves}  -  BOSS" : $"WAVE {waves.Wave} / {waves.TotalWaves}";
            countText.text = waves.Remaining > 0 ? $"{waves.Remaining} robots left" : "";
        }
        killsText.text = $"KILLS  {PlayerStats.Kills}";

        hitMarker.SetActive(Time.unscaledTime < hitMarkerUntil);
        flashAlpha = Mathf.MoveTowards(flashAlpha, 0f, Time.unscaledDeltaTime * 0.9f);
        damageFlash.color = new Color(1f, 0f, 0f, flashAlpha);

        UpdateMarkers();
    }

    // Red diamonds over the last few enemies (clamped to the screen edge when off-screen).
    void UpdateMarkers()
    {
        Camera cam = Camera.main;
        List<GameObject> targets = waves && waves.Remaining <= 4 ? waves.Alive : null;
        int n = cam && targets != null ? targets.Count : 0;
        while (markers.Count < n)
        {
            Image m = Panel("Enemy Marker", canvas, Red);
            m.rectTransform.sizeDelta = new Vector2(22, 22);
            m.rectTransform.localRotation = Quaternion.Euler(0, 0, 45);
            m.rectTransform.anchorMin = m.rectTransform.anchorMax = Vector2.zero;
            markers.Add(m.rectTransform);
        }
        for (int i = 0; i < markers.Count; i++)
        {
            bool on = i < n && targets[i];
            markers[i].gameObject.SetActive(on);
            if (!on) continue;
            Vector3 sp = cam.WorldToScreenPoint(targets[i].transform.position + Vector3.up * 2.4f);
            if (sp.z < 0) { sp.x = Screen.width - sp.x; sp.y = 0; }
            Vector2 size = canvas.rect.size;
            Vector2 p = new Vector2(sp.x / Screen.width * size.x, sp.y / Screen.height * size.y);
            markers[i].anchoredPosition = new Vector2(Mathf.Clamp(p.x, 30, size.x - 30), Mathf.Clamp(p.y, 30, size.y - 30));
        }
    }

    // "-shot": saves a few screenshots next to the log, then quits (for checking the HUD).
    IEnumerator DevShots()
    {
        string dir = Application.persistentDataPath;
        Application.runInBackground = true;
        yield return new WaitForSecondsRealtime(2.5f);
        ScreenCapture.CaptureScreenshot(dir + "/shot1.png");
        yield return new WaitForSecondsRealtime(11f);
        ScreenCapture.CaptureScreenshot(dir + "/shot2.png");
        yield return new WaitForSecondsRealtime(1f);
        OnDamaged();
        OnEnemyHit();
        yield return null;
        ScreenCapture.CaptureScreenshot(dir + "/shot3.png");
        foreach (WeaponSO so in Resources.FindObjectsOfTypeAll<WeaponSO>())
            if (so.CanZoom) { weapon.SwitchWeapon(so); break; }
        var devInput = FindAnyObjectByType<StarterAssetsInputs>();
        devInput.ZoomInput(true);
        yield return new WaitForSecondsRealtime(1f);
        Debug.Log($"[DevShots] zoom={devInput.zoom} fov={Camera.main.fieldOfView} weapon={weapon.WeaponName} enabled={weapon.isActiveAndEnabled}");
        ScreenCapture.CaptureScreenshot(dir + "/shot5.png");
        yield return new WaitForSecondsRealtime(0.3f);
        devInput.ZoomInput(false);
        StartCoroutine(PickUpgrade(new List<Upgrade>(Upgrade.All().GetRange(0, 3))));
        yield return new WaitForSecondsRealtime(1f);
        ScreenCapture.CaptureScreenshot(dir + "/shot4.png");
        yield return new WaitForSecondsRealtime(1f);
        Debug.Log("[DevShots] saved to " + dir);
        Application.Quit();
    }

    // ------------------------------------------------------------------ banners

    public IEnumerator Banner(string title, string subtitle, float seconds, Color color)
    {
        bannerText.text = title;
        subText.text = subtitle;
        for (float t = 0f; t < seconds; t += Time.deltaTime)
        {
            float a = Mathf.Clamp01(Mathf.Min(t * 4f, (seconds - t) * 2f));
            bannerText.color = new Color(color.r, color.g, color.b, a);
            subText.color = new Color(1, 1, 1, a * 0.9f);
            bannerText.transform.localScale = Vector3.one * (1f + 0.15f * Mathf.Clamp01(1f - t * 3f));
            yield return null;
        }
        bannerText.color = subText.color = Color.clear;
    }

    // ------------------------------------------------------------------ upgrades

    public IEnumerator PickUpgrade(List<Upgrade> choices)
    {
        Upgrade picked = null;
        var inputs = FindAnyObjectByType<StarterAssetsInputs>();
        var controller = FindAnyObjectByType<FirstPersonController>();
        if (inputs) inputs.SetCursorState(false);
        if (controller) controller.enabled = false;
        if (weapon) weapon.enabled = false;
        Time.timeScale = 0f;
        Sfx.Play("cleared", 0.8f, 0f);

        Image dim = Panel("Upgrade Panel", canvas, new Color(0.03f, 0.04f, 0.08f, 0.78f));
        Stretch(dim.rectTransform);
        Label(dim.transform, "WAVE CLEARED", 90, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 330), new Vector2(1400, 120), Gold).fontStyle = FontStyle.Bold;
        Label(dim.transform, "Choose an upgrade", 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 0.5f), new Vector2(0, 240), new Vector2(1400, 60), Color.white);
        for (int i = 0; i < choices.Count; i++)
        {
            Upgrade u = choices[i];
            Image card = Panel("Card", dim.transform, new Color(0.14f, 0.17f, 0.26f, 0.96f));
            Place(card.rectTransform, new Vector2(0.5f, 0.5f), new Vector2((i - (choices.Count - 1) * 0.5f) * 430, -40), new Vector2(390, 380));
            Image stripe = Panel("Stripe", card.transform, u.Color);
            Place(stripe.rectTransform, new Vector2(0.5f, 1), new Vector2(0, -6), new Vector2(390, 12));
            stripe.rectTransform.pivot = new Vector2(0.5f, 1);
            Label(card.transform, u.Title, 40, TextAnchor.MiddleCenter, new Vector2(0.5f, 1), new Vector2(0, -90), new Vector2(360, 60), u.Color).fontStyle = FontStyle.Bold;
            Label(card.transform, u.Description, 30, TextAnchor.UpperCenter, new Vector2(0.5f, 1), new Vector2(0, -150), new Vector2(340, 200), Color.white);
            Label(card.transform, GameSettings.Touch ? "tap to pick" : "click to pick", 24, TextAnchor.MiddleCenter, new Vector2(0.5f, 0), new Vector2(0, 30), new Vector2(340, 40), new Color(1, 1, 1, 0.5f));
            card.raycastTarget = true;
            Button b = card.gameObject.AddComponent<Button>();
            b.targetGraphic = card;
            ColorBlock cb = b.colors;
            cb.highlightedColor = new Color(1.35f, 1.35f, 1.35f);
            cb.fadeDuration = 0.05f;
            b.colors = cb;
            b.onClick.AddListener(() => picked = u);
        }

        while (picked == null) yield return null;
        picked.Apply();
        Sfx.Play("upgrade", 0.8f, 0f);
        Destroy(dim.gameObject);
        Time.timeScale = 1f;
        if (controller) controller.enabled = true;
        if (weapon) weapon.enabled = true;
        if (inputs) { inputs.ShootInput(false); inputs.SetCursorState(true); }
        yield return Banner(picked.Title.ToUpper(), picked.Description, 1.6f, picked.Color);
    }

    // ------------------------------------------------------------------ UI helpers

    static string Pretty(string s)
    {
        var sb = new System.Text.StringBuilder();
        for (int i = 0; i < s.Length; i++)
        {
            if (i > 0 && char.IsUpper(s[i]) && !char.IsUpper(s[i - 1])) sb.Append(' ');
            sb.Append(s[i]);
        }
        return sb.ToString();
    }

    static Image Panel(string name, Transform parent, Color c)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = c;
        img.raycastTarget = false;
        return img;
    }

    Text Label(Transform parent, string content, int size, TextAnchor align, Vector2 anchor, Vector2 pos, Vector2 box, Color c)
    {
        var go = new GameObject("Label", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(parent, false);
        Place((RectTransform)go.transform, anchor, pos, box);
        Text t = go.GetComponent<Text>();
        t.font = font;
        t.fontSize = size;
        t.alignment = align;
        t.color = c;
        t.text = content;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.55f);
        go.GetComponent<Outline>().effectDistance = new Vector2(2, -2);
        return t;
    }

    static void Place(RectTransform rt, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = rt.anchorMax = rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }
}

public class Upgrade
{
    public string Title, Description;
    public Color Color;
    public Action Apply;

    public static List<Upgrade> All()
    {
        PlayerHealth hp = UnityEngine.Object.FindAnyObjectByType<PlayerHealth>();
        FirstPersonController fpc = UnityEngine.Object.FindAnyObjectByType<FirstPersonController>();
        ActiveWeapon aw = UnityEngine.Object.FindAnyObjectByType<ActiveWeapon>();
        Color orange = new Color(1f, 0.55f, 0.2f), green = new Color(0.4f, 0.95f, 0.5f), blue = new Color(0.4f, 0.8f, 1f), pink = new Color(1f, 0.4f, 0.7f);
        return new List<Upgrade>
        {
            new Upgrade { Title = "Heavy Rounds", Description = "+35% damage\nwith every weapon", Color = orange, Apply = () => PlayerStats.DamageMult += 0.35f },
            new Upgrade { Title = "Rapid Fire", Description = "Shoot 25% faster", Color = orange, Apply = () => PlayerStats.FireRateMult *= 0.75f },
            new Upgrade { Title = "Big Mags", Description = "+50% magazine size\nand full ammo", Color = blue, Apply = () => { PlayerStats.MagazineMult += 0.5f; if (aw) aw.AdjustAmmo(9999); } },
            new Upgrade { Title = "Armor Plating", Description = "+3 max health\nand full heal", Color = green, Apply = () => { if (hp) hp.AddMaxHealth(3); } },
            new Upgrade { Title = "Nanobots", Description = "Regenerate 1 health\nevery 4 seconds", Color = green, Apply = () => PlayerStats.RegenInterval = PlayerStats.RegenInterval > 0 ? PlayerStats.RegenInterval * 0.6f : 4f },
            new Upgrade { Title = "Vampire", Description = "Each kill has a 30% chance\nto heal 1 health", Color = pink, Apply = () => PlayerStats.LifestealChance += 0.3f },
            new Upgrade { Title = "Jet Boots", Description = "+18% move speed\nand higher jumps", Color = blue, Apply = () => { if (fpc) { fpc.MoveSpeed *= 1.18f; fpc.SprintSpeed *= 1.18f; fpc.JumpHeight *= 1.25f; } } },
        };
    }
}
