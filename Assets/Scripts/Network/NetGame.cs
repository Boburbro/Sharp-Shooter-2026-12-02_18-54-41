using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using StarterAssets;
using UnityEngine;
using UnityEngine.AI;

// In-level networking. The host simulates everything (robots, gates, turrets, projectiles, pickups, win).
// Clients show copies and send their own position, shots (enemy hits) and pickups to the host.
public class NetGame : MonoBehaviour
{
    public static NetGame Instance;
    public static bool Waiting => Instance != null && !Instance.go;

    class RobotPuppet { public EnemyHealth Eh; public Vector3 Pos; public float Yaw; }
    class ProjPuppet { public GameObject Go; public Vector3 Dir; public float Speed; }

    static readonly Vector3[] SpawnPoints = { new Vector3(0, 0.1f, 0), new Vector3(3, 0.1f, 0), new Vector3(-3, 0.1f, 0) };

    NetSession net;
    NetPrefabs prefabs;
    Transform localPlayer;
    FirstPersonController localFpc;

    readonly Dictionary<int, EnemyHealth> staticEnemies = new Dictionary<int, EnemyHealth>();
    readonly Dictionary<int, EnemyHealth> hostRobots = new Dictionary<int, EnemyHealth>();
    readonly Dictionary<int, RobotPuppet> robotPuppets = new Dictionary<int, RobotPuppet>();
    readonly Dictionary<int, ProjPuppet> projPuppets = new Dictionary<int, ProjPuppet>();
    readonly Dictionary<int, RemotePlayer> remotes = new Dictionary<int, RemotePlayer>();
    readonly Dictionary<int, Pickup> pickups = new Dictionary<int, Pickup>();

    bool go;
    int readyCount;
    float startTime;
    int nextRobotId = 1000;
    int nextProjId = 1;
    float stateTimer;
    float snapTimer;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { Instance = null; }

    void Awake()
    {
        Instance = this;
        net = NetSession.I;
        net.GameMessage += OnMessage;
        net.PeerLeft += OnPeerLeft;
        startTime = Time.unscaledTime;
        go = NetSession.IsClient;
    }

    void OnDestroy()
    {
        if (net != null)
        {
            net.GameMessage -= OnMessage;
            net.PeerLeft -= OnPeerLeft;
        }
        if (Instance == this) Instance = null;
    }

    void Start()
    {
        prefabs = FindFirstObjectByType<NetPrefabs>();

        localFpc = FindFirstObjectByType<FirstPersonController>();
        if (localFpc)
        {
            localPlayer = localFpc.transform;
            CharacterController cc = localPlayer.GetComponent<CharacterController>();
            cc.enabled = false;
            localPlayer.position = SpawnPoints[net.MyId % SpawnPoints.Length];
            cc.enabled = true;
        }

        // Same ids on every machine: sort objects in a deterministic way.
        EnemyHealth[] enemies = FindObjectsByType<EnemyHealth>(FindObjectsSortMode.None)
            .Where(e => e.GetComponent<Robot>() == null)
            .OrderBy(e => e.name, StringComparer.Ordinal).ToArray();
        for (int i = 0; i < enemies.Length; i++)
        {
            enemies[i].NetId = i + 1;
            staticEnemies[i + 1] = enemies[i];
        }

        Pickup[] list = FindObjectsByType<Pickup>(FindObjectsSortMode.None)
            .OrderBy(p => p.transform.position.x).ThenBy(p => p.transform.position.z).ToArray();
        for (int i = 0; i < list.Length; i++)
        {
            list[i].NetId = i;
            pickups[i] = list[i];
        }

        foreach (int id in net.PlayerIds)
        {
            if (id == net.MyId) continue;
            remotes[id] = RemotePlayer.Create(id, SpawnPoints[id % SpawnPoints.Length]);
        }

        if (NetSession.IsClient) net.SendToServer(Msg.Ready);
        else if (net.PlayerIds.Count <= 1) Go();
    }

    void Go()
    {
        if (go) return;
        go = true;
        GameManager gm = FindFirstObjectByType<GameManager>();
        if (gm) BroadcastEnemiesLeft(gm.EnemiesLeft);
    }

    void Update()
    {
        if (NetSession.IsHost && !go)
        {
            if (readyCount >= net.PlayerIds.Count - 1 || Time.unscaledTime - startTime > 15f) Go();
        }

        stateTimer += Time.deltaTime;
        if (stateTimer >= 0.05f)
        {
            stateTimer = 0f;
            SendLocalState();
        }

        if (NetSession.IsHost && go)
        {
            snapTimer += Time.deltaTime;
            if (snapTimer >= 0.1f)
            {
                snapTimer = 0f;
                SendEnemySnapshot();
            }
        }

        if (NetSession.IsClient)
        {
            foreach (RobotPuppet p in robotPuppets.Values)
            {
                if (!p.Eh) continue;
                Transform t = p.Eh.transform;
                t.position = Vector3.Lerp(t.position, p.Pos, 12f * Time.deltaTime);
                t.rotation = Quaternion.Lerp(t.rotation, Quaternion.Euler(0, p.Yaw, 0), 12f * Time.deltaTime);
            }
            foreach (ProjPuppet p in projPuppets.Values)
                if (p.Go) p.Go.transform.position += p.Dir * (p.Speed * Time.deltaTime);
        }
    }

