using System.Collections.Generic;
using UnityEngine;

// All players that enemies can target (the local player and remote player copies).
public static class NetTargets
{
    static readonly List<Transform> all = new List<Transform>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void Reset() { all.Clear(); }

    public static void Add(Transform t) { if (t && !all.Contains(t)) all.Add(t); }
    public static void Remove(Transform t) { all.Remove(t); }

    public static int Count
    {
        get
        {
            all.RemoveAll(t => !t);
            return all.Count;
        }
    }

    public static Transform Nearest(Vector3 from)
    {
        Transform best = null;
        float bestDist = float.MaxValue;
        for (int i = all.Count - 1; i >= 0; i--)
        {
            Transform t = all[i];
            if (!t) { all.RemoveAt(i); continue; }
            float d = (t.position - from).sqrMagnitude;
            if (d < bestDist) { bestDist = d; best = t; }
        }
        return best;
    }
}
