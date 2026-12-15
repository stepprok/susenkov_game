using System.Collections;
using System.Collections.Generic;
using System.Text.RegularExpressions;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Vstupní domy.
/// Ze všech domů ve scéně (objekty pojmenované "House_123_typ", ~4000 kusů) vybere
/// <see cref="enterableCount"/> domů (výchozí 500). Výběr je deterministický (seed),
/// takže jsou to při každém spuštění stejné domy.
///
/// Vybrané domy mají obrys (outline shader Susenkov/CookieOutline). Když hráč dojde
/// k domu a zmáčkne E, obrazovka ztmavne a hráč se teleportuje do interiéru.
/// Z interiéru se vrací stejně - E u dveří.
///
/// Interiéry zatím neexistují, takže se použije jednoduchá zástupná místnost.
/// Až budou hotové, stačí vyplnit <see cref="interiors"/> (prefab podle typu domu).
///
/// Použití: NIC není potřeba - systém se sám vytvoří v každé scéně, kde najde domy.
/// Pokud ho chceš nastavovat v Inspectoru, přidej skript na GameObject ve scéně ručně.
/// </summary>
public class HouseEntrySystem : MonoBehaviour
{
    public static HouseEntrySystem Instance { get; private set; }

    /// <summary>Je hráč právě v interiéru?</summary>
    public static bool IsInside => Instance != null && Instance.currentHouse != null;

    /// <summary>Aktuální interiér (pro mise).</summary>
    public GameObject CurrentInterior => currentInterior;
    public Transform CurrentExit => interiorExit;

    /// <summary>Vyvolá se po vstupu do domu / po odchodu ven.</summary>
    public static event System.Action<EnterableHouse> OnEnteredHouse, OnExitedHouse;

    [System.Serializable]
    public struct InteriorEntry
    {
        [Tooltip("Typ domu z názvu (shed, townhouse, shop, cottage, tenement, apartment, villa, skyscraper, mansion). Prázdné = výchozí.")]
        public string houseType;
        public GameObject prefab;
        [Tooltip("Název child objektu v prefabu, kde se hráč objeví (a kde jsou dveře ven). Prázdné = střed prefabu.")]
        public string spawnPointName;
    }

    [Header("Výběr domů")]
    public int enterableCount = 500;
    public int seed = 1234;
    [Tooltip("Typy domů, které se nikdy nevyberou (např. \"skyscraper\").")]
    public List<string> excludedTypes = new List<string>();

    [Header("Ovládání")]
#if ENABLE_INPUT_SYSTEM
    public Key interactKey = Key.E;
#else
    public KeyCode interactKey = KeyCode.E;
#endif
    [Tooltip("Jak blízko (v metrech od stěny domu) musí hráč stát, aby mohl vejít.")]
    public float interactDistance = 3f;

    [Header("Obrys")]
    public Color outlineColor = new Color(1f, 0.85f, 0.2f, 0.9f);
    public Color highlightColor = new Color(0.45f, 1f, 0.45f, 1f);
    [Range(0f, 0.5f)] public float outlineWidth = 0.08f;
    [Tooltip("Do jaké vzdálenosti od hráče se obrys kreslí (šetří výkon).")]
    public float outlineDistance = 80f;

    [Header("Interiéry (doplníš později)")]
    public List<InteriorEntry> interiors = new List<InteriorEntry>();
    [Tooltip("Kam pod mapu se interiéry umisťují.")]
    public Vector3 interiorOrigin = new Vector3(0f, -2000f, 0f);
    public float fadeTime = 0.35f;

    // ---------------------------------------------------------------
    static readonly Regex HouseName = new Regex(@"^House_(\d+)_([A-Za-z]+)");

    readonly List<EnterableHouse> houses = new List<EnterableHouse>();
    Material outlineMat, highlightMat;
    Transform player;
    CharacterController playerCC;

    EnterableHouse nearest;          // dům, u kterého hráč stojí
    EnterableHouse currentHouse;     // dům, ve kterém hráč je
    GameObject currentInterior;
    Transform interiorExit;
    Vector3 returnPos;
    Quaternion returnRot;
    bool busy;
    float nextOutlineRefresh;