    // ------------------------------------------------------------ helpers

    static void WV(BinaryWriter w, Vector3 v) { w.Write(v.x); w.Write(v.y); w.Write(v.z); }
    static Vector3 RV(BinaryReader r) { return new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }

    void SendLocalState()
    {
        if (!localPlayer) return;
        Vector3 pos = localPlayer.position;
        float yaw = localPlayer.eulerAngles.y;
        float pitch = localFpc ? localFpc.Pitch : 0f;
        int id = net.MyId;
        Action<BinaryWriter> write = w => { w.Write(id); WV(w, pos); w.Write(yaw); w.Write(pitch); };
        if (NetSession.IsHost) net.Broadcast(Msg.State, write);
        else net.SendToServer(Msg.State, write);
    }

    void SendEnemySnapshot()
    {
        List<KeyValuePair<int, EnemyHealth>> live = hostRobots.Where(kv => kv.Value).ToList();
        if (live.Count == 0) return;
        net.Broadcast(Msg.Enemies, w =>
        {
            w.Write(live.Count);
            foreach (KeyValuePair<int, EnemyHealth> kv in live)
            {
                Transform t = kv.Value.transform;
                w.Write(kv.Key);
                WV(w, t.position);
                w.Write(t.eulerAngles.y);
            }
        });
    }

    EnemyHealth FindEnemy(int id)
    {
        if (staticEnemies.TryGetValue(id, out EnemyHealth e)) return e;
        if (hostRobots.TryGetValue(id, out e)) return e;
        if (robotPuppets.TryGetValue(id, out RobotPuppet p)) return p.Eh;
        return null;
    }

    // ------------------------------------------------------------ calls from game scripts

    // host: a robot was spawned
    public void RobotSpawned(GameObject robot)
    {
        if (!NetSession.IsHost) return;
        int id = nextRobotId++;
        EnemyHealth eh = robot.GetComponent<EnemyHealth>();
        eh.NetId = id;
        hostRobots[id] = eh;
        Vector3 pos = robot.transform.position;
        float yaw = robot.transform.eulerAngles.y;
        net.Broadcast(Msg.EnemySpawn, w => { w.Write(id); WV(w, pos); w.Write(yaw); });
    }

    // host: a projectile was fired
    public void ProjectileSpawned(Projectile p)
    {
        if (!NetSession.IsHost) return;
        int id = nextProjId++;
        p.NetId = id;
        Vector3 pos = p.transform.position;
        Vector3 dir = p.transform.forward;
        float speed = p.Speed;
        net.Broadcast(Msg.ProjSpawn, w => { w.Write(id); WV(w, pos); WV(w, dir); w.Write(speed); });
    }

    public void ProjectileGone(int id, Vector3 pos)
    {
        if (!NetSession.IsHost || id == 0) return;
        net.Broadcast(Msg.ProjGone, w => { w.Write(id); WV(w, pos); });
    }

    // host: an enemy (robot / turret / gate) was destroyed
    public void EnemyDied(EnemyHealth e)
    {
        if (!NetSession.IsHost) return;
        int id = e.NetId;
        hostRobots.Remove(id);
        net.Broadcast(Msg.EnemyDead, w => w.Write(id));
    }

    public void BroadcastEnemiesLeft(int n)
    {
        if (!NetSession.IsHost || !go) return;
        net.Broadcast(Msg.EnemiesLeft, w => w.Write(n));
    }

    public void SendDamageTo(int playerId, int amount)
    {
        if (!NetSession.IsHost) return;
        if (playerId == net.MyId)
        {
            PlayerHealth ph = FindFirstObjectByType<PlayerHealth>();
            if (ph) ph.TakeDamage(amount);
            return;
        }
        net.SendTo(playerId, Msg.Damage, w => w.Write(amount));
    }

    // client: I hit an enemy
    public void SendEnemyHit(int id, int damage)
    {
        net.SendToServer(Msg.EnemyHit, w => { w.Write(id); w.Write(damage); });
    }

    public void PickupTaken(int id)
    {
        pickups.Remove(id);
        Action<BinaryWriter> write = w => w.Write(id);
        if (NetSession.IsHost) net.Broadcast(Msg.Pickup, write);
        else net.SendToServer(Msg.Pickup, write);
    }

    public void LocalPlayerDied()
    {
        localPlayer = null;
        int id = net.MyId;
        Action<BinaryWriter> write = w => w.Write(id);
        if (NetSession.IsHost) net.Broadcast(Msg.PlayerDead, write);
        else net.SendToServer(Msg.PlayerDead, write);
    }

    // ------------------------------------------------------------ incoming

    void OnPeerLeft(int id)
    {
        if (remotes.TryGetValue(id, out RemotePlayer rp) && rp) Destroy(rp.gameObject);
        remotes.Remove(id);
    }

