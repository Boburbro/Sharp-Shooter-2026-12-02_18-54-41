using UnityEngine;

public abstract class Pickup : MonoBehaviour
{
    [SerializeField] float rotationSpeed = 100f;

    // Same on every machine in multiplayer (set by NetGame).
    [System.NonSerialized] public int NetId = -1; // -1: dropped at runtime, not tracked online

    const string PLAYER_STRING = "Player";

    void Update()
    {
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f);
    }

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(PLAYER_STRING))
        {
            // Remote player copies have no weapon: only the real local player picks things up.
            ActiveWeapon activeWeapon = other.GetComponentInChildren<ActiveWeapon>();
            if (!activeWeapon) return;

            OnPickup(activeWeapon);
            Sfx.Play("pickup", 0.8f, 0f);
            if (NetGame.Instance != null && NetId >= 0) NetGame.Instance.PickupTaken(NetId);
            Destroy(this.gameObject);
        }
    }

    protected abstract void OnPickup(ActiveWeapon activeWeapon);
}
