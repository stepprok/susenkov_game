using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Mise uvnitř domu: uklidit / parkour / sušenky / nádobí / útěk před sušenkou.
/// Interiér staví <see cref="HouseInteriorBuilder"/> (více místností + nábytek).
/// </summary>
public class HouseInteriorMission : MonoBehaviour
{
    public static HouseInteriorMission Instance { get; private set; }

    public enum MissionType { Clean, Parkour, CollectCookies, WashDishes, EscapeCookie }

    [Header("Odměny")]
    public int cookieRewardMin = 3;
    public int cookieRewardMax = 8;
    public float moneyRewardMin = 10f;
    public float moneyRewardMax = 40f;
    [Header("Náhrada, když je plný inventář / slot sušenek")]
    public float moneyPerCookie = 5f;
    public float rareFallbackMoney = 20f;
    public float legendaryFallbackMoney = 100f;

    [Header("Parkour")]
    [Tooltip("Prefab sušenky nad cílem (zvětší se 4x a bude zlatá). Když je prázdné, hledá se Resources/GoldenCookie.")]
    public GameObject goldCookiePrefab;
    public float goldTime = 75f;     // do tohoto času legendární odměna
    public float silverTime = 120f;  // do tohoto času vzácná odměna

    public bool HasBroom { get; private set; }
    HouseBroom broom;
    [Range(0f, 1f)] public float rareItemChance = 0.35f;
    [Range(0f, 1f)] public float legendaryItemChance = 0.08f;

    [Header("Obtížnost")]
    public int cleanTarget = 6;
    public int dishTarget = 5;
    public int cookieTarget = 5;
    public float escapeSeconds = 25f;

    MissionType type;
    EnterableHouse house;
    Transform room;
    int progress, goal;
    bool active, completed, failed;
    float escapeTimer;
    Transform monster;
    HouseParkourRun parkour;
    readonly List<GameObject> spawned = new List<GameObject>();
    readonly HashSet<int> doneHouses = new HashSet<int>();

    CanvasGroup hudGroup;
    TextMeshProUGUI titleText, progressText;
    GameObject toastGo;
    TextMeshProUGUI toastText;

