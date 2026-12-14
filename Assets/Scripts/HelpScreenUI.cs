using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
#endif

/// <summary>
/// Vytvoří v levém horním rohu nápis [H] Nápověda a po stisku H zobrazí
/// přehlednou obrazovku s ovládáním a cíli hry. Všechny ikony se kreslí kódem,
/// takže nepotřebuješ žádné obrázky ani assety.
///
/// Použití: přidej skript na libovolný GameObject ve scéně a spusť hru.
/// </summary>
public class HelpScreenUI : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    [Header("Ovládání")]
#if ENABLE_INPUT_SYSTEM
    [SerializeField] private Key toggleKey = Key.H;
#else
    [SerializeField] private KeyCode toggleKey = KeyCode.H;
#endif
    [SerializeField] private bool showOnStart = false;
    [SerializeField] private bool pauseGameWhileOpen = false;

    [Header("Vlastní obrázky (nepovinné, prázdné = nakreslená ikona)")]
    [SerializeField] private Sprite cookieImage;
    [SerializeField] private Sprite swapImage;
    [SerializeField] private Sprite coinImage;
    [SerializeField] private Sprite upgradeImage;
    [SerializeField] private Sprite mouseImage;
    [SerializeField] private Sprite busImage;

    [Header("Barvy")]
    [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.72f);
    [SerializeField] private Color cardColor = new Color32(0x1B, 0x1D, 0x2A, 245);
    [SerializeField] private Color columnColor = new Color32(0x24, 0x27, 0x3B, 255);
    [SerializeField] private Color accentColor = new Color32(0xF2, 0xB8, 0x4B, 255);
    [SerializeField] private Color textColor = new Color32(0xE6, 0xE8, 0xF0, 255);
    [SerializeField] private Color mutedColor = new Color32(0x8D, 0x92, 0xAA, 255);
    [SerializeField] private Color keyFace = new Color32(0x3A, 0x3E, 0x5C, 255);
    [SerializeField] private Color keyShadow = new Color32(0x12, 0x13, 0x1D, 255);

    private GameObject overlay;
    private Sprite rounded;
    private Sprite iconCookie, iconSwap, iconCoin, iconUpgrade, iconMouse, iconArrow, iconBus, iconHouse, iconVacuum, iconFlashlight;
    private bool isOpen;
    private float previousTimeScale = 1f;

    private static readonly Color Clear = new Color(0, 0, 0, 0);

    private void Awake()
    {
        rounded = CreateRoundedSprite(64, 16);
        CreateIcons();
        Build();
        SetOpen(showOnStart);
    }

    private void Update()
    {
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return;
        if (kb[toggleKey].wasPressedThisFrame) Toggle();
        else if (isOpen && kb.escapeKey.wasPressedThisFrame) SetOpen(false);
#else
        if (Input.GetKeyDown(toggleKey)) Toggle();
        else if (isOpen && Input.GetKeyDown(KeyCode.Escape)) SetOpen(false);
#endif
    }

    private void OnDestroy()
    {
        if (isOpen && pauseGameWhileOpen) Time.timeScale = previousTimeScale;
        IsOpen = false;
    }

    public void Toggle() => SetOpen(!isOpen);

    public void SetOpen(bool open)
    {
        if (pauseGameWhileOpen)
        {
            if (open && !isOpen) { previousTimeScale = Time.timeScale; Time.timeScale = 0f; }
            else if (!open && isOpen) { Time.timeScale = previousTimeScale; }
        }

        isOpen = open;
        IsOpen = open;
        if (overlay != null) overlay.SetActive(open);
    }

    // ------------------------------------------------------------------
    // Stavba UI
    // ------------------------------------------------------------------

    private void Build()
    {
        var canvasGo = new GameObject("HelpCanvas");
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        BuildCornerHint(canvasGo.transform);
        BuildHelpScreen(canvasGo.transform);
    }

    private void BuildCornerHint(Transform canvas)
    {
        var pill = NewUI("HelpHint", canvas);
        var rt = pill.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(0, 1);
        rt.anchoredPosition = new Vector2(30, -30);

        var img = pill.AddComponent<Image>();
        img.sprite = rounded;
        img.type = Image.Type.Sliced;
        img.color = new Color32(0x1B, 0x1D, 0x2A, 210);

        var hlg = pill.AddComponent<HorizontalLayoutGroup>();
        hlg.padding = new RectOffset(14, 22, 10, 14);
        hlg.spacing = 14;
        hlg.childAlignment = TextAnchor.MiddleCenter;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var fitter = pill.AddComponent<ContentSizeFitter>();
        fitter.horizontalFit = ContentSizeFitter.FitMode.PreferredSize;
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        Keycap(pill.transform, "H", null, 46, 46, 28);
    }

    private void BuildHelpScreen(Transform canvas)
    {
        overlay = NewUI("HelpOverlay", canvas);
        Stretch(overlay.GetComponent<RectTransform>());
        overlay.AddComponent<Image>().color = dimColor;

        var card = NewUI("Card", overlay.transform);
        var cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0.5f, 0.5f);
        cardRt.sizeDelta = new Vector2(1400, 1060);
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = rounded;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = cardColor;

        var vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(32, 32, 28, 24);
        vlg.spacing = 16;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var header = NewUI("Header", card.transform);
        header.AddComponent<LayoutElement>().preferredHeight = 64;
        var hh = header.AddComponent<HorizontalLayoutGroup>();
        hh.childControlWidth = true;
        hh.childControlHeight = true;
        hh.childForceExpandWidth = false;
        hh.childForceExpandHeight = true;
        hh.spacing = 20;

        var title = Text(header.transform, "NÁPOVĚDA", 46, accentColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        title.characterSpacing = 8;
        title.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        var closeRow = NewUI("CloseHint", header.transform);
        var ch = closeRow.AddComponent<HorizontalLayoutGroup>();
        ch.spacing = 10;
        ch.childAlignment = TextAnchor.MiddleRight;
        ch.childControlWidth = true;
        ch.childControlHeight = true;
        ch.childForceExpandWidth = false;
        ch.childForceExpandHeight = false;
        Text(closeRow.transform, "zavřít", 26, mutedColor, FontStyles.Normal, TextAlignmentOptions.MidlineRight);
        Keycap(closeRow.transform, "H", null, 46, 46, 28);

        var divider = NewUI("Divider", card.transform);
        divider.AddComponent<Image>().color = accentColor;
        divider.AddComponent<LayoutElement>().preferredHeight = 3;

        var columns = NewUI("Columns", card.transform);
        columns.AddComponent<LayoutElement>().flexibleHeight = 1;
        var colLayout = columns.AddComponent<HorizontalLayoutGroup>();
        colLayout.spacing = 28;
        colLayout.childControlWidth = true;
        colLayout.childControlHeight = true;
        colLayout.childForceExpandWidth = true;
        colLayout.childForceExpandHeight = true;

        BuildControlsColumn(columns.transform);
        BuildGoalsColumn(columns.transform);

        var footer = Text(card.transform, "Zavřeš klávesou H nebo Esc", 24, mutedColor,
            FontStyles.Italic, TextAlignmentOptions.Center);
        footer.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
    }

    private void BuildControlsColumn(Transform parent)
    {
        var col = NewColumn(parent, "OVLÁDÁNÍ");
        const float k = 52; const int f = 24;

        var r = ControlRow(col, "Chůze");
        Keycap(r, "W", null, k, k, f);
        Keycap(r, "A", null, k, k, f);
        Keycap(r, "S", null, k, k, f);
        Keycap(r, "D", null, k, k, f);

        r = ControlRow(col, "Běh / skok");
        Keycap(r, "Shift", null, 96, k, 20);
        Keycap(r, "Mezera", null, 110, k, 20);

        r = ControlRow(col, "Přikrčení / skluz");
        Keycap(r, "C", null, k, k, f);
        Keycap(r, "Ctrl", null, 80, k, 20);

        r = ControlRow(col, "Interakce s věcmi");
        Icon(r, iconMouse, 56);

        r = ControlRow(col, "Sníst sušenku / úder předmětem");
        Keycap(r, "F", null, k, k, f);
        Keycap(r, "PTM", null, 80, k, 20);

        r = ControlRow(col, "Vysavač (sání: levé tlačítko)");
        Keycap(r, "V", null, k, k, f);

        r = ControlRow(col, "Svítilna");
        Keycap(r, "T", null, k, k, f);

        r = ControlRow(col, "Batoh / vylepšení");
        Keycap(r, "I", null, k, k, f);
        Keycap(r, "U", null, k, k, f);

        r = ControlRow(col, "Vstoupit do domu s obrysem / odejít");
        Keycap(r, "E", null, k, k, f);

        r = ControlRow(col, "Zastávka, stánek: otevřít");
        Keycap(r, "E", null, k, k, f);
        Keycap(r, "", iconArrow, k, k, f, false);
        Keycap(r, "", iconArrow, k, k, f, true);

        r = ControlRow(col, "Rychlé uložení");
        Keycap(r, "F5", null, 64, k, 20);

        r = ControlRow(col, "Pauza / zrušit menu");
        Keycap(r, "Esc", null, 80, k, 20);
    }

    private void BuildGoalsColumn(Transform parent)
    {
        var col = NewColumn(parent, "CÍL HRY");

        GoalRow(col, iconCookie, 1, "Posbírej sušenky (rukou nebo vysavačem)");
        GoalRow(col, iconSwap, 2, "Směň sušenky s lidmi");
        GoalRow(col, iconCoin, 3, "Prodej směněné věci na stánku");
        GoalRow(col, iconUpgrade, 4, "Vylepši postavu");
        GoalRow(col, iconBus, 5, "Dosáhni lvl 8 a 15 a odemkni další části města");
        GoalRow(col, iconHouse, 6, "Domy se <b>zlatým obrysem</b> jdou otevřít – vejdi dovnitř klávesou E");

        var line = NewUI("Line", col);
        line.AddComponent<Image>().color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.45f);
        line.AddComponent<LayoutElement>().preferredHeight = 2;

        InfoRow(col, iconVacuum, "Vysavač", "koupíš ve vylepšeních (U)",
            "Klávesou <b>V</b> ho vezmeš do ruky. Drž <b>levé tlačítko myši</b> a sušenky před tebou se samy přitáhnou do batohu (dosah 6 m, přes zdi nesaje).");
        InfoRow(col, iconFlashlight, "Svítilna", "koupíš ve vylepšeních (U)",
            "Klávesou <b>T</b> ji zapneš a vypneš. Baterie vydrží 3 minuty a po vybití se sama vymění za náhradní. Stav vidíš vlevo dole.");
    }

    private void InfoRow(Transform column, Sprite icon, string title, string hint, string body)
    {
        var row = NewUI("InfoRow", column);
        row.AddComponent<LayoutElement>().minHeight = 100;
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 20;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Icon(row.transform, icon, 60);

        string accent = ColorUtility.ToHtmlStringRGB(accentColor);
        string muted = ColorUtility.ToHtmlStringRGB(mutedColor);
        var t = Text(row.transform,
            $"<color=#{accent}><b>{title}</b></color>  <size=80%><color=#{muted}>{hint}</color></size>\n{body}",
            22, textColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
    }

    // ------------------------------------------------------------------
    // Stavební kameny UI
    // ------------------------------------------------------------------

    private Transform NewColumn(Transform parent, string heading)
    {
        var col = NewUI("Column", parent);
        var img = col.AddComponent<Image>();
        img.sprite = rounded;
        img.type = Image.Type.Sliced;
        img.color = columnColor;
        col.AddComponent<LayoutElement>().flexibleWidth = 1;

        var vlg = col.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(26, 26, 20, 20);
        vlg.spacing = 8;
        vlg.childAlignment = TextAnchor.UpperLeft;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var h = Text(col.transform, heading, 30, accentColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        h.characterSpacing = 6;

        var line = NewUI("Line", col.transform);
        var lineImg = line.AddComponent<Image>();
        lineImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.45f);
        line.AddComponent<LayoutElement>().preferredHeight = 2;

        return col.transform;
    }

    private Transform ControlRow(Transform column, string description)
    {
        var row = NewUI("ControlRow", column);
        row.AddComponent<LayoutElement>().minHeight = 52;
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        var keys = NewUI("Keys", row.transform);
        var kle = keys.AddComponent<LayoutElement>();
        kle.minWidth = 230;
        kle.preferredWidth = 230;
        var khl = keys.AddComponent<HorizontalLayoutGroup>();
        khl.spacing = 8;
        khl.childAlignment = TextAnchor.MiddleLeft;
        khl.childControlWidth = true;
        khl.childControlHeight = true;
        khl.childForceExpandWidth = false;
        khl.childForceExpandHeight = false;

        var t = Text(row.transform, description, 24, textColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;

        return keys.transform;
    }

    private void GoalRow(Transform column, Sprite icon, int number, string text)
    {
        var row = NewUI("GoalRow", column);
        row.AddComponent<LayoutElement>().minHeight = 72;
        var hlg = row.AddComponent<HorizontalLayoutGroup>();
        hlg.spacing = 24;
        hlg.childAlignment = TextAnchor.MiddleLeft;
        hlg.childControlWidth = true;
        hlg.childControlHeight = true;
        hlg.childForceExpandWidth = false;
        hlg.childForceExpandHeight = false;

        Icon(row.transform, icon, 60);

        string accent = ColorUtility.ToHtmlStringRGB(accentColor);
        var t = Text(row.transform, $"<color=#{accent}><b>{number}.</b></color>  {text}", 26,
            textColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
    }

    private void Icon(Transform parent, Sprite sprite, float size)
    {
        var go = NewUI("Icon", parent);
        var img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.preserveAspect = true;
        img.raycastTarget = false;
        var le = go.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = size;
        le.preferredHeight = le.minHeight = size;
    }

    private void Keycap(Transform parent, string label, Sprite icon, float w, float h, int fontSize, bool flip = false)
    {
        var root = NewUI("Key", parent);
        var le = root.AddComponent<LayoutElement>();
        le.preferredWidth = le.minWidth = w;
        le.preferredHeight = le.minHeight = h;

        var shadow = NewUI("Shadow", root.transform);
        var srt = shadow.GetComponent<RectTransform>();
        Stretch(srt);
        srt.offsetMin = new Vector2(0, -5);
        srt.offsetMax = new Vector2(0, -5);
        var simg = shadow.AddComponent<Image>();
        simg.sprite = rounded;
        simg.type = Image.Type.Sliced;
        simg.color = keyShadow;
        simg.raycastTarget = false;

        var face = NewUI("Face", root.transform);
        Stretch(face.GetComponent<RectTransform>());
        var fimg = face.AddComponent<Image>();
        fimg.sprite = rounded;
        fimg.type = Image.Type.Sliced;
        fimg.color = keyFace;
        fimg.raycastTarget = false;

        if (icon != null)
        {
            var ic = NewUI("Icon", face.transform);
            var irt = ic.GetComponent<RectTransform>();
            irt.anchorMin = irt.anchorMax = irt.pivot = new Vector2(0.5f, 0.5f);
            irt.sizeDelta = new Vector2(h * 0.55f, h * 0.55f);
            if (flip) irt.localRotation = Quaternion.Euler(0, 0, 180);
            var iimg = ic.AddComponent<Image>();
            iimg.sprite = icon;
            iimg.preserveAspect = true;
            iimg.raycastTarget = false;
        }
        else
        {
            var t = Text(face.transform, label, fontSize, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
            Stretch(t.rectTransform);
        }
    }

    private TextMeshProUGUI Text(Transform parent, string txt, int size, Color color,
        FontStyles style, TextAlignmentOptions align)
    {
        var go = NewUI("Text", parent);
        var t = go.AddComponent<TextMeshProUGUI>();
        t.text = txt;
        t.fontSize = size;
        t.color = color;
        t.fontStyle = style;
        t.alignment = align;
        t.richText = true;
        t.raycastTarget = false;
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
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // ------------------------------------------------------------------
    // Ikony kreslené kódem
    // ------------------------------------------------------------------

    private void CreateIcons()
    {
        iconCookie = cookieImage != null ? cookieImage : MakeIcon(128, CookieShader);
        iconSwap = swapImage != null ? swapImage : MakeIcon(128, SwapShader);
        iconCoin = coinImage != null ? coinImage : MakeIcon(128, CoinShader);
        iconUpgrade = upgradeImage != null ? upgradeImage : MakeIcon(128, UpgradeShader);
        iconMouse = mouseImage != null ? mouseImage : MakeIcon(128, MouseShader);
        iconBus = busImage != null ? busImage : MakeIcon(128, BusShader);
        iconArrow = MakeIcon(128, ArrowShader);
        iconHouse = MakeIcon(128, HouseShader);
        iconVacuum = MakeIcon(128, VacuumShader);
        iconFlashlight = MakeIcon(128, FlashlightShader);
    }

    private static readonly Vector2[] Chips =
    {
        new Vector2(-0.30f,  0.35f), new Vector2( 0.25f,  0.40f), new Vector2( 0.42f, -0.10f),
        new Vector2(-0.45f, -0.15f), new Vector2( 0.00f, -0.50f), new Vector2( 0.30f, -0.45f),
    };

    private static Color CookieShader(float x, float y)
    {
        if (!InCircle(x, y, 0, 0, 0.88f)) return Clear;
        foreach (var c in Chips)
            if (InCircle(x, y, c.x, c.y, 0.11f)) return new Color(0.33f, 0.19f, 0.10f, 1f);
        if (!InCircle(x, y, 0, 0, 0.78f)) return new Color(0.72f, 0.45f, 0.20f, 1f);
        return new Color(0.93f, 0.68f, 0.36f, 1f);
    }

    private static Color SwapShader(float x, float y)
    {
        if (InBox(x, y, -0.225f, 0.40f, 0.475f, 0.10f) ||
            InTri(x, y, 0.25f, 0.70f, 0.25f, 0.10f, 0.82f, 0.40f))
            return new Color(0.45f, 0.78f, 1f, 1f);
        if (InBox(x, y, 0.225f, -0.40f, 0.475f, 0.10f) ||
            InTri(x, y, -0.25f, -0.10f, -0.25f, -0.70f, -0.82f, -0.40f))
            return new Color(0.95f, 0.72f, 0.29f, 1f);
        return Clear;
    }

    private static Color CoinShader(float x, float y)
    {
        float d = Mathf.Sqrt(x * x + y * y);
        if (d > 0.88f) return Clear;
        if (d > 0.78f) return new Color(0.85f, 0.58f, 0.10f, 1f);
        if (d > 0.62f && d < 0.70f) return new Color(0.80f, 0.54f, 0.08f, 1f);
        if (InBox(x, y, 0, 0, 0.06f, 0.42f)) return new Color(0.80f, 0.54f, 0.08f, 1f);
        return new Color(0.98f, 0.77f, 0.25f, 1f);
    }

    private static Color UpgradeShader(float x, float y)
    {
        var green = new Color(0.40f, 0.86f, 0.50f, 1f);
        if (InTri(x, y, 0f, 0.90f, -0.62f, 0.20f, 0.62f, 0.20f)) return green;
        if (InBox(x, y, 0f, -0.20f, 0.22f, 0.40f)) return green;
        if (InBox(x, y, 0f, -0.82f, 0.62f, 0.08f)) return green;
        return Clear;
    }

    private static Color MouseShader(float x, float y)
    {
        var outline = new Color(0.85f, 0.87f, 0.94f, 1f);
        var body = new Color(0.16f, 0.17f, 0.25f, 1f);
        var gold = new Color(0.95f, 0.72f, 0.29f, 1f);

        float d = SegDist(x, y, 0f, -0.40f, 0f, 0.40f);
        if (d > 0.55f) return Clear;
        if (d > 0.46f) return outline;
        if (Mathf.Abs(y - 0.15f) < 0.035f) return outline;
        if (y > 0.15f)
        {
            if (Mathf.Abs(x) < 0.04f) return outline;
            if (x < 0f) return gold;
        }
        return body;
    }

    private static Color ArrowShader(float x, float y)
    {
        var white = new Color(0.92f, 0.94f, 0.98f, 1f);
        if (InTri(x, y, 0f, 0.85f, -0.62f, 0.05f, 0.62f, 0.05f)) return white;
        if (InBox(x, y, 0f, -0.35f, 0.22f, 0.45f)) return white;
        return Clear;
    }

    private static Color HouseShader(float x, float y)
    {
        var gold = new Color(0.95f, 0.72f, 0.29f, 1f);
        if (InBox(x, y, 0f, -0.62f, 0.14f, 0.22f)) return new Color(0.35f, 0.20f, 0.10f, 1f);   // dveře
        if (InBox(x, y, 0.33f, -0.22f, 0.11f, 0.11f)) return new Color(0.45f, 0.75f, 0.95f, 1f); // okno
        if (InTri(x, y, 0f, 0.88f, -0.85f, 0.10f, 0.85f, 0.10f)) return new Color(0.80f, 0.32f, 0.25f, 1f); // střecha
        if (InBox(x, y, 0f, -0.37f, 0.62f, 0.47f)) return new Color(0.93f, 0.86f, 0.72f, 1f);
        if (InBox(x, y, 0f, -0.37f, 0.70f, 0.55f)) return gold; // obrys
        return Clear;
    }

    private static Color VacuumShader(float x, float y)
    {
        var red = new Color(0.85f, 0.20f, 0.20f, 1f);
        var grey = new Color(0.62f, 0.65f, 0.70f, 1f);
        var dark = new Color(0.20f, 0.20f, 0.25f, 1f);
        if (InBox(x, y, 0.80f, 0f, 0.07f, 0.34f)) return dark;                    // ústí
        if (InBox(x, y, 0.52f, 0f, 0.22f, 0.13f)) return grey;                    // hubice
        if (InBox(x, y, -0.28f, 0.50f, 0.07f, 0.20f) ||
            InBox(x, y, -0.10f, 0.66f, 0.25f, 0.06f)) return dark;                // rukojeť
        if (InCircle(x, y, -0.55f, -0.40f, 0.16f) ||
            InCircle(x, y, 0.10f, -0.40f, 0.16f)) return dark;                    // kola
        if (InBox(x, y, -0.15f, -0.02f, 0.52f, 0.34f)) return red;                // tělo
        return Clear;
    }

    private static Color FlashlightShader(float x, float y)
    {
        var dark = new Color(0.20f, 0.21f, 0.27f, 1f);
        var metal = new Color(0.75f, 0.78f, 0.84f, 1f);
        if (InBox(x, y, -0.52f, 0f, 0.36f, 0.14f)) return dark;                   // tělo
        if (InBox(x, y, -0.06f, 0f, 0.10f, 0.24f)) return metal;                  // hlava
        if (InTri(x, y, 0.08f, 0.20f, 0.95f, 0.70f, 0.95f, -0.70f) ||
            InTri(x, y, 0.08f, 0.20f, 0.08f, -0.20f, 0.95f, -0.70f))
            return new Color(1f, 0.92f, 0.50f, 0.6f);                              // paprsek
        return Clear;
    }

    private static Color BusShader(float x, float y)
    {
        if (InCircle(x, y, -0.5f, -0.45f, 0.18f) || InCircle(x, y, 0.5f, -0.45f, 0.18f))
            return new Color(0.15f, 0.15f, 0.18f, 1f);
        if (InBox(x, y, -0.55f, 0.15f, 0.14f, 0.14f) || InBox(x, y, -0.2f, 0.15f, 0.14f, 0.14f) ||
            InBox(x, y, 0.15f, 0.15f, 0.14f, 0.14f) || InBox(x, y, 0.6f, 0.12f, 0.12f, 0.17f))
            return new Color(0.45f, 0.75f, 0.95f, 1f);
        if (InBox(x, y, 0f, -0.05f, 0.85f, 0.45f)) return new Color(0.98f, 0.77f, 0.25f, 1f);
        return Clear;
    }

    private static bool InCircle(float x, float y, float cx, float cy, float r)
        => (x - cx) * (x - cx) + (y - cy) * (y - cy) <= r * r;

    private static bool InBox(float x, float y, float cx, float cy, float hw, float hh)
        => Mathf.Abs(x - cx) <= hw && Mathf.Abs(y - cy) <= hh;

    private static float TriSign(float px, float py, float ax, float ay, float bx, float by)
        => (px - bx) * (ay - by) - (ax - bx) * (py - by);

    private static bool InTri(float x, float y, float ax, float ay, float bx, float by, float cx, float cy)
    {
        float d1 = TriSign(x, y, ax, ay, bx, by);
        float d2 = TriSign(x, y, bx, by, cx, cy);
        float d3 = TriSign(x, y, cx, cy, ax, ay);
        bool neg = d1 < 0 || d2 < 0 || d3 < 0;
        bool pos = d1 > 0 || d2 > 0 || d3 > 0;
        return !(neg && pos);
    }

    private static float SegDist(float px, float py, float ax, float ay, float bx, float by)
    {
        float abx = bx - ax, aby = by - ay;
        float t = Mathf.Clamp01(((px - ax) * abx + (py - ay) * aby) / (abx * abx + aby * aby));
        float dx = px - (ax + abx * t), dy = py - (ay + aby * t);
        return Mathf.Sqrt(dx * dx + dy * dy);
    }

    private static Sprite MakeIcon(int size, System.Func<float, float, Color> shader)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        const int ss = 3;
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float r = 0, g = 0, b = 0, a = 0;
                for (int sy = 0; sy < ss; sy++)
                {
                    for (int sx = 0; sx < ss; sx++)
                    {
                        float u = ((x + (sx + 0.5f) / ss) / size) * 2f - 1f;
                        float v = ((y + (sy + 0.5f) / ss) / size) * 2f - 1f;
                        Color c = shader(u, v);
                        r += c.r * c.a; g += c.g * c.a; b += c.b * c.a; a += c.a;
                    }
                }
                px[y * size + x] = a > 0f
                    ? (Color32)new Color(r / a, g / a, b / a, a / (ss * ss))
                    : new Color32(0, 0, 0, 0);
            }
        }

        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite CreateRoundedSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();

        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }
}