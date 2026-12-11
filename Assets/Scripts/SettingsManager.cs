using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

public class SettingsManager : MonoBehaviour
{
    public static SettingsManager Instance;

    /// <summary>True, dokud je panel nastavení otevřený (používá ho pauza).</summary>
    public static bool IsOpen { get; private set; }

    [Header("Panely")]
    [Tooltip("Starý settings canvas. Zůstane zapnutý kvůli pozadí, ovládací prvky na něm se schovají.")]
    public GameObject settingsCanvas;
    public GameObject mainMenuCanvas;

    [Header("Písmo")]
    [Tooltip("TMP font s českými znaky. Když zůstane prázdný, použije se výchozí.")]
    [SerializeField] private TMP_FontAsset font;

    [Header("Barvy")]
    [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.78f);
    [SerializeField] private Color cardColor = new Color32(0x1B, 0x1D, 0x2A, 248);
    [SerializeField] private Color columnColor = new Color32(0x24, 0x27, 0x3B, 255);
    [SerializeField] private Color rowColor = new Color32(0x2E, 0x32, 0x50, 255);
    [SerializeField] private Color arrowColor = new Color32(0x3C, 0x41, 0x66, 255);
    [SerializeField] private Color accentColor = new Color32(0xF2, 0xB8, 0x4B, 255);
    [SerializeField] private Color textColor = new Color32(0xE6, 0xE8, 0xF0, 255);
    [SerializeField] private Color mutedColor = new Color32(0x8D, 0x92, 0xAA, 255);
    [SerializeField] private Color darkText = new Color32(0x1B, 0x1D, 0x2A, 255);

    // ------------------------------------------------------------------
    // Data nastavení (statická, aby šla aplikovat i ve hře bez tohoto objektu)
    // ------------------------------------------------------------------

    private class Opt
    {
        public string id, label;
        public int group;
        public string[] names;
        public float[] vals;   // skutečné hodnoty (když null, používá se index)
        public int[] preset;   // index pro každou předvolbu 0..4 (null = nepatří do předvoleb)
        public Opt(string id, string label, int group, string[] names, float[] vals, int[] preset)
        { this.id = id; this.label = label; this.group = group; this.names = names; this.vals = vals; this.preset = preset; }
    }

    private static readonly string[] PresetNames = { "Very Low", "Low", "Medium", "High", "Ultra High", "Vlastní" };
    private const int CustomPreset = 5;
    private const int DefaultPreset = 3;

    private static List<Opt> opts;
    private static int[] cur;
    private static readonly Dictionary<string, int> idx = new Dictionary<string, int>();
    private static readonly List<Vector2Int> resList = new List<Vector2Int>();

    private static void EnsureLoaded()
    {
        if (opts != null) return;

        var list = new List<Opt>();

        // --- Obecné (group 0) ---
        list.Add(new Opt("preset", "Předvolba", 0, PresetNames, null, null));

        resList.Clear();
        var resNames = new List<string>();
        foreach (var r in Screen.resolutions)
        {
            var v = new Vector2Int(r.width, r.height);
            if (!resList.Contains(v)) { resList.Add(v); resNames.Add(v.x + " x " + v.y); }
        }
        if (resList.Count == 0)
        {
            resList.Add(new Vector2Int(Screen.width, Screen.height));
            resNames.Add(Screen.width + " x " + Screen.height);
        }
        list.Add(new Opt("res", "Rozlišení", 0, resNames.ToArray(), null, null));
        list.Add(new Opt("full", "Režim", 0, new[] { "Okno", "Celá obrazovka" }, null, null));
        list.Add(new Opt("vsync", "VSync", 0, new[] { "Vypnuto", "Zapnuto" }, null, new[] { 0, 0, 1, 1, 1 }));
        list.Add(new Opt("fps", "Limit FPS", 0, new[] { "30", "60", "90", "120", "144", "Bez limitu" },
            new float[] { 30, 60, 90, 120, 144, -1 }, new[] { 1, 1, 2, 3, 5 }));

        var volNames = new string[11]; var volVals = new float[11];
        for (int i = 0; i <= 10; i++) { volNames[i] = (i * 10) + " %"; volVals[i] = i / 10f; }
        list.Add(new Opt("vol", "Hlasitost", 0, volNames, volVals, null));

        // --- Grafika (group 1) ---
        list.Add(new Opt("shDist", "Vzdálenost stínů", 1, new[] { "Vypnuto", "25 m", "50 m", "100 m", "150 m" },
            new float[] { 0, 25, 50, 100, 150 }, new[] { 0, 1, 2, 3, 4 }));
        list.Add(new Opt("shRes", "Kvalita stínů", 1, new[] { "Nízká", "Střední", "Vysoká", "Velmi vysoká" },
            null, new[] { 0, 0, 1, 2, 3 }));
        list.Add(new Opt("aa", "Vyhlazování hran", 1, new[] { "Vypnuto", "2x", "4x", "8x" },
            new float[] { 0, 2, 4, 8 }, new[] { 0, 0, 1, 2, 3 }));
        list.Add(new Opt("tex", "Kvalita textur", 1, new[] { "Plná", "1/2", "1/4", "1/8" },
            null, new[] { 3, 2, 1, 0, 0 }));
        list.Add(new Opt("aniso", "Anizotropní filtr", 1, new[] { "Vypnuto", "Zapnuto", "Vynucený" },
            null, new[] { 0, 0, 1, 1, 2 }));
        list.Add(new Opt("lod", "Detaily objektů (LOD)", 1, new[] { "0.5", "0.75", "1", "1.5", "2" },
            new float[] { 0.5f, 0.75f, 1f, 1.5f, 2f }, new[] { 0, 1, 2, 3, 4 }));

        // --- Svět a výkon (group 2) ---
        list.Add(new Opt("view", "Dohlednost", 2, new[] { "150 m", "250 m", "400 m", "700 m", "1000 m" },
            new float[] { 150, 250, 400, 700, 1000 }, new[] { 0, 1, 2, 3, 4 }));
        list.Add(new Opt("lodAuto", "Auto-LOD", 2, new[] { "Vypnuto", "Jemné", "Střední", "Agresivní" },
            null, new[] { 3, 3, 2, 1, 0 }));
        list.Add(new Opt("houseDist", "Domy v dálce", 2,
            new[] { "100 m", "200 m", "350 m", "500 m", "Vždy" },
            new float[] { 100, 200, 350, 500, 0 }, new[] { 0, 1, 2, 3, 4 }));
        list.Add(new Opt("npc", "Počet NPC", 2, new[] { "5", "15", "30", "50", "80" },
            new float[] { 5, 15, 30, 50, 80 }, new[] { 0, 1, 2, 3, 4 }));
        list.Add(new Opt("cookieAnim", "Padající sušenky", 2, new[] { "Vypnuto", "Zapnuto" }, null, null));
        list.Add(new Opt("rain", "Intenzita deště", 2, new[] { "Minimální", "Nízká", "Střední", "Vysoká", "Maximální" },
            new float[] { 500, 2000, 4000, 6000, 8000 }, new[] { 0, 1, 2, 3, 4 }));

        opts = list;
        idx.Clear();
        for (int i = 0; i < opts.Count; i++) idx[opts[i].id] = i;
        cur = new int[opts.Count];

        Load();
    }

