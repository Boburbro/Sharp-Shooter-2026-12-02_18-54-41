using UnityEngine;

public class Projectile : MonoBehaviour
{
    [SerializeField] float speed = 30f;
    [SerializeField] GameObject projectileHitVFX;

    [HideInInspector] public int NetId;
    public float Speed => speed;

    Rigidbody rb;

    int damage;

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        rb.linearVelocity = transform.forward * speed;
        Destroy(this.gameObject, 10f);
    }

    public void Init(int damage)
    {
        this.damage = damage;
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.isTrigger) return;
        if (other.GetComponentInParent<EnemyHealth>()) return;

        PlayerHealth playerHealth = other.GetComponent<PlayerHealth>();
        playerHealth?.TakeDamage(damage);

        RemotePlayer remote = other.GetComponent<RemotePlayer>();
        if (remote) remote.TakeDamage(damage);

        Instantiate(projectileHitVFX, transform.position, Quaternion.identity);
        Sfx.Play("pop", transform.position, 0.6f);
        Destroy(this.gameObject);
    }

    void OnDestroy()
    {
        if (NetGame.Instance != null) NetGame.Instance.ProjectileGone(NetId, transform.position);
    }
}
