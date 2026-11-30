using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using UnityEngine;

[Serializable]
public class SaveData
{
    public int version = 1;
    public string savedAt;

    public float[] playerPos = new float[3];
    public float playerYaw;

    public int playerLevel = 1;
    public float money;
    public int capacity;
    public int upgradeLevel;
    public List<string> items = new List<string>();
}

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;

    /// Nastav na true v hlavním menu u tlačítka "Pokračovat", než načteš scénu hry.
    public static bool LoadOnStart = false;

    [Header("Reference")]
    public Transform player;
    public BusStopManager busManager;

    [Header("Ukládání")]
    public string fileName = "save1.json";
    public float autosaveInterval = 60f;   // 0 = vypnuto
    public KeyCode quickSaveKey = KeyCode.F5;

    private string folder;
    private string FilePath => Path.Combine(folder, fileName);
    public bool HasSave => File.Exists(FilePath);

    void Awake()
    {
        Instance = this;
        folder = Path.Combine(Application.persistentDataPath, "Saves");
        Directory.CreateDirectory(folder);
    }

    void Start()
    {
        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p) player = p.transform;
        }
        if (busManager == null) busManager = FindFirstObjectByType<BusStopManager>();

        if (LoadOnStart && HasSave) StartCoroutine(LoadNextFrame());

        if (autosaveInterval > 0f)
            InvokeRepeating(nameof(Save), autosaveInterval, autosaveInterval);
    }

    // počká jeden frame, aby ostatní skripty stihly Awake/Start
    System.Collections.IEnumerator LoadNextFrame()
    {
        yield return null;
        Load();
        LoadOnStart = false;
    }

    void Update()
    {
        if (Input.GetKeyDown(quickSaveKey) && !PauseMenuUI.IsPaused) Save();
    }

    void OnApplicationQuit() { Save(); }

    // ------------------------------------------------ ULOŽIT
    public void Save()
    {
        if (player == null) return;

        var d = new SaveData();
        d.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        d.playerPos = new[] { player.position.x, player.position.y, player.position.z };
        d.playerYaw = player.eulerAngles.y;

        if (busManager) d.playerLevel = busManager.playerLevel;

        var inv = InventoryManager.Instance;
        if (inv != null)
        {
            d.money = inv.money;
            d.capacity = inv.capacity;
            d.items = ReadItems(inv);
        }

        var um = FindFirstObjectByType<UpgradeManager>();
        if (um != null) d.upgradeLevel = um.InventoryUpgradeLevel;

        try
        {
            // zapíše se do .tmp a pak přejmenuje, aby se save nepoškodil při pádu
            string tmp = FilePath + ".tmp";
            File.WriteAllText(tmp, JsonUtility.ToJson(d, true));
            if (File.Exists(FilePath)) File.Delete(FilePath);
            File.Move(tmp, FilePath);
            Debug.Log("Hra uložena: " + FilePath);
        }
        catch (Exception e)
        {
            Debug.LogError("Uložení selhalo: " + e.Message);
        }
    }

    // ------------------------------------------------ NAČÍST
    public bool Load()
    {
        if (!HasSave) { Debug.Log("Žádný save nenalezen."); return false; }

        SaveData d;
        try { d = JsonUtility.FromJson<SaveData>(File.ReadAllText(FilePath)); }
        catch (Exception e) { Debug.LogError("Načtení selhalo: " + e.Message); return false; }
        if (d == null) return false;

        // pozice hráče
        if (player != null)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = new Vector3(d.playerPos[0], d.playerPos[1], d.playerPos[2]);
            player.rotation = Quaternion.Euler(0f, d.playerYaw, 0f);
            if (cc) cc.enabled = true;
        }

        if (busManager) busManager.playerLevel = d.playerLevel;

        var inv = InventoryManager.Instance;
        if (inv != null)
        {
            inv.money = d.money;
            inv.capacity = d.capacity;
            WriteItems(inv, d.items);
        }

        Debug.Log("Hra načtena (uloženo " + d.savedAt + ")");
        return true;
    }

    public void DeleteSave()
    {
        if (HasSave) File.Delete(FilePath);
    }

    // ------------------------------------------------ BATOH (přes reflexi)
    // Nevím, jak se jmenuje seznam věcí v InventoryManageru, tak hledám
    // první List<string> s "item" v názvu (kromě cookieNames).
    FieldInfo FindItemsField(InventoryManager inv)
    {
        var flags = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
        FieldInfo fallback = null;
        foreach (var f in inv.GetType().GetFields(flags))
        {
            if (f.FieldType != typeof(List<string>)) continue;
            if (f.Name == "cookieNames") continue;
            if (f.Name.ToLower().Contains("item")) return f;
            if (fallback == null) fallback = f;
        }
        return fallback;
    }

    List<string> ReadItems(InventoryManager inv)
    {
        var f = FindItemsField(inv);
        if (f == null)
        {
            Debug.LogWarning("SaveManager: nenašel jsem seznam věcí v InventoryManageru, batoh se neuloží.");
            return new List<string>();
        }
        return new List<string>((List<string>)f.GetValue(inv));
    }

    void WriteItems(InventoryManager inv, List<string> items)
    {
        var f = FindItemsField(inv);
        if (f == null) return;
        var list = (List<string>)f.GetValue(inv);
        list.Clear();
        list.AddRange(items);
    }
}