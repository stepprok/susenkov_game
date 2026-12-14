using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Developer menu (F10). Funguje jen kdyz DevAccess.IsDeveloper (GitHub ucet stepprok / jnakol potvrzeny GitHubem).
/// Ostatni hraci: F10 nedela nic a menu se nikdy nevykresli.
/// </summary>
public class DevMenu : MonoBehaviour
{
    bool open;
    Rect win = new Rect(40, 40, 340, 560);
    string customMoney = "1000000";
    string customLevels = "1";
    string info = "";
    CursorLockMode prevLock;
    bool prevVisible;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Create()
    {
        if (FindFirstObjectByType<DevMenu>() != null) return;
        var go = new GameObject("DevMenu");
        DontDestroyOnLoad(go);
        go.AddComponent<DevMenu>();
    }

    void Update()
    {
        if (Keyboard.current == null) return;

        if (open && !DevAccess.IsDeveloper) { Close(); return; }   // odhlaseni = menu zmizi
        if (!Keyboard.current.f10Key.wasPressedThisFrame) return;
        if (!DevAccess.IsDeveloper) return;

        if (open) Close(); else Open();
    }

    void Open()
    {
        open = true;
        prevLock = Cursor.lockState;
        prevVisible = Cursor.visible;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    void Close()
    {
        if (!open) return;
        open = false;
        Cursor.lockState = prevLock == CursorLockMode.None ? CursorLockMode.Locked : prevLock;
        Cursor.visible = prevLock == CursorLockMode.None ? false : prevVisible;
    }

    void OnGUI()
    {
        if (!open || !DevAccess.IsDeveloper) return;
        win = GUILayout.Window(918273, win, Draw, "DEV MENU  (F10)");
    }

    void Draw(int id)
    {
        var inv = InventoryManager.Instance;
        var lm = LevelManager.Instance;
        var um = UpgradeManager.Instance;

        GUILayout.Label($"Penize: {(inv != null ? MoneyFormat.Short(inv.money) : "-")} $   Level: {(lm != null ? lm.currentLevel : 0)}");

        GUILayout.Label("Penize");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+1 tis.")) Money(1000f);
        if (GUILayout.Button("+1 mil.")) Money(1000000f);
        if (GUILayout.Button("+1 mld.")) Money(1000000000f);
        GUILayout.EndHorizontal();
        GUILayout.BeginHorizontal();
        customMoney = GUILayout.TextField(customMoney, GUILayout.Width(150));
        if (GUILayout.Button("Pridat")) { if (float.TryParse(customMoney, out float m)) Money(m); }
        if (GUILayout.Button("Vynulovat")) { if (inv != null) { inv.money = 0f; inv.UpdateUI(); } }
        GUILayout.EndHorizontal();

        GUILayout.Space(6);
        GUILayout.Label("Level (1 level = 1 upgrade)");
        GUILayout.BeginHorizontal();
        if (GUILayout.Button("+1")) Levels(1);
        if (GUILayout.Button("+5")) Levels(5);
        if (GUILayout.Button("+10")) Levels(10);
        customLevels = GUILayout.TextField(customLevels, GUILayout.Width(60));
        if (GUILayout.Button("Pridat")) { if (int.TryParse(customLevels, out int n)) Levels(n); }
        GUILayout.EndHorizontal();
        if (GUILayout.Button("Level 8 (zona 2)")) SetLevel(8);
        if (GUILayout.Button("Level 15 (zona 3)")) SetLevel(15);
        if (GUILayout.Button("Level 1")) SetLevel(1);

        GUILayout.Space(6);
        GUILayout.Label("Tovarna  (" + CookieProgress.Format(CookieProgress.Total) + " / " + CookieProgress.Format(CookieProgress.Goal) + " susenek)");
        if (GUILayout.Button("Odemknout tovarnu (level + 10k susenek)")) UnlockFactory();
        if (GUILayout.Button("+1000 susenek do postupu")) { CookieProgress.Add(1000); info = "+1000 susenek do postupu"; }

        GUILayout.Space(6);
        GUILayout.Label("Batoh / vybaveni");
        if (GUILayout.Button("+20 slotu batohu")) { if (inv != null) { inv.capacity += 20; inv.UpdateUI(); } }
        if (GUILayout.Button("Naplnit batoh susenkami")) FillCookies();
        if (GUILayout.Button("Odemknout vysavac + svitilnu")) Unlock();

        GUILayout.Space(6);
        GUILayout.Label(info);
        GUI.DragWindow();
    }

    void Money(float amount)
    {
        var inv = InventoryManager.Instance;
        if (inv == null) return;
        inv.AddMoney(amount);
        info = "+" + MoneyFormat.Short(amount) + " $";
    }

    void Levels(int add)
    {
        var lm = LevelManager.Instance;
        if (lm == null) return;
        lm.SetProgress(lm.TotalUpgradesBought + add);
        info = "Level " + lm.currentLevel;
    }

    void SetLevel(int level)
    {
        var lm = LevelManager.Instance;
        if (lm == null) return;
        lm.SetProgress(Mathf.Max(0, (level - 1) * Mathf.Max(1, lm.upgradesPerLevel)));
        info = "Level " + lm.currentLevel;
    }

    // splni obe podminky vstupu do tovarny: level z Teleporteru + cilovy pocet sebranych susenek
    void UnlockFactory()
    {
        var lm = LevelManager.Instance;
        var tp = FindFirstObjectByType<Teleporter>();
        int needLevel = tp != null ? tp.requiredLevel : 20;
        if (lm != null && lm.currentLevel < needLevel) SetLevel(needLevel);
        CookieProgress.Set(Mathf.Max(CookieProgress.Total, CookieProgress.Goal));
        info = "Tovarna odemcena";
    }

    void FillCookies()
    {
        var inv = InventoryManager.Instance;
        if (inv == null) return;
        int n = 0;
        while (inv.AddItem("Cookies")) { if (++n > 100000) break; }
        info = "+" + n + " susenek";
    }

    void Unlock()
    {
        var um = UpgradeManager.Instance;
        if (um == null) return;
        int[] lv = um.GetLevelsCopy();
        lv[(int)UpgradeId.Vacuum] = Mathf.Max(1, lv[(int)UpgradeId.Vacuum]);
        lv[(int)UpgradeId.Flashlight] = Mathf.Max(1, lv[(int)UpgradeId.Flashlight]);
        um.SetLevels(lv, 0);
        if (FlashlightController.Instance != null) FlashlightController.Instance.AddBattery();
        info = "Odemceno";
    }
}