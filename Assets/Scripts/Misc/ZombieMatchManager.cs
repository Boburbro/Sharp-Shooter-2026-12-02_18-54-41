using UnityEngine;
using UnityEngine.AI;

// Sets up a 5v5 CS Zombie match:
// Single Player: Player + 4 Allied Bots (5 survivors) vs 5 Zombies.
public class ZombieMatchManager : MonoBehaviour
{
    [SerializeField] GameObject allyBotPrefab;
    [SerializeField] GameObject zombiePrefab;
    [SerializeField] Vector3[] zombieSpawnPoints = new Vector3[]
    {
        new Vector3(0f, 3f, 24f),
        new Vector3(-12f, 3f, 22f),
        new Vector3(12f, 3f, 22f),
        new Vector3(-20f, 3f, 16f),
        new Vector3(20f, 3f, 16f)
    };

    void Start()
    {
        if (NetSession.IsClient) return;

        // Spawn 4 Allied Bots near the Player in Single Player (making 5 survivors total)
        if (!NetSession.IsOnline && allyBotPrefab != null)
        {
            GameObject player = GameObject.FindWithTag("Player");
            Vector3 basePos = player ? player.transform.position : Vector3.zero;
            Vector3[] allyOffsets =
            {
                new Vector3(-2.5f, 0f, -1.5f),
                new Vector3(2.5f, 0f, -1.5f),
                new Vector3(-4.5f, 0f, -3f),
                new Vector3(4.5f, 0f, -3f)
            };

            for (int i = 0; i < allyOffsets.Length; i++)
            {
                Vector3 pos = SampleNavMesh(basePos + allyOffsets[i], basePos);
                GameObject ally = Instantiate(allyBotPrefab, pos, player ? player.transform.rotation : Quaternion.identity);
                ally.name = $"Ally Bot {i + 1}";
            }
        }

        // Spawn 5 CS Zombies
        if (zombiePrefab != null)
        {
            for (int i = 0; i < zombieSpawnPoints.Length; i++)
            {
                Vector3 pos = SampleNavMesh(zombieSpawnPoints[i], Vector3.zero);
                GameObject z = Instantiate(zombiePrefab, pos, Quaternion.Euler(0f, 180f, 0f));
                z.name = $"Zombie {i + 1}";
                if (NetGame.Instance != null) NetGame.Instance.RobotSpawned(z);
            }
        }
    }

    static Vector3 SampleNavMesh(Vector3 desired, Vector3 fallback)
    {
        if (NavMesh.SamplePosition(desired, out NavMeshHit hit, 12f, NavMesh.AllAreas))
            return hit.position;
        if (NavMesh.SamplePosition(fallback, out hit, 20f, NavMesh.AllAreas))
            return hit.position;
        return desired;
    }
}
