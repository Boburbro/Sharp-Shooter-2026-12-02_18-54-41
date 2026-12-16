using UnityEngine;

public class HealthPickup : Pickup
{
    [SerializeField] int healAmount = 3;

    protected override void OnPickup(ActiveWeapon activeWeapon)
    {
        PlayerHealth health = activeWeapon.GetComponentInParent<PlayerHealth>();
        if (health) health.Heal(healAmount);
    }
}
