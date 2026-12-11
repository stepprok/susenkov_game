using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem.UI;
#endif

/// <summary>
/// UI batohu – vypadá jako skutečný batoh: chlopeň, spony, popruhy, kapsy.
/// Při otevření animuje odklopení chlopně.
/// Ovládání (I, šipky, Enter) zůstává v InventoryManageru.
///
/// Otevření: inventoryUI.SetActive(true);  (+ BackpackBridge zavolá PlayOpen)
/// Zavření:  BackpackBridge.CloseAnimated() nebo PlayClose(() => inventoryUI.SetActive(false))
/// </summary>
[DefaultExecutionOrder(-50)]
public class BackpackUI : MonoBehaviour
{
    [Header("Obecné")]
    [SerializeField] private string title = "BATOH";
    [SerializeField] private Vector2 panelSize = new Vector2(920, 700);
    [SerializeField] private Vector2 slotSize = new Vector2(160, 195);
    [SerializeField] private Sprite cookieIcon;

    [Header("Animace")]
    [SerializeField] private float openDuration = 0.35f;
    [SerializeField] private float closeDuration = 0.22f;

    static readonly Color32 LeatherDark  = new Color32(0x2A, 0x1A, 0x10, 250);
    static readonly Color32 LeatherMid   = new Color32(0x3E, 0x28, 0x18, 255);
    static readonly Color32 LeatherLight = new Color32(0x5A, 0x3C, 0x24, 255);
    static readonly Color32 LeatherDeep  = new Color32(0x1E, 0x12, 0x0A, 255);
    static readonly Color32 Brass        = new Color32(0xD4, 0xA0, 0x3A, 255);
    static readonly Color32 BrassDark    = new Color32(0xA0, 0x78, 0x28, 255);
    static readonly Color32 Stitch       = new Color32(0xC8, 0xA8, 0x78, 40);
    static readonly Color32 Cream        = new Color32(0xF0, 0xE4, 0xD0, 255);
    static readonly Color32 Muted        = new Color32(0xB0, 0x98, 0x78, 255);
    static readonly Color32 PriceGreen   = new Color32(0x7C, 0xD4, 0x8A, 255);
    static readonly Color32 PocketInner  = new Color32(0x24, 0x16, 0x0C, 255);

    private class Slot
    {
        public GameObject go;
        public RectTransform rt;
        public Image bg, border, icon;
        public TextMeshProUGUI letter, count, name, price;
        public string item;
    }

    private GameObject panel;
    private TextMeshProUGUI hiddenText;
    private TextMeshProUGUI moneyText, capacityText, stockText, emptyText;
    private RectTransform gridRt, viewportRt, flapRt;
    private LayoutElement flapLe;
    private ScrollRect scroll;
    private Sprite roundedSprite, circleSprite;
    private readonly List<Slot> slots = new List<Slot>();
    private int lastCount = -1, lastStock = -1, lastCap = -1, lastListVer = -1;
    private float lastMoney = float.NaN;
    private string lastSelected;
    private Coroutine animRoutine;
    private float flapOpenHeight = 110f;

    private void Awake()
    {
        roundedSprite = CreateRoundedSprite(64, 12);
        circleSprite = CreateCircleSprite(64);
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

        // levnější dirty-check bez string.Join / ToString každý frame
        string sel = inv.SelectedItem;
        if (inv.items.Count == lastCount &&
            inv.capacity == lastCap &&
            StockMarket.Version == lastStock &&
            inv.money == lastMoney &&
            sel == lastSelected &&
            ItemPickup.ListVersion == lastListVer)
            return;

        lastCount = inv.items.Count;
        lastCap = inv.capacity;
        lastStock = StockMarket.Version;
        lastMoney = inv.money;
        lastSelected = sel;
        lastListVer = ItemPickup.ListVersion;
        Refresh(inv);
    }

    private void LinkToInventory()
    {
        var inv = FindFirstObjectByType<InventoryManager>();
        if (inv == null)
        {
            Debug.LogWarning("BackpackUI: ve scéně není InventoryManager.");
            return;
        }
        if (inv.inventoryUI != null && inv.inventoryUI != panel
            && !panel.transform.IsChildOf(inv.inventoryUI.transform))
            inv.inventoryUI.SetActive(false);

        inv.inventoryUI = panel;
        inv.inventoryText = hiddenText;
    }

