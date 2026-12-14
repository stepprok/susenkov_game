using System;
using System.Collections.Generic;
using UnityEngine;
using TMPro;
using UnityEngine.InputSystem;

public enum UpgradeId { Backpack, FastHands, BigHands, Stamina /* nepoužité – index kvůli savům */, Vacuum, Flashlight, Battery }

[Serializable]
public class UpgradeDef
{
    public UpgradeId id;
    public string displayName;
    public float baseCost;
    public float costMultiplier = 1f;
    public int maxLevel;          // 0 = neomezeně
    public bool consumable;       // nepočítá se do levelu hráče (baterie)

    public UpgradeDef(UpgradeId id, string name, float cost, float mult, int max, bool consumable = false)
    {
        this.id = id; displayName = name; baseCost = cost; costMultiplier = mult;
        maxLevel = max; this.consumable = consumable;
    }
}

public class UpgradeManager : MonoBehaviour
{
    public static UpgradeManager Instance;

    [Header("UI Elementy")]
    public GameObject upgradeUI;
    public TextMeshProUGUI upgradeText;

    [Header("Vylepšení (pořadí = pořadí v menu)")]
    public List<UpgradeDef> upgrades = new List<UpgradeDef>
    {
        new UpgradeDef(UpgradeId.Backpack,   "Rozšíření batohu", 2f,   2f,   0),
        new UpgradeDef(UpgradeId.FastHands,  "Rychlé ruce",      5f,   2f,   5),
        new UpgradeDef(UpgradeId.BigHands,   "Větší ruce",       10f,  2.2f, 5),
        new UpgradeDef(UpgradeId.Vacuum,     "Vysavač na sušenky", 500f, 1f, 1),
        new UpgradeDef(UpgradeId.Flashlight, "Svítilna",         50f,  1f,   1),
        new UpgradeDef(UpgradeId.Battery,    "Baterie",          10f,  1f,   0, true),
    };

    [Header("Efekty")]
    public int slotsPerUpgrade = 20;
    public float pickupCooldownBase = 1.0f;
    public float pickupCooldownStep = 0.15f;
    public float pickupCooldownMin = 0.1f;

    private readonly int[] levels = new int[Enum.GetValues(typeof(UpgradeId)).Length];
    private bool isUpgradeMenuOpen;

    public IReadOnlyList<UpgradeDef> Defs => upgrades;
    public int SelectedIndex { get; private set; }
    /// <summary>Zvýší se při každé změně, UpgradeUI podle toho překresluje.</summary>
    public int Version { get; private set; }
    public string LastFailReason { get; private set; } = "";

    public event Action OnUpgradePurchased;
    public event Action OnPurchaseFailed;

    // ---- čtení stavu ----
    public int GetLevel(UpgradeId id) => levels[(int)id];
    public int InventoryUpgradeLevel => GetLevel(UpgradeId.Backpack);
    public bool HasVacuum => GetLevel(UpgradeId.Vacuum) > 0;
    public bool HasFlashlight => GetLevel(UpgradeId.Flashlight) > 0;
    public float PickupCooldown => Mathf.Max(pickupCooldownMin, pickupCooldownBase - pickupCooldownStep * GetLevel(UpgradeId.FastHands));
    public int PickupCount => 1 + GetLevel(UpgradeId.BigHands);

    /// <summary>Počet koupených upgradů (bez baterií) – pro kolečko levelu v UpgradeUI.</summary>
    public int TotalPurchased
    {
        get
        {
            int s = 0;
            foreach (var d in upgrades)
                if (!d.consumable) s += levels[(int)d.id];
            return s;
        }
    }

    public bool IsMaxed(int i)
    {
        var d = upgrades[i];
        return d.maxLevel > 0 && levels[(int)d.id] >= d.maxLevel;
    }

    public bool IsUnlocked(int i) => upgrades[i].id != UpgradeId.Battery || HasFlashlight;

    public float GetCost(int i)
    {
        var d = upgrades[i];
        return d.baseCost * Mathf.Pow(d.costMultiplier, levels[(int)d.id]);
    }

    public float GetCurrentUpgradeCost() => GetCost(IndexOf(UpgradeId.Backpack));