    static readonly Dictionary<Color, Material> mats = new Dictionary<Color, Material>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Boot()
    {
        if (FindAnyObjectByType<HouseInteriorMission>() != null) return;
        new GameObject("HouseInteriorMission").AddComponent<HouseInteriorMission>();
    }

    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
        BuildHud();
    }

    void OnDestroy() { if (Instance == this) Instance = null; }

    public static void Begin(EnterableHouse house, GameObject interior, Transform exit)
    {
        if (Instance == null)
            Instance = new GameObject("HouseInteriorMission").AddComponent<HouseInteriorMission>();
        Instance.StartMission(house, interior, exit);
    }

    public static void End() => Instance?.Clear();

    void StartMission(EnterableHouse h, GameObject interior, Transform exit)
    {
        Clear();
        if (h == null || interior == null) return;

        house = h;
        room = interior.transform;
        active = true;
        completed = failed = false;
        progress = 0;

        var rng = MissionRng(h.HouseId);
        type = (MissionType)rng.Next(0, 5);

        if (doneHouses.Contains(h.HouseId))
        {
            completed = true;
            SetHud("Dům už je hotový", "Odměnu jsi dostal. E u dveří = ven.");
            return;
        }

        switch (type)
        {
            case MissionType.Clean: SetupClean(rng); break;
            case MissionType.Parkour: SetupParkour(rng); break;
            case MissionType.CollectCookies: SetupCookies(rng); break;
            case MissionType.WashDishes: SetupDishes(rng); break;
            case MissionType.EscapeCookie: SetupEscape(rng); break;
        }

        SetHud(TitleFor(type), ProgressLabel());
        ShowToast(TitleFor(type));
    }

    static System.Random MissionRng(int houseId) => new System.Random(houseId * 73856093 ^ 19349663);

    /// <summary>Jaký úkol dostane dům (interiér to potřebuje vědět předem).</summary>
    public static MissionType TypeFor(int houseId) => (MissionType)MissionRng(houseId).Next(0, 5);

    void Clear()
    {
        active = completed = failed = false;
        house = null;
        room = null;
        monster = null;
        parkour = null;
        spawned.Clear();
        RemoveBroom();
        if (hudGroup != null) hudGroup.alpha = 0f;
    }

    static string TitleFor(MissionType t) => t switch
    {
        MissionType.Clean => "Úkol: Zameť nepořádek",
        MissionType.Parkour => "Úkol: Dojdi ke zlaté sušence!",
        MissionType.CollectCookies => "Úkol: Posbírej sušenky",
        MissionType.WashDishes => "Úkol: Umyj nádobí (E)",
        MissionType.EscapeCookie => "Úkol: Uteč velké sušence!",
        _ => "Úkol"
    };

    string ProgressLabel()
    {
        if (failed) return "Neuspěl jsi… E u dveří = ven";
        if (completed) return "Hotovo! E u dveří = ven";
        if (type == MissionType.EscapeCookie)
            return $"Přežij ještě {Mathf.Max(0f, escapeTimer):0}s";
        if (type == MissionType.Parkour && parkour != null)
        {
            float t = parkour.Elapsed;
            string medal = t <= goldTime ? $"zlato do {goldTime:0}s"
                : t <= silverTime ? $"stříbro do {silverTime:0}s" : "dokonči to";
            return $"Čas {t:0}s ({medal}) • pády {parkour.Falls} • Backspace = restart";
        }
        if (type == MissionType.Clean)
            return HasBroom ? $"Zametej levým tlačítkem myši: {progress} / {goal}" : "Vezmi si metlu v chodbě (E)";
        return $"{progress} / {goal}";
    }

    List<Vector3> Spots()
    {
        var info = room != null ? room.GetComponent<HouseInteriorInfo>() : null;
        if (info != null && info.spots != null && info.spots.Count > 0)
            return new List<Vector3>(info.spots);
        // fallback
        return new List<Vector3>
        {
            new Vector3(-2f, 0.05f, 2f), new Vector3(2f, 0.05f, 2f),
            new Vector3(-2f, 0.05f, 4f), new Vector3(2f, 0.05f, 4f),
            new Vector3(0f, 0.05f, 3f), new Vector3(0f, 0.05f, 5f)
        };
    }

    void SetupClean(System.Random rng)
    {
        goal = cleanTarget;
        var spots = Spots();
        Color dirty = new Color(0.35f, 0.28f, 0.18f);
        for (int i = 0; i < goal; i++)
        {
            Vector3 lp = spots[i % spots.Count] + new Vector3(
                (float)(rng.NextDouble() - 0.5) * 0.4f, 0.12f, (float)(rng.NextDouble() - 0.5) * 0.4f);
            var go = Prim(PrimitiveType.Cube, "Trash", room, lp, new Vector3(0.3f, 0.2f, 0.3f), dirty);
            for (int c = 0; c < 6; c++)
            {
                // drobky kolem hromádky (v poměru k jejímu měřítku)
                var crumb = Prim(PrimitiveType.Cube, "Crumb", go.transform,
                    new Vector3((float)rng.NextDouble() * 2.4f - 1.2f, -0.35f, (float)rng.NextDouble() * 2.4f - 1.2f),
                    new Vector3(0.25f, 0.3f, 0.25f), dirty);
                Destroy(crumb.GetComponent<Collider>());
            }
            go.AddComponent<HouseMissionPickup>().Init(this, HouseMissionPickup.Kind.Clean);
            spawned.Add(go);
        }
        SpawnBroom();
    }

    void SpawnBroom()
    {
        var info = room.GetComponent<HouseInteriorInfo>();
        var root = new GameObject("Broom");
        root.transform.SetParent(room, false);
        root.transform.localPosition = (info != null ? info.broomStart : new Vector3(-1f, 0f, 5f)) + Vector3.up * 0.95f;
        root.transform.localRotation = Quaternion.Euler(0f, 0f, 12f);   // opřená o zeď

        Color stick = new Color(0.65f, 0.45f, 0.22f);
        Part(root.transform, PrimitiveType.Cylinder, Vector3.zero, new Vector3(0.06f, 0.75f, 0.06f), stick);
        Part(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.76f, 0f), new Vector3(0.55f, 0.1f, 0.18f), new Color(0.75f, 0.12f, 0.1f));
        Part(root.transform, PrimitiveType.Cube, new Vector3(0f, -0.89f, 0f), new Vector3(0.52f, 0.18f, 0.13f), new Color(0.9f, 0.75f, 0.3f));

        broom = root.AddComponent<HouseBroom>();
        broom.Init(this);
    }

    static void Part(Transform parent, PrimitiveType shape, Vector3 pos, Vector3 scale, Color c)
    {
        var go = Prim(shape, "BroomPart", parent, pos, scale, c);
        Destroy(go.GetComponent<Collider>());
    }

    void RemoveBroom()
    {
        // metla v ruce je pod kamerou, takže ji interiér sám neuklidí
        if (broom != null) Destroy(broom.gameObject);
        broom = null;
        HasBroom = false;
    }

    public void TakeBroom()
    {
        HasBroom = true;
        SetHud(TitleFor(type), ProgressLabel());
        ShowToast("Máš metlu! Jdi k nepořádku a klikej.");
    }

    void SetupParkour(System.Random rng)
    {
        goal = 1;
        var info = room.GetComponent<HouseInteriorInfo>();
        Vector3 start = info != null ? info.parkourStart : new Vector3(0f, 0f, 2.5f);
        var prefab = goldCookiePrefab != null ? goldCookiePrefab : Resources.Load<GameObject>("GoldenCookie");
        parkour = HouseParkourRun.Build(room, start, house.HouseId, prefab);
        var goalT = parkour.GoalTrigger;
        goalT.gameObject.AddComponent<HouseMissionPickup>().Init(this, HouseMissionPickup.Kind.ParkourGoal);
        spawned.Add(goalT.gameObject);
    }

    void SetupCookies(System.Random rng)
{
    goal = cookieTarget;
    var spots = Spots();

    // zkus najít normální prefab sušenky
    GameObject prefab = null;
    var spawner = FindFirstObjectByType<CookieSpawner>();
    if (spawner != null && spawner.cookiePrefab != null)
        prefab = spawner.cookiePrefab;
    if (prefab == null)
        prefab = Resources.Load<GameObject>("Cookie"); // případně uprav název v Resources

    for (int i = 0; i < goal; i++)
    {
        Vector3 lp = spots[i % spots.Count] + Vector3.up * 0.15f;
        GameObject go;

        if (prefab != null)
        {
            go = Instantiate(prefab, room);
            go.transform.localPosition = lp;
            go.transform.localRotation = Quaternion.Euler(0f, rng.Next(0, 360), 0f);
            // ať se nepočítá do world cookie savu / progressu továrny
            var pickup = go.GetComponent<ItemPickup>();
            if (pickup != null) pickup.enabled = false; // sběr řeší HouseMissionPickup
            // vypni Rigidbody fyziku (interiér)
            var rb = go.GetComponent<Rigidbody>();
            if (rb != null) { rb.isKinematic = true; rb.useGravity = false; }
        }
        else
        {
            // fallback na primitivum
            go = Prim(PrimitiveType.Cylinder, "Cookie", room, lp, new Vector3(0.4f, 0.07f, 0.4f),
                new Color(0.72f, 0.48f, 0.22f));
            go.transform.localRotation = Quaternion.Euler(90f, rng.Next(0, 360), 0f);
        }

        go.AddComponent<HouseMissionPickup>().Init(this, HouseMissionPickup.Kind.Cookie);
        spawned.Add(go);
    }
}

    void SetupDishes(System.Random rng)
    {
        goal = dishTarget;
        // talíře na kuchyňské lince
        var info = room.GetComponent<HouseInteriorInfo>();
        Color plate = new Color(0.92f, 0.92f, 0.95f);
        for (int i = 0; i < goal; i++)
        {
            var go = Prim(PrimitiveType.Cylinder, "Dish", room,
                info != null && info.dishSpots.Count > 0
                    ? info.dishSpots[i % info.dishSpots.Count]
                    : new Vector3(2.3f + i * 0.55f, 1f, 2.5f),
                new Vector3(0.32f, 0.04f, 0.32f), plate);
            go.AddComponent<HouseMissionPickup>().Init(this, HouseMissionPickup.Kind.Dish);
            spawned.Add(go);
        }
    }

    void SetupEscape(System.Random rng)
    {
        goal = 1;
        escapeTimer = escapeSeconds;
        var info = room.GetComponent<HouseInteriorInfo>();
        var go = Prim(PrimitiveType.Cylinder, "GiantCookie", room,
            info != null ? info.monsterStart : new Vector3(0f, 0.85f, 5f),
            new Vector3(1.5f, 0.3f, 1.5f), new Color(0.7f, 0.45f, 0.2f));
        go.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        var col = go.GetComponent<Collider>();
        if (col != null) col.isTrigger = true;
        go.AddComponent<HouseMissionPickup>().Init(this, HouseMissionPickup.Kind.Monster);
        monster = go.transform;
        spawned.Add(go);
    }

    void Update()
    {
        if (!active || room == null) return;
        if (completed || failed) return;
        if (type == MissionType.Parkour) { SetHud(TitleFor(type), ProgressLabel()); return; }
        if (type != MissionType.EscapeCookie) return;

        escapeTimer -= Time.deltaTime;
        if (monster != null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player != null)
            {
                Vector3 t = player.transform.position;
                t.y = monster.position.y;
                monster.position = Vector3.MoveTowards(monster.position, t, 2.6f * Time.deltaTime);
                monster.Rotate(0f, 80f * Time.deltaTime, 0f, Space.World);
            }
        }
        if (escapeTimer <= 0f)
        {
            progress = 1;
            Complete();
        }
        else SetHud(TitleFor(type), ProgressLabel());
    }

    public void Notify(HouseMissionPickup.Kind kind)
    {
        if (!active || completed || failed) return;
        switch (kind)
        {
            case HouseMissionPickup.Kind.Clean:
            case HouseMissionPickup.Kind.Cookie:
            case HouseMissionPickup.Kind.Dish:
                progress++;
                SetHud(TitleFor(type), ProgressLabel());
                if (progress >= goal) Complete();
                break;
            case HouseMissionPickup.Kind.ParkourGoal:
                progress = 1;
                if (parkour != null) parkour.Finish();
                Complete();
                break;
            case HouseMissionPickup.Kind.Monster:
                failed = true;
                SetHud("Chytila tě sušenka!", "E u dveří = ven (bez odměny)");
                ShowToast("Neúspěch…");
                break;
        }
    }

    void Complete()
    {
        if (completed) return;
        completed = true;
        if (house != null) doneHouses.Add(house.HouseId);
        RemoveBroom();

        // rychlý parkour = lepší odměna (2 = legendární, 1 = vzácná, 0 = běžná)
        int medal = 0;
        if (type == MissionType.Parkour && parkour != null)
            medal = parkour.Elapsed <= goldTime ? 2 : parkour.Elapsed <= silverTime ? 1 : 0;
        string reward = GiveReward(medal);
        SetHud("Úkol splněn!", reward + "\nE u dveří = ven");
        ShowToast("Odměna: " + reward);
        if (monster != null) monster.gameObject.SetActive(false);
    }

    string GiveReward(int medal)
    {
        var inv = InventoryManager.Instance;
        var rng = new System.Random(house != null ? house.HouseId + 42 : 1);
        float roll = (float)rng.NextDouble();
        if (medal == 2) roll = 0f;                        // jistá legendární
        else if (medal == 1) roll = legendaryItemChance;  // jistá vzácná

        if (medal == 2 || roll < legendaryItemChance)
        {
            string item = PickTier(7, 8, rng);
            if (item != null && inv != null && inv.AddItem(item)) return item + " (legendární!)";
            if (item != null || medal == 2) return GiveMoney(legendaryFallbackMoney) + " (místo legendární)";
        }
        if (medal >= 1 || roll < rareItemChance)
        {
            string item = PickTier(5, 6, rng);
            if (item != null && inv != null && inv.AddItem(item)) return item + " (vzácné)";
            if (item != null || medal == 1) return GiveMoney(rareFallbackMoney) + " (místo vzácné)";
        }
        if (rng.NextDouble() < 0.45 && inv != null)
        {
            float money = Mathf.Round(Mathf.Lerp(moneyRewardMin, moneyRewardMax, (float)rng.NextDouble()) * 100f) / 100f;
            return GiveMoney(money);
        }
        int n = rng.Next(cookieRewardMin, cookieRewardMax + 1), given = 0;
        if (inv != null)
            for (int i = 0; i < n; i++)
                if (inv.AddItem("Cookies")) given++;
                else break;
        // co se nevešlo, vyplatí se v penězích
        if (inv == null || given == n) return given + "× sušenka";
        string paid = GiveMoney((n - given) * moneyPerCookie);
        return given == 0 ? paid + " (plno)" : given + "× sušenka + " + paid + " (zbytek se nevešel)";
    }

    static string GiveMoney(float amount)
    {
        InventoryManager.Instance?.AddMoney(amount);
        return amount.ToString("0.##") + " $";
    }

    static string PickTier(int minT, int maxT, System.Random rng)
    {
        try
        {
            var list = new List<string>();
            foreach (var it in ItemCatalog.All)
                if (it.tier >= minT && it.tier <= maxT) list.Add(it.name);
            return list.Count > 0 ? list[rng.Next(list.Count)] : null;
        }
        catch { return null; }
    }

    // ----- UI -----
    void BuildHud()
    {
        var canvasGo = new GameObject("HouseMissionHUD");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 250;
        var sc = canvasGo.AddComponent<CanvasScaler>();
        sc.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        sc.referenceResolution = new Vector2(1920, 1080);

        var panel = new GameObject("Panel", typeof(RectTransform));
        panel.transform.SetParent(canvasGo.transform, false);
        var rt = panel.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = new Vector2(0, -24);
        rt.sizeDelta = new Vector2(520, 90);
        panel.AddComponent<Image>().color = new Color(0.08f, 0.09f, 0.12f, 0.88f);
        hudGroup = panel.AddComponent<CanvasGroup>();
        hudGroup.alpha = 0f;

        titleText = MkText(panel.transform, "Úkol", 26, FontStyles.Bold, new Vector2(0, -12), new Vector2(480, 36));
        progressText = MkText(panel.transform, "", 20, FontStyles.Normal, new Vector2(0, -48), new Vector2(480, 32));
        progressText.color = new Color(0.95f, 0.72f, 0.3f);

        toastGo = new GameObject("Toast", typeof(RectTransform));
        toastGo.transform.SetParent(canvasGo.transform, false);
        var tr = toastGo.GetComponent<RectTransform>();
        tr.anchorMin = tr.anchorMax = new Vector2(0.5f, 0.55f);
        tr.sizeDelta = new Vector2(620, 50);
        toastText = MkText(toastGo.transform, "", 28, FontStyles.Bold, Vector2.zero, new Vector2(620, 50));
        toastGo.SetActive(false);
    }

    static TextMeshProUGUI MkText(Transform parent, string t, float size, FontStyles style, Vector2 pos, Vector2 dim)
    {
        var go = new GameObject("T", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 1f);
        rt.pivot = new Vector2(0.5f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = dim;
        var tmp = go.AddComponent<TextMeshProUGUI>();
        tmp.text = t; tmp.fontSize = size; tmp.fontStyle = style;
        tmp.alignment = TextAlignmentOptions.Center; tmp.color = Color.white; tmp.raycastTarget = false;
        return tmp;
    }

    void SetHud(string title, string prog)
    {
        if (hudGroup == null) return;
        hudGroup.alpha = 1f;
        if (titleText) titleText.text = title;
        if (progressText) progressText.text = prog;
    }

    void ShowToast(string msg)
    {
        if (toastGo == null) return;
        StopCoroutine(nameof(ToastCo));
        StartCoroutine(ToastCo(msg));
    }

    IEnumerator ToastCo(string msg)
    {
        toastText.text = msg;
        toastGo.SetActive(true);
        yield return new WaitForSecondsRealtime(2.2f);
        toastGo.SetActive(false);
    }

    static GameObject Prim(PrimitiveType type, string name, Transform parent, Vector3 localPos, Vector3 scale, Color color)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localScale = scale;
        var r = go.GetComponent<Renderer>();
        if (r != null)
        {
            if (!mats.TryGetValue(color, out var m) || m == null)
            {
                var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
                m = new Material(sh) { color = color };
                mats[color] = m;
            }
            r.sharedMaterial = m;
        }
        return go;
    }
}

