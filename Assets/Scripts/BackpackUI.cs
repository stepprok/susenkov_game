using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// UI batohu: mřížka okýnek. V každém okýnku je věc (sušenka má svou ikonku), počet kusů
/// a pod tím předpokládaná prodejní cena ve stánku (včetně aktuálních akcií).
/// Ovládání (klávesa I, šipky, Enter) zůstává v InventoryManageru, okýnko jde vybrat i kliknutím.
///
/// Použití: přidej tento skript na libovolný GameObject ve scéně (např. na ten s InventoryManager).
/// </summary>
[DefaultExecutionOrder(-50)]
public class BackpackUI : MonoBehaviour
{
    [Header("Obecné")]
    [SerializeField] private string title = "BATOH";
    [SerializeField] private Vector2 panelSize = new Vector2(960, 640);
    [SerializeField] private Vector2 slotSize = new Vector2(150, 190);
    [Tooltip("Ikonka sušenky. Když je prázdné, vezme se z HUDManageru, jinak se nakreslí.")]
    [SerializeField] private Sprite cookieIcon;

    [Header("Barvy")]
    [SerializeField] private Color panelColor = new Color32(0x1B, 0x1D, 0x2A, 240);
    [SerializeField] private Color headerColor = new Color32(0x2A, 0x2D, 0x44, 255);
    [SerializeField] private Color slotColor = new Color32(0x2A, 0x2D, 0x44, 255);
    [SerializeField] private Color accentColor = new Color32(0xF2, 0xB8, 0x4B, 255);
    [SerializeField] private Color textColor = new Color32(0xE6, 0xE8, 0xF0, 255);
    [SerializeField] private Color mutedColor = new Color32(0x9A, 0xA3, 0xAD, 255);
    [SerializeField] private Color priceColor = new Color32(0x6B, 0xE0, 0x8A, 255);
    [SerializeField] private Color trackColor = new Color32(0xFF, 0xFF, 0xFF, 25);
    [SerializeField] private Color handleColor = new Color32(0xF2, 0xB8, 0x4B, 200);

    private class Slot
    {
        public GameObject go;
        public RectTransform rt;
        public Image bg, border, icon;
        public TextMeshProUGUI letter, count, name, price;
        public string item;
    }

    private GameObject panel;
    private TextMeshProUGUI hiddenText; // InventoryManager do něj dál píše (kvůli kompatibilitě)
    private TextMeshProUGUI moneyText, capacityText, stockText, emptyText;
    private RectTransform gridRt, viewportRt;
    private ScrollRect scroll;
    private Sprite roundedSprite;
    private readonly List<Slot> slots = new List<Slot>();
    private string lastKey;

    // ------------------------------------------------------------------
    // Životní cyklus
    // ------------------------------------------------------------------

    private void Awake()
    {
        roundedSprite = CreateRoundedSprite(64, 16);
        if (cookieIcon == null)
        {
            var hud = FindFirstObjectByType<HUDManager>();
            if (hud != null) cookieIcon = hud.cookieIcon;
        }
        if (cookieIcon == null) cookieIcon = CreateCookieSprite(96);

        EnsureEventSystem();
        Build();
        panel.SetActive(false);
        LinkToInventory();
    }

    private void LateUpdate()
    {
        if (panel == null || !panel.activeInHierarchy) return;
        var inv = InventoryManager.Instance;
        if (inv == null) return;

        // překreslit jen když se něco změnilo
        string key = inv.items.Count + "|" + inv.SelectedItem + "|" + inv.money.ToString("F3") + "|" +
                     StockMarket.Version + "|" + inv.capacity + "|" + string.Join(",", inv.items);
        if (key == lastKey) return;
        lastKey = key;
        Refresh(inv);
    }

    // ------------------------------------------------------------------
    // Napojení na InventoryManager
    // ------------------------------------------------------------------

    private void LinkToInventory()
    {
        var inv = FindFirstObjectByType<InventoryManager>();
        if (inv == null)
        {
            Debug.LogWarning("BackpackUI: ve scéně není InventoryManager, UI není s čím propojit.");
            return;
        }

        if (inv.inventoryUI != null && inv.inventoryUI != panel
            && !panel.transform.IsChildOf(inv.inventoryUI.transform))
        {
            inv.inventoryUI.SetActive(false);
        }

        inv.inventoryUI = panel;
        inv.inventoryText = hiddenText;
    }

    // ------------------------------------------------------------------
    // Data -> okýnka
    // ------------------------------------------------------------------