    public bool CanBuy(int i)
    {
        var inv = InventoryManager.Instance;
        return inv != null && !IsMaxed(i) && IsUnlocked(i) && inv.money >= GetCost(i);
    }

    private int IndexOf(UpgradeId id)
    {
        for (int i = 0; i < upgrades.Count; i++)
            if (upgrades[i].id == id) return i;
        return 0;
    }

    public string GetDescription(int i)
    {
        var inv = InventoryManager.Instance;
        int lvl = levels[(int)upgrades[i].id];
        switch (upgrades[i].id)
        {
            case UpgradeId.Backpack:
                int cap = inv != null ? inv.capacity : 0;
                return $"Kapacita {cap} → {cap + slotsPerUpgrade} slotů";
            case UpgradeId.FastHands:
                return IsMaxed(i)
                    ? $"Pauza mezi sběry {PickupCooldown:F2} s (max)"
                    : $"Pauza mezi sběry {PickupCooldown:F2} s → {Mathf.Max(pickupCooldownMin, pickupCooldownBase - pickupCooldownStep * (lvl + 1)):F2} s";
            case UpgradeId.BigHands:
                return $"Sebereš najednou {PickupCount} → {PickupCount + 1} sušenek";
            case UpgradeId.Vacuum:
                return "[V] vzít do ruky, drž LMB a vysávej";
            case UpgradeId.Flashlight:
                return "[T] zapnout/vypnout, obsahuje 1 baterii";
            case UpgradeId.Battery:
                int spare = FlashlightController.Instance != null ? FlashlightController.Instance.SpareBatteries : 0;
                return HasFlashlight
                    ? $"Zásoba {spare} ks, jedna svítí {(FlashlightController.Instance != null ? FlashlightController.Instance.batterySeconds : 0):F0} s"
                    : "Nejdřív kup svítilnu";
        }
        return "";
    }

    // ---- životní cyklus ----
    private void Awake()
    {
        if (Instance == null) Instance = this;
        else Destroy(gameObject);
    }

    private void Start()
    {
        if (upgradeUI != null) upgradeUI.SetActive(false);

        var p = GameObject.FindGameObjectWithTag("Player");
        GameObject host = p != null ? p : gameObject;
        if (FlashlightController.Instance == null) host.AddComponent<FlashlightController>();
        if (CookieVacuum.Instance == null) host.AddComponent<CookieVacuum>();
    }

    private void Update()
    {
        if (Keyboard.current == null) return;

        if (Keyboard.current.uKey.wasPressedThisFrame) ToggleUpgradeMenu();
        else if (isUpgradeMenuOpen && Keyboard.current.escapeKey.wasPressedThisFrame) CloseUpgradeMenu();

        if (!isUpgradeMenuOpen) return;

        if (Keyboard.current.downArrowKey.wasPressedThisFrame) Select((SelectedIndex + 1) % upgrades.Count);
        else if (Keyboard.current.upArrowKey.wasPressedThisFrame) Select((SelectedIndex - 1 + upgrades.Count) % upgrades.Count);

        if (Keyboard.current.enterKey.wasPressedThisFrame) BuySelected();
    }

    public void Select(int i)
    {
        SelectedIndex = Mathf.Clamp(i, 0, upgrades.Count - 1);
        Version++;
        UpdateUI();
    }

    public void ToggleUpgradeMenu()
    {
        isUpgradeMenuOpen = !isUpgradeMenuOpen;
        if (upgradeUI != null) upgradeUI.SetActive(isUpgradeMenuOpen);
        Cursor.lockState = isUpgradeMenuOpen ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = isUpgradeMenuOpen;
        if (isUpgradeMenuOpen) { Version++; UpdateUI(); }
    }

    public void CloseUpgradeMenu()
    {
        isUpgradeMenuOpen = false;
        if (upgradeUI != null) upgradeUI.SetActive(false);
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
    }

    // ---- nákup ----
    public void BuySelected() => Buy(SelectedIndex);
    public void BuyInventoryUpgrade() => Buy(IndexOf(UpgradeId.Backpack));