    private static int V(string id) => cur[idx[id]];
    private static float F(string id) { var o = opts[idx[id]]; return o.vals != null ? o.vals[cur[idx[id]]] : cur[idx[id]]; }

    private static void Load()
    {
        bool firstRun = !PlayerPrefs.HasKey("set_preset");

        for (int i = 0; i < opts.Count; i++)
        {
            var o = opts[i];
            int def = 0;
            if (o.id == "preset") def = DefaultPreset;
            else if (o.preset != null) def = o.preset[DefaultPreset];
            else if (o.id == "full") def = Screen.fullScreen ? 1 : 0;
            else if (o.id == "vol") def = 10;
            else if (o.id == "cookieAnim") def = 1;
            else if (o.id == "res") def = FindResolution(Screen.width, Screen.height);

            if (!firstRun && o.id == "res")
            {
                string s = PlayerPrefs.GetString("set_res", "");
                var p = s.Split('x');
                if (p.Length == 2 && int.TryParse(p[0], out int w) && int.TryParse(p[1], out int h))
                    def = FindResolution(w, h);
            }
            else if (!firstRun)
            {
                def = PlayerPrefs.GetInt("set_" + o.id, def);
            }
            cur[i] = Mathf.Clamp(def, 0, o.names.Length - 1);
        }
        cur[0] = DetectPreset();
    }

    private static int FindResolution(int w, int h)
    {
        for (int i = 0; i < resList.Count; i++) if (resList[i].x == w && resList[i].y == h) return i;
        return resList.Count - 1;
    }

    private static void Save()
    {
        for (int i = 0; i < opts.Count; i++)
        {
            if (opts[i].id == "res")
            {
                var r = resList[Mathf.Clamp(cur[i], 0, resList.Count - 1)];
                PlayerPrefs.SetString("set_res", r.x + "x" + r.y);
            }
            else PlayerPrefs.SetInt("set_" + opts[i].id, cur[i]);
        }
        PlayerPrefs.Save();
    }

    private static int DetectPreset()
    {
        for (int p = 0; p < 5; p++)
        {
            bool match = true;
            for (int i = 0; i < opts.Count && match; i++)
                if (opts[i].preset != null && cur[i] != opts[i].preset[p]) match = false;
            if (match) return p;
        }
        return CustomPreset;
    }

    private static void SetPreset(int p)
    {
        for (int i = 0; i < opts.Count; i++)
            if (opts[i].preset != null) cur[i] = opts[i].preset[p];
        cur[0] = p;
    }

    public static bool CookieAnimation
    {
        get { EnsureLoaded(); return V("cookieAnim") == 1; }
    }

    /// <summary>0 = Vypnuto, 1 = Jemné, 2 = Střední, 3 = Agresivní (viz AutoLod).</summary>
    public static int AutoLodLevel
    {
        get { EnsureLoaded(); return V("lodAuto"); }
    }

