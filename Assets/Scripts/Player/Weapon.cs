using System;
using UnityEngine;

public class Weapon : MonoBehaviour
{
    [SerializeField] ParticleSystem muzzleFlash;
    [SerializeField] LayerMask interactionLayers;

    public static event Action EnemyHit;

    public void Shoot(WeaponSO weaponSO)
    {
        muzzleFlash.Play();
        Sfx.Play(weaponSO.name == "MachineGun" ? "mg" : weaponSO.name == "SniperRifle" ? "sniper" : "pistol", weaponSO.name == "MachineGun" ? 0.7f : 0.9f);

        RaycastHit hit;
        Camera cam = Camera.main;

        bool found = Physics.Raycast(cam.transform.position, cam.transform.forward, out hit, Mathf.Infinity, interactionLayers, QueryTriggerInteraction.Ignore);
        if (GameSettings.Touch && !(found && hit.collider.GetComponentInParent<EnemyHealth>())) found = AimAssist(cam.transform, ref hit) || found;
        if (found)
        {
            EnemyHealth enemyHealth = hit.collider.GetComponentInParent<EnemyHealth>();
            Instantiate(weaponSO.HitVFXPrefab, hit.point, Quaternion.identity);
            if (!enemyHealth) Sfx.Play("pop", hit.point, 0.25f, 0.2f);
            if (enemyHealth)
            {
                enemyHealth.TakeDamage(PlayerStats.Damage(weaponSO.Damage));
                EnemyHit?.Invoke();
                Sfx.Play(enemyHealth.Health <= 0 ? "kill" : "hit", 0.25f);
            }
            if (hit.rigidbody && !hit.rigidbody.isKinematic)
                hit.rigidbody.AddForceAtPosition(cam.transform.forward * (2f + weaponSO.Damage * 2.5f), hit.point, ForceMode.Impulse);
        }
    }

    // Fingers are less precise than a mouse: on touch screens a near miss still counts if nothing is in the way.
    bool AimAssist(Transform cam, ref RaycastHit hit)
    {
        int enemies = LayerMask.GetMask("Enemy");
        if (!Physics.SphereCast(cam.position, 0.7f, cam.forward, out RaycastHit near, 80f, enemies, QueryTriggerInteraction.Ignore)) return false;
        Vector3 to = near.collider.bounds.center - cam.position;
        if (Physics.Raycast(cam.position, to.normalized, out RaycastHit block, to.magnitude, interactionLayers & ~enemies, QueryTriggerInteraction.Ignore)
            && !block.collider.GetComponentInParent<EnemyHealth>()) return false;
        hit = near;
        return true;
    }
}
