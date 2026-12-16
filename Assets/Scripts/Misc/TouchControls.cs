using System;
using StarterAssets;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Phone controls: a floating stick on the left (push it all the way to sprint), drag on the right
// to look around, and buttons to shoot, aim, jump, change weapon and pause.
public class TouchControls : MonoBehaviour
{
    StarterAssetsInputs inputs;
    ActiveWeapon weapon;
    GameObject root, zoomButton;
    Image zoomPlate;

    public void Build(RectTransform canvas)
    {
        inputs = FindAnyObjectByType<StarterAssetsInputs>();
        weapon = FindAnyObjectByType<ActiveWeapon>();
        if (!inputs) return;
        inputs.UseTouch();

        root = new GameObject("Touch Controls", typeof(RectTransform));
        root.transform.SetParent(canvas, false);
        Ui.Stretch(root.transform);
        // above the damage flash and scope, below banners and menus
        root.transform.SetSiblingIndex(2);

        // drag anywhere on the right part of the screen to look
        Image lookArea = Ui.Box(root.transform, "Look Area", Color.clear, true);
        var lr = Ui.Stretch(lookArea);
        lr.anchorMin = new Vector2(0.4f, 0f);
        lookArea.gameObject.AddComponent<TouchPad>().Dragged = d => inputs.AddTouchLook(d);

        // movement stick
        Image moveArea = Ui.Box(root.transform, "Move Area", Color.clear, true);
        var mr = Ui.Stretch(moveArea);
        mr.anchorMax = new Vector2(0.4f, 0.75f);
        Image ring = Ui.Box(root.transform, "Stick", new Color(1f, 1f, 1f, 0.16f));
        ring.sprite = Ui.Circle;
        var home = new Vector2(280, 270);
        Ui.Place(ring, Vector2.zero, new Vector2(0.5f, 0.5f), home, new Vector2(300, 300));
        Image knob = Ui.Box(ring.transform, "Knob", new Color(1f, 1f, 1f, 0.55f));
        knob.sprite = Ui.Circle;
        knob.rectTransform.sizeDelta = new Vector2(130, 130);
        var stick = moveArea.gameObject.AddComponent<TouchStick>();
        stick.Init(inputs, ring.rectTransform, knob.rectTransform, home);

        // FIRE also turns the view while held, so you can track a target
        var fire = Round(TouchIcons.Fire, new Vector2(1, 0), new Vector2(-250, 270), 230, Ui.Orange);
        var fp = fire.gameObject.AddComponent<TouchPad>();
        fp.Pressed = down => inputs.ShootInput(down);
        fp.Dragged = d => inputs.AddTouchLook(d);

        var jump = Round(TouchIcons.Jump, new Vector2(1, 0), new Vector2(-105, 505), 150, Ui.Cyan);
        jump.gameObject.AddComponent<TouchPad>().Pressed = down => inputs.touchJump = down;

        zoomPlate = Round(TouchIcons.Aim, new Vector2(1, 0), new Vector2(-500, 180), 150, Color.white);
        zoomButton = zoomPlate.gameObject;
        zoomButton.AddComponent<TouchPad>().Pressed = down => { if (down) inputs.ZoomInput(!inputs.zoom); };

        var swap = Round(TouchIcons.Swap, new Vector2(1, 0), new Vector2(-430, 420), 140, new Color(0.5f, 1f, 0.6f));
        swap.gameObject.AddComponent<TouchPad>().Pressed = down => { if (down && weapon && weapon.enabled) weapon.NextWeapon(); };

        var pause = Round(TouchIcons.Pause, new Vector2(1, 1), new Vector2(-410, -90), 100, Color.white);
        pause.gameObject.AddComponent<TouchPad>().Pressed = down => { if (down && PauseMenu.I) PauseMenu.I.Toggle(); };
    }

    // Round button: tinted disc, coloured rim and a white icon.
    Image Round(Sprite icon, Vector2 anchor, Vector2 pos, float size, Color color)
    {
        Image img = Ui.Box(root.transform, "Button", new Color(color.r, color.g, color.b, 0.35f), true);
        img.sprite = Ui.Circle;
        Ui.Place(img, anchor, new Vector2(0.5f, 0.5f), pos, new Vector2(size, size));
        Image rim = Ui.Box(img.transform, "Rim", new Color(color.r, color.g, color.b, 0.95f));
        rim.sprite = TouchIcons.Ring;
        Ui.Stretch(rim);
        Image mark = Ui.Box(img.transform, "Icon", new Color(1f, 1f, 1f, 0.95f));
        mark.sprite = icon;
        Ui.Place(mark, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(size, size) * 0.6f);
        return img;
    }

    void Update()
    {
        if (!root || !inputs) return;
        // hidden while a menu or the upgrade cards are up, and after the player is gone
        var c = inputs.GetComponent<FirstPersonController>();
        root.SetActive(c && c.enabled && Time.timeScale > 0f);
        if (zoomButton && weapon)
        {
            zoomButton.SetActive(weapon.CanZoom);
            zoomPlate.color = inputs.zoom ? new Color(1f, 0.8f, 0.2f, 0.7f) : new Color(1f, 1f, 1f, 0.35f);
        }
    }
}

// Reports presses and finger movement (in reference-resolution units).
public class TouchPad : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    public Action<bool> Pressed;
    public Action<Vector2> Dragged;

    int finger = int.MinValue;

    public void OnPointerDown(PointerEventData e)
    {
        if (finger != int.MinValue) return;
        finger = e.pointerId;
        Pressed?.Invoke(true);
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId == finger) Dragged?.Invoke(e.delta * (1080f / Screen.height));
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId != finger) return;
        finger = int.MinValue;
        Pressed?.Invoke(false);
    }

    void OnDisable()
    {
        if (finger == int.MinValue) return;
        finger = int.MinValue;
        Pressed?.Invoke(false);
    }
}

public class TouchStick : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IDragHandler
{
    const float Radius = 130f;

    StarterAssetsInputs inputs;
    RectTransform ring, knob;
    Vector2 home, origin;
    int finger = int.MinValue;

    public void Init(StarterAssetsInputs input, RectTransform ringRect, RectTransform knobRect, Vector2 rest)
    {
        inputs = input; ring = ringRect; knob = knobRect; home = rest;
    }

    Vector2 Local(PointerEventData e)
    {
        var parent = (RectTransform)ring.parent;
        RectTransformUtility.ScreenPointToLocalPointInRectangle(parent, e.position, null, out Vector2 p);
        return p - parent.rect.min;
    }

    public void OnPointerDown(PointerEventData e)
    {
        if (finger != int.MinValue) return;
        finger = e.pointerId;
        origin = Local(e);
        ring.anchoredPosition = origin;
    }

    public void OnDrag(PointerEventData e)
    {
        if (e.pointerId != finger) return;
        Vector2 v = Vector2.ClampMagnitude((Local(e) - origin) / Radius, 1f);
        knob.anchoredPosition = v * Radius;
        inputs.touchMove = v;
        inputs.touchSprint = v.magnitude > 0.95f && v.y > 0.5f;
    }

    public void OnPointerUp(PointerEventData e)
    {
        if (e.pointerId == finger) Release();
    }

    void OnDisable() { Release(); }

    void Release()
    {
        finger = int.MinValue;
        if (!ring) return;
        ring.anchoredPosition = home;
        knob.anchoredPosition = Vector2.zero;
        if (inputs) { inputs.touchMove = Vector2.zero; inputs.touchSprint = false; }
    }
}
