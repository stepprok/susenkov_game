using UnityEngine;
using UnityEngine.UI;
using TMPro;

/// <summary>
/// Builds the whole HUD at runtime (no manual UI setup needed):
///  - top-left:    [CTRL] + [H] Help
///  - top-center:  progress bar sebraných sušenek (cíl 10 000 = vstup do továrny)
///  - bottom-left: cookie icon + number of cookies
///  - top-right:   clock + day
/// Put this on an empty GameObject and drag the sprites into the slots.
/// </summary>
public class HUDManager : MonoBehaviour
{
    [Header("Icons (drag your sprites here)")]
    public Sprite cookieIcon;
    public Sprite clockIcon; // optional, leave empty to hide the icon

    [Header("Clock")]
    public bool showClock = true;
    public bool showDay = true;
    public string dayLabel = "Day";

    [Header("Data")]
    public string helpModifierLabel = "CTRL";
    public string helpLabel = "Help";

    [Header("Look")]
    public TMP_FontAsset font; // optional, leave empty for the TMP default
    public int sortingOrder = 0;
    public float margin = 60f;
    public Color textColor = Color.white;
    [Header("Kolecko cooldownu sbirani")]
    public Color cooldownRingColor = new Color(1f, 0.85f, 0.3f, 0.9f);
    public float cooldownRingSize = 44f;
    public Color barBackground = new Color(0f, 0f, 0f, 0.55f);
    public Color levelBarColor = new Color(0.45f, 0.85f, 0.4f);

    [Header("Postup do továrny (sebrané sušenky)")]
    public string progressLabel = "Továrna";
    public string progressDoneLabel = "Továrna - odemknuto";
    public Color progressDoneColor = new Color(1f, 0.82f, 0.25f);
    public float progressBarWidth = 700f;

    private TextMeshProUGUI levelNameText, levelPercentText, cookieText, clockText, dayText;
    private string lastClock;
    private int lastDay = -1;
    private RectTransform levelFill;
    private Image levelFillImage;
    private int lastProgressCount = -1, lastProgressGoal = -1;
    private Canvas hudCanvas; // schovává se, dokud hráč neprodá ve stánku (QuestManager.HudVisible)

    private int lastCookieCap = -1;
    private int lastCookies = -1, lastLevelPct = -1;
    private string lastLevelName;

    private void Awake()
    {
        // nová scéna hry = počítadlo od nuly; případný save ho hned po startu přepíše
        CookieProgress.Reset();
        BuildHUD();
    }

    private void Update()
    {
        if (hudCanvas != null && hudCanvas.enabled != QuestManager.HudVisible)
            hudCanvas.enabled = QuestManager.HudVisible;

        UpdateCookies();
        UpdateFactoryProgress();
        UpdateClock();
        UpdateCooldownRing();
    }

    // kolecko uprostred obrazovky: dobiha behem pauzy mezi sbiranim susenek
    private Image cooldownRing, cooldownRingBg;
    private float ringAlpha;

    private void UpdateCooldownRing()
    {
        if (cooldownRing == null) return;
        float p = ItemPickup.CooldownProgress;
        bool active = p < 1f;
        cooldownRing.fillAmount = p;
        // pri cooldownu hned viditelne, po dobehnuti plynule zmizi
        ringAlpha = active ? 1f : Mathf.MoveTowards(ringAlpha, 0f, Time.unscaledDeltaTime * 4f);
        Color c = cooldownRingColor; c.a *= ringAlpha; cooldownRing.color = c;
        Color b = new Color(0f, 0f, 0f, 0.35f * ringAlpha); cooldownRingBg.color = b;
    }

