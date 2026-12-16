using UnityEngine;
using UnityEngine.AI;

// Slow, tough melee enemy that slams whoever it reaches.
[RequireComponent(typeof(NavMeshAgent))]
public class BruteBot : MonoBehaviour
{
    [SerializeField] Transform model;
    [SerializeField] float attackRange = 2.6f;
    [SerializeField] float attackCooldown = 1.3f;
    [SerializeField] int damage = 2;

    NavMeshAgent agent;
    float nextAttack;
    float slamUntil;
    Vector3 modelScale;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        if (model) modelScale = model.localScale;
    }

    void Update()
    {
        // Squash on a slam, then spring back.
        if (model)
        {
            float t = Mathf.Clamp01((slamUntil - Time.time) / 0.25f);
            model.localScale = Vector3.Scale(modelScale, new Vector3(1f + 0.2f * t, 1f - 0.25f * t, 1f + 0.2f * t));
        }
        if (NetSession.IsClient) return;

        Transform target = NetTargets.Nearest(transform.position);
        if (!target) return;
        if (agent.isOnNavMesh) agent.SetDestination(target.position);

        Vector3 flat = target.position - transform.position;
        flat.y = 0f;
        if (flat.magnitude > attackRange || Time.time < nextAttack) return;

        nextAttack = Time.time + attackCooldown;
        slamUntil = Time.time + 0.25f;
        Sfx.Play("slam", transform.position, 1f);
        if (flat.sqrMagnitude > 0.01f) transform.rotation = Quaternion.LookRotation(flat);

        PlayerHealth player = target.GetComponentInParent<PlayerHealth>();
        if (player) { player.TakeDamage(damage); return; }
        RemotePlayer remote = target.GetComponentInParent<RemotePlayer>();
        if (remote) remote.TakeDamage(damage);
    }
}
