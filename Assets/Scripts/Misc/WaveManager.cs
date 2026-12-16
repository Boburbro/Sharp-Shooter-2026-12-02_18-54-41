using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Arena mode: waves of robots come through the portals, each wave bigger than the last.
// Waves 5 and 10 bring a boss; after every wave the player picks an upgrade.
public class WaveManager : MonoBehaviour
{
    [SerializeField] GameObject runnerPrefab;
    [SerializeField] GameObject dronePrefab;
    [SerializeField] GameObject brutePrefab;
    [SerializeField] Vector3[] spawnPoints;
    [SerializeField] int totalWaves = 10;
    [SerializeField] float spawnInterval = 0.6f;
    [SerializeField] int maxAlive = 16;

    readonly List<GameObject> alive = new List<GameObject>();
    int toSpawn;

    public int Wave { get; private set; }
    public int TotalWaves => totalWaves;
    public bool IsBossWave => Wave % 5 == 0;
    public int Remaining => Count() + toSpawn;
    public List<GameObject> Alive { get { Count(); return alive; } }

    void Awake() { PlayerStats.Reset(); Time.timeScale = 1f; Sfx.Preload(); }

    void Start()
    {
        if (!NetSession.IsClient) StartCoroutine(Run());
    }

    IEnumerator Run()
    {
        while (NetGame.Waiting) yield return null;
        while (!ArenaHud.I) yield return null;
        yield return null;

        yield return ArenaHud.I.Banner("SURVIVE 10 WAVES", "Robots come through the pink portals. Weapons wait on the orange towers.", 4.5f, new Color(0.4f, 0.85f, 1f));

        for (Wave = 1; Wave <= totalWaves; Wave++)
        {
            List<GameObject> list = Composition(Wave);
            toSpawn = list.Count + (IsBossWave ? 1 : 0);
            string sub = IsBossWave ? "A boss is coming!" : Wave == 2 ? "Drones shoot from range" : Wave == 4 ? "Brutes hit hard - keep your distance" : "";
            Sfx.Play(IsBossWave ? "boss" : "horn", 0.7f, 0f);
            yield return ArenaHud.I.Banner(Wave == totalWaves ? "FINAL WAVE" : $"WAVE {Wave}", sub, 2.5f, IsBossWave ? new Color(1f, 0.3f, 0.3f) : new Color(1f, 0.82f, 0.3f));

            if (IsBossWave) { SpawnBoss(); toSpawn--; }
            foreach (GameObject prefab in list)
            {
                while (Count() >= maxAlive) yield return null;
                Spawn(prefab);
                toSpawn--;
                yield return new WaitForSeconds(spawnInterval);
            }
            while (Count() > 0) yield return null;

            if (Wave < totalWaves)
            {
                if (NetSession.IsOnline) yield return ArenaHud.I.Banner("WAVE CLEARED", "", 2f, new Color(0.4f, 0.95f, 0.5f));
                else yield return ArenaHud.I.PickUpgrade(PickThree());
            }
        }

        FindAnyObjectByType<GameManager>().Win();
    }

    static List<Upgrade> PickThree()
    {
        List<Upgrade> all = Upgrade.All();
        var three = new List<Upgrade>();
        while (three.Count < 3 && all.Count > 0)
        {
            int i = Random.Range(0, all.Count);
            three.Add(all[i]);
            all.RemoveAt(i);
        }
        return three;
    }

    // Runners from the start, drones from wave 2, brutes from wave 4; the order is shuffled.
    List<GameObject> Composition(int wave)
    {
        var list = new List<GameObject>();
        for (int i = 0; i < 4 + wave * 2; i++) list.Add(runnerPrefab);
        if (dronePrefab) for (int i = 0; i < wave - 1; i++) list.Add(dronePrefab);
        if (brutePrefab) for (int i = 0; i < (wave - 2) / 2; i++) list.Add(brutePrefab);
        for (int i = list.Count - 1; i > 0; i--)
        {
            int j = Random.Range(0, i + 1);
            (list[i], list[j]) = (list[j], list[i]);
        }
        return list;
    }

    void SpawnBoss()
    {
        GameObject boss = Spawn(brutePrefab);
        boss.name = "Boss";
        boss.transform.localScale = Vector3.one * 1.8f;
        boss.GetComponent<EnemyHealth>().SetMaxHealth(Wave == totalWaves ? 90 : 50);
        NavMeshAgent agent = boss.GetComponent<NavMeshAgent>();
        agent.speed *= 1.15f;
    }

    GameObject Spawn(GameObject prefab)
    {
        // a random portal, but not one right next to a player
        var far = new List<Vector3>();
        foreach (Vector3 sp in spawnPoints)
        {
            Transform t = NetTargets.Nearest(sp);
            if (!t || (t.position - sp).sqrMagnitude > 22f * 22f) far.Add(sp);
        }
        if (far.Count == 0) far.AddRange(spawnPoints);
        Vector3 p = far[Random.Range(0, far.Count)] + new Vector3(Random.Range(-2f, 2f), 0f, Random.Range(-2f, 2f));
        if (NavMesh.SamplePosition(p, out NavMeshHit hit, 4f, NavMesh.AllAreas)) p = hit.position;
        Vector3 toCenter = -p;
        toCenter.y = 0f;
        GameObject go = Instantiate(prefab, p, Quaternion.LookRotation(toCenter));
        alive.Add(go);
        Sfx.Play("portal", p + Vector3.up, 0.6f);
        if (NetGame.Instance != null) NetGame.Instance.RobotSpawned(go);
        return go;
    }

    int Count()
    {
        alive.RemoveAll(g => !g);
        return alive.Count;
    }
}
