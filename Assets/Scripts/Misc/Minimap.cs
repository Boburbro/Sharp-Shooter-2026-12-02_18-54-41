using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering.Universal;
using UnityEngine.UI;

// Map in the top right corner, zoomed in around the player and turning with them (ahead is up).
// The arena is photographed once from above; robots, pickups and other players are drawn on top.
// Robots and players outside the visible area stick to the edge, showing which way they are.
public class Minimap : MonoBehaviour
{
    const float HalfWorld = 51f; // arena half size including the walls
    const float Size = 300f;     // on a 1920x1080 reference canvas
    const float ViewRadius = 28f; // metres from the centre of the map to its edge
    const float PixelsPerMetre = Size * 0.5f / ViewRadius;

    RectTransform map, arrow;
    Vector3 centre;
    float yaw;
    RenderTexture texture;
    RawImage picture;
    readonly List<Image> dots = new List<Image>();
    EnemyHealth[] enemies = new EnemyHealth[0];
    Pickup[] pickups = new Pickup[0];
    RemotePlayer[] others = new RemotePlayer[0];
    float nextScan;
    int used;
    Sprite circle;

    public void Build(RectTransform canvas)
    {
        circle = MakeSprite(32, (x, y) => (x - 0.5f) * (x - 0.5f) + (y - 0.5f) * (y - 0.5f) <= 0.25f);

        var frame = new GameObject("Minimap", typeof(RectTransform), typeof(Image));
        frame.transform.SetParent(canvas, false);
        frame.transform.SetSiblingIndex(1); // under banners and end screens
        var frameRect = (RectTransform)frame.transform;
        frameRect.anchorMin = frameRect.anchorMax = frameRect.pivot = Vector2.one;
        frameRect.anchoredPosition = new Vector2(-30, -30);
        frameRect.sizeDelta = new Vector2(Size + 8, Size + 8);
        Image border = frame.GetComponent<Image>();
        border.color = new Color(0f, 0f, 0f, 0.6f);
        border.raycastTarget = false;

        var view = new GameObject("View", typeof(RectTransform), typeof(Image), typeof(RectMask2D));
        view.transform.SetParent(frame.transform, false);
        map = (RectTransform)view.transform;
        map.sizeDelta = new Vector2(Size, Size);
        Image ground = view.GetComponent<Image>();
        ground.color = new Color(0.05f, 0.06f, 0.1f, 1f); // beyond the arena walls
        ground.raycastTarget = false;

        var photoGo = new GameObject("Photo", typeof(RectTransform), typeof(RawImage));
        photoGo.transform.SetParent(map, false);
        picture = photoGo.GetComponent<RawImage>();
        picture.rectTransform.sizeDelta = Vector2.one * (HalfWorld * 2f * PixelsPerMetre);
        picture.raycastTarget = false;
        picture.color = new Color(0.1f, 0.12f, 0.18f, 1f); // until the photo is ready
        texture = new RenderTexture(1024, 1024, 24);

        var a = new GameObject("Player Arrow", typeof(RectTransform), typeof(Image), typeof(Outline));
        a.transform.SetParent(map, false);
        arrow = (RectTransform)a.transform;
        arrow.sizeDelta = new Vector2(22, 26);
        Image img = a.GetComponent<Image>();
        // triangle pointing up, with a notch at the back
        img.sprite = MakeSprite(64, (x, y) => Mathf.Abs(x - 0.5f) <= (1f - y) * 0.5f && y >= 0.3f - Mathf.Abs(x - 0.5f) * 0.6f);
        img.raycastTarget = false;
        a.GetComponent<Outline>().effectColor = Color.black;

        StartCoroutine(Photograph());
    }