    CanvasGroup fade;
    GameObject prompt;
    TextMeshProUGUI promptText;

    // ---------- automatické vytvoření ----------
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    static void Bootstrap()
    {
        SceneManager.sceneLoaded -= OnSceneLoaded;
        SceneManager.sceneLoaded += OnSceneLoaded;
        TryCreate();
    }

    static void OnSceneLoaded(Scene s, LoadSceneMode m) => TryCreate();

    static void TryCreate()
    {
        if (FindAnyObjectByType<HouseEntrySystem>() != null) return;
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
            if (HouseName.IsMatch(r.name))
            {
                new GameObject("HouseEntrySystem").AddComponent<HouseEntrySystem>();
                return;
            }
    }

    // ---------------------------------------------------------------
    void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;
    }

    void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    IEnumerator Start()
    {
        BuildMaterials();
        BuildUI();
        // počkat snímek, ať jsou ostatní systémy (MapLoader, culling) hotové
        yield return null;
        SelectHouses();
    }

    void BuildMaterials()
    {
        var shader = Shader.Find("Susenkov/CookieOutline");
        if (shader == null) { Debug.LogWarning("HouseEntrySystem: shader Susenkov/CookieOutline nenalezen - domy budou bez obrysu."); return; }
        outlineMat = new Material(shader) { name = "House Outline" };
        outlineMat.SetColor("_OutlineColor", outlineColor);
        outlineMat.SetFloat("_OutlineWidth", outlineWidth);
        highlightMat = new Material(shader) { name = "House Outline Highlight" };
        highlightMat.SetColor("_OutlineColor", highlightColor);
        highlightMat.SetFloat("_OutlineWidth", outlineWidth * 1.5f);
    }

    void SelectHouses()
    {
        var all = new List<(MeshRenderer r, int id, string type)>();
        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None))
        {
            var m = HouseName.Match(r.name);
            if (!m.Success) continue;
            string type = m.Groups[2].Value.ToLowerInvariant();
            if (excludedTypes.Contains(type)) continue;
            all.Add((r, int.Parse(m.Groups[1].Value), type));
        }

        // seřadit podle ID -> výběr nezávisí na pořadí ve scéně
        all.Sort((a, b) => a.id != b.id ? a.id.CompareTo(b.id) : string.CompareOrdinal(a.r.name, b.r.name));

        // částečný Fisher-Yates s pevným seedem
        var rnd = new System.Random(seed);
        int count = Mathf.Min(enterableCount, all.Count);
        for (int i = 0; i < count; i++)
        {
            int j = rnd.Next(i, all.Count);
            (all[i], all[j]) = (all[j], all[i]);
        }

        for (int i = 0; i < count; i++)
        {
            var h = all[i].r.gameObject.AddComponent<EnterableHouse>();
            h.Init(all[i].id, all[i].type, outlineMat);
            houses.Add(h);
        }

        Debug.Log($"HouseEntrySystem: {count} vstupních domů z {all.Count}.");
    }

    // ---------------------------------------------------------------
    void Update()
    {
        if (!FindPlayer()) return;

        if (Time.unscaledTime >= nextOutlineRefresh && !IsInside)
        {
            nextOutlineRefresh = Time.unscaledTime + 0.25f;
            RefreshOutlines();
        }

        bool canAct = !busy && Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f && !HelpScreenUI.IsOpen;

        string text = null;
        if (canAct)
        {
            if (IsInside)
            {
                if (interiorExit != null && FlatDistance(player.position, interiorExit.position) <= interactDistance)
                    text = "Odejít ven";
            }
            else
            {
                UpdateNearest();
                if (nearest != null && !OtherInteractableInSight()) text = "Vstoupit do domu";
            }
        }
        else if (!IsInside) SetNearest(null);

        SetPrompt(text);

        if (text != null && InteractPressed())
        {
            if (IsInside) StartCoroutine(ExitRoutine());
            else StartCoroutine(EnterRoutine(nearest));
        }
    }

    bool FindPlayer()
    {
        if (player != null) return true;
        var fpc = FindAnyObjectByType<EasyPeasyFirstPersonController.FirstPersonController>();
        if (fpc == null) return false;
        player = fpc.transform;
        playerCC = fpc.GetComponent<CharacterController>();
        return true;
    }

    bool InteractPressed()
    {
#if ENABLE_INPUT_SYSTEM
        return Keyboard.current != null && Keyboard.current[interactKey].wasPressedThisFrame;
#else
        return Input.GetKeyDown(interactKey);
#endif
    }

    void RefreshOutlines()
    {
        float d2 = outlineDistance * outlineDistance;
        Vector3 p = player.position;
        foreach (var h in houses)
            if (h != null) h.SetOutlineVisible((h.Center - p).sqrMagnitude <= d2 + h.Radius * h.Radius);
    }

    void UpdateNearest()
    {
        EnterableHouse best = null;
        float bestD = interactDistance;
        Vector3 p = player.position + Vector3.up * 0.9f;
        foreach (var h in houses)
        {
            if (h == null || !h.OutlineVisible) continue;
            float d = h.DistanceTo(p);
            if (d <= bestD) { bestD = d; best = h; }
        }
        SetNearest(best);
    }

    void SetNearest(EnterableHouse h)
    {
        if (nearest == h) return;
        if (nearest != null) nearest.SetHighlight(false, outlineMat);
        nearest = h;
        if (nearest != null) nearest.SetHighlight(true, highlightMat);
    }

    // Když se hráč dívá na stánek / obchodníka / zastávku, nechat E jim.
    bool OtherInteractableInSight()
    {
        var cam = Camera.main;
        if (cam == null) return false;
        if (!Physics.Raycast(cam.transform.position, cam.transform.forward, out var hit, 5f, ~0, QueryTriggerInteraction.Collide))
            return false;
        var c = hit.collider;
        return c.GetComponentInParent<Stall>() != null
            || c.GetComponentInParent<NPCTrader>() != null
            || c.GetComponentInParent<BusStopTrigger>() != null;
    }

    static float FlatDistance(Vector3 a, Vector3 b) { a.y = b.y = 0; return Vector3.Distance(a, b); }

    // ---------------------------------------------------------------
    IEnumerator EnterRoutine(EnterableHouse house)
    {
        busy = true;
        SetPrompt(null);
        yield return Fade(1f);

        returnPos = house.ExitPointFor(player.position);
        returnRot = Quaternion.LookRotation(Flat(returnPos - house.Center), Vector3.up);

        SetNearest(null);
        foreach (var h in houses) if (h != null) h.SetOutlineVisible(false);

        currentHouse = house;
        Vector3 spawn = BuildInterior(house, out Quaternion spawnRot);
        Teleport(spawn, spawnRot);

        // vygeneruj úkol + odměnu v interiéru
        HouseInteriorMission.Begin(house, currentInterior, interiorExit);
        QuestManager.Instance?.NotifyHouse();

        OnEnteredHouse?.Invoke(house);
        yield return Fade(0f);
        busy = false;
    }

    IEnumerator ExitRoutine()
    {
        busy = true;
        SetPrompt(null);
        yield return Fade(1f);

        var house = currentHouse;
        HouseInteriorMission.End();
        Teleport(returnPos, returnRot);
        if (currentInterior != null) Destroy(currentInterior);
        currentInterior = null;
        interiorExit = null;
        currentHouse = null;
        nextOutlineRefresh = 0f;

        OnExitedHouse?.Invoke(house);
        yield return Fade(0f);
        busy = false;
    }

    void Teleport(Vector3 pos, Quaternion rot)
    {
        bool had = playerCC != null && playerCC.enabled;
        if (had) playerCC.enabled = false;
        player.SetPositionAndRotation(pos, rot);
        Physics.SyncTransforms();
        if (had) playerCC.enabled = true;
    }

    static Vector3 Flat(Vector3 v) { v.y = 0; return v.sqrMagnitude < 0.0001f ? Vector3.forward : v.normalized; }

    // ---------------------------------------------------------------
    // Interiér: vlastní prefab podle typu, jinak zástupná místnost
    // ---------------------------------------------------------------
    Vector3 BuildInterior(EnterableHouse house, out Quaternion spawnRot)
    {
        InteriorEntry? entry = null;
        foreach (var e in interiors)
            if (e.prefab != null && string.Equals(e.houseType, house.HouseType, System.StringComparison.OrdinalIgnoreCase)) { entry = e; break; }
        if (entry == null)
            foreach (var e in interiors)
                if (e.prefab != null && string.IsNullOrEmpty(e.houseType)) { entry = e; break; }

        if (entry != null)
        {
            currentInterior = Instantiate(entry.Value.prefab, interiorOrigin, Quaternion.identity);
            currentInterior.name = "Interior_" + house.name;
            Transform sp = string.IsNullOrEmpty(entry.Value.spawnPointName) ? null : FindDeep(currentInterior.transform, entry.Value.spawnPointName);
            interiorExit = sp != null ? sp : currentInterior.transform;
            spawnRot = interiorExit.rotation;
            return interiorExit.position;
        }

        var built = HouseInteriorBuilder.Build(house.HouseType, interiorOrigin, house.HouseId);
        currentInterior = built.root;
        interiorExit = built.exitDoor != null ? built.exitDoor : currentInterior.transform;
        spawnRot = Quaternion.identity;
        return interiorExit.position + new Vector3(0f, 0.1f, 1.2f);
    }

    static Transform FindDeep(Transform t, string name)
    {
        if (t.name == name) return t;
        foreach (Transform c in t) { var r = FindDeep(c, name); if (r != null) return r; }
        return null;
    }

    GameObject BuildPlaceholderRoom(EnterableHouse house)
    {
        var root = new GameObject("Interior_" + house.name + " (placeholder)");
        root.transform.position = interiorOrigin;

        const float w = 10f, d = 10f, hgt = 3.2f, t = 0.2f;
        Color wall = new Color(0.85f, 0.78f, 0.66f), floor = new Color(0.45f, 0.32f, 0.22f), ceil = new Color(0.95f, 0.95f, 0.92f);

        Box(root.transform, "Floor", new Vector3(0, -t / 2, 0), new Vector3(w, t, d), floor);
        Box(root.transform, "Ceiling", new Vector3(0, hgt + t / 2, 0), new Vector3(w, t, d), ceil);
        Box(root.transform, "WallN", new Vector3(0, hgt / 2, d / 2), new Vector3(w, hgt, t), wall);
        Box(root.transform, "WallS", new Vector3(0, hgt / 2, -d / 2), new Vector3(w, hgt, t), wall);
        Box(root.transform, "WallE", new Vector3(w / 2, hgt / 2, 0), new Vector3(t, hgt, d), wall);
        Box(root.transform, "WallW", new Vector3(-w / 2, hgt / 2, 0), new Vector3(t, hgt, d), wall);

        // dveře ven (jižní stěna)
        var door = Box(root.transform, "ExitDoor", new Vector3(0, 1.05f, -d / 2 + 0.15f), new Vector3(1.1f, 2.1f, 0.1f), new Color(0.35f, 0.2f, 0.1f));
        Destroy(door.GetComponent<Collider>());

        var lightGo = new GameObject("Light");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0, hgt - 0.4f, 0);
        var l = lightGo.AddComponent<Light>();
        l.type = LightType.Point; l.range = 14f; l.intensity = 2.5f; l.color = new Color(1f, 0.93f, 0.8f);

        var label = new GameObject("Label").AddComponent<TextMeshPro>();
        label.transform.SetParent(root.transform, false);
        label.transform.localPosition = new Vector3(0, 2f, d / 2 - 0.15f);
        label.transform.localRotation = Quaternion.identity;
        label.text = $"Dům ({house.HouseType}) – splň úkol nahoře";
        label.fontSize = 3; label.alignment = TextAlignmentOptions.Center; label.color = new Color(0.2f, 0.15f, 0.1f);
        label.rectTransform.sizeDelta = new Vector2(8, 2);

        return root;
    }

    static readonly Dictionary<Color, Material> roomMats = new Dictionary<Color, Material>();

    static GameObject Box(Transform parent, string name, Vector3 pos, Vector3 size, Color col)
    {
        var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = size;
        if (!roomMats.TryGetValue(col, out var m) || m == null)
        {
            var sh = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            m = new Material(sh) { color = col };
            roomMats[col] = m;
        }
        go.GetComponent<Renderer>().sharedMaterial = m;
        return go;
    }

    // ---------------------------------------------------------------
    // UI: výzva "[E] Vstoupit do domu" + zatmívačka
    // ---------------------------------------------------------------
    void BuildUI()
    {
        var canvasGo = new GameObject("HouseEntryCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 150;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        // výzva
        prompt = new GameObject("Prompt", typeof(RectTransform));
        prompt.transform.SetParent(canvasGo.transform, false);
        var prt = prompt.GetComponent<RectTransform>();
        prt.anchorMin = prt.anchorMax = prt.pivot = new Vector2(0.5f, 0.5f);
        prt.anchoredPosition = new Vector2(0, -120);
        prt.sizeDelta = new Vector2(520, 64);
        prompt.AddComponent<Image>().color = new Color32(0x1B, 0x1D, 0x2A, 210);

        var keyGo = new GameObject("Key", typeof(RectTransform));
        keyGo.transform.SetParent(prompt.transform, false);
        var krt = keyGo.GetComponent<RectTransform>();
        krt.anchorMin = krt.anchorMax = krt.pivot = new Vector2(0, 0.5f);
        krt.anchoredPosition = new Vector2(12, 0);
        krt.sizeDelta = new Vector2(44, 44);
        keyGo.AddComponent<Image>().color = new Color32(0x3A, 0x3E, 0x5C, 255);
        var keyText = NewTMP(keyGo.transform, "E", 28, FontStyles.Bold);
        keyText.alignment = TextAlignmentOptions.Center;

        promptText = NewTMP(prompt.transform, "", 28, FontStyles.Normal);
        promptText.alignment = TextAlignmentOptions.MidlineLeft;
        var trt = promptText.rectTransform;
        trt.offsetMin = new Vector2(70, 0);
        promptText.color = new Color32(0xE6, 0xE8, 0xF0, 255);
        prompt.SetActive(false);

        // zatmívačka
        var fadeGo = new GameObject("Fade", typeof(RectTransform));
        fadeGo.transform.SetParent(canvasGo.transform, false);
        var frt = fadeGo.GetComponent<RectTransform>();
        frt.anchorMin = Vector2.zero; frt.anchorMax = Vector2.one; frt.offsetMin = frt.offsetMax = Vector2.zero;
        var fimg = fadeGo.AddComponent<Image>();
        fimg.color = Color.black;
        fimg.raycastTarget = false;
        fade = fadeGo.AddComponent<CanvasGroup>();
        fade.alpha = 0f;
        fade.blocksRaycasts = false;
    }

    static TextMeshProUGUI NewTMP(Transform parent, string text, int size, FontStyles style)
    {
        var go = new GameObject("Text", typeof(RectTransform));
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = text; t.fontSize = size; t.fontStyle = style; t.raycastTarget = false;
        var rt = t.rectTransform;
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one; rt.offsetMin = rt.offsetMax = Vector2.zero;
        return t;
    }

    void SetPrompt(string text)
    {
        bool show = text != null;
        if (prompt != null && prompt.activeSelf != show) prompt.SetActive(show);
        if (show && promptText.text != text) promptText.text = text;
    }

    IEnumerator Fade(float target)
    {
        if (fade == null) yield break;
        float start = fade.alpha, t = 0f;
        while (t < fadeTime)
        {
            t += Time.unscaledDeltaTime;
            fade.alpha = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }
        fade.alpha = target;
    }
}
