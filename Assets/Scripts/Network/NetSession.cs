using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.IO;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Threading;
using UnityEngine;
using UnityEngine.SceneManagement;

public enum NetMode { Offline, Host, Client }

// Message ids. 1-9: lobby/session, 10+: gameplay (handled by NetGame).
public static class Msg
{
    public const byte Welcome = 1, Lobby = 2, Start = 3, Full = 4, PlayerLeft = 5;
    public const byte State = 10, EnemyHit = 11, EnemySpawn = 12, Enemies = 13, EnemyDead = 14,
        ProjSpawn = 15, ProjGone = 16, Damage = 17, Pickup = 18, EnemiesLeft = 19, PlayerDead = 20, Ready = 21;
}

public class NetPeer
{
    public int Id;
    public TcpClient Tcp;
    public NetworkStream Stream;
    public volatile bool Dead;
}

public class FoundGame
{
    public string Ip;
    public string Info;
    public DateTime Seen;
}

// Plain C# TCP (game) + UDP broadcast (discovery). Host is authoritative, clients talk only to the host.
// Lives across scenes (DontDestroyOnLoad).
public class NetSession : MonoBehaviour
{
    public const int GamePort = 7777;
    public const int DiscoveryPort = 7778;
    public const int MaxPlayers = 3;
    public const string GameScene = "Main";
    public const string MenuScene = "MainMenu";

    public static NetSession I;
    public static NetMode Mode => I != null ? I.mode : NetMode.Offline;
    public static bool IsHost => Mode == NetMode.Host;
    public static bool IsClient => Mode == NetMode.Client;
    public static bool IsOnline => Mode != NetMode.Offline;

    public NetMode mode = NetMode.Offline;
    public int MyId;
    public bool Connected;
    public bool InGame;
    public string Status = "";
    public string LocalIP = "";
    public readonly List<int> PlayerIds = new List<int>();

    public event Action LobbyChanged;
    public event Action<int> PeerLeft;
    public event Action<int, byte, BinaryReader> GameMessage;

    struct Incoming { public int From; public byte[] Data; }

    ConcurrentQueue<Incoming> inbox = new ConcurrentQueue<Incoming>();
    ConcurrentQueue<TcpClient> pendingAccepts = new ConcurrentQueue<TcpClient>();
    ConcurrentQueue<TcpClient> connectedQueue = new ConcurrentQueue<TcpClient>();
    volatile string connectError;
    readonly Dictionary<int, NetPeer> peers = new Dictionary<int, NetPeer>();
    NetPeer server;
    TcpListener listener;
    Thread acceptThread;
    bool running;

    UdpClient bcast;
    float nextBcast;
    UdpClient browse;
    Thread browseThread;
    readonly ConcurrentDictionary<string, FoundGame> found = new ConcurrentDictionary<string, FoundGame>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { I = null; }