    // ============================================================ ANIMACE

    public void PlayOpen()
    {
        if (panel == null) return;
        if (!panel.activeSelf) panel.SetActive(true);
        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(OpenAnim());
    }

    public void PlayClose(System.Action onDone = null)
    {
        if (panel == null || !panel.activeSelf)
        {
            onDone?.Invoke();
            return;
        }
        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(CloseAnim(onDone));
    }

    private IEnumerator OpenAnim()
    {
        if (flapLe == null || panel == null) yield break;

        flapLe.preferredHeight = 8f;
        panel.transform.localScale = new Vector3(0.92f, 0.85f, 1f);
        if (gridRt != null) gridRt.localScale = new Vector3(1f, 0.01f, 1f);

        float t = 0f;
        float dur = Mathf.Max(0.05f, openDuration);

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / dur;
            float e = EaseOutBack(Mathf.Clamp01(t));

            flapLe.preferredHeight = Mathf.Lerp(8f, flapOpenHeight, e);
            panel.transform.localScale = Vector3.Lerp(
                new Vector3(0.92f, 0.85f, 1f), Vector3.one, e);

            if (gridRt != null && t > 0.2f)
            {
                float g = EaseOutBack(Mathf.Clamp01((t - 0.2f) / 0.55f));
                gridRt.localScale = new Vector3(1f, Mathf.Lerp(0.01f, 1f, g), 1f);
            }
            yield return null;
        }

