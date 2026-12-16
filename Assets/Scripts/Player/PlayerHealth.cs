using System;
using StarterAssets;
using UnityEngine;
using UnityEngine.UI;

public class PlayerHealth : MonoBehaviour
{
    [Range(1, 10)]
    [SerializeField] int startingHealth = 5;
    [SerializeField] Camera deathCamera;
    [SerializeField] Image[] shieldBars;
    [SerializeField] GameObject gameOverContainer;

    int currentHealth;
    float regenTimer;

    public int CurrentHealth => currentHealth;
    public int MaxHealth { get; private set; }
    public static event Action Damaged;

    void Awake()
    {
        MaxHealth = startingHealth;
        currentHealth = startingHealth;
        AdjustShieldUI();
    }

    void Update()
    {
        if (PlayerStats.RegenInterval <= 0f || currentHealth >= MaxHealth) { regenTimer = 0f; return; }
        regenTimer += Time.deltaTime;
        if (regenTimer >= PlayerStats.RegenInterval) { regenTimer = 0f; Heal(1); }
    }

    public void TakeDamage(int amount)
    {
        currentHealth -= amount;
        AdjustShieldUI();
        Damaged?.Invoke();
        Sfx.Play("hurt", 0.8f);

        if (currentHealth <= 0)
        {
            PlayerGameOver();
        }
    }

    public bool Heal(int amount)
    {
        if (currentHealth >= MaxHealth) return false;
        currentHealth = Mathf.Min(MaxHealth, currentHealth + amount);
        AdjustShieldUI();
        return true;
    }

    public void AddMaxHealth(int amount)
    {
        MaxHealth += amount;
        currentHealth = MaxHealth;
        AdjustShieldUI();
    }

    void PlayerGameOver()
    {
        if (NetGame.Instance != null) NetGame.Instance.LocalPlayerDied();
        Sfx.Play("lose", 0.9f, 0f);
        deathCamera.gameObject.SetActive(true);
        gameOverContainer.SetActive(true);
        StarterAssetsInputs starterAssetsInputs = FindFirstObjectByType<StarterAssetsInputs>();
        starterAssetsInputs.SetCursorState(false);
        Destroy(this.gameObject);
    }

    void AdjustShieldUI()
    {
        for (int i = 0; i < shieldBars.Length; i++)
        {
            shieldBars[i].gameObject.SetActive(i < currentHealth);
        }
    }
}
