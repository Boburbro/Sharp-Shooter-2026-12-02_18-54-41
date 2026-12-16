using System.Collections;
using UnityEngine;

public class Turret : MonoBehaviour
{
    [SerializeField] GameObject projectilePrefab;
    [SerializeField] Transform turretHead;
    [SerializeField] Transform playerTargetPoint; // kept for old scenes, nearest player is used now
    [SerializeField] Transform projectileSpawnPoint;
    [SerializeField] float fireRate = 2f;
    [SerializeField] int damage = 2;

    static readonly Vector3 AimOffset = new Vector3(0f, 1.2f, 0f);

    void Start()
    {
        // In multiplayer only the host shoots; clients just turn the head.
        if (!NetSession.IsClient) StartCoroutine(FireRoutine());
    }

    void Update()
    {
        Transform target = NetTargets.Nearest(transform.position);
        if (!target) return;
        turretHead.LookAt(target.position + AimOffset);
    }

    IEnumerator FireRoutine()
    {
        while (NetGame.Waiting) yield return null;

        while (NetTargets.Count > 0)
        {
            yield return new WaitForSeconds(fireRate);

            Transform target = NetTargets.Nearest(transform.position);
            if (!target) break;

            Projectile newProjectile = Instantiate(projectilePrefab, projectileSpawnPoint.position, Quaternion.identity).GetComponent<Projectile>();
            newProjectile.transform.LookAt(target.position + AimOffset);
            newProjectile.Init(damage);
            if (NetGame.Instance != null) NetGame.Instance.ProjectileSpawned(newProjectile);
        }
    }
}
