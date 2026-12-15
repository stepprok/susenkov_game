using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

public class BusStopManager : MonoBehaviour
{
    public static BusStopManager Instance;

    [Header("Hráč")]
    public Transform player;
    public MonoBehaviour playerController;
    public int playerLevel = 1;
    public float playerYawOffset = 0f;

    [Header("Všechny zastávky")]
    public BusStopInfo[] allStops;

    [Header("Pravidla levelů")]
    public int levelForWorld2 = 8;
    public int levelForWorld3 = 15;

    [Header("Lodě")]
    [Tooltip("Mezi zónou 2 a 3 se jezdí lodí, autobus tam nejede. Až bude loď hotová, vypni.")]
    public bool boatBetween2And3 = true;

    [Header("Zóny")]
    public string[] zoneNames = { "ZÓNA 1", "ZÓNA 2", "ZÓNA 3" };
    public Color[] zoneColors =
    {
        new Color(0.30f, 0.80f, 0.45f),
        new Color(0.25f, 0.60f, 1.00f),
        new Color(0.72f, 0.45f, 1.00f),
    };

    [Header("Fade")]
    public float fadeTime = 0.6f;

    // barvy
    static readonly Color Dark = new Color(0.07f, 0.08f, 0.11f);
    static readonly Color Panel = new Color(0.11f, 0.12f, 0.17f);
    static readonly Color CardNormal = new Color(0.17f, 0.19f, 0.26f);
    static readonly Color CardLocked = new Color(0.14f, 0.14f, 0.16f);
    static readonly Color GrayText = new Color(0.50f, 0.50f, 0.54f);
    static readonly Color GrayAccent = new Color(0.30f, 0.30f, 0.33f);
    static readonly Color TicketYellow = new Color(1f, 0.78f, 0.1f);

    const int ZoneCount = 3;
    const int Cols = 2;
    const float CellW = 500f, CellH = 104f, Spacing = 16f, Pad = 14f;

    class Row
    {
        public Image bg, accent, badge;
        public Text label, sub, badgeText;
        public BusStopInfo info;
        public bool ok;
    }

    class Tab
    {
        public Image bg, bar;
        public Text name, status;
        public int zone;
    }

    // UI
    private GameObject root;
    private Image frameImg, headerIcon, bannerBg;
    private Text headerTitle, headerSub, bannerText;
    private RectTransform content, viewport;
    private ScrollRect scroll;
    private Text emptyText;
    private CanvasGroup fadeGroup;
    private Font uiFont;
    private Sprite busSprite;
    private Texture2D ticketCursor;

    private List<Row> rows = new List<Row>();
    private List<Tab> tabs = new List<Tab>();
    private int selected = -1;
    private int viewZone = 1;

    private BusStopTrigger currentStop;
    private bool isTraveling;
    public bool IsMenuOpen => isTraveling || (root != null && root.activeSelf);

    void Awake()
    {
        Instance = this;
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        ticketCursor = MakeTicket();
        busSprite = MakeBusSprite();
        BuildUI();
    }

    // ================================================ ZÓNY
    // worldIndex 0 (nenastaveno) se bere jako zóna 1
    int ZoneOf(BusStopInfo info)
    {
        return Mathf.Clamp(info.worldIndex, 1, ZoneCount);
    }

    Color ZoneColor(int zone)
    {
        if (zoneColors == null || zoneColors.Length < ZoneCount)
        {
            Color[] def =
            {
                new Color(0.30f, 0.80f, 0.45f),
                new Color(0.25f, 0.60f, 1.00f),
                new Color(0.72f, 0.45f, 1.00f),
            };
            return def[Mathf.Clamp(zone - 1, 0, ZoneCount - 1)];
        }
        return zoneColors[Mathf.Clamp(zone - 1, 0, zoneColors.Length - 1)];
    }

    string ZoneName(int zone)
    {
        if (zoneNames == null || zoneNames.Length < ZoneCount) return "ZÓNA " + zone;
        return zoneNames[Mathf.Clamp(zone - 1, 0, zoneNames.Length - 1)];
    }

    int RequiredLevel(int zone)
    {
        if (zone >= 3) return levelForWorld3;
        if (zone == 2) return levelForWorld2;
        return 1;
    }

    // název zastávky, na které hráč právě stojí (když není vyplněný, vezme se jméno objektu)
    string CurrentStopName()
    {
        if (currentStop == null) return null;
        if (currentStop.stopInfo != null && !string.IsNullOrEmpty(currentStop.stopInfo.stopName))
            return currentStop.stopInfo.stopName;
        return currentStop.name;
    }