/// <summary>Metla: E = vzít, levé tlačítko myši = zamést.</summary>
public class HouseBroom : MonoBehaviour
{
    const float TakeDistance = 1.8f, SweepDistance = 2.5f, SwingTime = 0.4f;

    HouseInteriorMission owner;
    Transform player;
    float swing;
    static readonly Vector3 HandPos = new Vector3(0.35f, -0.3f, 1f);

    public void Init(HouseInteriorMission o) => owner = o;

    void Update()
    {
        if (owner == null || Time.timeScale <= 0f) return;
        if (player == null)
        {
            var fpc = FindAnyObjectByType<EasyPeasyFirstPersonController.FirstPersonController>();
            if (fpc == null) return;
            player = fpc.transform;
        }

        if (!owner.HasBroom)
        {
            Vector3 to = player.position - transform.position;
            to.y = 0f;
            var cam = Camera.main;
            if (to.magnitude <= TakeDistance && TakePressed() && cam != null)
            {
                transform.SetParent(cam.transform, false);
                transform.localPosition = HandPos;
                transform.localRotation = Quaternion.Euler(-50f, 0f, 0f);
                transform.localScale = Vector3.one;
                owner.TakeBroom();
            }
            return;
        }

        if (swing > 0f)
        {
            swing -= Time.deltaTime;
            float a = Mathf.Sin(Mathf.Clamp01(1f - swing / SwingTime) * Mathf.PI * 2f);
            transform.localPosition = HandPos + Vector3.right * (a * 0.35f);
            transform.localRotation = Quaternion.Euler(-50f, a * 30f, 0f);
        }
        else if (SweepPressed())
        {
            swing = SwingTime;
            SweepNearest();
        }
    }

