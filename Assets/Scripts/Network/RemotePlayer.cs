using UnityEngine;

// A copy of another player on this machine (simple capsule soldier). Moves toward the last received state.
public class RemotePlayer : MonoBehaviour
{
    public int Id;

    static readonly Color[] Colors =
    {
        new Color(0.9f, 0.25f, 0.25f), new Color(0.25f, 0.6f, 0.95f), new Color(0.3f, 0.85f, 0.35f), new Color(0.95f, 0.8f, 0.2f)
    };

    Vector3 targetPos;
    float targetYaw;
    float targetPitch;
    Transform head;
    bool alive = true;

    public static RemotePlayer Create(int id, Vector3 pos)
    {
        GameObject root = new GameObject("Remote Player " + (id + 1));
        root.tag = "Player";
        root.layer = LayerMask.NameToLayer("Player");
        root.transform.position = pos;

        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.height = 2f;
        col.radius = 0.4f;
        col.center = new Vector3(0, 1f, 0);
        Rigidbody rb = root.AddComponent<Rigidbody>();
        rb.isKinematic = true;
        rb.useGravity = false;

        Material mat = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        mat.SetColor("_BaseColor", Colors[id % Colors.Length]);

        Material dark = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        dark.SetColor("_BaseColor", new Color(0.1f, 0.1f, 0.12f));
        Material glow = new Material(Shader.Find("Universal Render Pipeline/Lit"));
        glow.SetColor("_BaseColor", Color.white);
        glow.EnableKeyword("_EMISSION");
        glow.SetColor("_EmissionColor", Colors[id % Colors.Length] * 2f);
        Humanoid.Build(root.transform, mat, dark, glow, true);

        RemotePlayer rp = root.AddComponent<RemotePlayer>();
        rp.Id = id;
        rp.head = root.transform.Find("Head");
        rp.targetPos = pos;
        return rp;
    }

    void OnEnable() { NetTargets.Add(transform); }
    void OnDisable() { NetTargets.Remove(transform); }

    public void SetState(Vector3 pos, float yaw, float pitch)
    {
        targetPos = pos;
        targetYaw = yaw;
        targetPitch = pitch;
    }

    void Update()
    {
        transform.position = Vector3.Lerp(transform.position, targetPos, 15f * Time.deltaTime);
        transform.rotation = Quaternion.Lerp(transform.rotation, Quaternion.Euler(0, targetYaw, 0), 15f * Time.deltaTime);
        if (head) head.localRotation = Quaternion.Euler(targetPitch, 0, 0);
    }

    // Called on the host only (explosions and projectiles run there).
    public void TakeDamage(int amount)
    {
        if (!alive) return;
        if (NetGame.Instance != null) NetGame.Instance.SendDamageTo(Id, amount);
    }

    public void SetAlive(bool value)
    {
        alive = value;
        gameObject.SetActive(value);
    }
}