    void OnMessage(int from, byte type, BinaryReader r)
    {
        switch (type)
        {
            case Msg.State:
            {
                int id = r.ReadInt32();
                Vector3 pos = RV(r);
                float yaw = r.ReadSingle();
                float pitch = r.ReadSingle();
                if (remotes.TryGetValue(id, out RemotePlayer rp) && rp) rp.SetState(pos, yaw, pitch);
                if (NetSession.IsHost)
                    net.Broadcast(Msg.State, w => { w.Write(id); WV(w, pos); w.Write(yaw); w.Write(pitch); }, from);
                break;
            }
            case Msg.Ready:
                readyCount++;
                break;
            case Msg.EnemyHit:
            {
                int id = r.ReadInt32();
                int dmg = r.ReadInt32();
                if (NetSession.IsHost)
                {
                    EnemyHealth e = FindEnemy(id);
                    if (e) e.TakeDamage(dmg);
                }
                break;
            }
            case Msg.EnemySpawn:
            {
                int id = r.ReadInt32();
                Vector3 pos = RV(r);
                float yaw = r.ReadSingle();
                if (NetSession.IsClient) CreateRobotPuppet(id, pos, yaw);
                break;
            }
            case Msg.Enemies:
            {
                int count = r.ReadInt32();
                for (int i = 0; i < count; i++)
                {
                    int id = r.ReadInt32();
                    Vector3 pos = RV(r);
                    float yaw = r.ReadSingle();
                    if (robotPuppets.TryGetValue(id, out RobotPuppet p)) { p.Pos = pos; p.Yaw = yaw; }
                }
                break;
            }
            case Msg.EnemyDead:
            {
                int id = r.ReadInt32();
                if (!NetSession.IsClient) break;
                EnemyHealth e = FindEnemy(id);
                robotPuppets.Remove(id);
                staticEnemies.Remove(id);
                if (e) e.ClientDie();
                break;
            }
            case Msg.ProjSpawn:
            {
                int id = r.ReadInt32();
                Vector3 pos = RV(r);
                Vector3 dir = RV(r);
                float speed = r.ReadSingle();
                if (NetSession.IsClient) CreateProjectilePuppet(id, pos, dir, speed);
                break;
            }
            case Msg.ProjGone:
            {
                int id = r.ReadInt32();
                Vector3 pos = RV(r);
                if (projPuppets.TryGetValue(id, out ProjPuppet p))
                {
                    if (p.Go) Destroy(p.Go);
                    projPuppets.Remove(id);
                    if (prefabs && prefabs.projectileHitVfx) Instantiate(prefabs.projectileHitVfx, pos, Quaternion.identity);
                }
                break;
            }
            case Msg.Damage:
            {
                int amount = r.ReadInt32();
                PlayerHealth ph = FindFirstObjectByType<PlayerHealth>();
                if (ph) ph.TakeDamage(amount);
                break;
            }
            case Msg.Pickup:
            {
                int id = r.ReadInt32();
                if (pickups.TryGetValue(id, out Pickup pk))
                {
                    pickups.Remove(id);
                    if (pk) Destroy(pk.gameObject);
                }
                if (NetSession.IsHost) net.Broadcast(Msg.Pickup, w => w.Write(id), from);
                break;
            }
            case Msg.EnemiesLeft:
            {
                int n = r.ReadInt32();
                GameManager gm = FindFirstObjectByType<GameManager>();
                if (gm && NetSession.IsClient) gm.SetEnemiesLeft(n);
                break;
            }
            case Msg.PlayerDead:
            {
                int id = r.ReadInt32();
                if (remotes.TryGetValue(id, out RemotePlayer rp) && rp) rp.SetAlive(false);
                if (NetSession.IsHost) net.Broadcast(Msg.PlayerDead, w => w.Write(id), from);
                break;
            }
        }
    }

    // ------------------------------------------------------------ client puppets

    void CreateRobotPuppet(int id, Vector3 pos, float yaw)
    {
        if (!prefabs || !prefabs.robotPrefab) return;
        GameObject g = Instantiate(prefabs.robotPrefab, pos, Quaternion.Euler(0, yaw, 0));
        DestroyImmediate(g.GetComponent<Robot>());
        DestroyImmediate(g.GetComponent<NavMeshAgent>());
        DestroyImmediate(g.GetComponent<SphereCollider>());
        EnemyHealth eh = g.GetComponent<EnemyHealth>();
        eh.NetId = id;
        robotPuppets[id] = new RobotPuppet { Eh = eh, Pos = pos, Yaw = yaw };
    }

    void CreateProjectilePuppet(int id, Vector3 pos, Vector3 dir, float speed)
    {
        if (!prefabs || !prefabs.projectilePrefab) return;
        GameObject g = Instantiate(prefabs.projectilePrefab, pos, Quaternion.LookRotation(dir));
        DestroyImmediate(g.GetComponent<Projectile>());
        DestroyImmediate(g.GetComponent<Rigidbody>());
        DestroyImmediate(g.GetComponent<SphereCollider>());
        projPuppets[id] = new ProjPuppet { Go = g, Dir = dir, Speed = speed };
    }
}
