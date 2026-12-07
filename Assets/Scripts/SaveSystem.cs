using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class SaveData
{
    public int version = 3;
    public string savedAt;

    // hráč
    public float[] playerPos = new float[3];
    public float playerYaw;

    // inventář
    public float money;
    public int capacity = 20;
    public List<string> items = new List<string>();

    // upgrady a level
    public int upgradeLevel;          // starý formát (jen batoh)
    public int[] upgradeLevels;       // nový formát (všechny upgrady)
    public int totalUpgradesBought;
    public int currentLevel = 1;
    public int busPlayerLevel = 1;

    // svítilna
    public float flashCharge;
    public int flashSpare;

    // čas a počasí
    public bool hasClock;
    public float timeOfDay = 8f;
    public int day = 1;
    public bool hasWeather;
    public int weather;

    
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
    public Key quickSaveKey = Key.F5;
    public bool saveOnQuit = true;

    private string folder;
    private bool loading;
    private string FilePath => Path.Combine(folder, PlayerProfile.SaveFileName);
    public bool HasSave => File.Exists(FilePath);

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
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
        else LoadOnStart = false;

        if (autosaveInterval > 0f)
            InvokeRepeating(nameof(Save), autosaveInterval, autosaveInterval);
    }

    // Počká jeden frame, aby ostatní skripty stihly Awake/Start
    System.Collections.IEnumerator LoadNextFrame()
    {
        loading = true;
        yield return null;
        Load();
        LoadOnStart = false;
        loading = false;
    }

    void Update()
    {
        if (Keyboard.current != null &&
            Keyboard.current[quickSaveKey].wasPressedThisFrame &&
            !PauseMenuUI.IsPaused)
            Save();
    }

    void OnApplicationQuit()
    {
        if (saveOnQuit) Save();
    }

    // ------------------------------------------------ ULOŽIT
    public void Save()
    {
        // během načítání neukládáme, aby se nepřepsal save výchozími hodnotami
        if (loading || player == null) return;

        var d = new SaveData();
        d.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");

        d.playerPos = new[] { player.position.x, player.position.y, player.position.z };
        d.playerYaw = player.eulerAngles.y;

        if (busManager) d.busPlayerLevel = busManager.playerLevel;

        var inv = InventoryManager.Instance;
        if (inv != null)
        {
            d.money = inv.money;
            d.capacity = inv.capacity;
            d.items = new List<string>(inv.items);
        }

        var um = UpgradeManager.Instance;
        if (um != null)
        {
            d.upgradeLevel = um.InventoryUpgradeLevel;   // kvůli starším verzím savu
            d.upgradeLevels = um.GetLevelsCopy();
        }

        var fl = FlashlightController.Instance;
        if (fl != null)
        {
            d.flashCharge = fl.Charge;
            d.flashSpare = fl.SpareBatteries;
        }

        var lm = LevelManager.Instance;
        if (lm != null)
        {
            d.totalUpgradesBought = lm.TotalUpgradesBought;
            d.currentLevel = lm.currentLevel;
        }

        var clock = ClockSystem.Instance;
        if (clock != null)
        {
            d.hasClock = true;
            d.timeOfDay = clock.TimeOfDay;
            d.day = clock.Day;
        }

        var ws = WeatherSystem.Instance;
        if (ws != null)
        {
            d.hasWeather = true;
            d.weather = (int)ws.Current;
        }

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
        if (player != null && d.playerPos != null && d.playerPos.Length == 3)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            player.position = new Vector3(d.playerPos[0], d.playerPos[1], d.playerPos[2]);
            player.rotation = Quaternion.Euler(0f, d.playerYaw, 0f);
            if (cc) cc.enabled = true;
        }

        if (busManager) busManager.playerLevel = d.busPlayerLevel;

        // inventář
        var inv = InventoryManager.Instance;
        if (inv != null)
        {
            inv.money = d.money;
            inv.capacity = Mathf.Max(d.capacity, 1);
            inv.items.Clear();
            if (d.items != null) inv.items.AddRange(d.items);
            inv.UpdateUI();
        }

        // upgrady (nový formát, nebo starý save s jen batohem)
        var um = UpgradeManager.Instance;
        if (um != null) um.SetLevels(d.upgradeLevels, d.upgradeLevel);

        // svítilna
        var fl = FlashlightController.Instance;
        if (fl != null) fl.Restore(d.flashCharge, d.flashSpare);

        // level
        var lm = LevelManager.Instance;
        if (lm != null) lm.SetProgress(d.totalUpgradesBought);

        // čas
        var clock = ClockSystem.Instance;
        if (clock != null && d.hasClock)
        {
            clock.SetDay(d.day);
            clock.SetTime(Mathf.FloorToInt(d.timeOfDay),
                          Mathf.FloorToInt((d.timeOfDay - Mathf.Floor(d.timeOfDay)) * 60f));
        }

        // počasí
        var ws = WeatherSystem.Instance;
        if (ws != null && d.hasWeather)
            ws.SetWeather((WeatherType)d.weather, true);

        Debug.Log("Hra načtena (uloženo " + d.savedAt + ")");
        return true;
    }

    public void DeleteSave()
    {
        if (HasSave) File.Delete(FilePath);
    }
}