    int CurrentZone()
    {
        return currentStop != null && currentStop.stopInfo != null ? ZoneOf(currentStop.stopInfo) : 1;
    }

    enum ZoneState { Open, LockedLevel, NeedBoat }

    // level hrace se bere z LevelManageru (drive zustaval porad na 1)
    void SyncLevel()
    {
        if (LevelManager.Instance != null) playerLevel = LevelManager.Instance.currentLevel;
    }

    ZoneState GetZoneState(int zone)
    {
        SyncLevel();
        if (playerLevel < RequiredLevel(zone)) return ZoneState.LockedLevel;
        int cur = CurrentZone();
        if (boatBetween2And3 && ((cur <= 2 && zone == 3) || (cur == 3 && zone <= 2)))
            return ZoneState.NeedBoat;
        return ZoneState.Open;
    }

    bool ZoneOpen(int zone) { return GetZoneState(zone) == ZoneState.Open; }

    // ================================================ OBRÁZKY V KÓDU
    Texture2D NewTex(int w, int h)
    {
        Texture2D t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.filterMode = FilterMode.Point;
        Color[] px = new Color[w * h];
        for (int i = 0; i < px.Length; i++) px[i] = Color.clear;
        t.SetPixels(px);
        return t;
    }

    void Rect(Texture2D t, int x0, int y0, int x1, int y1, Color c)
    {
        for (int x = x0; x <= x1; x++)
            for (int y = y0; y <= y1; y++)
                if (x >= 0 && y >= 0 && x < t.width && y < t.height) t.SetPixel(x, y, c);
    }

    void Circle(Texture2D t, int cx, int cy, int r, Color c)
    {
        for (int x = -r; x <= r; x++)
            for (int y = -r; y <= r; y++)
                if (x * x + y * y <= r * r)
                {
                    int px = cx + x, py = cy + y;
                    if (px >= 0 && py >= 0 && px < t.width && py < t.height) t.SetPixel(px, py, c);
                }
    }

    Texture2D MakeTicket()
    {
        int w = 64, h = 40;
        Texture2D t = NewTex(w, h);
        Color outline = new Color(0.25f, 0.15f, 0f);
        Rect(t, 2, 2, w - 3, h - 3, outline);
        Rect(t, 3, 3, w - 4, h - 4, TicketYellow);
        Circle(t, 2, h / 2, 5, Color.clear);
        Circle(t, w - 3, h / 2, 5, Color.clear);
        for (int y = 4; y < h - 4; y += 4) Rect(t, 44, y, 44, y + 1, outline);
        Rect(t, 9, 27, 36, 29, outline);
        Rect(t, 9, 20, 30, 21, outline);
        Rect(t, 9, 14, 34, 15, outline);
        Rect(t, 9, 8, 22, 9, outline);
        Circle(t, 53, 20, 5, outline);
        Circle(t, 53, 20, 3, TicketYellow);
        t.Apply();
        return t;
    }