    private void BuildCooldownRing(RectTransform root)
    {
        Sprite ring = MakeRingSprite(128, 0.78f);
        cooldownRingBg = NewImage("CooldownRingBg", root, ring, Color.clear);
        Place(cooldownRingBg.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cooldownRingSize, cooldownRingSize));
        cooldownRing = NewImage("CooldownRing", root, ring, Color.clear);
        Place(cooldownRing.rectTransform, new Vector2(0.5f, 0.5f), new Vector2(0.5f, 0.5f), Vector2.zero, new Vector2(cooldownRingSize, cooldownRingSize));
        cooldownRing.type = Image.Type.Filled;
        cooldownRing.fillMethod = Image.FillMethod.Radial360;
        cooldownRing.fillOrigin = (int)Image.Origin360.Top;
        cooldownRing.fillClockwise = true;
    }

    private static Sprite MakeRingSprite(int size, float inner)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r)) / r;
                float a = Mathf.Clamp01((1f - d) * r) * Mathf.Clamp01((d - inner) * r); // vyhlazene okraje
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }

    // ---------------------------------------------------------------- Updating

    private void UpdateClock()
    {
        if (clockText == null) return;
        ClockSystem c = ClockSystem.Instance;
        if (c == null) return;

        string t = c.TimeString();
        if (t != lastClock)
        {
            lastClock = t;
            clockText.text = t;
        }

        if (dayText != null && c.Day != lastDay)
        {
            lastDay = c.Day;
            dayText.text = dayLabel + " " + c.Day;
        }
    }

    private void UpdateCookies()
    {
        var inv = InventoryManager.Instance;
        int count = inv != null ? inv.CountCookies() : 0;
        int cap = inv != null ? inv.CookieCapacity() : 0;
        if (count != lastCookies || cap != lastCookieCap)
        {
            lastCookies = count;
            lastCookieCap = cap;
            cookieText.text = count + " / " + cap;
        }
    }

    private void UpdateFactoryProgress()
    {
        if (levelFill == null) return;

        int count = CookieProgress.Total;
        int goal = CookieProgress.Goal;
        if (count == lastProgressCount && goal == lastProgressGoal) return;
        lastProgressCount = count;
        lastProgressGoal = goal;

        bool done = count >= goal;
        levelNameText.text = done ? progressDoneLabel : progressLabel;
        levelPercentText.text = CookieProgress.Format(Mathf.Min(count, goal)) + " / " + CookieProgress.Format(goal);
        SetBar(levelFill, CookieProgress.Normalized);
        if (levelFillImage != null) levelFillImage.color = done ? progressDoneColor : levelBarColor;
    }

    private static void SetBar(RectTransform fill, float value01)
    {
        fill.anchorMax = new Vector2(Mathf.Clamp01(value01), 1f);
    }

    // ---------------------------------------------------------------- Building

    private void BuildHUD()
    {
        GameObject canvasGo = new GameObject("HUD Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler));
        canvasGo.transform.SetParent(transform, false);

        Canvas canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;
        hudCanvas = canvas;

        CanvasScaler scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;

        RectTransform root = (RectTransform)canvasGo.transform;

        //BuildHelpHint(root);
        BuildLevelProgress(root);
        BuildCookies(root);
        BuildCooldownRing(root);
        if (showClock) BuildClock(root);
    }

    // top-right: [icon] 08:30
    //                   Day 1
    private void BuildClock(RectTransform root)
    {
        RectTransform clock = NewRect("Clock", root);
        Place(clock, new Vector2(1, 1), new Vector2(1, 1), new Vector2(-margin, -margin), new Vector2(300, showDay ? 100 : 70));

        float textLeft = 0f;
        if (clockIcon != null)
        {
            Image icon = NewImage("Icon", clock, clockIcon, Color.white);
            Place(icon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(70, 70));
            textLeft = 80f;
        }

        clockText = NewText("Time", clock, "00:00", 56, TextAlignmentOptions.MidlineRight, FontStyles.Bold);
        Stretch(clockText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(textLeft, showDay ? -66 : -70), Vector2.zero);

        if (showDay)
        {
            dayText = NewText("Day", clock, dayLabel + " 1", 28, TextAlignmentOptions.MidlineRight);
            Stretch(dayText.rectTransform, new Vector2(0, 0), new Vector2(1, 0), new Vector2(textLeft, 0), new Vector2(0, 34));
        }
    }

    private void BuildHelpHint(RectTransform root)
    {

    }

    // top-center: [Továrna ............ 1 234 / 10 000]
    //             [=========-------------------------]
    private void BuildLevelProgress(RectTransform root)
    {
        RectTransform level = NewRect("Factory Progress", root);
        Place(level, new Vector2(0.5f, 1f), new Vector2(0.5f, 1f), new Vector2(0f, -margin * 0.6f), new Vector2(progressBarWidth, 80));

        levelNameText = NewText("Name", level, progressLabel, 34, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(levelNameText.rectTransform, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -44), new Vector2(-280, 0));

        levelPercentText = NewText("Count", level, "0 / " + CookieProgress.Format(CookieProgress.Goal), 28, TextAlignmentOptions.MidlineRight);
        Place(levelPercentText.rectTransform, new Vector2(1, 1), new Vector2(1, 1), Vector2.zero, new Vector2(280, 44));

        levelFill = NewBar("Bar", level, levelBarColor, out levelFillImage);
        Stretch((RectTransform)levelFill.parent, new Vector2(0, 1), new Vector2(1, 1), new Vector2(0, -70), new Vector2(0, -48));
        SetBar(levelFill, 0f);
    }

    private void BuildCookies(RectTransform root)
    {
        RectTransform cookies = NewRect("Cookies", root);
        Place(cookies, new Vector2(0, 0), new Vector2(0, 0), new Vector2(margin, margin), new Vector2(400, 90));

        Image icon = NewImage("Icon", cookies, cookieIcon, Color.white);
        Place(icon.rectTransform, new Vector2(0, 0.5f), new Vector2(0, 0.5f), Vector2.zero, new Vector2(84, 84));

        cookieText = NewText("Count", cookies, "0", 54, TextAlignmentOptions.MidlineLeft, FontStyles.Bold);
        Stretch(cookieText.rectTransform, Vector2.zero, Vector2.one, new Vector2(104, 0), Vector2.zero);
    }

    // ---------------------------------------------------------------- Helpers

    private static RectTransform NewRect(string name, Transform parent)
    {
        GameObject go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return (RectTransform)go.transform;
    }

    private static void Stretch(RectTransform rt, Vector2 aMin, Vector2 aMax, Vector2 oMin, Vector2 oMax)
    {
        rt.anchorMin = aMin;
        rt.anchorMax = aMax;
        rt.offsetMin = oMin;
        rt.offsetMax = oMax;
    }

    private static void Place(RectTransform rt, Vector2 anchor, Vector2 pivot, Vector2 pos, Vector2 size)
    {
        rt.anchorMin = anchor;
        rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
    }

    private static Image NewImage(string name, Transform parent, Sprite sprite, Color color)
    {
        RectTransform rt = NewRect(name, parent);
        Image img = rt.gameObject.AddComponent<Image>();
        img.sprite = sprite;
        img.color = color;
        img.preserveAspect = true;
        img.raycastTarget = false;
        return img;
    }

    private TextMeshProUGUI NewText(string name, Transform parent, string text, float size, TextAlignmentOptions align, FontStyles style = FontStyles.Normal)
    {
        RectTransform rt = NewRect(name, parent);
        TextMeshProUGUI t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
        t.text = text;
        t.fontSize = size;
        t.color = textColor;
        t.alignment = align;
        t.fontStyle = style;
        t.raycastTarget = false;
        return t;
    }

    /// <summary>Creates a background + fill. Returns the fill RectTransform (its parent is the background).</summary>
    private RectTransform NewBar(string name, Transform parent, Color fillColor, out Image fillImage)
    {
        Image bg = NewImage(name, parent, null, barBackground);
        bg.preserveAspect = false;

        RectTransform fillRt = NewRect("Fill", bg.transform);
        fillImage = fillRt.gameObject.AddComponent<Image>();
        fillImage.color = fillColor;
        fillImage.raycastTarget = false;
        Stretch(fillRt, Vector2.zero, Vector2.one, Vector2.zero, Vector2.zero);
        return fillRt;
    }
}
