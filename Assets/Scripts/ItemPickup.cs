using System.Collections.Generic;
using UnityEngine;

public class ItemPickup : MonoBehaviour
{
    public string itemName = "Cookies";
    public float pickupDistance = 3.0f;
    [Tooltip("Do jaké vzdálenosti od kliknuté sušenky se berou další (Větší ruce).")]
    public float multiPickupRadius = 2.0f;

    private static Transform playerTransform;
    private static float nextPickupTime;
    private static float lastCooldown;

    /// <summary>0 = cooldown prave zacal, 1 = muzu sbirat (pro kolecko v HUD).</summary>
    public static float CooldownProgress =>
        lastCooldown <= 0f ? 1f : Mathf.Clamp01(1f - (nextPickupTime - Time.time) / lastCooldown);
    private static float lastSoundTime;
    private static readonly List<ItemPickup> all = new List<ItemPickup>();
    public static IReadOnlyList<ItemPickup> All => all;

    private bool collected;

    private void OnEnable() { all.Add(this); }
    private void OnDisable() { all.Remove(this); }

    private void Start()
    {
        if (playerTransform == null)
        {
            GameObject player = GameObject.FindGameObjectWithTag("Player");
            if (player != null) playerTransform = player.transform;
        }
    }

    private void OnMouseDown()
    {
        if (playerTransform == null || collected) return;
        if (Time.time < nextPickupTime) return; // Rychlé ruce: pauza mezi sběry

        if ((playerTransform.position - transform.position).sqrMagnitude > pickupDistance * pickupDistance)
        {
            Debug.Log("Jsi příliš daleko od sušenky!");
            return;
        }

        var um = UpgradeManager.Instance;
        int count = um != null ? um.PickupCount : 1;       // Větší ruce
        float cooldown = um != null ? um.PickupCooldown : 0f;

        var targets = new List<ItemPickup> { this };

        if (count > 1)
        {
            var candidates = new List<ItemPickup>();
            float r2 = multiPickupRadius * multiPickupRadius;
            float d2 = pickupDistance * pickupDistance;
            foreach (var p in all)
            {
                if (p == this || p.collected || p.itemName != itemName) continue;
                if ((p.transform.position - transform.position).sqrMagnitude > r2) continue;
                if ((p.transform.position - playerTransform.position).sqrMagnitude > d2) continue;
                candidates.Add(p);
            }
            Vector3 origin = transform.position;
            candidates.Sort((a, b) =>
                (a.transform.position - origin).sqrMagnitude.CompareTo((b.transform.position - origin).sqrMagnitude));
            for (int i = 0; i < candidates.Count && targets.Count < count; i++) targets.Add(candidates[i]);
        }

        int picked = 0;
        foreach (var t in targets)
        {
            if (!t.TryCollect(picked == 0)) break; // déšť sušenek jen jednou
            picked++;
        }

        if (picked > 0) { nextPickupTime = Time.time + cooldown; lastCooldown = cooldown; }
    }

    /// <summary>Přidá do inventáře a zničí objekt. Používá i vysavač.</summary>
    public bool TryCollect(bool triggerRain)
    {
        if (collected || InventoryManager.Instance == null) return false;
        if (!InventoryManager.Instance.AddItem(itemName)) return false;

        collected = true;

        // při sebrání více sušenek najednou zazní zvuk jen jednou
        if (Time.unscaledTime - lastSoundTime > 0.08f)
        {
            lastSoundTime = Time.unscaledTime;
            SFX.Susenka();
        }

        if (triggerRain && CookieSpawner.Instance != null)
        {
            Vector3 pos = playerTransform != null ? playerTransform.position : transform.position;
            CookieSpawner.Instance.TriggerCookieRain(pos);
        }

        Destroy(gameObject);
        return true;
    }
}