    private void Refresh(InventoryManager inv)
    {
        moneyText.text = $"{inv.money:F2} $";
        capacityText.text = $"{inv.items.Count} / {inv.capacity}";
        float m = StockMarket.Multiplier;
        string mc = m >= 1f ? "#6BE08A" : "#FF5A4D";
        stockText.text = $"Akcie <color={mc}>×{m:0.0}</color>";

        var kinds = inv.DistinctItems();
        emptyText.gameObject.SetActive(kinds.Count == 0);

        while (slots.Count < kinds.Count) slots.Add(CreateSlot());
        string selected = inv.SelectedItem;
        var stall = StallManager.Instance;

        for (int i = 0; i < slots.Count; i++)
        {
            var s = slots[i];
            bool used = i < kinds.Count;
            s.go.SetActive(used);
            if (!used) continue;

            string item = kinds[i];
            s.item = item;
            int count = inv.GetItemCount(item);
            bool cookie = inv.IsCookie(item);

            s.icon.sprite = cookie ? cookieIcon : roundedSprite;
            s.icon.type = cookie ? Image.Type.Simple : Image.Type.Sliced;
            s.icon.preserveAspect = cookie;
            s.icon.color = cookie ? Color.white : ColorFor(item);
            s.letter.text = cookie ? "" : item.Substring(0, 1).ToUpperInvariant();

            s.count.text = count > 1 ? "×" + count : "";
            s.name.text = item;

            if (stall != null)
            {
                float each = stall.GetItemPrice(item);
                s.price.text = count > 1
                    ? $"≈ {Money(each)} $/ks\n<size=80%><color=#9AA3AD>celkem {Money(each * count)} $</color></size>"
                    : $"≈ {Money(each)} $";
            }
            else s.price.text = "? $";

            bool sel = item == selected;
            s.border.color = sel ? accentColor : new Color(1, 1, 1, 0.06f);
            s.rt.localScale = Vector3.one * (sel ? 1.04f : 1f);
        }

        ScrollToSelected(kinds.IndexOf(selected));
    }

    private void ScrollToSelected(int index)
    {
        if (index < 0) return;
        Canvas.ForceUpdateCanvases();
        var grid = gridRt.GetComponent<GridLayoutGroup>();
        int cols = Mathf.Max(1, Mathf.FloorToInt((gridRt.rect.width - grid.padding.horizontal + grid.spacing.x) / (grid.cellSize.x + grid.spacing.x)));
        int row = index / cols;
        float rowH = grid.cellSize.y + grid.spacing.y;
        float top = grid.padding.top + row * rowH;
        float bottom = top + grid.cellSize.y;

        float viewH = viewportRt.rect.height;
        float max = Mathf.Max(0f, gridRt.rect.height - viewH);
        float off = gridRt.anchoredPosition.y;
        if (bottom + 8 > off + viewH) off = bottom + 8 - viewH;
        if (top - 8 < off) off = top - 8;
        scroll.velocity = Vector2.zero;
        gridRt.anchoredPosition = new Vector2(gridRt.anchoredPosition.x, Mathf.Clamp(off, 0f, max));
    }

    private static string Money(float v) => v < 0.1f ? v.ToString("F3") : v.ToString("F2");

    private static Color ColorFor(string item)
    {
        // každá věc má stálou barvu podle názvu
        int h = 0;
        foreach (char c in item) h = h * 31 + c;
        float hue = (Mathf.Abs(h) % 360) / 360f;
        return Color.HSVToRGB(hue, 0.45f, 0.85f);
    }

    // ------------------------------------------------------------------
    // Stavba UI
    // ------------------------------------------------------------------

    private void Build()
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            canvas = CreateCanvas();

        panel = NewUI("BackpackPanel", canvas.transform);
        var panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = panelSize;
        SetRounded(panel.AddComponent<Image>(), panelColor);