    /// <summary>Do kolika metrů jsou vidět domy (0 = vždy), viz HouseLod.</summary>
    public static float HouseDistance
    {
        get { EnsureLoaded(); return F("houseDist"); }
    }

    /// <summary>Použije všechna nastavení. Volá se při startu, při načtení scény i po každé změně.</summary>
    public static void ApplyAll()
    {
        EnsureLoaded();

        // grafika
        float sd = F("shDist");
        QualitySettings.shadows = sd <= 0f ? ShadowQuality.Disable : ShadowQuality.All;
        QualitySettings.shadowDistance = Mathf.Max(1f, sd);
        QualitySettings.shadowResolution = (ShadowResolution)V("shRes");
        QualitySettings.antiAliasing = (int)F("aa");
        ApplyUrp(sd, V("shRes"), (int)F("aa"));   // URP QualitySettings ignoruje, bere hodnoty z URP assetu
        QualitySettings.globalTextureMipmapLimit = V("tex");
        QualitySettings.anisotropicFiltering = (AnisotropicFiltering)V("aniso");

        // LOD: jeden posuvník "Detaily objektů" řídí vzdálenosti přepínání LOD u všeho
        float lodMul = F("lod");
        QualitySettings.lodBias = lodMul;                       // objekty s LODGroup + Auto-LOD (viz AutoLod)
        QualitySettings.skinWeights = lodMul <= 0.5f ? SkinWeights.OneBone
                                    : lodMul <= 0.75f ? SkinWeights.TwoBones
                                    : SkinWeights.FourBones;    // levnější animace postav na nízkých detailech
        ApplyTerrainLod(lodMul);                                // tráva, stromy (billboardy), síť terénu

        // obraz a zvuk
        QualitySettings.vSyncCount = V("vsync");
        Application.targetFrameRate = (int)F("fps");
        AudioListener.volume = F("vol");

        // okno
        var r = resList[Mathf.Clamp(V("res"), 0, resList.Count - 1)];
        bool full = V("full") == 1;
        if (Screen.width != r.x || Screen.height != r.y || Screen.fullScreen != full)
            Screen.SetResolution(r.x, r.y, full ? FullScreenMode.FullScreenWindow : FullScreenMode.Windowed);

        // věci ve hře (když ve scéně nejsou, přeskočí se)
        var cam = Camera.main;
        if (cam != null)
        {
            float view = F("view");
            int terrainLayer = LayerMask.NameToLayer("Terrain");
            var distances = new float[32];

            if (terrainLayer >= 0)
            {
                cam.farClipPlane = 3000f;       // terén je vidět daleko
                for (int i = 0; i < 32; i++) distances[i] = view;
                distances[terrainLayer] = 0f;   // 0 = až po farClipPlane
            }
            else cam.farClipPlane = view;

            cam.layerCullDistances = distances;
        }

        // DistanceRenderCulling se nepoužívá: mizení řeší kamera výše a vrstva Terrain zůstává
        var cull = FindFirstObjectByType<DistanceRenderCulling>();
        if (cull != null) cull.enabled = false;

        var npc = FindFirstObjectByType<NPCSpawner>();
        if (npc != null) npc.SetMaxNPCs((int)F("npc"));

        if (WeatherSystem.Instance != null)
            WeatherSystem.Instance.maxRainPerSecond = (int)F("rain");
    }


    // ------------------------------------------------------------------
    // URP: stíny a vyhlazování hran se berou z URP assetu, QualitySettings je ignoruje.
    // Hodnoty se mění přes reflexi (názvy polí odpovídají serializovanému URP assetu),
    // původní hodnoty se v editoru po skončení hry vrátí, ať se asset v projektu nezmění.
    // ------------------------------------------------------------------

    private static readonly List<(UnityEngine.Rendering.RenderPipelineAsset asset, System.Reflection.FieldInfo field, object value)> urpOriginals
        = new List<(UnityEngine.Rendering.RenderPipelineAsset, System.Reflection.FieldInfo, object)>();
    private static readonly HashSet<string> urpRemembered = new HashSet<string>();
    private static bool urpRestoreHooked;

    private static System.Reflection.FieldInfo UrpField(UnityEngine.Rendering.RenderPipelineAsset asset, string name)
    {
        var f = asset.GetType().GetField(name,
            System.Reflection.BindingFlags.Instance |
            System.Reflection.BindingFlags.Public |
            System.Reflection.BindingFlags.NonPublic);
        if (f == null) return null;

        string key = asset.GetEntityId() + "/" + name;
        if (urpRemembered.Add(key))
        {
            urpOriginals.Add((asset, f, f.GetValue(asset)));
#if UNITY_EDITOR
            if (!urpRestoreHooked) { urpRestoreHooked = true; Application.quitting += RestoreUrp; }
#endif
        }
        return f;
    }

    private static void SetUrp(UnityEngine.Rendering.RenderPipelineAsset asset, string name, object value)
    {
        var f = UrpField(asset, name);
        if (f == null) return;
        object v = f.FieldType.IsEnum ? Enum.ToObject(f.FieldType, value) : Convert.ChangeType(value, f.FieldType);
        f.SetValue(asset, v);
    }