        flapLe.preferredHeight = flapOpenHeight;
        panel.transform.localScale = Vector3.one;
        if (gridRt != null) gridRt.localScale = Vector3.one;
        animRoutine = null;
    }

    private IEnumerator CloseAnim(System.Action onDone)
    {
        if (flapLe == null || panel == null)
        {
            onDone?.Invoke();
            yield break;
        }

        float t = 0f;
        float dur = Mathf.Max(0.05f, closeDuration);
        Vector3 startScale = panel.transform.localScale;
        float startFlap = flapLe.preferredHeight;
        float startGridY = gridRt != null ? gridRt.localScale.y : 1f;

        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / dur;
            float e = Mathf.Clamp01(t);

            flapLe.preferredHeight = Mathf.Lerp(startFlap, 8f, e);
            panel.transform.localScale = Vector3.Lerp(startScale, new Vector3(0.92f, 0.85f, 1f), e);
            if (gridRt != null)
                gridRt.localScale = new Vector3(1f, Mathf.Lerp(startGridY, 0.01f, e), 1f);
            yield return null;
        }

        animRoutine = null;
        onDone?.Invoke();
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
    }

    // ============================================================ REFRESH

    private void Refresh(InventoryManager inv)
    {
        moneyText.text = $"{inv.money:F2} $";
        capacityText.text = $"{inv.items.Count}/{inv.capacity}";
        float m = StockMarket.Multiplier;
        string mc = m >= 1f ? "#7CD48A" : "#FF6B5A";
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
                    ? $"≈ {Money(each)} $/ks\n<color=#B09878><size=80%>celkem {Money(each * count)} $</size></color>"
                    : $"≈ {Money(each)} $";
            }
            else s.price.text = "? $";

            bool sel = item == selected;
            s.border.color = sel ? (Color)Brass : new Color(1f, 0.85f, 0.6f, 0.15f);
            s.rt.localScale = Vector3.one * (sel ? 1.05f : 1f);
        }

        ScrollToSelected(kinds.IndexOf(selected));
    }

    private void ScrollToSelected(int index)
    {
        if (index < 0) return;
        Canvas.ForceUpdateCanvases();
        var grid = gridRt.GetComponent<GridLayoutGroup>();
        int cols = Mathf.Max(1, Mathf.FloorToInt(
            (gridRt.rect.width - grid.padding.horizontal + grid.spacing.x) /
            (grid.cellSize.x + grid.spacing.x)));
        int row = index / cols;
        float rowH = grid.cellSize.y + grid.spacing.y;
        float top = grid.padding.top + row * rowH;
        float bottom = top + grid.cellSize.y;
        float viewH = viewportRt.rect.height;
        float max = Mathf.Max(0f, gridRt.rect.height - viewH);
        float off = gridRt.anchoredPosition.y;
        if (bottom + 12 > off + viewH) off = bottom + 12 - viewH;
        if (top - 12 < off) off = top - 12;
        scroll.velocity = Vector2.zero;
        gridRt.anchoredPosition = new Vector2(gridRt.anchoredPosition.x, Mathf.Clamp(off, 0f, max));
    }

    private static string Money(float v) => v < 0.1f ? v.ToString("F3") : v.ToString("F2");

    private static Color ColorFor(string item)
    {
        int h = 0;
        foreach (char c in item) h = h * 31 + c;
        return Color.HSVToRGB((Mathf.Abs(h) % 360) / 360f, 0.4f, 0.7f);
    }

    // ============================================================ BUILD

    private void Build()
    {
        Canvas canvas = FindFirstObjectByType<Canvas>();
        if (canvas == null || canvas.renderMode != RenderMode.ScreenSpaceOverlay)
            canvas = CreateCanvas();

        panel = NewUI("BackpackPanel", canvas.transform);
        var panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = panelRt.anchorMax = panelRt.pivot = new Vector2(0.5f, 0.5f);
        panelRt.sizeDelta = panelSize;
        SetRounded(panel.AddComponent<Image>(), LeatherDark);

        var root = panel.AddComponent<VerticalLayoutGroup>();
        root.padding = new RectOffset(0, 0, 0, 0);
        root.spacing = 0;
        root.childControlWidth = true;
        root.childControlHeight = true;
        root.childForceExpandWidth = true;
        root.childForceExpandHeight = false;

        BuildFlap();
        BuildBody();
        BuildFooter();
        BuildStraps();

        var hiddenGo = NewUI("LegacyText", panel.transform);
        hiddenGo.AddComponent<LayoutElement>().ignoreLayout = true;
        hiddenText = hiddenGo.AddComponent<TextMeshProUGUI>();
        hiddenText.enabled = false;
    }

    private void BuildFlap()
    {
        var flap = NewUI("Flap", panel.transform);
        SetRounded(flap.AddComponent<Image>(), LeatherMid);
        flapLe = flap.AddComponent<LayoutElement>();
        flapLe.preferredHeight = flapOpenHeight;
        flapRt = flap.GetComponent<RectTransform>();

        var flapInner = NewUI("FlapInner", flap.transform);
        var fiRt = flapInner.GetComponent<RectTransform>();
        Stretch(fiRt);
        fiRt.offsetMin = new Vector2(10, 8);
        fiRt.offsetMax = new Vector2(-10, -8);
        SetRounded(flapInner.AddComponent<Image>(), LeatherLight);
        flapInner.GetComponent<Image>().raycastTarget = false;

        AddStitchLine(flap.transform, 0.18f);
        AddStitchLine(flap.transform, 0.82f);

        var headerRow = NewUI("HeaderRow", flap.transform);
        var hrRt = headerRow.GetComponent<RectTransform>();
        Stretch(hrRt);
        hrRt.offsetMin = new Vector2(28, 16);
        hrRt.offsetMax = new Vector2(-28, -16);
        var hh = headerRow.AddComponent<HorizontalLayoutGroup>();
        hh.spacing = 20;
        hh.childAlignment = TextAnchor.MiddleLeft;
        hh.childControlWidth = true;
        hh.childControlHeight = true;
        hh.childForceExpandWidth = false;
        hh.childForceExpandHeight = true;

        var titleTmp = Text(headerRow.transform, title, 38, Brass, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        titleTmp.characterSpacing = 4;
        titleTmp.textWrappingMode = TextWrappingModes.NoWrap;
        titleTmp.overflowMode = TextOverflowModes.Overflow;
        var tLe = titleTmp.gameObject.AddComponent<LayoutElement>();
        tLe.flexibleWidth = 1;
        tLe.minWidth = 130;

        stockText = Text(headerRow.transform, "", 22, Cream, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        stockText.textWrappingMode = TextWrappingModes.NoWrap;
        moneyText = Text(headerRow.transform, "", 26, PriceGreen, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        moneyText.textWrappingMode = TextWrappingModes.NoWrap;
        capacityText = Text(headerRow.transform, "", 22, Muted, FontStyles.Bold, TextAlignmentOptions.MidlineRight);
        capacityText.textWrappingMode = TextWrappingModes.NoWrap;

        var buckle = NewUI("Buckle", flap.transform);
        var bRt = buckle.GetComponent<RectTransform>();
        bRt.anchorMin = bRt.anchorMax = new Vector2(0.5f, 0f);
        bRt.pivot = new Vector2(0.5f, 0f);
        bRt.sizeDelta = new Vector2(56, 22);
        bRt.anchoredPosition = new Vector2(0, -6);
        SetRounded(buckle.AddComponent<Image>(), BrassDark);

        var buckleInner = NewUI("BuckleInner", buckle.transform);
        var biRt = buckleInner.GetComponent<RectTransform>();
        Stretch(biRt);
        biRt.offsetMin = new Vector2(6, 5);
        biRt.offsetMax = new Vector2(-6, -5);
        SetRounded(buckleInner.AddComponent<Image>(), Brass);
        buckleInner.GetComponent<Image>().raycastTarget = false;
    }

    private void BuildBody()
    {
        var belt = NewUI("Belt", panel.transform);
        belt.AddComponent<Image>().color = Brass;
        belt.AddComponent<LayoutElement>().preferredHeight = 5;

        var beltShadow = NewUI("BeltShadow", panel.transform);
        beltShadow.AddComponent<Image>().color = new Color(0, 0, 0, 0.35f);
        beltShadow.AddComponent<LayoutElement>().preferredHeight = 4;

        var body = NewUI("Body", panel.transform);
        var bodyLe = body.AddComponent<LayoutElement>();
        bodyLe.flexibleHeight = 1;
        bodyLe.minHeight = 200;
        var bodyBg = body.AddComponent<Image>();
        bodyBg.color = LeatherDeep;
        bodyBg.raycastTarget = false;

        var bodyPad = body.AddComponent<VerticalLayoutGroup>();
        bodyPad.padding = new RectOffset(36, 28, 18, 10);
        bodyPad.childControlWidth = true;
        bodyPad.childControlHeight = true;
        bodyPad.childForceExpandWidth = true;
        bodyPad.childForceExpandHeight = true;

        var scrollGo = NewUI("Scroll View", body.transform);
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
        gridRt.offsetMin = Vector2.zero;
        gridRt.offsetMax = new Vector2(-12, 0);

        var grid = gridGo.AddComponent<GridLayoutGroup>();
        grid.cellSize = slotSize;
        grid.spacing = new Vector2(14, 14);
        grid.padding = new RectOffset(4, 4, 6, 10);
        grid.startCorner = GridLayoutGroup.Corner.UpperLeft;
        grid.childAlignment = TextAnchor.UpperLeft;
        gridGo.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        emptyText = Text(viewport.transform, "Batoh je prázdný.", 28, Muted, FontStyles.Italic, TextAlignmentOptions.Center);
        Stretch(emptyText.rectTransform);

        var scrollbarGo = NewUI("Scrollbar", scrollGo.transform);
        var sbRt = scrollbarGo.GetComponent<RectTransform>();
        sbRt.anchorMin = new Vector2(1, 0);
        sbRt.anchorMax = new Vector2(1, 1);
        sbRt.pivot = new Vector2(1, 1);
        sbRt.sizeDelta = new Vector2(7, 0);
        SetRounded(scrollbarGo.AddComponent<Image>(), new Color(1, 1, 1, 0.08f));

        var slidingArea = NewUI("Sliding Area", scrollbarGo.transform);
        Stretch(slidingArea.GetComponent<RectTransform>());
        var handle = NewUI("Handle", slidingArea.transform);
        var handleImg = handle.AddComponent<Image>();
        SetRounded(handleImg, Brass);
        var scrollbar = scrollbarGo.AddComponent<Scrollbar>();
        scrollbar.handleRect = handle.GetComponent<RectTransform>();
        scrollbar.targetGraphic = handleImg;
        scrollbar.direction = Scrollbar.Direction.BottomToTop;

        scroll.viewport = viewportRt;
        scroll.content = gridRt;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 36;
        scroll.verticalScrollbar = scrollbar;
        scroll.verticalScrollbarVisibility = ScrollRect.ScrollbarVisibility.AutoHide;
    }

    private void BuildFooter()
    {
        var footer = NewUI("Footer", panel.transform);
        SetRounded(footer.AddComponent<Image>(), LeatherMid);
        footer.AddComponent<LayoutElement>().preferredHeight = 44;

        var footPad = footer.AddComponent<HorizontalLayoutGroup>();
        footPad.padding = new RectOffset(20, 20, 0, 0);
        footPad.childAlignment = TextAnchor.MiddleCenter;
        footPad.childControlWidth = true;
        footPad.childForceExpandWidth = true;

        string a = ColorUtility.ToHtmlStringRGB(Brass);
        var hint = Text(footer.transform,
            $"<color=#{a}>[Šipky]</color> výběr  ·  <color=#{a}>[Enter]</color> do ruky  ·  <color=#{a}>[I]</color> zavřít  ·  <color=#B09878>ceny = odhad ve stánku</color>",
            18, Muted, FontStyles.Normal, TextAlignmentOptions.Center);
        hint.textWrappingMode = TextWrappingModes.NoWrap;
        hint.overflowMode = TextOverflowModes.Ellipsis;
    }

    private void BuildStraps()
    {
        MakeStrap(true);
        MakeStrap(false);
        MakeDRing(true);
        MakeDRing(false);
    }

    private void MakeStrap(bool left)
    {
        var strap = NewUI(left ? "StrapL" : "StrapR", panel.transform);
        var rt = strap.GetComponent<RectTransform>();
        rt.anchorMin = left ? new Vector2(0, 0.05f) : new Vector2(1, 0.05f);
        rt.anchorMax = left ? new Vector2(0, 0.88f) : new Vector2(1, 0.88f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(18, 0);
        rt.anchoredPosition = left ? new Vector2(14, 0) : new Vector2(-14, 0);

        var img = strap.AddComponent<Image>();
        img.sprite = roundedSprite;
        img.type = Image.Type.Sliced;
        img.color = LeatherLight;
        img.raycastTarget = false;
        strap.AddComponent<LayoutElement>().ignoreLayout = true;

        var inner = NewUI("StrapInner", strap.transform);
        var iRt = inner.GetComponent<RectTransform>();
        Stretch(iRt);
        iRt.offsetMin = new Vector2(5, 4);
        iRt.offsetMax = new Vector2(-5, -4);
        var iImg = inner.AddComponent<Image>();
        iImg.sprite = roundedSprite;
        iImg.type = Image.Type.Sliced;
        iImg.color = new Color(0, 0, 0, 0.25f);
        iImg.raycastTarget = false;
    }

    private void MakeDRing(bool left)
    {
        var ring = NewUI(left ? "DRingL" : "DRingR", panel.transform);
        var rt = ring.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = left ? new Vector2(0, 0.92f) : new Vector2(1, 0.92f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(16, 16);
        rt.anchoredPosition = left ? new Vector2(14, 0) : new Vector2(-14, 0);

        var img = ring.AddComponent<Image>();
        img.sprite = circleSprite;
        img.color = Brass;
        img.raycastTarget = false;
        ring.AddComponent<LayoutElement>().ignoreLayout = true;
    }

    private void AddStitchLine(Transform parent, float yNorm)
    {
        var line = NewUI("Stitch", parent);
        var rt = line.GetComponent<RectTransform>();
        rt.anchorMin = new Vector2(0.1f, yNorm);
        rt.anchorMax = new Vector2(0.9f, yNorm);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(0, 2);
        var img = line.AddComponent<Image>();
        img.color = Stitch;
        img.raycastTarget = false;
    }

    private Slot CreateSlot()
    {
        var s = new Slot();
        s.go = NewUI("Pocket", gridRt);
        s.rt = s.go.GetComponent<RectTransform>();

        s.border = s.go.AddComponent<Image>();
        SetRounded(s.border, new Color(1f, 0.85f, 0.6f, 0.15f));

        var bgGo = NewUI("Bg", s.go.transform);
        var bgRt = bgGo.GetComponent<RectTransform>();
        Stretch(bgRt);
        bgRt.offsetMin = new Vector2(3, 3);
        bgRt.offsetMax = new Vector2(-3, -3);
        s.bg = bgGo.AddComponent<Image>();
        SetRounded(s.bg, LeatherMid);
        s.bg.raycastTarget = false;

        var lip = NewUI("Lip", bgGo.transform);
        var lipRt = lip.GetComponent<RectTransform>();
        lipRt.anchorMin = new Vector2(0, 1);
        lipRt.anchorMax = new Vector2(1, 1);
        lipRt.pivot = new Vector2(0.5f, 1);
        lipRt.sizeDelta = new Vector2(0, 14);
        lipRt.anchoredPosition = Vector2.zero;
        var lipImg = lip.AddComponent<Image>();
        SetRounded(lipImg, LeatherLight);
        lipImg.raycastTarget = false;

        var inner = NewUI("Inner", bgGo.transform);
        var innerRt = inner.GetComponent<RectTransform>();
        Stretch(innerRt);
        innerRt.offsetMin = new Vector2(5, 5);
        innerRt.offsetMax = new Vector2(-5, -16);
        var innerImg = inner.AddComponent<Image>();
        SetRounded(innerImg, PocketInner);
        innerImg.raycastTarget = false;

        var iconGo = NewUI("Icon", bgGo.transform);
        var irt = iconGo.GetComponent<RectTransform>();
        irt.anchorMin = irt.anchorMax = new Vector2(0.5f, 1f);
        irt.pivot = new Vector2(0.5f, 1f);
        irt.sizeDelta = new Vector2(72, 72);
        irt.anchoredPosition = new Vector2(0, -22);
        s.icon = iconGo.AddComponent<Image>();
        s.icon.raycastTarget = false;
        s.letter = Text(iconGo.transform, "", 40, LeatherDark, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(s.letter.rectTransform);

        s.count = Text(bgGo.transform, "", 20, Brass, FontStyles.Bold, TextAlignmentOptions.TopRight);
        var crt = s.count.rectTransform;
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1, 1);
        crt.sizeDelta = new Vector2(56, 26);
        crt.anchoredPosition = new Vector2(-6, -4);
        s.count.textWrappingMode = TextWrappingModes.NoWrap;

        s.name = Text(bgGo.transform, "", 17, Cream, FontStyles.Bold, TextAlignmentOptions.Center);
        var nrt = s.name.rectTransform;
        nrt.anchorMin = new Vector2(0, 1);
        nrt.anchorMax = new Vector2(1, 1);
        nrt.pivot = new Vector2(0.5f, 1);
        nrt.offsetMin = new Vector2(6, -112);
        nrt.offsetMax = new Vector2(-6, -90);
        s.name.textWrappingMode = TextWrappingModes.NoWrap;
        s.name.overflowMode = TextOverflowModes.Ellipsis;

        s.price = Text(bgGo.transform, "", 16, PriceGreen, FontStyles.Bold, TextAlignmentOptions.Center);
        var prt = s.price.rectTransform;
        prt.anchorMin = new Vector2(0, 0);
        prt.anchorMax = new Vector2(1, 0);
        prt.pivot = new Vector2(0.5f, 0);
        prt.offsetMin = new Vector2(5, 8);
        prt.offsetMax = new Vector2(-5, 46);
        s.price.lineSpacing = -16f;

        var btn = s.go.AddComponent<Button>();
        btn.targetGraphic = s.border;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        btn.onClick.AddListener(() =>
        {
            if (InventoryManager.Instance != null && s.item != null)
                InventoryManager.Instance.SelectItem(s.item);
            if (EventSystem.current != null)
                EventSystem.current.SetSelectedGameObject(null);
        });
        return s;
    }

    // ============================================================ HELPERS

    private void SetRounded(Image img, Color color)
    {
        img.sprite = roundedSprite;
        img.type = Image.Type.Sliced;
        img.color = color;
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

    private static Sprite CreateCircleSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        float r = size * 0.5f;
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01(r - d + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    private static Sprite CreateCookieSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        Vector2[] chips =
        {
            new Vector2(0.35f, 0.62f), new Vector2(0.62f, 0.68f),
            new Vector2(0.55f, 0.4f), new Vector2(0.3f, 0.35f), new Vector2(0.72f, 0.45f)
        };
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