    Sprite MakeBusSprite()
    {
        int w = 64, h = 40;
        Texture2D t = NewTex(w, h);
        Color outline = new Color(0.25f, 0.15f, 0f);
        Rect(t, 2, 7, 61, 33, outline);
        Rect(t, 3, 8, 60, 32, Color.white);
        Rect(t, 3, 13, 60, 15, new Color(0.7f, 0.7f, 0.7f));
        Color glass = new Color(0.45f, 0.75f, 0.95f);
        for (int i = 0; i < 4; i++) Rect(t, 7 + i * 11, 21, 15 + i * 11, 29, glass);
        Rect(t, 51, 19, 59, 30, glass);
        Rect(t, 58, 9, 60, 11, new Color(1f, 0.95f, 0.6f));
        Circle(t, 15, 7, 6, outline);
        Circle(t, 15, 7, 3, Color.gray);
        Circle(t, 47, 7, 6, outline);
        Circle(t, 47, 7, 3, Color.gray);
        t.Apply();
        return Sprite.Create(t, new UnityEngine.Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }

    // ================================================ UI V KÓDU
    void BuildUI()
    {
        UIInputFix.Ensure(); // spravny input modul pro mys (New Input System)

        GameObject canvasGO = new GameObject("BusCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        // rámeček (barva podle zóny)
        root = NewUI("Frame", canvasGO.transform);
        frameImg = root.AddComponent<Image>();
        RectTransform frt = root.GetComponent<RectTransform>();
        frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 0.5f);
        frt.sizeDelta = new Vector2(1500, 880);

        GameObject inner = NewUI("Inner", root.transform);
        inner.AddComponent<Image>().color = Dark;
        Stretch(inner.GetComponent<RectTransform>(), 6, 6, -6, -6);

        // ---- hlavička
        GameObject header = NewUI("Header", inner.transform);
        header.AddComponent<Image>().color = Panel;
        RectTransform hrt = header.GetComponent<RectTransform>();
        hrt.anchorMin = new Vector2(0, 1);
        hrt.anchorMax = new Vector2(1, 1);
        hrt.pivot = new Vector2(0.5f, 1);
        hrt.sizeDelta = new Vector2(0, 100);
        hrt.anchoredPosition = Vector2.zero;

        GameObject icon = NewUI("BusIcon", header.transform);
        headerIcon = icon.AddComponent<Image>();
        headerIcon.sprite = busSprite;
        headerIcon.preserveAspect = true;
        headerIcon.raycastTarget = false;
        RectTransform irt = icon.GetComponent<RectTransform>();
        irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
        irt.pivot = new Vector2(0, 0.5f);
        irt.sizeDelta = new Vector2(130, 82);
        irt.anchoredPosition = new Vector2(24, 0);

        headerTitle = CreateText("Title", header.transform, "AUTOBUSOVÁ ZASTÁVKA", 46, TextAnchor.MiddleLeft, Color.white);
        headerTitle.fontStyle = FontStyle.Bold;
        headerTitle.supportRichText = true;
        headerTitle.resizeTextForBestFit = true;      // dlouhý název se zmenší, nepřeteče
        headerTitle.resizeTextMinSize = 26;
        headerTitle.resizeTextMaxSize = 46;
        Stretch(headerTitle.rectTransform, 180, 38, -20, -8);
        headerSub = CreateText("Sub", header.transform, "", 26, TextAnchor.MiddleLeft, GrayText);
        Stretch(headerSub.rectTransform, 182, 6, -20, -66);

        // ---- postranní panel se zónami
        GameObject side = NewUI("Sidebar", inner.transform);
        side.AddComponent<Image>().color = Panel;
        RectTransform srt = side.GetComponent<RectTransform>();
        srt.anchorMin = Vector2.zero;
        srt.anchorMax = Vector2.one;
        srt.offsetMin = new Vector2(16, 70);
        srt.offsetMax = new Vector2(-(1488f - 346f), -116);   // šířka panelu ~330

        VerticalLayoutGroup svl = side.AddComponent<VerticalLayoutGroup>();
        svl.padding = new RectOffset(12, 12, 12, 12);
        svl.spacing = 12;
        svl.childControlWidth = true;
        svl.childControlHeight = false;
        svl.childForceExpandWidth = true;
        svl.childForceExpandHeight = false;

        for (int z = 1; z <= ZoneCount; z++) CreateTab(side.transform, z);

        // ---- banner (stav zóny)
        GameObject banner = NewUI("Banner", inner.transform);
        bannerBg = banner.AddComponent<Image>();
        RectTransform brt = banner.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0, 1);
        brt.anchorMax = new Vector2(1, 1);
        brt.pivot = new Vector2(0.5f, 1);
        brt.offsetMin = new Vector2(362, -176);
        brt.offsetMax = new Vector2(-16, -116);
        bannerText = CreateText("BannerText", banner.transform, "", 28, TextAnchor.MiddleLeft, Color.white);
        bannerText.fontStyle = FontStyle.Bold;
        Stretch(bannerText.rectTransform, 20, 0, -20, 0);

        // ---- scroll oblast se zastávkami
        GameObject scrollGO = NewUI("Scroll", inner.transform);
        scrollGO.AddComponent<Image>().color = Panel;
        RectTransform scrt = scrollGO.GetComponent<RectTransform>();
        scrt.anchorMin = Vector2.zero;
        scrt.anchorMax = Vector2.one;
        scrt.offsetMin = new Vector2(362, 70);
        scrt.offsetMax = new Vector2(-16, -188);

        GameObject vp = NewUI("Viewport", scrollGO.transform);
        Image vpImg = vp.AddComponent<Image>();
        vpImg.color = new Color(0, 0, 0, 0.01f);
        vp.AddComponent<RectMask2D>();
        viewport = vp.GetComponent<RectTransform>();
        Stretch(viewport, 0, 0, 0, 0);

        GameObject ct = NewUI("Content", vp.transform);
        content = ct.GetComponent<RectTransform>();
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.anchoredPosition = Vector2.zero;
        content.sizeDelta = new Vector2(0, 100);
        GridLayoutGroup grid = ct.AddComponent<GridLayoutGroup>();
        grid.cellSize = new Vector2(CellW, CellH);
        grid.spacing = new Vector2(Spacing, Spacing);
        grid.padding = new RectOffset((int)Pad, (int)Pad, (int)Pad, (int)Pad);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.startAxis = GridLayoutGroup.Axis.Horizontal;
        grid.constraint = GridLayoutGroup.Constraint.FixedColumnCount;
        grid.constraintCount = Cols;
        grid.childAlignment = TextAnchor.UpperLeft;

        scroll = scrollGO.AddComponent<ScrollRect>();
        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;

        emptyText = CreateText("Empty", scrollGO.transform, "V této zóně zatím nejsou žádné další zastávky.", 30, TextAnchor.MiddleCenter, GrayText);
        Stretch(emptyText.rectTransform, 20, 20, -20, -20);
        emptyText.gameObject.SetActive(false);

        // ---- nápověda dole
        Text hint = CreateText("Hint", inner.transform,
            "Q / E  zóna      W A S D / šipky  výběr      Enter / Mezerník  jet      Esc  zrušit",
            24, TextAnchor.MiddleCenter, GrayText);
        RectTransform hr = hint.rectTransform;
        hr.anchorMin = new Vector2(0, 0);
        hr.anchorMax = new Vector2(1, 0);
        hr.pivot = new Vector2(0.5f, 0);
        hr.sizeDelta = new Vector2(0, 56);
        hr.anchoredPosition = new Vector2(0, 8);

        root.SetActive(false);

        // fade
        GameObject fadeGO = NewUI("FadePanel", canvasGO.transform);
        fadeGO.AddComponent<Image>().color = Color.black;
        Stretch(fadeGO.GetComponent<RectTransform>(), 0, 0, 0, 0);
        fadeGroup = fadeGO.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeGroup.interactable = false;
    }