    /// <summary>Zapnuto = vrátí hodnotu, kterou má asset z projektu; vypnuto = false.</summary>
    private static void SetUrpEnabled(UnityEngine.Rendering.RenderPipelineAsset asset, string name, bool enabled)
    {
        var f = UrpField(asset, name);
        if (f == null) return;

        bool original = true;
        foreach (var o in urpOriginals)
            if (o.asset == asset && o.field == f) { original = o.value is bool b ? b : true; break; }

        f.SetValue(asset, enabled && original);
    }

    private static void RestoreUrp()
    {
        foreach (var o in urpOriginals)
            if (o.asset != null) o.field.SetValue(o.asset, o.value);
    }

    private static void ApplyUrp(float shadowDistance, int shadowQuality, int msaa)
    {
        var asset = UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline;
        if (asset == null) return;   // ne-URP projekt, stačí QualitySettings

        bool shadowsOn = shadowDistance > 0f;
        SetUrpEnabled(asset, "m_MainLightShadowsSupported", shadowsOn);
        SetUrpEnabled(asset, "m_AdditionalLightShadowsSupported", shadowsOn);
        if (shadowsOn) SetUrp(asset, "m_ShadowDistance", shadowDistance);

        int[] shadowRes = { 512, 1024, 2048, 4096 };   // Nízká, Střední, Vysoká, Velmi vysoká
        SetUrp(asset, "m_MainLightShadowmapResolution", shadowRes[Mathf.Clamp(shadowQuality, 0, shadowRes.Length - 1)]);

        SetUrp(asset, "m_MSAA", Mathf.Max(1, msaa));    // 0 = vypnuto -> 1
    }

    /// <summary>LOD terénu: m = 1 odpovídá výchozím hodnotám Unity, vyšší = detailnější do větší dálky.</summary>
    private static void ApplyTerrainLod(float m)
    {
        foreach (var t in Terrain.activeTerrains)
        {
            if (t == null) continue;
            t.heightmapPixelError = Mathf.Clamp(5f / m, 1f, 20f);  // nižší = jemnější síť terénu
            t.basemapDistance = 1000f * m;
            t.detailObjectDistance = 80f * m;                      // tráva a detaily
            t.treeBillboardDistance = 50f * m;                     // dál se stromy mění na billboardy
            t.treeCrossFadeLength = 20f;                           // plynulý přechod, bez poskočení
            t.treeMaximumFullLODCount = Mathf.RoundToInt(50f * m); // kolik stromů smí být naplno
        }
    }

    // ------------------------------------------------------------------
    // UI
    // ------------------------------------------------------------------