    void Awake()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
    }

    void OnSceneLoaded(Scene scene, LoadSceneMode loadMode)
    {
        if (scene.name == GameScene && IsOnline && InGame && NetGame.Instance == null)
            new GameObject("NetGame").AddComponent<NetGame>();
    }

    public static NetSession EnsureExists()
    {
        if (I == null)
        {
            GameObject go = new GameObject("NetSession");
            DontDestroyOnLoad(go);
            I = go.AddComponent<NetSession>();
        }
        return I;
    }

    // ------------------------------------------------------------ public API

    public void StartHost()
    {
        Leave();
        try
        {
            listener = new TcpListener(IPAddress.Any, GamePort);
            listener.Start();
        }
        catch (Exception e)
        {
            Status = "Cannot host: " + e.Message;
            return;
        }
        mode = NetMode.Host;
        MyId = 0;
        Connected = true;
        PlayerIds.Clear();
        PlayerIds.Add(0);
        running = true;
        LocalIP = GetLocalIP();
        acceptThread = new Thread(AcceptLoop) { IsBackground = true };
        acceptThread.Start();
        try { bcast = new UdpClient(); bcast.EnableBroadcast = true; } catch { bcast = null; }
        Status = "Hosting";
        LobbyChanged?.Invoke();
    }

    public void Join(string ip)
    {
        Leave();
        mode = NetMode.Client;
        running = true;
        Status = "Connecting to " + ip + "...";
        Thread t = new Thread(() =>
        {
            try
            {
                TcpClient c = new TcpClient();
                c.NoDelay = true;
                IAsyncResult ar = c.BeginConnect(ip, GamePort, null, null);
                if (!ar.AsyncWaitHandle.WaitOne(4000)) { c.Close(); connectError = "Connection timed out"; return; }
                c.EndConnect(ar);
                connectedQueue.Enqueue(c);
            }
            catch (Exception e) { connectError = "Cannot connect: " + e.Message; }
        });
        t.IsBackground = true;
        t.Start();
    }

    public void Leave()
    {
        running = false;
        bool wasOnline = mode != NetMode.Offline;
        mode = NetMode.Offline;
        Connected = false;
        InGame = false;
        MyId = 0;
        try { listener?.Stop(); } catch { }
        listener = null;
        foreach (NetPeer p in peers.Values) ClosePeer(p);
        peers.Clear();
        ClosePeer(server);
        server = null;
        try { bcast?.Close(); } catch { }
        bcast = null;
        PlayerIds.Clear();
        inbox = new ConcurrentQueue<Incoming>();
        while (pendingAccepts.TryDequeue(out TcpClient c)) { try { c.Close(); } catch { } }
        while (connectedQueue.TryDequeue(out TcpClient c2)) { try { c2.Close(); } catch { } }
        connectError = null;
        if (wasOnline) LobbyChanged?.Invoke();
    }

    public void StartGame()
    {
        if (mode != NetMode.Host || InGame) return;
        InGame = true;
        try { listener?.Stop(); } catch { }
        Broadcast(Msg.Start);
        StopBrowsing();
        SceneManager.LoadScene(GameScene);
    }

    public void StartBrowsing()
    {
        if (browse != null) return;
        try
        {
            browse = new UdpClient();
            browse.Client.SetSocketOption(SocketOptionLevel.Socket, SocketOptionName.ReuseAddress, true);
            browse.Client.Bind(new IPEndPoint(IPAddress.Any, DiscoveryPort));
            UdpClient udp = browse;
            browseThread = new Thread(() =>
            {
                try
                {
                    while (true)
                    {
                        IPEndPoint ep = new IPEndPoint(IPAddress.Any, 0);
                        byte[] data = udp.Receive(ref ep);
                        string s = Encoding.UTF8.GetString(data);
                        if (!s.StartsWith("SSHOOT1|")) continue;
                        string ip = ep.Address.ToString();
                        found[ip] = new FoundGame { Ip = ip, Info = s.Substring(8), Seen = DateTime.UtcNow };
                    }
                }
                catch { }
            });
            browseThread.IsBackground = true;
            browseThread.Start();
        }
        catch (Exception e)
        {
            Debug.LogWarning("Discovery unavailable: " + e.Message);
            browse = null;
        }
    }

    public void StopBrowsing()
    {
        try { browse?.Close(); } catch { }
        browse = null;
        found.Clear();
    }

    public List<FoundGame> GetFoundGames()
    {
        List<FoundGame> list = new List<FoundGame>();
        foreach (FoundGame g in found.Values)
            if ((DateTime.UtcNow - g.Seen).TotalSeconds < 4.0) list.Add(g);
        return list;
    }

    // ------------------------------------------------------------ sending

    byte[] Pack(byte type, Action<BinaryWriter> write)
    {
        MemoryStream ms = new MemoryStream();
        BinaryWriter w = new BinaryWriter(ms);
        w.Write(0);
        w.Write(type);
        write?.Invoke(w);
        w.Flush();
        byte[] buf = ms.ToArray();
        BitConverter.GetBytes(buf.Length - 4).CopyTo(buf, 0);
        return buf;
    }

    void RawSend(NetPeer p, byte[] buf)
    {
        if (p == null || p.Dead) return;
        try { p.Stream.Write(buf, 0, buf.Length); }
        catch { ClosePeer(p); }
    }

    public void SendToServer(byte type, Action<BinaryWriter> write = null)
    {
        if (mode == NetMode.Client) RawSend(server, Pack(type, write));
    }

    public void SendTo(int id, byte type, Action<BinaryWriter> write = null)
    {
        if (mode == NetMode.Host && peers.TryGetValue(id, out NetPeer p)) RawSend(p, Pack(type, write));
    }

    public void Broadcast(byte type, Action<BinaryWriter> write = null, int except = -1)
    {
        if (mode != NetMode.Host) return;
        byte[] buf = Pack(type, write);
        foreach (KeyValuePair<int, NetPeer> kv in peers)
            if (kv.Key != except) RawSend(kv.Value, buf);
    }

    void BroadcastLobby()
    {
        Broadcast(Msg.Lobby, w =>
        {
            w.Write((byte)PlayerIds.Count);
            foreach (int id in PlayerIds) w.Write(id);
        });
    }

    // ------------------------------------------------------------ update loop

    void Update()
    {
        if (mode == NetMode.Client)
        {
            if (connectError != null)
            {
                string err = connectError;
                Leave();
                Status = err;
                return;
            }
            if (connectedQueue.TryDequeue(out TcpClient c) && server == null)
            {
                server = new NetPeer { Id = 0, Tcp = c, Stream = c.GetStream() };
                c.SendTimeout = 2000;
                StartReader(server);
                Status = "Connected";
            }
        }

        if (!running) return;

        while (pendingAccepts.TryDequeue(out TcpClient acc)) HandleAccept(acc);

        int n = 0;
        while (n++ < 1000 && running && inbox.TryDequeue(out Incoming inc)) Handle(inc);

        if (mode == NetMode.Host && !InGame && bcast != null && Time.unscaledTime >= nextBcast)
        {
            nextBcast = Time.unscaledTime + 1f;
            try
            {
                byte[] data = Encoding.UTF8.GetBytes("SSHOOT1|" + PlayerIds.Count + "/" + MaxPlayers);
                bcast.Send(data, data.Length, new IPEndPoint(IPAddress.Broadcast, DiscoveryPort));
            }
            catch { }
        }
    }

    void HandleAccept(TcpClient c)
    {
        if (mode != NetMode.Host) { try { c.Close(); } catch { } return; }

        c.NoDelay = true;
        c.SendTimeout = 2000;
        int id = -1;
        if (!InGame)
            for (int i = 1; i < MaxPlayers; i++)
                if (!PlayerIds.Contains(i)) { id = i; break; }

        NetPeer p = new NetPeer { Id = id, Tcp = c, Stream = c.GetStream() };
        if (id < 0)
        {
            RawSend(p, Pack(Msg.Full, null));
            ClosePeer(p);
            return;
        }

        peers[id] = p;
        PlayerIds.Add(id);
        PlayerIds.Sort();
        StartReader(p);
        RawSend(p, Pack(Msg.Welcome, w => w.Write(id)));
        BroadcastLobby();
        LobbyChanged?.Invoke();
    }

    void Handle(Incoming inc)
    {
        if (inc.Data == null) { OnDisconnected(inc.From); return; }

        byte type = inc.Data[0];
        using (MemoryStream ms = new MemoryStream(inc.Data, 1, inc.Data.Length - 1))
        using (BinaryReader r = new BinaryReader(ms))
        {
            switch (type)
            {
                case Msg.Welcome:
                    MyId = r.ReadInt32();
                    Connected = true;
                    LobbyChanged?.Invoke();
                    break;
                case Msg.Lobby:
                    int count = r.ReadByte();
                    PlayerIds.Clear();
                    for (int i = 0; i < count; i++) PlayerIds.Add(r.ReadInt32());
                    LobbyChanged?.Invoke();
                    break;
                case Msg.Start:
                    InGame = true;
                    StopBrowsing();
                    SceneManager.LoadScene(GameScene);
                    break;
                case Msg.Full:
                    Leave();
                    Status = "Game is full or already started";
                    break;
                case Msg.PlayerLeft:
                    int left = r.ReadInt32();
                    PlayerIds.Remove(left);
                    PeerLeft?.Invoke(left);
                    break;
                default:
                    GameMessage?.Invoke(inc.From, type, r);
                    break;
            }
        }
    }

    void OnDisconnected(int id)
    {
        if (mode == NetMode.Host)
        {
            if (!peers.TryGetValue(id, out NetPeer p)) return;
            ClosePeer(p);
            peers.Remove(id);
            PlayerIds.Remove(id);
            if (InGame) Broadcast(Msg.PlayerLeft, w => w.Write(id));
            else BroadcastLobby();
            PeerLeft?.Invoke(id);
            LobbyChanged?.Invoke();
        }
        else if (mode == NetMode.Client)
        {
            bool inGame = InGame;
            Leave();
            Status = "Disconnected from host";
            if (inGame || SceneManager.GetActiveScene().name == GameScene) SceneManager.LoadScene(MenuScene);
        }
    }

    // ------------------------------------------------------------ threads / sockets

    void AcceptLoop()
    {
        TcpListener l = listener;
        while (true)
        {
            try { pendingAccepts.Enqueue(l.AcceptTcpClient()); }
            catch { break; }
        }
    }

    void StartReader(NetPeer p)
    {
        ConcurrentQueue<Incoming> q = inbox;
        Thread t = new Thread(() =>
        {
            try
            {
                byte[] hdr = new byte[4];
                while (true)
                {
                    ReadExact(p.Stream, hdr, 4);
                    int len = BitConverter.ToInt32(hdr, 0);
                    if (len < 1 || len > (1 << 20)) break;
                    byte[] buf = new byte[len];
                    ReadExact(p.Stream, buf, len);
                    q.Enqueue(new Incoming { From = p.Id, Data = buf });
                }
            }
            catch { }
            q.Enqueue(new Incoming { From = p.Id, Data = null });
        });
        t.IsBackground = true;
        t.Start();
    }

    static void ReadExact(Stream s, byte[] buf, int count)
    {
        int off = 0;
        while (off < count)
        {
            int n = s.Read(buf, off, count - off);
            if (n <= 0) throw new IOException("closed");
            off += n;
        }
    }

    static void ClosePeer(NetPeer p)
    {
        if (p == null) return;
        p.Dead = true;
        try { p.Tcp?.Close(); } catch { }
    }

    static string GetLocalIP()
    {
        try
        {
            using (Socket s = new Socket(AddressFamily.InterNetwork, SocketType.Dgram, ProtocolType.Udp))
            {
                s.Connect("8.8.8.8", 65530);
                return ((IPEndPoint)s.LocalEndPoint).Address.ToString();
            }
        }
        catch { return "127.0.0.1"; }
    }

    void OnDestroy()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        Leave();
        StopBrowsing();
        if (I == this) I = null;
    }
}