    void CreateTab(Transform parent, int zone)
    {
        Tab tb = new Tab { zone = zone };

        GameObject go = NewUI("Tab" + zone, parent);
        tb.bg = go.AddComponent<Image>();
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 150);

        GameObject bar = NewUI("Bar", go.transform);
        tb.bar = bar.AddComponent<Image>();
        tb.bar.raycastTarget = false;
        RectTransform bt = bar.GetComponent<RectTransform>();
        bt.anchorMin = new Vector2(0, 0);
        bt.anchorMax = new Vector2(0, 1);
        bt.pivot = new Vector2(0, 0.5f);
        bt.sizeDelta = new Vector2(14, 0);
        bt.anchoredPosition = Vector2.zero;

        tb.name = CreateText("Name", go.transform, ZoneName(zone), 40, TextAnchor.MiddleLeft, Color.white);
        tb.name.fontStyle = FontStyle.Bold;
        Stretch(tb.name.rectTransform, 34, 70, -10, -10);

        tb.status = CreateText("Status", go.transform, "", 24, TextAnchor.UpperLeft, GrayText);
        Stretch(tb.status.rectTransform, 34, 10, -10, -85);

        Button b = go.AddComponent<Button>();
        b.targetGraphic = tb.bg;
        b.transition = Selectable.Transition.None;
        int z = zone;
        b.onClick.AddListener(() => SetViewZone(z));

