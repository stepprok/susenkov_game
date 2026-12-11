using System;
using System.Collections.Generic;
using UnityEngine;

// ============================================================
//  CookieWorldSaver - ukládá sušenky ve světě (rozmetané i spadnuté)
//  do tvého stávajícího SaveData / SaveManageru.
//  Sušenky se hledají podle tagu (výchozí "Cookie").
// ============================================================

[Serializable]
public class CookieSave
{
    public string id;        // ID sušenky ze scény; prázdné = dynamická (spadnutá)
    public Vector3 pos;
    public Quaternion rot;
    public Vector3 vel;
}

/// <summary>Přidává se sušenkám automaticky (podle tagu), není třeba nic nastavovat ručně.</summary>
public class TrackedCookie : MonoBehaviour
{
    public static readonly List<TrackedCookie> All = new List<TrackedCookie>();

    public string id = "";
    public bool fromScene;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics() { All.Clear(); }

    void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    void OnDisable() { All.Remove(this); }
}

public static class CookieWorldSaver
{
    static string cookieTag = "Cookie";
    static bool ready;

    /// <summary>Volá se jednou ze SaveManager.Start (před načtením savu).</summary>
    public static void Init(string tag)
    {
        cookieTag = tag;
        ready = Register(true);
        Debug.Log("[Save/Sušenky] Init: nalezeno sušenek s tagem '" + tag + "': " + TrackedCookie.All.Count + (ready ? "" : "  (TAG NEEXISTUJE)"));
    }

    // Přidá TrackedCookie všem sušenkám s tagem, které ho ještě nemají.
    // fromScene = true: sušenky umístěné ve scéně (stabilní ID z názvu a pozice)
    // fromScene = false: nové sušenky za běhu (spadnuté)
    // Vrací false, pokud tag neexistuje.
    static bool Register(bool fromScene)
    {
        if (string.IsNullOrEmpty(cookieTag)) return false;

        GameObject[] found;
        try { found = GameObject.FindGameObjectsWithTag(cookieTag); }
        catch (UnityException)
        {
            Debug.LogWarning("[Save] Tag '" + cookieTag + "' neexistuje, sušenky se neukládají. Vytvoř ho (Tags & Layers).");
            return false;
        }

        var used = new HashSet<string>();
        foreach (var c in TrackedCookie.All) if (c != null && !string.IsNullOrEmpty(c.id)) used.Add(c.id);

        foreach (var go in found)
        {
            if (go.GetComponent<TrackedCookie>() != null) continue;
            var tc = go.AddComponent<TrackedCookie>();
            tc.fromScene = fromScene;
            if (!fromScene) continue;

            Vector3 p = go.transform.position;
            string baseId = "c_" + go.name + "_" + Mathf.RoundToInt(p.x * 100) + "_" +
                            Mathf.RoundToInt(p.y * 100) + "_" + Mathf.RoundToInt(p.z * 100);
            string final = baseId;
            int n = 1;
            while (!used.Add(final)) final = baseId + "_" + (n++);
            tc.id = final;
        }
        return true;
    }

    // ------------------------------------------------ ULOŽIT
    public static void Capture(SaveData d)
    {
        if (!ready) return;                       // Init neproběhl / tag neexistuje -> nic nepřepisovat
        if (!Register(false)) return;             // zachytí nové spadnuté sušenky

        d.cookies = new List<CookieSave>();
        foreach (var c in TrackedCookie.All)
        {
            if (c == null) continue;
            var rb = c.GetComponent<Rigidbody>();
            d.cookies.Add(new CookieSave
            {
                id = c.fromScene ? c.id : "",
                pos = c.transform.position,
                rot = c.transform.rotation,
                vel = rb != null && !rb.isKinematic ? rb.linearVelocity : Vector3.zero
            });
        }
        d.hasCookies = true;
        int sc = 0; foreach (var c in d.cookies) if (!string.IsNullOrEmpty(c.id)) sc++;
        Debug.Log("[Save/Sušenky] Uloženo: " + d.cookies.Count + " (ze scény " + sc + ", spadnutých " + (d.cookies.Count - sc) + ")");
    }

    // ------------------------------------------------ NAČÍST
    public static void Restore(SaveData d, GameObject prefab)
    {
        if (!ready || !d.hasCookies || d.cookies == null) return;   // starý save bez sušenek: nic nemazat

        var scene = new Dictionary<string, TrackedCookie>();
        var dynamicOnes = new List<TrackedCookie>();
        foreach (var c in new List<TrackedCookie>(TrackedCookie.All))
        {
            if (c == null) continue;
            if (c.fromScene && !string.IsNullOrEmpty(c.id)) scene[c.id] = c;
            else dynamicOnes.Add(c);
        }

        // Bez prefabu jen přesuneme existující a nic nemažeme ani nevytváříme (nic se neztratí)
        bool canSpawn = prefab != null;
        if (!canSpawn)
            Debug.LogWarning("[Save] SaveManager nemá nastavený Cookie Prefab, spadnuté sušenky se neobnoví.");

        int moved = 0, spawned = 0, removed = 0;
        Debug.Log("[Save/Sušenky] Načítám: v savu " + d.cookies.Count + ", teď ve scéně " + scene.Count + " + " + dynamicOnes.Count +
                  " dynamických, prefab: " + (prefab ? prefab.name : "CHYBÍ") +
                  (prefab != null && prefab.scene.IsValid() ? "  (POZOR: je to objekt ve scéně, ne prefab z Projectu!)" : ""));
        var kept = new HashSet<string>();
        if (canSpawn) foreach (var c in dynamicOnes) if (c != null) UnityEngine.Object.Destroy(c.gameObject);

        foreach (var s in d.cookies)
        {
            if (!string.IsNullOrEmpty(s.id) && scene.TryGetValue(s.id, out var existing))
            {
                Apply(existing.gameObject, s);
                kept.Add(s.id);
                moved++;
            }
            else if (canSpawn)
            {
                var go = UnityEngine.Object.Instantiate(prefab, s.pos, s.rot);
                var tc = go.GetComponent<TrackedCookie>() ?? go.AddComponent<TrackedCookie>();
                tc.fromScene = false;
                Apply(go, s);
                spawned++;
            }
        }

        // Sušenky ze scény, které v savu nejsou = už byly sebrané
        if (canSpawn)
            foreach (var kv in scene)
                if (!kept.Contains(kv.Key) && kv.Value != null)
                {
                    UnityEngine.Object.Destroy(kv.Value.gameObject);
                    removed++;
                }
        Debug.Log("[Save/Sušenky] Hotovo: přesunuto " + moved + ", znovu vytvořeno " + spawned + ", smazáno (už sebrané) " + removed);
    }

    static void Apply(GameObject go, CookieSave s)
    {
        go.transform.SetPositionAndRotation(s.pos, s.rot);
        var rb = go.GetComponent<Rigidbody>();
        if (rb != null && !rb.isKinematic) rb.linearVelocity = s.vel;
    }
}