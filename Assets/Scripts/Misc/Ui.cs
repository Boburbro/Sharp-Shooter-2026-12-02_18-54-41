using System;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Small helpers for the interfaces that are built from code (menu, pause screen, touch controls).
public static class Ui
{
    public static readonly Color Cyan = new Color(0.3f, 0.86f, 1f);
    public static readonly Color Orange = new Color(1f, 0.52f, 0.16f);
    public static readonly Color Dark = new Color(0.07f, 0.09f, 0.16f, 0.82f);

    static Font font;
    public static Font Font => font ? font : font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");

    static Sprite circle;
    public static Sprite Circle
    {
        get
        {
            if (circle) return circle;
            const int n = 128;
            var t = new Texture2D(n, n, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < n; y++)
                for (int x = 0; x < n; x++)
                {
                    float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(n / 2f, n / 2f));
                    t.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(n / 2f - d)));
                }
            t.Apply();
            return circle = Sprite.Create(t, new Rect(0, 0, n, n), new Vector2(0.5f, 0.5f));
        }
    }

    public static Image Box(Transform parent, string name, Color color, bool raycast = false)
    {
        var go = new GameObject(name, typeof(RectTransform), typeof(Image));
        go.transform.SetParent(parent, false);
        Image img = go.GetComponent<Image>();
        img.color = color;
        img.raycastTarget = raycast;
        return img;
    }

    public static RectTransform Place(Component c, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        var rt = (RectTransform)c.transform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    public static RectTransform Stretch(Component c)
    {
        var rt = (RectTransform)c.transform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
        return rt;
    }

    public static Text Label(Transform parent, string content, int size, TextAnchor align, Color color)
    {
        var go = new GameObject("Text", typeof(RectTransform), typeof(Text), typeof(Outline));
        go.transform.SetParent(parent, false);
        Text t = go.GetComponent<Text>();
        t.font = Font;
        t.text = content;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        t.raycastTarget = false;
        go.GetComponent<Outline>().effectColor = new Color(0, 0, 0, 0.5f);
        go.GetComponent<Outline>().effectDistance = new Vector2(2, -2);
        return t;
    }

    // A game-style button: dark plate with a coloured bar that slides and grows when hovered.
    public static Button Button(Transform parent, string label, Vector2 pos, Vector2 size, Action onClick, Color accent, bool primary = false, int fontSize = 40)
    {
        Image plate = Box(parent, label + " Button", primary ? accent : Dark, true);
        Place(plate, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, size);
        Image bar = Box(plate.transform, "Bar", primary ? Color.white : accent);
        Place(bar, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(10, size.y));
        Text t = Label(plate.transform, label, fontSize, TextAnchor.MiddleLeft, Color.white);
        t.fontStyle = FontStyle.Bold;
        Stretch(t).offsetMin = new Vector2(40, 0);

        Button b = plate.gameObject.AddComponent<Button>();
        b.targetGraphic = plate;
        ColorBlock cb = b.colors;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f);
        cb.selectedColor = Color.white;
        cb.pressedColor = new Color(0.7f, 0.7f, 0.7f);
        b.colors = cb;
        b.onClick.AddListener(() => { Sfx.Play("click", 0.7f); onClick(); });
        plate.gameObject.AddComponent<HoverGrow>();
        return b;
    }

    // Labelled slider; returns it so the caller can read or set the value.
    public static Slider Slider(Transform parent, string label, Vector2 pos, float width, float min, float max, float value, Action<float> changed)
    {
        Text title = Label(parent, label, 32, TextAnchor.MiddleLeft, Color.white);
        Place(title, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos + new Vector2(0, 46), new Vector2(width, 44));

        Image hit = Box(parent, label + " Slider", Color.clear, true);
        Place(hit, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), pos, new Vector2(width, 56));
        Image back = Box(hit.transform, "Back", new Color(0f, 0f, 0f, 0.6f));
        Place(back, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(width, 14));
        Image fill = Box(back.transform, "Fill", Cyan);
        Stretch(fill);
        Image knob = Box(back.transform, "Knob", Color.white, true);
        knob.sprite = Circle;
        knob.rectTransform.sizeDelta = new Vector2(46, 32);

        var s = hit.gameObject.AddComponent<Slider>();
        s.fillRect = fill.rectTransform;
        s.handleRect = knob.rectTransform;
        s.targetGraphic = knob;
        s.minValue = min;
        s.maxValue = max;
        s.value = value;
        s.onValueChanged.AddListener(v => changed(v));
        return s;
    }

    public static void EnsureEventSystem()
    {
        if (UnityEngine.Object.FindAnyObjectByType<EventSystem>()) return;
        var es = new GameObject("EventSystem", typeof(EventSystem), typeof(UnityEngine.InputSystem.UI.InputSystemUIInputModule));
        es.GetComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>().AssignDefaultActions();
    }
}

public class HoverGrow : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler
{
    bool over;
    public void OnPointerEnter(PointerEventData e) { over = true; }
    public void OnPointerExit(PointerEventData e) { over = false; }
    void OnDisable() { over = false; transform.localScale = Vector3.one; }
    void Update()
    {
        transform.localScale = Vector3.Lerp(transform.localScale, Vector3.one * (over ? 1.05f : 1f), 14f * Time.unscaledDeltaTime);
        var bar = transform.Find("Bar") as RectTransform;
        if (bar) bar.sizeDelta = new Vector2(Mathf.Lerp(bar.sizeDelta.x, over ? 22f : 10f, 14f * Time.unscaledDeltaTime), bar.sizeDelta.y);
    }
}