        tabs.Add(tb);
    }

    GameObject NewUI(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    void Stretch(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(right, top);
    }

    Text CreateText(string name, Transform parent, string txt, int size, TextAnchor anchor, Color col)
    {
        GameObject go = NewUI(name, parent);
        Text t = go.AddComponent<Text>();
        t.font = uiFont;
        t.text = txt;
        t.fontSize = size;
        t.alignment = anchor;
        t.color = col;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        return t;
    }

    Row CreateCard(BusStopInfo info, bool ok, Color zc)
    {
        Row r = new Row { info = info, ok = ok };
        int zone = ZoneOf(info);

        GameObject go = NewUI("StopCard", content);
        r.bg = go.AddComponent<Image>();
        r.bg.color = CardNormal;

        // barevný proužek vlevo
        GameObject ac = NewUI("Accent", go.transform);
        r.accent = ac.AddComponent<Image>();
        r.accent.raycastTarget = false;
        RectTransform art = ac.GetComponent<RectTransform>();
        art.anchorMin = new Vector2(0, 0);
        art.anchorMax = new Vector2(0, 1);
        art.pivot = new Vector2(0, 0.5f);
        art.sizeDelta = new Vector2(12, 0);
        art.anchoredPosition = Vector2.zero;

        // odznak s číslem zóny
        GameObject badge = NewUI("Badge", go.transform);
        r.badge = badge.AddComponent<Image>();
        r.badge.raycastTarget = false;
        RectTransform brt = badge.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0, 0.5f);
        brt.anchorMax = new Vector2(0, 0.5f);
        brt.pivot = new Vector2(0, 0.5f);
        brt.sizeDelta = new Vector2(64, 64);
        brt.anchoredPosition = new Vector2(28, 0);
        r.badgeText = CreateText("Num", badge.transform, zone.ToString(), 38, TextAnchor.MiddleCenter, Dark);
        r.badgeText.fontStyle = FontStyle.Bold;
        Stretch(r.badgeText.rectTransform, 0, 0, 0, 0);

        // název
        r.label = CreateText("Label", go.transform, info.stopName, 32, TextAnchor.LowerLeft, Color.white);
        r.label.fontStyle = FontStyle.Bold;
        Stretch(r.label.rectTransform, 108, 48, -110, -6);

        string subTxt = ok ? ZoneName(zone) : ZoneName(zone) + "  –  nedostupné";
        r.sub = CreateText("Sub", go.transform, subTxt, 22, TextAnchor.UpperLeft, GrayText);
        Stretch(r.sub.rectTransform, 108, 8, -110, -58);

        if (ok)
        {
            GameObject ic = NewUI("Icon", go.transform);
            Image img = ic.AddComponent<Image>();
            img.sprite = busSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            img.color = zc;
            RectTransform rt = ic.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(90, 56);
            rt.anchoredPosition = new Vector2(-16, 0);

            Button b = go.AddComponent<Button>();
            b.targetGraphic = r.bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => StartTravel(info));

            int index = rows.Count;
            EventTrigger et = go.AddComponent<EventTrigger>();
            EventTrigger.Entry e = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            e.callback.AddListener(_ => SetSelected(index));
            et.triggers.Add(e);
        }

        rows.Add(r);
        return r;
    }

    // ================================================ VÝBĚR A VZHLED
    void SetSelected(int idx)
    {
        selected = idx;
        Color zc = ZoneColor(viewZone);
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            if (!r.ok)
            {
                r.bg.color = CardLocked;
                r.accent.color = GrayAccent;
                r.badge.color = GrayAccent;
                r.badgeText.color = Dark;
                r.label.color = GrayText;
                r.sub.color = GrayAccent;
                continue;
            }
            bool sel = i == idx;
            r.bg.color = sel ? zc : CardNormal;
            r.accent.color = sel ? Dark : zc;
            r.badge.color = sel ? Dark : zc;
            r.badgeText.color = sel ? zc : Dark;
            r.label.color = sel ? Dark : Color.white;
            r.sub.color = sel ? new Color(0f, 0f, 0f, 0.6f) : GrayText;
        }
        ScrollToSelected();
    }

    void ScrollToSelected()
    {
        if (selected < 0 || selected >= rows.Count) return;
        int row = selected / Cols;
        float top = Pad + row * (CellH + Spacing);
        float bottom = top + CellH;
        float viewH = viewport.rect.height > 1f ? viewport.rect.height : 560f;
        float y = content.anchoredPosition.y;
        if (top < y) y = top - Pad;
        else if (bottom > y + viewH) y = bottom - viewH + Pad;
        float maxY = Mathf.Max(0f, content.sizeDelta.y - viewH);
        content.anchoredPosition = new Vector2(0f, Mathf.Clamp(y, 0f, maxY));
    }

    void SetViewZone(int zone)
    {
        viewZone = Mathf.Clamp(zone, 1, ZoneCount);
        RefreshView();
    }

    void RefreshView()
    {
        Color zc = ZoneColor(viewZone);
        ZoneState state = GetZoneState(viewZone);
        bool open = state == ZoneState.Open;
        Color shown = open ? zc : GrayAccent;

        frameImg.color = shown;
        headerIcon.color = shown;
        string here = CurrentStopName();
        if (here != null)
        {
            string hex = ColorUtility.ToHtmlStringRGB(ZoneColor(CurrentZone()));
            headerTitle.text = "Jsi na zastávce: <color=#" + hex + ">" + here + "</color>";
            headerSub.text = ZoneName(CurrentZone()) + "   •   vyber, kam chceš jet";
        }
        else
        {
            headerTitle.text = "AUTOBUSOVÁ ZASTÁVKA";
            headerSub.text = "";
        }
        headerSub.color = new Color(0.78f, 0.80f, 0.86f);

        foreach (Tab tb in tabs)
        {
            ZoneState st = GetZoneState(tb.zone);
            bool tOpen = st == ZoneState.Open;
            bool active = tb.zone == viewZone;
            Color c = ZoneColor(tb.zone);

            tb.bar.color = tOpen ? c : GrayAccent;
            tb.bg.color = active ? (tOpen ? new Color(c.r * 0.30f, c.g * 0.30f, c.b * 0.30f) : new Color(0.22f, 0.22f, 0.25f))
                                 : new Color(0.15f, 0.16f, 0.21f);
            tb.name.color = tOpen ? c : GrayText;
            switch (st)
            {
                case ZoneState.Open:
                    tb.status.text = tb.zone == CurrentZone() ? "Tady jsi" : "Dostupná";
                    tb.status.color = Color.white;
                    break;
                case ZoneState.LockedLevel:
                    tb.status.text = "ZAMČENO\nLevel " + RequiredLevel(tb.zone);
                    tb.status.color = GrayText;
                    break;
                case ZoneState.NeedBoat:
                    tb.status.text = "LOĎ\nAutobus tam nejede";
                    tb.status.color = GrayText;
                    break;
            }
        }

        switch (state)
        {
            case ZoneState.Open:
                bannerBg.color = new Color(zc.r * 0.35f, zc.g * 0.35f, zc.b * 0.35f);
                bannerText.text = ZoneName(viewZone) + "  –  vyber zastávku, kam chceš jet";
                bannerText.color = Color.white;
                break;
            case ZoneState.LockedLevel:
                bannerBg.color = new Color(0.2f, 0.2f, 0.22f);
                bannerText.text = ZoneName(viewZone) + " je zamčená  –  potřebuješ level " + RequiredLevel(viewZone) + " (tvůj level: " + playerLevel + ")";
                bannerText.color = GrayText;
                break;
            case ZoneState.NeedBoat:
                bannerBg.color = new Color(0.2f, 0.2f, 0.22f);
                bannerText.text = "Mezi zónou 2 a 3 se jezdí lodí  –  autobus tam nejede";
                bannerText.color = GrayText;
                break;
        }

        BuildCards();
    }

    void BuildCards()
    {
        var old = new List<GameObject>();
        foreach (Transform c in content) old.Add(c.gameObject);
        foreach (GameObject g in old) { g.transform.SetParent(null); Destroy(g); }
        rows.Clear();

        bool open = ZoneOpen(viewZone);
        Color zc = ZoneColor(viewZone);

        if (allStops == null || allStops.Length == 0)
            Debug.LogWarning("BusStopManager: pole All Stops je prázdné - přiřaď zastávky v inspektoru.");

        if (allStops != null)
        {
            foreach (var stop in allStops)
            {
                if (stop == null) continue;
                if (ZoneOf(stop) != viewZone) continue;
                // přeskočit zastávku, na které hráč právě stojí
                if (currentStop != null && currentStop.stopInfo != null && stop == currentStop.stopInfo) continue;
                if (currentStop != null && currentStop.stopInfo != null && stop.spawnPoint != null
                    && stop.spawnPoint == currentStop.stopInfo.spawnPoint) continue;
                CreateCard(stop, open, zc);
            }
        }

        int rowCount = Mathf.CeilToInt(rows.Count / (float)Cols);
        float h = Pad * 2f + rowCount * CellH + Mathf.Max(0, rowCount - 1) * Spacing;
        content.sizeDelta = new Vector2(0f, h);
        content.anchoredPosition = Vector2.zero;
        emptyText.gameObject.SetActive(rows.Count == 0);

        LayoutRebuilder.ForceRebuildLayoutImmediate(content);
        SetSelected(open && rows.Count > 0 ? 0 : -1);
    }

    // ================================================ MENU
    public void OpenMenu(BusStopTrigger stop)
    {
        if (isTraveling) return;
        currentStop = stop;
        root.SetActive(true);
        if (playerController) playerController.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Cursor.SetCursor(ticketCursor, new Vector2(32, 20), CursorMode.ForceSoftware);

        viewZone = Mathf.Clamp(CurrentZone(), 1, ZoneCount);
        RefreshView();
    }

    public void CloseMenu()
    {
        if (root != null) root.SetActive(false);
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (!isTraveling)
        {
            if (playerController) playerController.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    // zavře menu, jen když hráč odešel od zastávky, ze které ho otevřel (a nejede se)
    public void CloseIfStop(BusStopTrigger stop)
    {
        if (root != null && root.activeSelf && !isTraveling && currentStop == stop)
            CloseMenu();
    }

    void Move(int dx, int dy)
    {
        if (rows.Count == 0 || !ZoneOpen(viewZone)) return;
        if (selected < 0) { SetSelected(0); return; }

        int idx = selected + dx + dy * Cols;
        if (idx < 0) return;
        if (idx >= rows.Count)
        {
            if (dy > 0 && selected / Cols < (rows.Count - 1) / Cols) idx = rows.Count - 1;
            else return;
        }
        SetSelected(idx);
    }

    void Update()
    {
        if (root == null || !root.activeSelf || isTraveling) return;

        if (Input.GetKeyDown(KeyCode.Escape)) { CloseMenu(); return; }

        if (Input.GetKeyDown(KeyCode.Q) || Input.GetKeyDown(KeyCode.PageUp)) SetViewZone(viewZone - 1);
        if (Input.GetKeyDown(KeyCode.E) || Input.GetKeyDown(KeyCode.PageDown) || Input.GetKeyDown(KeyCode.Tab)) SetViewZone(viewZone % ZoneCount + 1);
        if (Input.GetKeyDown(KeyCode.Alpha1)) SetViewZone(1);
        if (Input.GetKeyDown(KeyCode.Alpha2)) SetViewZone(2);
        if (Input.GetKeyDown(KeyCode.Alpha3)) SetViewZone(3);

        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S)) Move(0, 1);
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W)) Move(0, -1);
        if (Input.GetKeyDown(KeyCode.RightArrow) || Input.GetKeyDown(KeyCode.D)) Move(1, 0);
        if (Input.GetKeyDown(KeyCode.LeftArrow) || Input.GetKeyDown(KeyCode.A)) Move(-1, 0);

        if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            && selected >= 0 && selected < rows.Count && rows[selected].ok)
        {
            StartTravel(rows[selected].info);
        }
    }

    int pendingBusZone = 1; // část města, do které bus právě jede

    void StartTravel(BusStopInfo info)
    {
        if (isTraveling || info == null || info.spawnPoint == null) return;
        pendingBusZone = ZoneOf(info);
        StartCoroutine(TravelRoutine(info.spawnPoint, true));
    }

    public bool IsTraveling => isTraveling;

    /// <summary>Přesun hráče na zadaný bod se stejným ztmavením jako u autobusu (používá loď, BoatTrigger).</summary>
    public void TravelToPoint(Transform spawn)
    {
        if (isTraveling || spawn == null || player == null) return;
        StartCoroutine(TravelRoutine(spawn, false));
    }

    // ================================================ CESTA (fade + teleport)
    IEnumerator TravelRoutine(Transform spawn, bool byBus)
    {
        isTraveling = true;
        root.SetActive(false);
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (playerController) playerController.enabled = false;

        yield return Fade(1f);

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;

        player.position = spawn.position;
        float yaw = spawn.eulerAngles.y + playerYawOffset;
        player.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (cc) cc.enabled = true;

        yield return new WaitForSeconds(0.3f);
        yield return Fade(0f);

        if (playerController) playerController.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
        if (byBus)
        {
            QuestManager.Instance?.NotifyBus();
            if (pendingBusZone == 2) QuestManager.Instance?.NotifyUnlockZone2();
        }
        Cursor.visible = false;
        isTraveling = false;
    }

    IEnumerator Fade(float target)
    {
        float start = fadeGroup.alpha;
        float t = 0;
        while (t < fadeTime)
        {
            t += Time.deltaTime;
            fadeGroup.alpha = Mathf.Lerp(start, target, t / fadeTime);
            yield return null;
        }
        fadeGroup.alpha = target;
    }
}