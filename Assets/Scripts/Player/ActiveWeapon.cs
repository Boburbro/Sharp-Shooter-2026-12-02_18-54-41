using StarterAssets;
using UnityEngine;
using System.Collections.Generic;
using UnityEngine.InputSystem;
using UnityEngine.UI;

public class ActiveWeapon : MonoBehaviour
{
    [SerializeField] WeaponSO startingWeapon;
    [SerializeField] Camera playerCamera;
    [SerializeField] GameObject zoomVignette;
    [SerializeField] Text ammoText;
    [SerializeField] float recoilKick = 0.08f;
    [SerializeField] float recoilRecovery = 12f;

    WeaponSO currentWeaponSO;
    StarterAssetsInputs starterAssetsInputs;
    FirstPersonController firstPersonController;
    Weapon currentWeapon;

    float timeSinceLastShot = 0f;
    float defaultFOV;
    float defaultRotationSpeed;
    int currentAmmo;
    Vector3 restPosition;
    readonly List<WeaponSO> owned = new List<WeaponSO>();
    readonly Dictionary<WeaponSO, int> ammoOf = new Dictionary<WeaponSO, int>();

    void Awake()
    {
        starterAssetsInputs = GetComponentInParent<StarterAssetsInputs>();
        firstPersonController = GetComponentInParent<FirstPersonController>();
        defaultFOV = playerCamera.fieldOfView;
        defaultRotationSpeed = firstPersonController.RotationSpeed;
        restPosition = transform.localPosition;
        SetUpScope();
    }

    void OnDisable()
    {
        if (!playerCamera) return;
        playerCamera.fieldOfView = defaultFOV;
        SetScoped(false);
        if (firstPersonController) firstPersonController.ChangeRotationSpeed(defaultRotationSpeed);
    }

    void Start()
    {
        SwitchWeapon(startingWeapon);
    }

    void Update()
    {
        HandleSwitchKeys();
        HandleShoot();
        HandleZoom();
        transform.localPosition = Vector3.Lerp(transform.localPosition, restPosition, recoilRecovery * Time.deltaTime);
    }

    public void AdjustAmmo(int amount)
    {
        currentAmmo += amount;

        if (currentAmmo > MagazineSize)
        {
            currentAmmo = MagazineSize;
        }

        ammoText.text = currentAmmo.ToString("D2");
    }

    public int MagazineSize => Mathf.RoundToInt(currentWeaponSO.MagazineSize * PlayerStats.MagazineMult);
    public string WeaponName => currentWeaponSO ? currentWeaponSO.name : "";
    public bool CanZoom => currentWeaponSO && currentWeaponSO.CanZoom;
    public Text AmmoText => ammoText;

    public void NextWeapon()
    {
        if (owned.Count < 2) return;
        starterAssetsInputs.ZoomInput(false);
        SwitchWeapon(owned[(owned.IndexOf(currentWeaponSO) + 1) % owned.Count]);
    }

    void HandleSwitchKeys()
    {
        Keyboard k = Keyboard.current;
        if (k == null) return;
        int idx = -1;
        if (k.digit1Key.wasPressedThisFrame) idx = 0;
        else if (k.digit2Key.wasPressedThisFrame) idx = 1;
        else if (k.digit3Key.wasPressedThisFrame) idx = 2;
        else if (k.qKey.wasPressedThisFrame && owned.Count > 1) idx = (owned.IndexOf(currentWeaponSO) + 1) % owned.Count;
        if (idx >= 0 && idx < owned.Count && owned[idx] != currentWeaponSO) SwitchWeapon(owned[idx]);
    }

    public void SwitchWeapon(WeaponSO weaponSO)
    {
        if (currentWeaponSO) ammoOf[currentWeaponSO] = currentAmmo;
        bool isNew = !owned.Contains(weaponSO);
        if (isNew) { owned.Add(weaponSO); ammoOf[weaponSO] = Mathf.RoundToInt(weaponSO.MagazineSize * PlayerStats.MagazineMult); }
        if (currentWeapon)
        {
            Destroy(currentWeapon.gameObject);
            Sfx.Play("switch", 0.6f);
        }

        // Leave zoom when changing weapon.
        playerCamera.fieldOfView = defaultFOV;
        SetScoped(false);
        firstPersonController.ChangeRotationSpeed(defaultRotationSpeed);

        Weapon newWeapon = Instantiate(weaponSO.weaponPrefab, transform).GetComponent<Weapon>();
        currentWeapon = newWeapon;
        this.currentWeaponSO = weaponSO;
        currentAmmo = 0;
        AdjustAmmo(ammoOf[weaponSO]);
    }

