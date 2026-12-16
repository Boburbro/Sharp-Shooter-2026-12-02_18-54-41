using UnityEngine;

// Decorative motion: turns around the local Y axis, optionally bobs up and down and pulses a light.
public class Spinner : MonoBehaviour
{
    public float degreesPerSecond = 30f;
    public float bobHeight;
    public float bobSpeed = 1f;
    public Light pulseLight;
    public float pulseAmount = 0.3f;

    Vector3 rest;
    float phase, baseIntensity;

    void Awake()
    {
        rest = transform.localPosition;
        phase = (transform.position.x * 0.37f + transform.position.z * 0.21f) % 6.28f;
        if (pulseLight) baseIntensity = pulseLight.intensity;
    }

    void Update()
    {
        if (degreesPerSecond != 0f) transform.Rotate(0f, degreesPerSecond * Time.deltaTime, 0f, Space.Self);
        float s = Mathf.Sin(Time.time * bobSpeed + phase);
        if (bobHeight != 0f) transform.localPosition = rest + Vector3.up * s * bobHeight;
        if (pulseLight) pulseLight.intensity = baseIntensity * (1f + s * pulseAmount);
    }
}
