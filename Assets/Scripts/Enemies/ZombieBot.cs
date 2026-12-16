using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
[RequireComponent(typeof(EnemyHealth))]
public class ZombieBot : MonoBehaviour
{
    [SerializeField] float attackRange = 2.1f;
    [SerializeField] float attackCooldown = 1.0f;
    [SerializeField] int damage = 1;

    NavMeshAgent agent;
    Animator animator;
    float nextAttackTime;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
    }

    void Update()
    {
        if (NetSession.IsClient) return;

        Transform target = NetTargets.Nearest(transform.position);
        if (!target) return;

        float dist = Vector3.Distance(transform.position, target.position);
        if (agent && agent.isOnNavMesh)
        {
            agent.SetDestination(target.position);
        }

        if (animator)
        {
            animator.SetFloat("Speed", agent ? agent.velocity.magnitude : 0f);
        }

        if (dist <= attackRange && Time.time >= nextAttackTime)
        {
            nextAttackTime = Time.time + attackCooldown;
            if (animator) animator.SetTrigger("Attack");

            Vector3 lookDir = target.position - transform.position;
            lookDir.y = 0f;
            if (lookDir.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.LookRotation(lookDir);
            }

            PlayerHealth ph = target.GetComponentInParent<PlayerHealth>();
            if (ph != null)
            {
                ph.TakeDamage(damage);
                return;
            }

            AllyBot ally = target.GetComponentInParent<AllyBot>();
            if (ally != null)
            {
                ally.TakeDamage(damage);
            }
        }
    }
}