    void HandleShoot()
    {
        timeSinceLastShot += Time.deltaTime;

        if (!starterAssetsInputs.shoot) return;

        if (timeSinceLastShot >= currentWeaponSO.FireRate * PlayerStats.FireRateMult && currentAmmo > 0)
        {
            currentWeapon.Shoot(currentWeaponSO);
            transform.localPosition = restPosition - new Vector3(0f, 0f, recoilKick);
            timeSinceLastShot = 0f;
            AdjustAmmo(-1);
        }
        else if (currentAmmo <= 0 && timeSinceLastShot >= currentWeaponSO.FireRate)
        {
            Sfx.Play("empty", 0.7f);
            timeSinceLastShot = 0f;
            starterAssetsInputs.ShootInput(false);
        }

        if (!currentWeaponSO.isAutomatic)
        {
            starterAssetsInputs.ShootInput(false);
        }
    }

    void HandleZoom()
    {
        bool zooming = currentWeaponSO.CanZoom && starterAssetsInputs.zoom;
        float target = zooming ? currentWeaponSO.ZoomAmount : defaultFOV;
        playerCamera.fieldOfView = Mathf.Lerp(playerCamera.fieldOfView, target, 1f - Mathf.Exp(-18f * Time.deltaTime));
        // the scope appears once the zoom is most of the way in
        SetScoped(zooming && playerCamera.fieldOfView < Mathf.Lerp(defaultFOV, currentWeaponSO.ZoomAmount, 0.75f));
        firstPersonController.ChangeRotationSpeed(zooming ? currentWeaponSO.ZoomRotationSpeed : defaultRotationSpeed);
    }

    GameObject crosshair;

    // While scoped the gun model and the dot crosshair are hidden, only the optic is drawn.
    void SetScoped(bool scoped)
    {
        if (zoomVignette) zoomVignette.SetActive(scoped); // can already be gone when the scene unloads
        if (crosshair) crosshair.SetActive(!scoped);
        if (currentWeapon)
            foreach (Renderer r in currentWeapon.GetComponentsInChildren<Renderer>()) r.enabled = !scoped;
    }

    // Turns the scene's full-screen dimmer into a round scope: black outside, thin reticle inside.
    void SetUpScope()
    {
        Transform dot = zoomVignette.transform.parent.Find("Crosshair");
        if (dot) crosshair = dot.gameObject;

        const int height = 720;
        int width = Mathf.RoundToInt(height * (float)Screen.width / Screen.height);
        float radius = height * 0.46f;
        var pixels = new Color32[width * height];
        Color32 black = new Color32(0, 0, 0, 255), line = new Color32(10, 12, 16, 235), red = new Color32(255, 50, 50, 255), clear = new Color32(0, 0, 0, 0);
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
            {
                float dx = x - width * 0.5f + 0.5f, dy = y - height * 0.5f + 0.5f;
                float ax = Mathf.Abs(dx), ay = Mathf.Abs(dy);
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color32 c = clear;
                if (d > radius) c = black;
                else if (d > radius - 24f) c = new Color32(0, 0, 0, (byte)(255 * (d - radius + 24f) / 24f)); // soft rim
                // thick outer bars, thin inner cross with a gap, range ticks, red centre dot
                if (d <= radius)
                {
                    bool thick = (ay < 3f && ax > radius * 0.55f) || (ax < 3f && dy < -radius * 0.55f);
                    bool thin = (ay < 1f && ax > 10f) || (ax < 1f && ay > 10f);
                    bool tick = (ax < 7f && dy < 0 && ay > 30f && ay % 36f < 2f) || (ay < 7f && ax > 30f && ax % 36f < 2f && ax < radius * 0.55f);
                    if (thick || thin || tick) c = line;
                    if (d < 3f) c = red;
                }
                pixels[y * width + x] = c;
            }
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        texture.SetPixels32(pixels);
        texture.Apply();

        Image image = zoomVignette.GetComponent<Image>();
        image.sprite = Sprite.Create(texture, new Rect(0, 0, width, height), new Vector2(0.5f, 0.5f));
        image.color = Color.white;
    }
}
