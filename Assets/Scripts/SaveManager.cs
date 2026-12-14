using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;

[Serializable]
public class SaveData
{
    public int version = 4;
    public string savedAt;

    // čí je to save (jen pro čitelnost souboru)
    public string profileName;
    public string provider;

    // hráč
    public bool hasPosition;          // false = pozice se neuložila, při načtení se nepoužije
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
    public int cookiesCollected;      // celkem sebraných sušenek (postup do továrny)

    // svítilna
    public float flashCharge;
    public int flashSpare;

    // čas a počasí
    public bool hasClock;
    public float timeOfDay = 8f;
    public int day = 1;
    public bool hasWeather;
    public int weather;

    // sušenky ve světě (rozmetané i spadnuté)
    public bool hasCookies;           // false = starý save bez sušenek, při načtení se sušenky nemění
    public List<CookieSave> cookies = new List<CookieSave>();
    /// <summary>True = déšť sušenek už proběhl, po načtení se znovu nespustí.</summary>
    public bool cookieRainTriggered;

    // questy
    public bool hasQuests;            // false = starý save bez questů
    public List<QuestManager.QuestProgress> quests = new List<QuestManager.QuestProgress>();
}

public class SaveManager : MonoBehaviour
{
    public static SaveManager Instance;

    /// Nastav na true v hlavním menu u tlačítka "Pokračovat", než načteš scénu hry.
    public static bool LoadOnStart = false;

    /// Nastaví MainMenuManager.PlayGame ("Nová hra"). Jen tehdy se smí začít od nuly, i když save existuje.
    public static bool NewGameRequested = false;

    [Header("Reference")]
    public Transform player;
    public BusStopManager busManager;

    [Header("Sušenky")]
    [Tooltip("Prefab sušenky, z něj se po načtení znovu vytvoří spadnuté sušenky.")]
    public GameObject cookiePrefab;
    [Tooltip("Tag, který mají sušenky ve scéně i prefab.")]
    public string cookieTag = "Cookie";

    [Header("Ukládání")]
    public float autosaveInterval = 60f;   // 0 = vypnuto
    public Key quickSaveKey = Key.F5;
    public bool saveOnQuit = true;
    [Tooltip("Vypisovat do konzole, kam a kdy se ukládá (pro hledání chyb).")]
    public bool verbose = true;

    private bool loading;
    private bool warnedNoPlayer;

    // vždy podle aktuálního profilu: <persistentDataPath>/Data/<provider>_<nick>.sav (šifrovaný)
    private string FilePath => PlayerProfile.SavePath;
    private string BackupPath => FilePath + ".bak";
    public bool HasSave => File.Exists(FilePath) || File.Exists(BackupPath);

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    void Start()
    {
        ImportPlainJson();   // jen editor / development build
        ResolvePlayer();
        CookieWorldSaver.Init(cookieTag);   // najde sušenky ve scéně, ještě před načtením savu
        if (busManager == null) busManager = FindFirstObjectByType<BusStopManager>();

        Log("Aktivní. Profil: " + (PlayerProfile.IsSet ? PlayerProfile.Provider + "/" + PlayerProfile.Nickname : "host")
            + "  |  soubor: " + FilePath + "  |  existuje: " + HasSave);

        // POJISTKA: save existuje a nikdo vědomě nezačal novou hru (např. scéna spuštěná přímo
        // v editoru) -> načíst, jinak by ho autosave přepsal prázdnou hrou.
        if (HasSave && (LoadOnStart || !NewGameRequested)) StartCoroutine(LoadNextFrame());
        LoadOnStart = false;
        NewGameRequested = false;

        if (autosaveInterval > 0f)
            InvokeRepeating(nameof(Save), autosaveInterval, autosaveInterval);
    }