    public bool Buy(int i)
    {
        var inv = InventoryManager.Instance;
        if (inv == null || i < 0 || i >= upgrades.Count) return false;

        var d = upgrades[i];
        if (IsMaxed(i)) return Fail("Už máš koupeno");
        if (!IsUnlocked(i)) return Fail("Nejdřív kup svítilnu");
        if (!inv.SpendMoney(GetCost(i))) return Fail("Nemáš dost peněz");

        if (!d.consumable) levels[(int)d.id]++;

        switch (d.id)
        {
            case UpgradeId.Backpack:
                inv.capacity += slotsPerUpgrade;
                break;
            case UpgradeId.Flashlight:
            case UpgradeId.Battery:
                if (FlashlightController.Instance != null) FlashlightController.Instance.AddBattery();
                break;
        }

        if (!d.consumable && LevelManager.Instance != null)
            LevelManager.Instance.AddUpgradeProgress();

        Version++;
        inv.UpdateUI();
        UpdateUI();
        OnUpgradePurchased?.Invoke();
        return true;
    }

    private bool Fail(string reason)
    {
        LastFailReason = reason;
        OnPurchaseFailed?.Invoke();
        return false;
    }

    // ---- ukládání ----
    public int[] GetLevelsCopy() => (int[])levels.Clone();

    /// <summary>Používá SaveManager. legacyBackpack = starý save, který znal jen upgrade batohu.</summary>
    public void SetLevels(int[] src, int legacyBackpack)
    {
        Array.Clear(levels, 0, levels.Length);
        if (src != null && src.Length > 0)
            for (int i = 0; i < levels.Length && i < src.Length; i++)
                levels[i] = Mathf.Max(0, src[i]);
        else
            levels[(int)UpgradeId.Backpack] = Mathf.Max(0, legacyBackpack);

        Version++;
        UpdateUI();
    }

    /// <summary>
    /// Dev / cheat: nastaví celkový počet koupených upgradů tak, aby UpgradeUI
    /// (kolečko levelu z TotalPurchased) sedělo s LevelManagerem.
    /// Přebytek jde do batohu (neomezený level); maxované upgrady se naplní.
    /// </summary>
    public void DevForceProgress(int totalPurchased)
    {
        totalPurchased = Mathf.Max(0, totalPurchased);
        Array.Clear(levels, 0, levels.Length);

        int remaining = totalPurchased;

        // nejdřív maxni omezené ne-consumable upgrady (rychlé/velké ruce, vysavač, svítilna)
        foreach (var d in upgrades)
        {
            if (d.consumable) continue;
            if (d.id == UpgradeId.Backpack) continue;
            if (d.maxLevel <= 0) continue;

            int take = Mathf.Min(remaining, d.maxLevel);
            levels[(int)d.id] = take;
            remaining -= take;
        }

        // zbytek do batohu (maxLevel 0 = neomezeně) + dorovnej kapacitu inventáře
        levels[(int)UpgradeId.Backpack] = remaining;

        var inv = InventoryManager.Instance;
        if (inv != null)
        {
            // výchozí kapacita + sloty za každý level batohu
            int baseCap = 20;
            inv.capacity = baseCap + levels[(int)UpgradeId.Backpack] * slotsPerUpgrade;
            inv.UpdateUI();
        }

        Version++;
        UpdateUI();
        OnUpgradePurchased?.Invoke();
    }

    private void UpdateUI()
    {
        if (upgradeText == null || InventoryManager.Instance == null) return;
        var sb = new System.Text.StringBuilder();
        sb.Append("<b>--- VYLEPŠENÍ ---</b>\n");
        sb.Append($"Moje peníze: <b>{InventoryManager.Instance.money:F2} $</b>\n\n");
        for (int i = 0; i < upgrades.Count; i++)
        {
            string price = IsMaxed(i) ? "KOUPENO" : $"{GetCost(i):F2} $";
            string line = $"{upgrades[i].displayName} - {price}\n   {GetDescription(i)}";
            sb.Append(i == SelectedIndex ? $"<color=yellow>> {line}</color>\n" : $"  {line}\n");
        }
        sb.Append("\n<size=80%><i>[↑/↓] vybrat  [ENTER] koupit  [U / ESC] zavřít</i></size>");
        upgradeText.text = sb.ToString();
    }
}