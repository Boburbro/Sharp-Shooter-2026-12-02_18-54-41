using UnityEngine;

// Upgrades picked between waves. Reset when a new match starts (WaveManager.Awake).
public static class PlayerStats
{
    public static float DamageMult = 1f;
    public static float FireRateMult = 1f;   // < 1 shoots faster
    public static float MagazineMult = 1f;
    public static float SpeedMult = 1f;
    public static float RegenInterval = 0f;  // seconds per HP, 0 = off
    public static float LifestealChance = 0f;
    public static int Kills;

    public static void Reset()
    {
        DamageMult = FireRateMult = MagazineMult = SpeedMult = 1f;
        RegenInterval = LifestealChance = 0f;
        Kills = 0;
    }

    public static int Damage(int baseDamage) => Mathf.Max(1, Mathf.RoundToInt(baseDamage * DamageMult));
}