    // Počká jeden frame, aby ostatní skripty stihly Awake/Start
    IEnumerator LoadNextFrame()
    {
        loading = true;
        yield return null;
        try { Load(); }
        catch (Exception e) { Debug.LogException(e); }
        // bez ohledu na chybu se ukládání zase povolí (dřív zůstalo zablokované navždy)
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

    // WebGL / mobil: tohle se volá při skrytí karty nebo aplikace, OnApplicationQuit tam nechodí
    void OnApplicationPause(bool paused)
    {
        if (paused) Save();
    }

    // ------------------------------------------------ POMOCNÉ
    void Log(string s) { if (verbose) Debug.Log("[Save] " + s); }

    // Každá část se ukládá/načítá zvlášť: když jeden systém spadne, ostatní se zpracují dál.
    static void Section(string name, Action a)
    {
        try { a(); }
        catch (Exception e) { Debug.LogError("[Save] Část '" + name + "' selhala: " + e); }
    }

    // Player se hledá i později a i mezi vypnutými objekty (dřív se hledal jen jednou ve Start).
    Transform ResolvePlayer()
    {
        if (player != null) return player;

        var p = GameObject.FindGameObjectWithTag("Player");
        if (p != null) { player = p.transform; return player; }

        foreach (var t in FindObjectsByType<Transform>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (t.CompareTag("Player")) { player = t; return player; }

        return null;
    }

    // čte se přes SaveFile: soubor se dešifruje a ověří, upravený nebo cizí save vrátí null
    static SaveData ReadFile(string path) => SaveFile.Read(path);

    SaveData ReadWithBackup()
    {
        var d = ReadFile(FilePath);
        if (d != null) return d;

        d = ReadFile(BackupPath);
        if (d != null) Debug.LogWarning("[Save] Hlavní soubor chybí nebo je poškozený, použita záloha: " + BackupPath);
        return d;
    }

    // ------------------------------------------------ ULOŽIT
    public void Save()
    {
        // během načítání neukládáme, aby se nepřepsal save výchozími hodnotami
        if (loading) { Log("Ukládání přeskočeno: právě se načítá."); return; }

        // vychází se z už uloženého souboru: systém, který teď chybí, tak nepřepíše staré hodnoty výchozími
        SaveData d = ReadFile(FilePath) ?? new SaveData();
        d.version = 4;
        d.savedAt = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss");
        d.profileName = PlayerProfile.IsSet ? PlayerProfile.Nickname : "host";
        d.provider = PlayerProfile.Provider;

        Section("hráč", () =>
        {
            var p = ResolvePlayer();
            if (p == null)
            {
                if (!warnedNoPlayer)
                {
                    warnedNoPlayer = true;
                    Debug.LogWarning("[Save] Nenašel jsem hráče (objekt s tagem Player), pozice se neukládá. " +
                                     "Nastav tag Player nebo přetáhni hráče do pole Player u SaveManageru.");
                }
                return;
            }
            d.hasPosition = true;
            d.playerPos = new[] { p.position.x, p.position.y, p.position.z };
            d.playerYaw = p.eulerAngles.y;
        });

        Section("autobus", () =>
        {
            if (busManager) d.busPlayerLevel = busManager.playerLevel;
        });

        Section("inventář", () =>
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return;
            d.money = inv.money;
            d.capacity = inv.capacity;
            d.items = new List<string>(inv.items);
        });

        Section("upgrady", () =>
        {
            var um = UpgradeManager.Instance;
            if (um == null) return;
            d.upgradeLevel = um.InventoryUpgradeLevel;   // kvůli starším verzím savu
            d.upgradeLevels = um.GetLevelsCopy();
        });

        Section("svítilna", () =>
        {
            var fl = FlashlightController.Instance;
            if (fl == null) return;
            d.flashCharge = fl.Charge;
            d.flashSpare = fl.SpareBatteries;
        });

        Section("level", () =>
        {
            var lm = LevelManager.Instance;
            if (lm == null) return;
            d.totalUpgradesBought = lm.TotalUpgradesBought;
            d.currentLevel = lm.currentLevel;
        });

        Section("postup sušenek", () => d.cookiesCollected = CookieProgress.Total);

        Section("čas", () =>
        {
            var clock = ClockSystem.Instance;
            if (clock == null) return;
            d.hasClock = true;
            d.timeOfDay = clock.TimeOfDay;
            d.day = clock.Day;
        });

        Section("počasí", () =>
        {
            var ws = WeatherSystem.Instance;
            if (ws == null) return;
            d.hasWeather = true;
            d.weather = (int)ws.Current;
        });

        Section("sušenky", () => CookieWorldSaver.Capture(d));

        Section("déšť sušenek", () =>
        {
            var cs = CookieSpawner.Instance;
            if (cs != null) d.cookieRainTriggered = cs.IsTriggered;
        });

        Section("questy", () =>
        {
            if (QuestManager.Instance != null)
                QuestManager.Instance.CaptureTo(d);
        });

        WriteFile(d);
    }

    void WriteFile(SaveData d)
    {
        try
        {
            string path = FilePath;
            Directory.CreateDirectory(Path.GetDirectoryName(path));

            // POJISTKA: existující save, který nejde přečíst, se nikdy nepřepíše bez kopie
            if (File.Exists(path) && ReadFile(path) == null)
            {
                string broken = path + ".broken-" + DateTime.Now.ToString("yyyyMMdd-HHmmss");
                File.Copy(path, broken, true);
                Debug.LogWarning("[Save] Save nešel přečíst, zkopírován do " + broken + " (nic se neztratí).");
            }

            // zapíše se do .tmp a pak přejmenuje, aby se save nepoškodil při pádu
            string tmp = path + ".tmp";
            File.WriteAllBytes(tmp, SaveFile.Pack(d));   // šifrovaně

            // záloha předchozího savu (jen když je čitelný, ať se dobrá záloha nepřepíše rozbitým souborem)
            if (File.Exists(path) && ReadFile(path) != null)
                File.Copy(path, path + ".bak", true);

            if (File.Exists(path)) File.Delete(path);
            File.Move(tmp, path);
            Log("Hra uložena: " + path);
        }
        catch (Exception e)
        {
            Debug.LogError("[Save] Uložení selhalo (" + FilePath + "): " + e);
        }
    }

    // ------------------------------------------------ NAČÍST
    public bool Load()
    {
        var d = ReadWithBackup();
        if (d == null) { Log("Žádný čitelný save: " + FilePath); return false; }

        Section("hráč", () =>
        {
            var p = ResolvePlayer();
            bool usePos = d.hasPosition || d.version < 4;   // starší savy měly pozici vždy
            if (p == null || !usePos || d.playerPos == null || d.playerPos.Length != 3) return;

            var cc = p.GetComponent<CharacterController>();
            if (cc) cc.enabled = false;
            try
            {
                p.position = new Vector3(d.playerPos[0], d.playerPos[1], d.playerPos[2]);
                p.rotation = Quaternion.Euler(0f, d.playerYaw, 0f);
            }
            finally
            {
                if (cc) cc.enabled = true;
            }
        });

        Section("autobus", () =>
        {
            if (busManager) busManager.playerLevel = d.busPlayerLevel;
        });

        Section("inventář", () =>
        {
            var inv = InventoryManager.Instance;
            if (inv == null) return;
            inv.money = d.money;
            inv.capacity = Mathf.Max(d.capacity, 1);
            inv.items.Clear();
            if (d.items != null) inv.items.AddRange(d.items);
            inv.UpdateUI();
        });

        // upgrady (nový formát, nebo starý save s jen batohem)
        Section("upgrady", () =>
        {
            var um = UpgradeManager.Instance;
            if (um != null) um.SetLevels(d.upgradeLevels, d.upgradeLevel);
        });

        Section("svítilna", () =>
        {
            var fl = FlashlightController.Instance;
            if (fl != null) fl.Restore(d.flashCharge, d.flashSpare);
        });

        Section("level", () =>
        {
            var lm = LevelManager.Instance;
            if (lm != null) lm.SetProgress(d.totalUpgradesBought);
        });

        Section("postup sušenek", () => CookieProgress.Set(d.cookiesCollected));

        Section("čas", () =>
        {
            var clock = ClockSystem.Instance;
            if (clock == null || !d.hasClock) return;
            clock.SetDay(d.day);
            clock.SetTime(Mathf.FloorToInt(d.timeOfDay),
                          Mathf.FloorToInt((d.timeOfDay - Mathf.Floor(d.timeOfDay)) * 60f));
        });

        Section("počasí", () =>
        {
            var ws = WeatherSystem.Instance;
            if (ws != null && d.hasWeather) ws.RestoreWeather((WeatherType)d.weather);
        });

        Section("sušenky", () => CookieWorldSaver.Restore(d, cookiePrefab));

        Section("déšť sušenek", () =>
        {
            var cs = CookieSpawner.Instance;
            if (cs != null)
                cs.RestoreAfterLoad(d.cookieRainTriggered);
        });

        Section("questy", () =>
        {
            if (QuestManager.Instance != null)
                QuestManager.Instance.RestoreFrom(d);
        });

        Log("Hra načtena (uloženo " + d.savedAt + ", profil " + d.profileName + ")");
        return true;
    }

    /// <summary>"Smazání" savu: soubor se nemaže, jen přesune do Data/Archiv (jde ho vrátit).</summary>
    public void DeleteSave() => ArchiveSave();

    public static void ArchiveSave()
    {
        try
        {
            string path = PlayerProfile.SavePath;
            string dir = Path.Combine(PlayerProfile.DataFolder, "Archiv");
            string stamp = DateTime.Now.ToString("yyyyMMdd-HHmmss");
            foreach (var f in new[] { path, path + ".bak" })
            {
                if (!File.Exists(f)) continue;
                Directory.CreateDirectory(dir);
                File.Move(f, Path.Combine(dir, Path.GetFileName(f) + "." + stamp));
            }
            Debug.Log("[Save] Starý save přesunut do " + dir);
        }
        catch (Exception e) { Debug.LogError("[Save] Archivace selhala: " + e.Message); }
    }

    // ------------------------------------------------ PRO TESTOVÁNÍ (pravý klik na komponentu v inspektoru)
    [ContextMenu("Uložit teď")] void CtxSave() => Save();

    /// <summary>Převede save na nové jméno účtu (GitHub přejmenování), ať progres nezmizí.</summary>
    public static void MigrateProfile(string oldNick, string oldProvider, string newNick, string newProvider)
    {
        try
        {
            string savedNick = PlayerProfile.Nickname, savedProv = PlayerProfile.Provider;
            PlayerProfile.Nickname = oldNick; PlayerProfile.Provider = oldProvider;
            string oldPath = PlayerProfile.SavePath;
            SaveData d = File.Exists(oldPath) ? SaveFile.Read(oldPath) : null;
            PlayerProfile.Nickname = newNick; PlayerProfile.Provider = newProvider;
            string newPath = PlayerProfile.SavePath;
            if (d != null && !File.Exists(newPath))
            {
                File.WriteAllBytes(newPath, SaveFile.Pack(d)); // zašifrovat pod novým jménem
                Debug.Log("[Save] Save převeden na nové jméno: " + newPath + " (starý zůstává jako záloha)");
            }
            PlayerProfile.Nickname = savedNick; PlayerProfile.Provider = savedProv;
        }
        catch (Exception e) { Debug.LogError("[Save] Převod savu selhal: " + e.Message); }
    }
    [ContextMenu("Načíst ze souboru")] void CtxLoad() { ImportPlainJson(); Load(); }
    [ContextMenu("Otevřít složku Data")] void CtxOpenFolder() => PlayerProfile.OpenDataFolder();

    // ------------------------------------------------ VÝVOJ: čitelný JSON (jen editor a development build)
    // V release buildu tenhle kód neexistuje, hráč tedy nemá jak podstrčit upravený JSON.
    //   1) "Exportovat do JSON" vytvoří vedle savu čitelný soubor <profil>.json
    //   2) uprav ho a spusť "Načíst ze souboru" (nebo restartuj hru): JSON se zašifruje do savu a smaže
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    [ContextMenu("DEBUG: Exportovat do JSON")]
    void CtxExportJson()
    {
        var d = ReadFile(FilePath);
        if (d == null) { Debug.LogWarning("[Save] Není co exportovat."); return; }
        File.WriteAllText(PlayerProfile.PlainDebugPath, SaveFile.ToReadableJson(d));
        Debug.Log("[Save] Exportováno: " + PlayerProfile.PlainDebugPath);
    }

    void ImportPlainJson()
    {
        string plain = PlayerProfile.PlainDebugPath;
        if (!File.Exists(plain)) return;
        try
        {
            var d = JsonUtility.FromJson<SaveData>(File.ReadAllText(plain));
            if (d == null) return;
            if (File.Exists(FilePath) && ReadFile(FilePath) != null) File.Copy(FilePath, BackupPath, true);
            File.WriteAllBytes(FilePath, SaveFile.Pack(d));
            File.Delete(plain);
            Debug.Log("[Save] Importován upravený JSON a zašifrován: " + FilePath);
        }
        catch (Exception e) { Debug.LogError("[Save] Import JSON selhal: " + e.Message); }
    }
#else
    void ImportPlainJson() { }
#endif
}