using UnityEngine;

public class EnemyHealth : MonoBehaviour
{
    [SerializeField] GameObject robotExplosionVFX;
    [SerializeField] int startingHealth = 3;
    [SerializeField] GameObject[] drops;
    [SerializeField, Range(0f, 1f)] float dropChance = 0.25f;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
    MaterialPropertyBlock flashBlock;
    float flashUntil = -1f;

    // Same on every machine in multiplayer (set by NetGame).
    [HideInInspector] public int NetId;

    int currentHealth;
    bool dead;

    GameManager gameManager;

    void Awake()
    {
        currentHealth = MaxHealth = startingHealth;
    }

    void Start()
    {
        gameManager = FindFirstObjectByType<GameManager>();
        // In multiplayer the host owns the enemy count and tells the clients.
        if (!NetSession.IsClient) gameManager.AdjustEnemiesLeft(1);
    }

    public int Health => currentHealth;
    public int MaxHealth { get; private set; }

    // For bosses spawned from a normal prefab.
    public void SetMaxHealth(int value) { startingHealth = currentHealth = MaxHealth = value; }

    public void TakeDamage(int amount)
    {
        // Clients only report the hit, the host decides.
        if (NetSession.IsClient)
        {
            if (NetGame.Instance != null) NetGame.Instance.SendEnemyHit(NetId, amount);
            return;
        }

        currentHealth -= amount;
        Flash(true);
        flashUntil = Time.time + 0.08f;

        if (currentHealth <= 0)
        {
            SelfDestruct();
        }
    }

    public void SelfDestruct()
    {
        if (dead) return;
        dead = true;

        if (gameManager) gameManager.AdjustEnemiesLeft(-1);
        if (currentHealth <= 0) PlayerStats.Kills++; // not when a runner blows itself up
        if (currentHealth <= 0 && PlayerStats.LifestealChance > 0f && Random.value < PlayerStats.LifestealChance)
        {
            PlayerHealth player = FindAnyObjectByType<PlayerHealth>();
            if (player) player.Heal(1);
        }
        if (NetGame.Instance != null) NetGame.Instance.EnemyDied(this);

        if (robotExplosionVFX) Instantiate(robotExplosionVFX, transform.position, Quaternion.identity);
        if (drops != null && drops.Length > 0 && Random.value < dropChance)
        {
            Vector3 ground = transform.position;
            if (Physics.Raycast(ground + Vector3.up, Vector3.down, out RaycastHit hit, 10f, ~0, QueryTriggerInteraction.Ignore))
                ground = hit.point;
            Destroy(Instantiate(drops[Random.Range(0, drops.Length)], ground, Quaternion.identity), 20f);
        }
        Humanoid.Shatter(transform, transform.position + Vector3.up, 4f);
        Destroy(this.gameObject);
    }

    void Update()
    {
        if (flashUntil > 0f && Time.time >= flashUntil)
        {
            flashUntil = -1f;
            Flash(false);
        }
    }

    // Brief white flash so every hit is visible.
    void Flash(bool on)
    {
        if (flashBlock == null) flashBlock = new MaterialPropertyBlock();
        foreach (Renderer r in GetComponentsInChildren<Renderer>())
        {
            if (on)
            {
                flashBlock.Clear();
                flashBlock.SetColor(BaseColorId, new Color(4f, 4f, 4f, 1f));
                r.SetPropertyBlock(flashBlock);
            }
            else r.SetPropertyBlock(null);
        }
    }

    // Client: the host said this enemy is gone.
    public void ClientDie()
    {
        if (dead) return;
        dead = true;
        Humanoid.Shatter(transform, transform.position + Vector3.up, 4f);
        if (robotExplosionVFX) Instantiate(robotExplosionVFX, transform.position, Quaternion.identity);
        Destroy(this.gameObject);
    }
}
