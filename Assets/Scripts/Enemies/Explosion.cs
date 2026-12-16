using UnityEngine;

public class Explosion : MonoBehaviour
{
    [SerializeField] float radius = 1.5f;
    [SerializeField] int damage = 3;

    void Start()
    {
        Sfx.Play("explosion", transform.position, 1f, 0.12f);
        // Physics push happens on every machine, damage is decided by the host (or in single player).
        foreach (Collider c in Physics.OverlapSphere(transform.position, radius * 3f))
        {
            Rigidbody rb = c.attachedRigidbody;
            if (rb && !rb.isKinematic) rb.AddExplosionForce(12f, transform.position, radius * 3f, 0.5f, ForceMode.Impulse);
        }
        if (!NetSession.IsClient) Explode();
    }

    void OnDrawGizmos()
    {
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(transform.position, radius);
    }

    void Explode()
    {
        Collider[] hitColliders = Physics.OverlapSphere(transform.position, radius);

        foreach (Collider hitCollider in hitColliders)
        {
            PlayerHealth playerhealth = hitCollider.GetComponent<PlayerHealth>();
            if (playerhealth)
            {
                playerhealth.TakeDamage(damage);
                continue;
            }

            RemotePlayer remote = hitCollider.GetComponent<RemotePlayer>();
            if (remote) remote.TakeDamage(damage);
        }
    }
}
