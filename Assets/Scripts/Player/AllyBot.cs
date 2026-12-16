using UnityEngine;
using UnityEngine.AI;

[RequireComponent(typeof(NavMeshAgent))]
public class AllyBot : MonoBehaviour
{
    [SerializeField] int startingHealth = 6;
    [SerializeField] float shootRange = 22f;
    [SerializeField] float fireRate = 0.55f;
    [SerializeField] int damage = 1;
    [SerializeField] LayerMask shootMask = ~0;
    [SerializeField] GameObject hitVfxPrefab;

    NavMeshAgent agent;
    Animator animator;
    int currentHealth;
    float nextFireTime;
    bool dead;

    // Where the rifle should point; null while no enemy is in sight.
    public Vector3? AimPoint { get; private set; }

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        animator = GetComponentInChildren<Animator>();
        currentHealth = startingHealth;
    }

    void OnEnable()
    {
        NetTargets.Add(transform);
    }

    void OnDisable()
    {
        NetTargets.Remove(transform);
    }

    public void TakeDamage(int amount)
    {
        if (dead) return;
        currentHealth -= amount;
        if (currentHealth <= 0)
        {
            dead = true;
            NetTargets.Remove(transform);
            Humanoid.Shatter(transform, transform.position + Vector3.up, 4f);
            Destroy(gameObject);
        }
    }

    void Update()
    {
        if (dead || NetSession.IsClient) return;

        if (animator)
        {
            animator.SetFloat("Speed", agent ? agent.velocity.magnitude : 0f);
        }

        AimPoint = null;
        EnemyHealth target = FindNearestEnemy();
        if (!target)
        {
            if (agent && agent.isOnNavMesh && agent.hasPath) agent.ResetPath();
            return;
        }

        Vector3 eye = transform.position + Vector3.up * 1.5f;
        Vector3 aim = target.transform.position + Vector3.up * 1.1f;
        Vector3 toTarget = aim - eye;
        float dist = toTarget.magnitude;

        bool hasSight = false;
        RaycastHit hit = default;
        if (dist <= shootRange && Physics.Raycast(eye, toTarget.normalized, out hit, shootRange, shootMask, QueryTriggerInteraction.Ignore))
        {
            if (hit.collider.GetComponentInParent<EnemyHealth>() == target)
            {
                hasSight = true;
            }
        }

        if (hasSight && dist <= shootRange)
        {
            AimPoint = aim;
            if (agent && agent.isOnNavMesh && agent.hasPath) agent.ResetPath();

            Vector3 flat = target.transform.position - transform.position;
            flat.y = 0f;
            if (flat.sqrMagnitude > 0.001f)
            {
                transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(flat), 10f * Time.deltaTime);
            }

            if (Time.time >= nextFireTime)
            {
                nextFireTime = Time.time + fireRate;
                if (hitVfxPrefab)
                {
                    Instantiate(hitVfxPrefab, hit.point, Quaternion.identity);
                }
                target.TakeDamage(damage);
            }
        }
        else if (agent && agent.isOnNavMesh)
        {
            agent.SetDestination(target.transform.position);
        }
    }

    EnemyHealth FindNearestEnemy()
    {
        EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None);
        EnemyHealth best = null;
        float bestSqr = float.MaxValue;
        Vector3 pos = transform.position;

        for (int i = 0; i < enemies.Length; i++)
        {
            EnemyHealth e = enemies[i];
            if (!e) continue;
            float sqr = (e.transform.position - pos).sqrMagnitude;
            if (sqr < bestSqr)
            {
                bestSqr = sqr;
                best = e;
            }
        }
        return best;
    }
}