        var vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 20, 20);
        vlg.spacing = 12;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // --- Hlavička: název | peníze | akcie | obsazenost ---
        var header = NewUI("Header", panel.transform);
        SetRounded(header.AddComponent<Image>(), headerColor);
        header.AddComponent<LayoutElement>().preferredHeight = 64;
        var hh = header.AddComponent<HorizontalLayoutGroup>();
        hh.padding = new RectOffset(24, 24, 0, 0);
        hh.spacing = 30;
        hh.childAlignment = TextAnchor.MiddleLeft;
        hh.childControlWidth = true;
        hh.childControlHeight = true;
        hh.childForceExpandWidth = false;
        hh.childForceExpandHeight = true;

        var titleTmp = Text(header.transform, title, 36, accentColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        titleTmp.characterSpacing = 6;
        titleTmp.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
        stockText = Text(header.transform, "", 26, textColor, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        moneyText = Text(header.transform, "", 30, priceColor, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        capacityText = Text(header.transform, "", 26, mutedColor, FontStyles.Bold, TextAlignmentOptions.MidlineRight);

        var divider = NewUI("Divider", panel.transform);
        divider.AddComponent<Image>().color = accentColor;
        divider.AddComponent<LayoutElement>().preferredHeight = 3;

        // --- Scroll s mřížkou ---
        var scrollGo = NewUI("Scroll View", panel.transform);
        var scrollLe = scrollGo.AddComponent<LayoutElement>();
        scrollLe.flexibleHeight = 1;
        scrollLe.minHeight = 100;
        scrollGo.AddComponent<Image>().color = new Color(0, 0, 0, 0.001f);
        scroll = scrollGo.AddComponent<ScrollRect>();

        var viewport = NewUI("Viewport", scrollGo.transform);
        viewportRt = viewport.GetComponent<RectTransform>();
        Stretch(viewportRt);
        viewport.AddComponent<RectMask2D>();

        var gridGo = NewUI("Grid", viewport.transform);
        gridRt = gridGo.GetComponent<RectTransform>();
        gridRt.anchorMin = new Vector2(0, 1);
        gridRt.anchorMax = new Vector2(1, 1);
        gridRt.pivot = new Vector2(0.5f, 1);
        gridRt.offsetMin = new Vector2(0, 0);
        gridRt.offsetMax = new Vector2(-14, 0);
        var grid = gridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = slotSize;
        grid.spacing = new Vector2(14, 14);
        grid.padding = new RectOffset(8, 8, 10, 10);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.childAlignment = TextAnchor.UpperLeft;
        var fitter = gridGo.AddComponent<ContentSizeFitter>();
        fitter.verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        emptyText = Text(viewport.transform, "Batoh je prázdný.", 30, mutedColor, FontStyles.Italic, TextAlignmentOptions.Center);
        Stretch(emptyText.rectTransform);

        // --- Scrollbar ---
        var scrollbarGo = NewUI("Scrollbar", scrollGo.transform);
        var sbRt = scrollbarGo.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(1, 0);
        sbRt.anchorMax = new Vector2(1, 1);
        sbRt.pivot = new Vector2(1, 1);
        sbRt.sizeDelta = new Vector2(8, 0);
        SetRounded(scrollbarGo.AddComponent<Image>(), trackColor);
        var slidingArea = NewUI("Sliding Area", scrollbarGo.transform);
        Stretch(slidingArea.GetComponent<RectTransform>());
        var handle = NewUI("Handle", slidingArea.transform);
        var handleImg = handle.AddComponent<Image>();
        SetRounded(handleImg, handleColor);
        var scrollbar = scrollbarGo.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle.GetComponent<RectTransform>();
        scrollbar.targetGraphic = handleImg;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;

        scroll.viewport = viewportRt;
        scroll.content = gridRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 30;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;

        // --- Nápověda ---
        string a = ColorUtility.ToHtmlStringRGB(accentColor);
        Text(panel.transform,
            $"<color=#{a}>[Šipky / klik]</color> výběr     <color=#{a}>[Enter]</color> vzít do ruky     <color=#{a}>[I]</color> zavřít     <color=#9AA3AD>ceny jsou odhad prodeje ve stánku</color>",
            20, mutedColor, FontStyles.Normal, TextAlignmentOptions.Center)
            .gameObject.AddComponent<LayoutElement>().preferredHeight = 28;

        // --- Skrytý text pro InventoryManager ---
        var hiddenGo = NewUI("LegacyText", panel.transform);
        hiddenGo.AddComponent<LayoutElement>().ignoreLayout = true;
        hiddenText = hiddenGo.AddComponent<TextMeshProUGUI>();
        hiddenText.enabled = false;
    }

    private Slot CreateSlot()
    {
        var s = new Slot();
        s.go = NewUI("Slot", gridRt);
        s.rt = s.go.GetComponent<RectTransform>();

        // rámeček (výběr) + pozadí
        s.border = s.go.AddComponent<Image>();
        SetRounded(s.border, new Color(1, 1, 1, 0.06f));
        var bgGo = NewUI("Bg", s.go.transform);
        var bgRt = bgGo.GetComponent<RectTransform>();
        Stretch(bgRt);
        bgRt.offsetMin = new Vector2(3, 3);
        bgRt.offsetMax = new Vector2(-3, -3);
        s.bg = bgGo.AddComponent<Image>();
        SetRounded(s.bg, slotColor);
        s.bg.raycastTarget = false;

        // ikona
        var iconGo = NewUI("Icon", bgGo.transform);
        var irt = iconGo.GetComponent<RectTransform>();
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1f);
        irt.pivot = new Vector2(0.5f, 1f);
        irt.sizeDelta = new Vector2(80, 80);
        irt.anchoredPosition = new Vector2(0, -12);
        s.icon = iconGo.AddComponent<Image>();
        s.icon.raycastTarget = false;
        s.letter = Text(iconGo.transform, "", 44, new Color32(0x1B, 0x1D, 0x2A, 255), FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(s.letter.rectTransform);

        // počet kusů (vpravo nahoře)
        s.count = Text(bgGo.transform, "", 24, textColor, FontStyles.Bold, TextAlignmentOptions.TopRight);
        var crt = s.count.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1, 1);
        crt.sizeDelta = new Vector2(70, 30);
        crt.anchoredPosition = new Vector2(-8, -6);
        s.count.textWrappingMode = TextWrappingModes.NoWrap;

        // název
        s.name = Text(bgGo.transform, "", 19, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
        var nrt = s.name.rectTransform;
        nrt.anchorMin = new Vector2(0, 1); nrt.anchorMax = new Vector2(1, 1); nrt.pivot = new Vector2(0.5f, 1);
        nrt.offsetMin = new Vector2(6, -126); nrt.offsetMax = new Vector2(-6, -98);
        s.name.textWrappingMode = TextWrappingModes.NoWrap;
        s.name.overflowMode = TextOverflowModes.Ellipsis;

        // předpokládaná prodejní cena
        s.price = Text(bgGo.transform, "", 20, priceColor, FontStyles.Bold, TextAlignmentOptions.Center);
        var prt = s.price.rectTransform;
        prt.anchorMin = new Vector2(0, 0); prt.anchorMax = new Vector2(1, 0); prt.pivot = new Vector2(0.5f, 0);
        prt.offsetMin = new Vector2(4, 8); prt.offsetMax = new Vector2(-4, 58);

        // klik = vybrat
        var btn = s.go.AddComponent<Button>();
        btn.targetGraphic = s.border;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        btn.onClick.AddListener(() =>
        {
            if (InventoryManager.Instance != null && s.item != null) InventoryManager.Instance.SelectItem(s.item);
            if (EventSystem.current != null) EventSystem.current.SetSelectedGameObject(null);
        });
        return s;
    }

    private Canvas CreateCanvas()
    {
        var go = new GameObject("UI Canvas");
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();
        return canvas;
    }

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
        go.AddComponent<InputSystemUIInputModule>();
#else
        go.AddComponent<StandaloneInputModule>();
#endif
    }

    // ------------------------------------------------------------------
    // Pomocné funkce
    // ------------------------------------------------------------------

    private void SetRounded(Image img, Color color)
    {
        img.sprite = roundedSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
    }

    private static TextMeshProUGUI Text(Transform parent, string txt, float size, Color color,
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

    /// <summary>Záložní ikonka sušenky (hnědé kolečko s čokoládovými kousky).</summary>
    private static Sprite CreateCookieSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2[] chips = { new Vector2(0.35f, 0.62f), new Vector2(0.62f, 0.68f), new Vector2(0.55f, 0.4f), new Vector2(0.3f, 0.35f), new Vector2(0.72f, 0.45f) };
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                Vector2 p = new Vector2((x + 0.5f) / size, (y + 0.5f) / size);
                float d = Vector2.Distance(p, new Vector2(0.5f, 0.5f));
                float a = Mathf.Clamp01((0.47f - d) * size);
                Color c = Color.Lerp(new Color(0.55f, 0.33f, 0.14f), new Color(0.82f, 0.58f, 0.3f), 1f - d * 1.6f);
                foreach (var ch in chips)
                    if (Vector2.Distance(p, ch) < 0.065f) c = new Color(0.25f, 0.13f, 0.06f);
                c.a = a;
                tex.SetPixel(x, y, c);
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    /// <summary>Vygeneruje zaoblený 9-slice sprite (funguje i v buildu).</summary>
    private static Sprite CreateRoundedSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                float alpha = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }
}
