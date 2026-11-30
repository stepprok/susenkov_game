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

    [Header("Fade")]
    public float fadeTime = 0.6f;

    // barvy
    static readonly Color Yellow = new Color(1f, 0.78f, 0.1f);
    static readonly Color Dark = new Color(0.09f, 0.1f, 0.14f);
    static readonly Color RowNormal = new Color(0.19f, 0.21f, 0.29f);
    static readonly Color RowLocked = new Color(0.13f, 0.14f, 0.17f);

    class Row
    {
        public Image bg, badge;
        public Text label, badgeText;
        public BusStopInfo info;
        public bool ok;
    }

    private GameObject stopSelectPanel;
    private Transform buttonContainer;
    private CanvasGroup fadeGroup;
    private Font uiFont;
    private Sprite busSprite;
    private Texture2D ticketCursor;

    private List<Row> rows = new List<Row>();
    private int selected = -1;

    private BusStopTrigger currentStop;
    private bool isTraveling;
    public bool IsMenuOpen => isTraveling || (stopSelectPanel != null && stopSelectPanel.activeSelf);

    void Awake()
    {
        Instance = this;
        uiFont = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (uiFont == null) uiFont = Resources.GetBuiltinResource<Font>("Arial.ttf");
        ticketCursor = MakeTicket();
        busSprite = MakeBusSprite();
        BuildUI();
    }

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
        Rect(t, 3, 3, w - 4, h - 4, Yellow);
        // výřezy po stranách
        Circle(t, 2, h / 2, 5, Color.clear);
        Circle(t, w - 3, h / 2, 5, Color.clear);
        // perforace
        for (int y = 4; y < h - 4; y += 4) Rect(t, 44, y, 44, y + 1, outline);
        // "text"
        Rect(t, 9, 27, 36, 29, outline);
        Rect(t, 9, 20, 30, 21, outline);
        Rect(t, 9, 14, 34, 15, outline);
        Rect(t, 9, 8, 22, 9, outline);
        // razítko
        Circle(t, 53, 20, 5, outline);
        Circle(t, 53, 20, 3, Yellow);
        t.Apply();
        return t;
    }

    Sprite MakeBusSprite()
    {
        int w = 64, h = 40;
        Texture2D t = NewTex(w, h);
        Color outline = new Color(0.25f, 0.15f, 0f);
        Rect(t, 2, 7, 61, 33, outline);
        Rect(t, 3, 8, 60, 32, Yellow);
        Rect(t, 3, 13, 60, 15, new Color(0.9f, 0.45f, 0.1f)); // pruh
        // okna
        Color glass = new Color(0.45f, 0.75f, 0.95f);
        for (int i = 0; i < 4; i++) Rect(t, 7 + i * 11, 21, 15 + i * 11, 29, glass);
        Rect(t, 51, 19, 59, 30, glass); // čelní sklo
        // světlo
        Rect(t, 58, 9, 60, 11, Color.white);
        // kola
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
        if (FindObjectOfType<EventSystem>() == null)
        {
            GameObject es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
            es.AddComponent<StandaloneInputModule>();
        }

        GameObject canvasGO = new GameObject("BusCanvas");
        Canvas canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        CanvasScaler scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        canvasGO.AddComponent<GraphicRaycaster>();

        // žlutý rámeček
        GameObject frame = NewUI("Frame", canvasGO.transform);
        Image fimg = frame.AddComponent<Image>();
        fimg.color = Yellow;
        RectTransform frt = frame.GetComponent<RectTransform>();
        frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 0.5f);
        frt.sizeDelta = new Vector2(780, 820);
        stopSelectPanel = frame;

        // tmavé pozadí
        GameObject inner = NewUI("Inner", frame.transform);
        inner.AddComponent<Image>().color = Dark;
        Stretch(inner.GetComponent<RectTransform>(), 8, 8, -8, -8);

        // hlavička (žlutá cedule)
        GameObject header = NewUI("Header", inner.transform);
        header.AddComponent<Image>().color = Yellow;
        RectTransform hrt = header.GetComponent<RectTransform>();
        hrt.anchorMin = new Vector2(0, 1);
        hrt.anchorMax = new Vector2(1, 1);
        hrt.pivot = new Vector2(0.5f, 1);
        hrt.sizeDelta = new Vector2(0, 110);
        hrt.anchoredPosition = Vector2.zero;

        // ikona busu v hlavičce
        GameObject icon = NewUI("BusIcon", header.transform);
        Image iconImg = icon.AddComponent<Image>();
        iconImg.sprite = busSprite;
        iconImg.preserveAspect = true;
        RectTransform irt = icon.GetComponent<RectTransform>();
        irt.anchorMin = irt.anchorMax = new Vector2(0, 0.5f);
        irt.pivot = new Vector2(0, 0.5f);
        irt.sizeDelta = new Vector2(140, 90);
        irt.anchoredPosition = new Vector2(25, 0);

        Text title = CreateText("Title", header.transform, "AUTOBUSOVÁ ZASTÁVKA", 44, TextAnchor.MiddleLeft, Dark);
        title.fontStyle = FontStyle.Bold;
        Stretch(title.rectTransform, 185, 30, -20, -10);
        Text sub = CreateText("Sub", header.transform, "Vyber, kam chceš jet", 26, TextAnchor.LowerLeft, new Color(0.3f, 0.2f, 0f));
        Stretch(sub.rectTransform, 185, 8, -20, -70);

        // kontejner řádků
        GameObject cont = NewUI("Rows", inner.transform);
        RectTransform crt = cont.GetComponent<RectTransform>();
        Stretch(crt, 30, 80, -30, -130);
        VerticalLayoutGroup vlg = cont.AddComponent<VerticalLayoutGroup>();
        vlg.spacing = 14;
        vlg.childControlWidth = true;
        vlg.childControlHeight = false;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;
        buttonContainer = cont.transform;

        // nápověda dole
        Text hint = CreateText("Hint", inner.transform,
            "W / S nebo šipky  výběr      Enter / Mezerník  jet      Esc  zrušit", 24, TextAnchor.MiddleCenter, Yellow);
        RectTransform hr = hint.rectTransform;
        hr.anchorMin = new Vector2(0, 0);
        hr.anchorMax = new Vector2(1, 0);
        hr.pivot = new Vector2(0.5f, 0);
        hr.sizeDelta = new Vector2(0, 60);
        hr.anchoredPosition = new Vector2(0, 10);

        stopSelectPanel.SetActive(false);

        // fade
        GameObject fadeGO = NewUI("FadePanel", canvasGO.transform);
        fadeGO.AddComponent<Image>().color = Color.black;
        Stretch(fadeGO.GetComponent<RectTransform>(), 0, 0, 0, 0);
        fadeGroup = fadeGO.AddComponent<CanvasGroup>();
        fadeGroup.alpha = 0f;
        fadeGroup.blocksRaycasts = false;
        fadeGroup.interactable = false;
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
        return t;
    }

    Row CreateRow(BusStopInfo info, bool ok)
    {
        Row r = new Row { info = info, ok = ok };

        GameObject go = NewUI("StopRow", buttonContainer);
        r.bg = go.AddComponent<Image>();
        go.GetComponent<RectTransform>().sizeDelta = new Vector2(0, 80);

        // číslo světa (odznak)
        GameObject badge = NewUI("Badge", go.transform);
        r.badge = badge.AddComponent<Image>();
        r.badge.raycastTarget = false;
        RectTransform brt = badge.GetComponent<RectTransform>();
        brt.anchorMin = new Vector2(0, 0);
        brt.anchorMax = new Vector2(0, 1);
        brt.pivot = new Vector2(0, 0.5f);
        brt.sizeDelta = new Vector2(70, -16);
        brt.anchoredPosition = new Vector2(10, 0);
        r.badgeText = CreateText("Num", badge.transform, info.worldIndex.ToString(), 38, TextAnchor.MiddleCenter, Dark);
        r.badgeText.fontStyle = FontStyle.Bold;
        Stretch(r.badgeText.rectTransform, 0, 0, 0, 0);

        // název
        string text = ok ? info.stopName : info.stopName + "   (lvl " + RequiredLevel(info.worldIndex) + ")";
        r.label = CreateText("Label", go.transform, text, 34, TextAnchor.MiddleLeft, Color.white);
        Stretch(r.label.rectTransform, 100, 0, -110, 0);

        // ikona busu vpravo
        if (ok)
        {
            GameObject ic = NewUI("Icon", go.transform);
            Image img = ic.AddComponent<Image>();
            img.sprite = busSprite;
            img.preserveAspect = true;
            img.raycastTarget = false;
            RectTransform rt = ic.GetComponent<RectTransform>();
            rt.anchorMin = rt.anchorMax = new Vector2(1, 0.5f);
            rt.pivot = new Vector2(1, 0.5f);
            rt.sizeDelta = new Vector2(90, 56);
            rt.anchoredPosition = new Vector2(-14, 0);
        }

        if (ok)
        {
            Button b = go.AddComponent<Button>();
            b.targetGraphic = r.bg;
            b.transition = Selectable.Transition.None;
            b.onClick.AddListener(() => StartTravel(info));

            // najetí myší = výběr
            int index = rows.Count;
            EventTrigger et = go.AddComponent<EventTrigger>();
            EventTrigger.Entry e = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
            e.callback.AddListener(_ => SetSelected(index));
            et.triggers.Add(e);
        }

        rows.Add(r);
        return r;
    }

    void SetSelected(int idx)
    {
        selected = idx;
        for (int i = 0; i < rows.Count; i++)
        {
            Row r = rows[i];
            if (!r.ok)
            {
                r.bg.color = RowLocked;
                r.label.color = new Color(0.5f, 0.5f, 0.55f);
                r.badge.color = new Color(0.3f, 0.3f, 0.33f);
                continue;
            }
            bool sel = i == idx;
            r.bg.color = sel ? Yellow : RowNormal;
            r.label.color = sel ? Dark : Color.white;
            r.badge.color = sel ? Dark : Yellow;
            r.badgeText.color = sel ? Yellow : Dark;
        }
    }

    // ================================================ LEVELY
    int RequiredLevel(int world)
    {
        if (world >= 3) return levelForWorld3;
        if (world == 2) return levelForWorld2;
        return 1;
    }

    int MaxWorldForLevel()
    {
        if (playerLevel >= levelForWorld3) return 3;
        if (playerLevel >= levelForWorld2) return 2;
        return 1;
    }

    // ================================================ MENU
    public void OpenMenu(BusStopTrigger stop)
    {
        if (isTraveling) return;
        currentStop = stop;
        stopSelectPanel.SetActive(true);
        if (playerController) playerController.enabled = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
        Cursor.SetCursor(ticketCursor, new Vector2(32, 20), CursorMode.ForceSoftware);
        BuildRows();
    }

    public void CloseMenu()
    {
        stopSelectPanel.SetActive(false);
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (!isTraveling)
        {
            if (playerController) playerController.enabled = true;
            Cursor.lockState = CursorLockMode.Locked;
            Cursor.visible = false;
        }
    }

    void BuildRows()
    {
        foreach (Transform c in buttonContainer) Destroy(c.gameObject);
        rows.Clear();
        int maxWorld = MaxWorldForLevel();

        foreach (var stop in allStops)
        {
            if (stop.spawnPoint == currentStop.stopInfo.spawnPoint) continue;
            CreateRow(stop, stop.worldIndex <= maxWorld);
        }

        SetSelected(NextSelectable(-1, 1));
    }

    int NextSelectable(int from, int dir)
    {
        if (rows.Count == 0) return -1;
        int i = from;
        for (int n = 0; n < rows.Count; n++)
        {
            i = (i + dir + rows.Count) % rows.Count;
            if (rows[i].ok) return i;
        }
        return -1;
    }

    void Update()
    {
        if (stopSelectPanel == null || !stopSelectPanel.activeSelf || isTraveling) return;

        if (Input.GetKeyDown(KeyCode.Escape))
        {
            CloseMenu();
            return;
        }

        if (Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S))
            SetSelected(NextSelectable(selected, 1));
        if (Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W))
            SetSelected(NextSelectable(selected, -1));

        if ((Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space))
            && selected >= 0 && selected < rows.Count && rows[selected].ok)
        {
            StartTravel(rows[selected].info);
        }
    }

    void StartTravel(BusStopInfo info)
    {
        if (isTraveling) return;
        StartCoroutine(TravelRoutine(info));
    }

    // ================================================ CESTA (fade + teleport)
    IEnumerator TravelRoutine(BusStopInfo target)
    {
        isTraveling = true;
        stopSelectPanel.SetActive(false);
        Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        if (playerController) playerController.enabled = false;

        yield return Fade(1f);

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;

        player.position = target.spawnPoint.position;
        float yaw = target.spawnPoint.eulerAngles.y + playerYawOffset;
        player.rotation = Quaternion.Euler(0f, yaw, 0f);

        if (cc) cc.enabled = true;

        yield return new WaitForSeconds(0.3f);
        yield return Fade(0f);

        if (playerController) playerController.enabled = true;
        Cursor.lockState = CursorLockMode.Locked;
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