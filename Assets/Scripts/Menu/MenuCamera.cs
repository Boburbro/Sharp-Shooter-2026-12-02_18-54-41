using UnityEngine;

// Slow orbit around the arena behind the main menu.
public class MenuCamera : MonoBehaviour
{
    public Vector3 target = new Vector3(0f, 3f, 0f);
    public float radius = 18f;
    public float height = 8f;
    public float speed = 4f;      // degrees per second
    public float startAngle = 200f;
    public float yawOffset = -14f; // keeps the middle of the arena to the right of the buttons

    void LateUpdate()
    {
        float a = startAngle + Time.unscaledTime * speed;
        Vector3 pos = target + Quaternion.Euler(0f, a, 0f) * Vector3.forward * radius;
        pos.y = height + Mathf.Sin(Time.unscaledTime * 0.25f) * 1.5f;
        transform.position = pos;
        transform.rotation = Quaternion.LookRotation(target - pos) * Quaternion.Euler(0f, yawOffset, 0f);
    }
}