    void SweepNearest()
    {
        HouseMissionPickup best = null;
        float bestD = SweepDistance;
        foreach (var p in FindObjectsByType<HouseMissionPickup>(FindObjectsSortMode.None))
        {
            if (!p.IsDirt) continue;
            Vector3 to = p.transform.position - player.position;
            to.y = 0f;
            if (to.magnitude <= bestD) { bestD = to.magnitude; best = p; }
        }
        if (best != null) best.Sweep();
    }

    static bool TakePressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame;
#else
        return Input.GetKeyDown(KeyCode.E);
#endif
    }

    static bool SweepPressed()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return false;
#if ENABLE_INPUT_SYSTEM
        return Mouse.current != null && Mouse.current.leftButton.wasPressedThisFrame;
#else
        return Input.GetMouseButtonDown(0);
#endif
    }
}

public class HouseMissionPickup : MonoBehaviour
{
    public enum Kind { Clean, Cookie, Dish, ParkourGoal, Monster }
    HouseInteriorMission owner;
    Kind kind;
    bool used;

    public void Init(HouseInteriorMission o, Kind k)
    {
        owner = o; kind = k;
        var col = GetComponent<Collider>();
        if (col != null && kind != Kind.Dish) col.isTrigger = true;
    }

    public bool IsDirt => !used && kind == Kind.Clean;
    int sweeps;

    /// <summary>Jedno máchnutí metlou. Na hromádku jsou potřeba tři.</summary>
    public void Sweep()
    {
        if (!IsDirt) return;
        if (++sweeps >= 3) Use();
        else transform.localScale *= 0.7f;
    }

    void Update()
    {
        if (used || owner == null || kind != Kind.Dish) return;
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;
        if ((player.transform.position - transform.position).sqrMagnitude > 2.8f * 2.8f) return;
#if ENABLE_INPUT_SYSTEM
        if (Keyboard.current != null && Keyboard.current.eKey.wasPressedThisFrame) Use();
#else
        if (Input.GetKeyDown(KeyCode.E)) Use();
#endif
    }

    void OnTriggerEnter(Collider other)
    {
        if (used) return;
        if (!other.CompareTag("Player") && other.GetComponentInParent<CharacterController>() == null) return;
        if (kind == Kind.Dish || kind == Kind.Clean) return;
        Use();
    }

    void Use()
    {
        if (used) return;
        used = true;
        owner?.Notify(kind);
        if (kind != Kind.Monster && kind != Kind.ParkourGoal)
            Destroy(gameObject);
    }
}