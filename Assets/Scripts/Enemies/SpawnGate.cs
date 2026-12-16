using System.Collections;
using UnityEngine;

public class SpawnGate : MonoBehaviour
{
    [SerializeField] GameObject robotPrefab;
    [SerializeField] float spawnTime = 5f;
    [SerializeField] Transform spawnPoint;

    void Start()
    {
        // In multiplayer only the host spawns robots; clients get copies.
        if (!NetSession.IsClient) StartCoroutine(SpawnRoutine());
    }

    IEnumerator SpawnRoutine()
    {
        while (NetGame.Waiting) yield return null;

        while (NetTargets.Count > 0)
        {
            GameObject robot = Instantiate(robotPrefab, spawnPoint.position, transform.rotation);
            if (NetGame.Instance != null) NetGame.Instance.RobotSpawned(robot);
            yield return new WaitForSeconds(spawnTime);
        }
    }
}
