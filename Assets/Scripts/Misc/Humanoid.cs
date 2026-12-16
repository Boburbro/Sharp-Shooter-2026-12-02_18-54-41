using UnityEngine;

// Builds a blocky humanoid out of primitives and animates its limbs from how fast it moves.
// Also knows how to break any object into physics debris.
public class Humanoid : MonoBehaviour
{
    public Transform armL, armR, legL, legR;
    public bool holdGun;          // arms raised in front (used for player copies)
    public bool zombiePose;       // both arms outstretched forward like a zombie

    Vector3 lastPos;
    float speed, phase;

    static Transform Part(Transform parent, string name, PrimitiveType type, Vector3 pos, Vector3 scale, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        Collider c = go.GetComponent<Collider>();
        if (c) { if (Application.isPlaying) Destroy(c); else DestroyImmediate(c); }
        return go.transform;
    }

    static Transform Limb(Transform parent, string name, Vector3 pivot, Vector3 size, Material mat)
    {
        Transform p = new GameObject(name).transform;
        p.SetParent(parent, false);
        p.localPosition = pivot;
        Part(p, "Mesh", PrimitiveType.Cube, new Vector3(0, -size.y * 0.5f, 0), size, mat);
        return p;
    }

    public static Humanoid Build(Transform root, Material main, Material dark, Material glow, bool holdGun)
    {
        Part(root, "Torso", PrimitiveType.Cube, new Vector3(0, 1.15f, 0), new Vector3(0.65f, 0.75f, 0.36f), main);
        Part(root, "Belt", PrimitiveType.Cube, new Vector3(0, 0.82f, 0), new Vector3(0.68f, 0.12f, 0.38f), dark);
        Transform head = Part(root, "Head", PrimitiveType.Cube, new Vector3(0, 1.74f, 0), new Vector3(0.38f, 0.38f, 0.38f), dark);
        Part(head, "Visor", PrimitiveType.Cube, new Vector3(0, 0.05f, 0.52f), new Vector3(0.85f, 0.25f, 0.12f), glow);

        Humanoid h = root.gameObject.AddComponent<Humanoid>();
        h.armL = Limb(root, "Arm L", new Vector3(-0.42f, 1.48f, 0), new Vector3(0.18f, 0.62f, 0.18f), main);
        h.armR = Limb(root, "Arm R", new Vector3(0.42f, 1.48f, 0), new Vector3(0.18f, 0.62f, 0.18f), main);
        h.legL = Limb(root, "Leg L", new Vector3(-0.17f, 0.8f, 0), new Vector3(0.24f, 0.8f, 0.26f), dark);
        h.legR = Limb(root, "Leg R", new Vector3(0.17f, 0.8f, 0), new Vector3(0.24f, 0.8f, 0.26f), dark);
        h.holdGun = holdGun;
        if (holdGun)
            Part(h.armR, "Gun", PrimitiveType.Cube, new Vector3(0, -0.55f, 0.35f), new Vector3(0.14f, 0.16f, 0.8f), dark);
        return h;
    }

    void OnEnable() { lastPos = transform.position; }

    void Update()
    {
        float dt = Mathf.Max(Time.deltaTime, 0.0001f);
        Vector3 d = transform.position - lastPos;
        d.y = 0;
        lastPos = transform.position;
        speed = Mathf.Lerp(speed, Mathf.Min(d.magnitude / dt, 12f), 10f * dt);

        phase += speed * dt * 1.5f;
        float amp = Mathf.Clamp01(speed / 3f) * 45f;
        float s = Mathf.Sin(phase) * amp;
        if (legL) legL.localRotation = Quaternion.Euler(s, 0, 0);
        if (legR) legR.localRotation = Quaternion.Euler(-s, 0, 0);
        if (holdGun)
        {
            if (armR) armR.localRotation = Quaternion.Euler(-85f, 0, 0);
            if (armL) armL.localRotation = Quaternion.Euler(-70f, 0, 0);
        }
        else if (zombiePose)
        {
            float sway = Mathf.Sin(phase * 0.5f) * 6f;
            if (armL) armL.localRotation = Quaternion.Euler(-88f + sway, 0, 0);
            if (armR) armR.localRotation = Quaternion.Euler(-88f - sway, 0, 0);
        }
        else
        {
            if (armL) armL.localRotation = Quaternion.Euler(-s * 0.8f, 0, 0);
            if (armR) armR.localRotation = Quaternion.Euler(s * 0.8f, 0, 0);
        }
    }

    // Break every mesh under root into loose cubes that fly apart (call right before Destroy(root)).
    public static void Shatter(Transform root, Vector3 center, float force)
    {
        var rs = new System.Collections.Generic.List<Renderer>(root.GetComponentsInChildren<MeshRenderer>());
        foreach (SkinnedMeshRenderer skin in root.GetComponentsInChildren<SkinnedMeshRenderer>())
        {
            // a skinned model has no separate parts: throw out some dark chunks instead
            for (int i = 0; i < 10; i++)
            {
                GameObject chunk = GameObject.CreatePrimitive(PrimitiveType.Cube);
                chunk.transform.position = skin.bounds.center + Random.insideUnitSphere * 0.5f;
                chunk.transform.rotation = Random.rotation;
                chunk.transform.localScale = Vector3.one * Random.Range(0.12f, 0.3f);
                Renderer cr = chunk.GetComponent<Renderer>();
                cr.sharedMaterial = skin.sharedMaterial; // the primitive's default material renders magenta in URP builds
                cr.material.color = new Color(0.12f, 0.12f, 0.14f);
                Rigidbody body = chunk.AddComponent<Rigidbody>();
                body.mass = 0.2f;
                body.AddExplosionForce(force * 0.4f, center + Vector3.down * 0.3f, 4f, 0.6f, ForceMode.Impulse);
                Destroy(chunk, 3.5f);
            }
        }
        int count = 0;
        foreach (Renderer r in rs)
        {
            if (count++ > 14) break;
            if (!r.enabled) continue;
            GameObject p = GameObject.CreatePrimitive(PrimitiveType.Cube);
            p.transform.SetPositionAndRotation(r.transform.position, r.transform.rotation);
            p.transform.localScale = r.transform.lossyScale * 0.9f;
            p.GetComponent<Renderer>().sharedMaterial = r.sharedMaterial;
            Rigidbody rb = p.AddComponent<Rigidbody>();
            rb.mass = Mathf.Max(0.2f, p.transform.localScale.x * p.transform.localScale.y * p.transform.localScale.z * 2f);
            rb.AddExplosionForce(force, center + Vector3.down * 0.3f, 4f, 0.6f, ForceMode.Impulse);
            rb.AddTorque(Random.insideUnitSphere * force * 0.2f, ForceMode.Impulse);
            Destroy(p, 3.5f);
        }
    }
}