    // Renders the arena from straight above for a couple of frames, then removes the camera.
    IEnumerator Photograph()
    {
        var go = new GameObject("Minimap Camera");
        Camera cam = go.AddComponent<Camera>();
        go.transform.SetPositionAndRotation(new Vector3(0f, 40f, 0f), Quaternion.Euler(90f, 0f, 0f));
        cam.orthographic = true;
        cam.orthographicSize = HalfWorld;
        cam.nearClipPlane = 1f;
        cam.farClipPlane = 80f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = Color.black;
        cam.cullingMask = ~LayerMask.GetMask("Player", "Enemy", "Weapon", "UI");
        cam.targetTexture = texture;
        go.AddComponent<UniversalAdditionalCameraData>().renderShadows = false;
        for (int i = 0; i < 5; i++) yield return null;
        yield return new WaitForEndOfFrame();

        // Copy without alpha: the camera leaves the alpha channel empty, which makes the UI see-through.
        var photo = new Texture2D(texture.width, texture.height, TextureFormat.RGB24, false);
        RenderTexture previous = RenderTexture.active;
        RenderTexture.active = texture;
        photo.ReadPixels(new Rect(0, 0, texture.width, texture.height), 0, 0);
        photo.Apply();
        RenderTexture.active = previous;
        picture.texture = photo;
        picture.color = Color.white;
        Destroy(go);
    }

    void OnDestroy()
    {
        if (texture) texture.Release();
    }

    void LateUpdate()
    {
        if (!map) return;
        if (Time.unscaledTime >= nextScan)
        {
            nextScan = Time.unscaledTime + 0.25f;
            enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
            pickups = FindObjectsByType<Pickup>(FindObjectsSortMode.None);
            others = FindObjectsByType<RemotePlayer>(FindObjectsSortMode.None);
        }

        if (FindPlayer())
        {
            centre = player.position;
            yaw = player.eulerAngles.y;
        }
        // the photo turns and slides under the fixed arrow
        Quaternion turn = Quaternion.Euler(0f, 0f, yaw);
        picture.rectTransform.localRotation = turn;
        picture.rectTransform.anchoredPosition = -(Vector2)(turn * new Vector3(centre.x, centre.z) * PixelsPerMetre);

        used = 0;
        foreach (Pickup p in pickups)
        {
            if (!p) continue;
            if (p is HealthPickup) Dot(p.transform.position, new Color(0.35f, 1f, 0.45f), 15, false);
            else if (p is WeaponPickup) Dot(p.transform.position, new Color(1f, 0.85f, 0.2f), 18, false);
            else Dot(p.transform.position, new Color(0.9f, 0.92f, 1f), 10, false);
        }
        foreach (RemotePlayer r in others)
            if (r) Dot(r.transform.position, new Color(0.3f, 0.75f, 1f), 16, true);
        foreach (EnemyHealth e in enemies)
            if (e) Dot(e.transform.position, new Color(1f, 0.2f, 0.25f), e.name == "Boss" ? 28 : 15, true);
        for (int i = used; i < dots.Count; i++) dots[i].gameObject.SetActive(false);

        arrow.gameObject.SetActive(player);
        arrow.SetAsLastSibling();
    }

    Transform player;

    bool FindPlayer()
    {
        if (!player)
        {
            PlayerHealth h = FindAnyObjectByType<PlayerHealth>();
            if (h) player = h.transform;
        }
        return player;
    }

    void Dot(Vector3 world, Color color, float size, bool keepOnEdge)
    {
        Vector2 at = Quaternion.Euler(0f, 0f, yaw) * new Vector3(world.x - centre.x, world.z - centre.z) * PixelsPerMetre;
        float limit = Size * 0.5f - 8f;
        float reach = Mathf.Max(Mathf.Abs(at.x), Mathf.Abs(at.y));
        if (reach > limit)
        {
            if (!keepOnEdge) return;
            at *= limit / reach;
            size *= 0.75f;
        }
        if (used == dots.Count)
        {
            var go = new GameObject("Dot", typeof(RectTransform), typeof(Image));
            go.transform.SetParent(map, false);
            Image img = go.GetComponent<Image>();
            img.sprite = circle;
            img.raycastTarget = false;
            dots.Add(img);
        }
        Image d = dots[used++];
        d.gameObject.SetActive(true);
        d.color = color;
        d.rectTransform.sizeDelta = new Vector2(size, size);
        d.rectTransform.anchoredPosition = at;
    }

    static Sprite MakeSprite(int n, System.Func<float, float, bool> inside)
    {
        var t = new Texture2D(n, n, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
                t.SetPixel(x, y, inside((x + 0.5f) / n, (y + 0.5f) / n) ? Color.white : Color.clear);
        t.Apply();
        return Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
    }
}