    private GameObject panel;
    private TextMeshProUGUI[] valueTexts;
    private bool oldControlsHidden;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        EnsureLoaded();
        EnsureEventSystem();
        Build();
        panel.SetActive(false);
        ApplyAll();
    }

    private void OnDestroy() { if (Instance == this) { Instance = null; IsOpen = false; } }

    private void Update()
    {
        if (panel != null && panel.activeSelf && Keyboard.current != null && Keyboard.current.escapeKey.wasPressedThisFrame)
            Close();
    }

    /// <summary>Schová staré ovládací prvky na starém canvasu, aby zůstalo jen pozadí.</summary>
    private void HideOldControls()
    {
        if (oldControlsHidden || settingsCanvas == null) return;
        oldControlsHidden = true;

        foreach (var s in settingsCanvas.GetComponentsInChildren<Selectable>(true))
            s.gameObject.SetActive(false);
        foreach (var t in settingsCanvas.GetComponentsInChildren<TMP_Text>(true))
            t.gameObject.SetActive(false);
    }

    public void Open()
    {
        // Ve hře (pauza) často zbývají mrtvé reference z hlavního menu – nikdy kvůli nim nesmí spadnout Open.
        try
        {
            if (settingsCanvas != null)
            {
                settingsCanvas.SetActive(true);
                HideOldControls();
            }
        }
        catch (MissingReferenceException) { settingsCanvas = null; }

        try
        {
            if (mainMenuCanvas != null) mainMenuCanvas.SetActive(false);
        }
        catch (MissingReferenceException) { mainMenuCanvas = null; }

        if (panel == null)
        {
            // Awake se nestihl / Build selhal – zkus znovu
            EnsureEventSystem();
            if (panel == null) Build();
            if (panel == null)
            {
                Debug.LogError("[Settings] Open: panel je null, UI se nepostavilo.");
                IsOpen = false;
                return;
            }
        }

        panel.SetActive(true);
        IsOpen = true;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        RefreshAll();
    }

    public void Close()
    {
        Save();
        IsOpen = false;
        if (panel != null) panel.SetActive(false);

        try
        {
            if (settingsCanvas != null) settingsCanvas.SetActive(false);
        }
        catch (MissingReferenceException) { settingsCanvas = null; }

        // Hlavní menu obnov jen mimo pauzu (ve hře mainMenuCanvas neexistuje / je mrtvý)
        if (!PauseMenuUI.IsPaused)
        {
            try
            {
                if (mainMenuCanvas != null) mainMenuCanvas.SetActive(true);
            }
            catch (MissingReferenceException) { mainMenuCanvas = null; }
        }
    }

    public void BackToMainMenu() => Close(); // kvůli starým tlačítkům

    private void Change(int i, int delta)
    {
        var o = opts[i];
        int n = o.names.Length;

        if (o.id == "preset")
        {
            int p = cur[0];
            if (p == CustomPreset) p = delta > 0 ? 0 : 4;
            else p = (p + delta + 5) % 5;
            SetPreset(p);
        }
        else
        {
            cur[i] = (cur[i] + delta + n) % n;
            if (o.preset != null) cur[0] = DetectPreset();
        }

        ApplyAll();
        Save();
        RefreshAll();
    }

    private void RefreshAll()
    {
        for (int i = 0; i < opts.Count; i++)
        {
            valueTexts[i].text = opts[i].names[cur[i]];
            valueTexts[i].color = (i == 0 && cur[0] == CustomPreset) ? mutedColor : accentColor;
        }
    }

    private void Build()
    {
        var canvasGo = new GameObject("SettingsCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 500;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        panel = NewUI("SettingsOverlay", canvasGo.transform);
        Stretch(panel.GetComponent<RectTransform>());
        var dim = panel.AddComponent<Image>();
        dim.color = settingsCanvas != null ? new Color(0f, 0f, 0f, 0f) : dimColor;

        var card = NewUI("Card", panel.transform);
        var crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(1760, 860);
        card.AddComponent<Image>().color = cardColor;
        VLG(card, 16, new RectOffset(36, 36, 28, 24), TextAnchor.UpperLeft, true);

        var title = Text(card.transform, "NASTAVENÍ", 46, accentColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        title.characterSpacing = 8;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;

        var divider = NewUI("Divider", card.transform);
        divider.AddComponent<Image>().color = accentColor;
        divider.AddComponent<LayoutElement>().preferredHeight = 3;

        var body = NewUI("Body", card.transform);
        body.AddComponent<LayoutElement>().flexibleHeight = 1;
        var bh = body.AddComponent<HorizontalLayoutGroup>();
        bh.spacing = 22;
        bh.childControlWidth = true;
        bh.childControlHeight = true;
        bh.childForceExpandWidth = true;
        bh.childForceExpandHeight = true;

        string[] groupNames = { "OBECNÉ", "GRAFIKA", "SVĚT A VÝKON" };
        var columns = new Transform[3];
        for (int g = 0; g < 3; g++)
        {
            var col = NewUI("Column" + g, body.transform);
            col.AddComponent<Image>().color = columnColor;
            col.AddComponent<LayoutElement>().flexibleWidth = 1;
            VLG(col, 10, new RectOffset(18, 18, 18, 18), TextAnchor.UpperLeft, true);
            var head = Text(col.transform, groupNames[g], 28, accentColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
            head.characterSpacing = 6;
            head.gameObject.AddComponent<LayoutElement>().preferredHeight = 44;
            columns[g] = col.transform;
        }

        valueTexts = new TextMeshProUGUI[opts.Count];
        for (int i = 0; i < opts.Count; i++) BuildRow(columns[opts[i].group], i);

        // spodní lišta
        var bottom = NewUI("Bottom", card.transform);
        bottom.AddComponent<LayoutElement>().preferredHeight = 70;
        var bt = bottom.AddComponent<HorizontalLayoutGroup>();
        bt.spacing = 20;
        bt.childAlignment = TextAnchor.MiddleCenter;
        bt.childControlWidth = true;
        bt.childControlHeight = true;
        bt.childForceExpandWidth = false;
        bt.childForceExpandHeight = false;

        MakeButton(bottom.transform, "VÝCHOZÍ (High)", 300, () => { SetPreset(DefaultPreset); ApplyAll(); Save(); RefreshAll(); });
        MakeButton(bottom.transform, "ZPĚT", 300, Close);

        var hint = Text(card.transform,
            $"<color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>[Esc]</color> zpět     Změny se použijí hned     Limit FPS funguje jen při vypnutém VSync",
            22, mutedColor, FontStyles.Normal, TextAlignmentOptions.Center);
        hint.gameObject.AddComponent<LayoutElement>().preferredHeight = 32;
    }

    private void BuildRow(Transform parent, int i)
    {
        var o = opts[i];
        var row = NewUI("Row_" + o.id, parent);
        row.AddComponent<Image>().color = rowColor;
        row.AddComponent<LayoutElement>().preferredHeight = 62;
        var h = row.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(18, 10, 6, 6);
        h.spacing = 8;
        h.childAlignment = TextAnchor.MiddleLeft;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = false;
        h.childForceExpandHeight = false;

        var label = Text(row.transform, o.label, 24, textColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        label.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        int index = i;
        MakeArrow(row.transform, "<", () => Change(index, -1));
        var val = Text(row.transform, "", 24, accentColor, FontStyles.Bold, TextAlignmentOptions.Center);
        var le = val.gameObject.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 170;
        MakeArrow(row.transform, ">", () => Change(index, 1));
        valueTexts[i] = val;
    }

    private void MakeArrow(Transform parent, string symbol, Action onClick)
    {
        var go = NewUI("Arrow", parent);
        var img = go.AddComponent<Image>();
        img.color = arrowColor;
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = 46;
        le.preferredHeight = le.minHeight = 46;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.highlightedColor = new Color(1.25f, 1.25f, 1.25f, 1f);
        cb.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick());
        // "<" a ">" by se jinak mohly brát jako začátek rich text značky
        var t = Text(go.transform, symbol, 28, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
        t.richText = false;
        Stretch(t.rectTransform);
    }

    private void MakeButton(Transform parent, string label, float width, Action onClick)
    {
        var go = NewUI("Button", parent);
        var img = go.AddComponent<Image>();
        img.color = accentColor;
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = width;
        le.preferredHeight = le.minHeight = 60;
        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.highlightedColor = new Color(0.86f, 0.86f, 0.86f, 1f);
        cb.pressedColor = new Color(0.7f, 0.7f, 0.7f, 1f);
        btn.colors = cb;
        btn.onClick.AddListener(() => onClick());
        var t = Text(go.transform, label, 26, darkText, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(t.rectTransform);
    }

    private static void VLG(GameObject go, float spacing, RectOffset padding, TextAnchor align, bool expandWidth)
    {
        var v = go.AddComponent<VerticalLayoutGroup>();
        v.spacing = spacing;
        v.padding = padding;
        v.childAlignment = align;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = expandWidth;
        v.childForceExpandHeight = false;
    }

    private TextMeshProUGUI Text(Transform parent, string txt, int size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var go = NewUI("Text", parent);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = txt; t.fontSize = size; t.color = color; t.fontStyle = style;
        t.alignment = align; t.richText = true; t.raycastTarget = false;
        return t;
    }

    private static GameObject NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
    }
}

/// <summary>Vytvoří se sám při startu hry a po každém načtení scény znovu použije uložená nastavení.</summary>
public class SettingsApplier : MonoBehaviour
{
    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        var go = new GameObject("SettingsApplier");
        DontDestroyOnLoad(go);
        go.AddComponent<SettingsApplier>();
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnLoaded;
        StartCoroutine(ApplyLater());
    }

    private void OnDisable() { SceneManager.sceneLoaded -= OnLoaded; }

    private void OnLoaded(Scene s, LoadSceneMode m) { StartCoroutine(ApplyLater()); }

    // počká, až doběhnou Start() ostatních skriptů
    private IEnumerator ApplyLater()
    {
        yield return null;
        yield return null;
        SettingsManager.ApplyAll();
    }
}

/// <summary>
/// Automatické LOD bez nutnosti cokoliv nastavovat v editoru. Vytvoří se samo při startu hry.
///
///  1) MALÉ OBJEKTY: každému menšímu objektu (kameny, bedny, rekvizity...) přidá LODGroup, který ho
///     schová, až je na obrazovce moc malý. Práh určuje volba Auto-LOD, vzdálenost navíc škáluje
///     "Detaily objektů" (QualitySettings.lodBias). Hotovo jádrem Unity (bez skriptu v každém snímku).
///  2) SUŠENKY: zblízka model, z dálky jednoduchý válec (taky LODGroup, takže zadarmo za běhu).
///  3) ANIMÁTORY: mimo záběr se nepočítají transformace kostí.
///
/// Vše se dělá po částech (max. FrameBudgetMs za snímek), takže při načtení scény ani při spawnu
/// stovek sušenek nic neseká. Ladění: F8 (editor / development build) ukáže počty na obrazovce.
/// </summary>
public class AutoLod : MonoBehaviour
{
    public static AutoLod Instance;

    /// <summary>Výška objektu na obrazovce (0-1), pod kterou zmizí. Pořadí: Vypnuto, Jemné, Střední, Agresivní.</summary>
    public static readonly float[] CullHeights = { 0f, 0.004f, 0.010f, 0.020f };

    private const float MaxObjectSize = 40f;          // větší věci (budovy, země) se nechají být
    private const float FrameBudgetMs = 1.5f;         // kolik ms za snímek smí LOD práce zabrat
    private const float PickupSwitchDistance = 25f;   // do kolika m (při lodBias 1) je u sušenky model, dál válec
    private const float PickupPollInterval = 0.25f;

    private struct Entry { public LODGroup group; public LOD[] lods; }

    private readonly List<Entry> entries = new List<Entry>(2048);
    private readonly Queue<Renderer> pending = new Queue<Renderer>(2048);
    private readonly Queue<ItemPickup> pendingPickups = new Queue<ItemPickup>(256);
    private readonly HashSet<EntityId> known = new HashSet<EntityId>();

    private float sweepCull = -1f;
    private int sweepIndex = -1;
    private float nextPoll, nextCompact;
    private int pickupLods;
    private int skipLayers;
    private Mesh cylinderMesh;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void Boot()
    {
        if (Instance != null) return;
        var go = new GameObject("AutoLod");
        DontDestroyOnLoad(go);
        go.AddComponent<AutoLod>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        skipLayers = LayerMask.GetMask("Terrain", "UI", "Water");
    }

    private void OnEnable()
    {
        SceneManager.sceneLoaded += OnSceneLoaded;
        StartCoroutine(ScanScene());
    }

    private void OnDisable() { SceneManager.sceneLoaded -= OnSceneLoaded; }

    private void OnSceneLoaded(Scene s, LoadSceneMode mode)
    {
        if (mode == LoadSceneMode.Single)
        {
            entries.Clear(); pending.Clear(); pendingPickups.Clear(); known.Clear();
            sweepIndex = -1; sweepCull = -1f; pickupLods = 0;
        }
        StartCoroutine(ScanScene());
    }

    /// <summary>Ručně přidá LOD objektu, který vznikl za běhu (spawnery apod.).</summary>
    public void Register(GameObject root)
    {
        if (root == null) return;
        foreach (var r in root.GetComponentsInChildren<MeshRenderer>(false)) pending.Enqueue(r);
    }

    // jednorázově po načtení scény: sesbírá objekty a rozloží zpracování do dalších snímků
    private IEnumerator ScanScene()
    {
        yield return null; yield return null; yield return null;   // ať doběhnou Awake/Start

        var renderers = FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None);
        for (int i = 0; i < renderers.Length; i++) pending.Enqueue(renderers[i]);

        foreach (var a in FindObjectsByType<Animator>(FindObjectsInactive.Exclude, FindObjectsSortMode.None))
            if (a.cullingMode == AnimatorCullingMode.AlwaysAnimate)
                a.cullingMode = AnimatorCullingMode.CullUpdateTransforms;
    }

    private void Update()
    {
        var sw = System.Diagnostics.Stopwatch.StartNew();

        // změna volby Auto-LOD: prahy všech objektů se přepočítají postupně
        float cull = CullHeights[Mathf.Clamp(SettingsManager.AutoLodLevel, 0, CullHeights.Length - 1)];
        if (!Mathf.Approximately(cull, sweepCull)) { sweepCull = cull; sweepIndex = 0; }

        if (Time.unscaledTime >= nextPoll)
        {
            nextPoll = Time.unscaledTime + PickupPollInterval;
            PollPickups();
        }

        while (pendingPickups.Count > 0 && sw.Elapsed.TotalMilliseconds < FrameBudgetMs)
            CreatePickupLod(pendingPickups.Dequeue());

        while (pending.Count > 0 && sw.Elapsed.TotalMilliseconds < FrameBudgetMs)
            CreateCullLod(pending.Dequeue());

        if (sweepIndex >= 0)
        {
            while (sweepIndex < entries.Count && sw.Elapsed.TotalMilliseconds < FrameBudgetMs)
            {
                var e = entries[sweepIndex++];
                if (e.group == null) continue;
                e.lods[0].screenRelativeTransitionHeight = sweepCull;
                e.group.SetLODs(e.lods);
            }
            if (sweepIndex >= entries.Count) sweepIndex = -1;
        }
        else if (Time.unscaledTime >= nextCompact)
        {
            nextCompact = Time.unscaledTime + 30f;
            entries.RemoveAll(e => e.group == null);   // smazané objekty
            if (known.Count > 50000) known.Clear();
        }

#if UNITY_EDITOR || DEVELOPMENT_BUILD
        if (Keyboard.current != null && Keyboard.current.f8Key.wasPressedThisFrame) showDebug = !showDebug;
#endif
    }

    // ---------------------------------------------------------------- malé objekty: zmizí, když jsou moc malé

    private void CreateCullLod(Renderer r)
    {
        if (r == null || !known.Add(r.GetEntityId())) return;

        var go = r.gameObject;
        if (!r.enabled || !go.activeInHierarchy) return;
        if (((1 << go.layer) & skipLayers) != 0) return;
        if (r.shadowCastingMode == UnityEngine.Rendering.ShadowCastingMode.ShadowsOnly) return;
        if (r.GetComponentInParent<LODGroup>(true) != null) return;            // už má vlastní LOD
        if (r.GetComponentInParent<ItemPickup>(true) != null) return;          // předměty nemizí (sušenky řeší CreatePickupLod)
        if (r.GetComponentInParent<CharacterController>(true) != null) return; // hráč a postavy

        Vector3 size = r.bounds.size;
        float big = Mathf.Max(size.x, Mathf.Max(size.y, size.z));
        if (big < 0.001f || big > MaxObjectSize) return;

        var g = go.AddComponent<LODGroup>();
        g.fadeMode = LODFadeMode.None;
        var lods = new[] { new LOD(sweepCull, new[] { r }) };
        g.SetLODs(lods);
        g.RecalculateBounds();
        entries.Add(new Entry { group = g, lods = lods });
    }

    // ---------------------------------------------------------------- sušenky: model blízko, válec daleko

    private void PollPickups()
    {
        foreach (var p in ItemPickup.All)
        {
            if (p == null || !known.Add(p.GetEntityId())) continue;
            if (IsCookie(p) && p.GetComponent<CookieLOD>() == null)   // sušenky s CookieLOD řeší CookieSpawner
                pendingPickups.Enqueue(p);
        }
    }

    private static bool IsCookie(ItemPickup p)
    {
        string n = p.name;
        var cs = CookieSpawner.Instance;
        if (cs != null && cs.cookiePrefab != null &&
            n.StartsWith(cs.cookiePrefab.name, StringComparison.OrdinalIgnoreCase)) return true;

        return n.IndexOf("cookie", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("sušen", StringComparison.OrdinalIgnoreCase) >= 0
            || n.IndexOf("susen", StringComparison.OrdinalIgnoreCase) >= 0;
    }

    private void CreatePickupLod(ItemPickup p)
    {
        if (p == null) return;
        var root = p.gameObject;
        if (!root.activeInHierarchy || root.GetComponent<LODGroup>() != null) return;

        var meshRenderers = root.GetComponentsInChildren<MeshRenderer>(false);
        if (meshRenderers.Length == 0) return;
        if (!TryLocalBounds(root.transform, meshRenderers, out Bounds lb)) return;

        // --- válec o velikosti sušenky (osa válce = nejtenčí rozměr, sušenka je plochý disk)
        var proxy = new GameObject("LOD_Proxy");
        var pt = proxy.transform;
        pt.SetParent(root.transform, false);
        pt.localPosition = lb.center;

        Vector3 e = lb.size;
        if (e.y <= e.x && e.y <= e.z)
        {
            pt.localRotation = Quaternion.identity;
            pt.localScale = new Vector3((e.x + e.z) * 0.5f, e.y * 0.5f, (e.x + e.z) * 0.5f);
        }
        else if (e.x <= e.z)
        {
            pt.localRotation = Quaternion.Euler(0f, 0f, 90f);
            pt.localScale = new Vector3((e.y + e.z) * 0.5f, e.x * 0.5f, (e.y + e.z) * 0.5f);
        }
        else
        {
            pt.localRotation = Quaternion.Euler(90f, 0f, 0f);
            pt.localScale = new Vector3((e.x + e.y) * 0.5f, e.z * 0.5f, (e.x + e.y) * 0.5f);
        }

        proxy.AddComponent<MeshFilter>().sharedMesh = GetCylinder();
        var pr = proxy.AddComponent<MeshRenderer>();
        pr.sharedMaterial = meshRenderers[0].sharedMaterial;
        pr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        pr.receiveShadows = false;

        // --- práh přepnutí: výška sušenky na obrazovce ve vzdálenosti PickupSwitchDistance
        Vector3 ls = root.transform.lossyScale;
        float worldSize = Mathf.Max(e.x, Mathf.Max(e.y, e.z)) * Mathf.Max(ls.x, Mathf.Max(ls.y, ls.z));
        var cam = Camera.main;
        float fov = cam != null ? cam.fieldOfView : 60f;
        float nearHeight = worldSize / (2f * PickupSwitchDistance * Mathf.Tan(fov * 0.5f * Mathf.Deg2Rad));
        nearHeight = Mathf.Clamp(nearHeight, 0.001f, 0.9f);

        var model = new Renderer[meshRenderers.Length];
        for (int i = 0; i < model.Length; i++) model[i] = meshRenderers[i];

        var lods = new LOD[2];
        lods[0] = new LOD(nearHeight, model);            // blízko: model
        lods[1] = new LOD(0f, new Renderer[] { pr });    // daleko: válec (nikdy nezmizí)

        var g = root.AddComponent<LODGroup>();
        g.fadeMode = LODFadeMode.None;
        g.SetLODs(lods);
        g.RecalculateBounds();
        pickupLods++;
    }

    private static bool TryLocalBounds(Transform root, MeshRenderer[] rs, out Bounds result)
    {
        bool has = false;
        result = new Bounds();
        foreach (var r in rs)
        {
            var mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;

            Bounds mb = mf.sharedMesh.bounds;
            for (int i = 0; i < 8; i++)
            {
                Vector3 corner = mb.center + new Vector3(
                    (i & 1) == 0 ? -mb.extents.x : mb.extents.x,
                    (i & 2) == 0 ? -mb.extents.y : mb.extents.y,
                    (i & 4) == 0 ? -mb.extents.z : mb.extents.z);
                Vector3 pt = root.InverseTransformPoint(mf.transform.TransformPoint(corner));
                if (!has) { result = new Bounds(pt, Vector3.zero); has = true; }
                else result.Encapsulate(pt);
            }
        }
        return has;
    }

    private Mesh GetCylinder()
    {
        if (cylinderMesh == null)
        {
            var tmp = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            cylinderMesh = tmp.GetComponent<MeshFilter>().sharedMesh;
            var col = tmp.GetComponent<Collider>();
            if (col != null) col.enabled = false;
            Destroy(tmp);
        }
        return cylinderMesh;
    }

    // ---------------------------------------------------------------- ladění (F8)
#if UNITY_EDITOR || DEVELOPMENT_BUILD
    private bool showDebug;

    private void OnGUI()
    {
        if (!showDebug) return;
        GUI.Label(new Rect(12, 12, 900, 28),
            "Auto-LOD: " + entries.Count + " malých objektů (práh " + sweepCull.ToString("0.000") + ")  |  sušenek s LOD: "
            + pickupLods + "  |  ve frontě: " + (pending.Count + pendingPickups.Count)
            + "  |  lodBias: " + QualitySettings.lodBias.ToString("0.00"));
    }
#endif
}