using UnityEngine;
using UnityEngine.AI;

// Hovering ranged enemy: keeps its distance and fires slow projectiles at the nearest player.
[RequireComponent(typeof(NavMeshAgent))]
public class DroneBot : MonoBehaviour
{
    [SerializeField] GameObject projectilePrefab;
    [SerializeField] Transform model;
    [SerializeField] float preferredMin = 8f;
    [SerializeField] float preferredMax = 15f;
    [SerializeField] float fireInterval = 1.8f;
    [SerializeField] int damage = 1;

    static readonly Vector3 AimOffset = new Vector3(0f, 1.2f, 0f);

    NavMeshAgent agent;
    float nextFire;
    float bobPhase;
    Vector3 modelRest;

    void Awake()
    {
        agent = GetComponent<NavMeshAgent>();
        agent.updateRotation = false;
        bobPhase = Random.value * 10f;
        nextFire = Time.time + Random.Range(1f, 2.5f);
        if (model) modelRest = model.localPosition;
    }

    void Update()
    {
        if (model) model.localPosition = modelRest + Vector3.up * Mathf.Sin((Time.time + bobPhase) * 2.2f) * 0.15f;
        if (NetSession.IsClient) return;

        Transform target = NetTargets.Nearest(transform.position);
        if (!target) return;

        Vector3 aim = target.position + AimOffset;
        Vector3 to = aim - transform.position;
        float dist = new Vector2(to.x, to.z).magnitude;
        bool sight = !Physics.Linecast(transform.position, aim, ~LayerMask.GetMask("Enemy", "Player", "Weapon"), QueryTriggerInteraction.Ignore);

        if (agent.isOnNavMesh)
        {
            if (!sight || dist > preferredMax) agent.SetDestination(target.position);
            else if (dist < preferredMin)
            {
                Vector3 away = transform.position - new Vector3(to.x, 0f, to.z).normalized * 4f;
                if (NavMesh.SamplePosition(away, out NavMeshHit hit, 3f, NavMesh.AllAreas)) agent.SetDestination(hit.position);
            }
            else if (agent.hasPath) agent.ResetPath();
        }

        if (to.sqrMagnitude > 0.01f)
            transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(to), 6f * Time.deltaTime);

        if (sight && dist <= preferredMax + 4f && Time.time >= nextFire && !NetGame.Waiting)
        {
            nextFire = Time.time + fireInterval * Random.Range(0.85f, 1.2f);
            Vector3 muzzle = transform.position + transform.forward * 0.8f;
            Projectile p = Instantiate(projectilePrefab, muzzle, Quaternion.LookRotation(aim - muzzle)).GetComponent<Projectile>();
            p.Init(damage);
            Sfx.Play("zap", muzzle, 0.8f);
            if (NetGame.Instance != null) NetGame.Instance.ProjectileSpawned(p);
        }
    }
}
