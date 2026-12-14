using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>
/// Quest systém – panel vpravo dole, Q = skrýt/ukázat.
/// Save: QuestManager.Instance.CaptureTo(saveData) / RestoreFrom(saveData)
/// </summary>
public class QuestManager : MonoBehaviour
{
    public static QuestManager Instance;

    [Header("Ovládání")]
    public Key toggleKey = Key.Q;

    [Header("Zvuky (volitelné)")]
    public AudioClip sfxQuestComplete;
    public AudioClip sfxQuestUnlock;
    public AudioClip sfxPanelToggle;
    [Range(0f, 1f)] public float sfxVolume = 0.7f;

    [Header("Vzhled")]
    public Color panelColor = new Color32(0x12, 0x14, 0x1C, 220);
    public Color accentColor = new Color32(0xF2, 0xB8, 0x4B, 255);
    public Color doneColor = new Color32(0x6B, 0xE0, 0x8A, 255);
    public Color textColor = new Color32(0xE8, 0xEA, 0xED, 255);
    public Color mutedColor = new Color32(0x9A, 0xA3, 0xAD, 255);
    public Color toastBg = new Color32(0x1B, 0x1D, 0x2A, 240);

    [Serializable]
    public class QuestProgress
    {
        public string id;
        public int current;
        public bool done;
        public bool unlocked;
    }

    private class Quest
    {
        public string id;
        public string title;
        public string progressLabel;
        public int target;
        public int current;
        public bool done;
        public bool unlocked;
    }

    private readonly List<Quest> quests = new List<Quest>();

    private CanvasGroup panelGroup;
    private TextMeshProUGUI headerText, hintText;
    private readonly List<TextMeshProUGUI> lineTexts = new List<TextMeshProUGUI>();
    private readonly List<Image> checkImgs = new List<Image>();

    private GameObject toastGo;
    private CanvasGroup toastGroup;
    private TextMeshProUGUI toastTitle, toastSub;
    private Coroutine toastRoutine;

    private bool panelVisible = true;
    private int lastCookieCount = -1;
    private AudioSource audioSrc;
    private Sprite roundedSprite, checkSprite;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(gameObject); return; }

        audioSrc = gameObject.AddComponent<AudioSource>();
        audioSrc.playOnAwake = false;
        audioSrc.spatialBlend = 0f;

        roundedSprite = CreateRoundedSprite(64, 12);
        checkSprite = CreateCheckSprite(64);

        BuildQuests();
        BuildUI();
        RefreshList();
    }

    private void OnDestroy()
    {
        if (Instance == this) Instance = null;
    }

    private void BuildQuests()
    {
        quests.Clear();
        quests.Add(new Quest { id = "cookies", title = "Nasbírej 10 sušenek", target = 10, unlocked = true });
        quests.Add(new Quest { id = "trade", title = "Směň s člověkem", target = 1, unlocked = false });
        quests.Add(new Quest { id = "sell", title = "Prodej předmět v obchodě", target = 1, unlocked = false });
        quests.Add(new Quest { id = "bus", title = "Projeď se autobusem", target = 1, unlocked = false });
        quests.Add(new Quest { id = "zone2", title = "Odemkni druhou část města", target = 1, unlocked = false });
        quests.Add(new Quest { id = "factory", title = "Zastav továrnu a zachraň město", target = 1, unlocked = false });
        UpdateProgressLabels();
    }

    private void Update()
    {
        if (Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
            TogglePanel();
        SyncCookies();
    }

    // ============================================================ SAVE / LOAD

    /// <summary>Zapiš stav questů do SaveData (volej ze SaveManager.Save).</summary>
    public void CaptureTo(SaveData d)
    {
        if (d == null) return;
        d.hasQuests = true;
        d.quests = new List<QuestProgress>();
        foreach (var q in quests)
        {
            d.quests.Add(new QuestProgress
            {
                id = q.id,
                current = q.current,
                done = q.done,
                unlocked = q.unlocked
            });
        }
    }

    /// <summary>Načti stav questů ze SaveData (volej ze SaveManager.Load).</summary>
    public void RestoreFrom(SaveData d)
    {
        if (d == null || !d.hasQuests || d.quests == null) return;

        foreach (var saved in d.quests)
        {
            if (string.IsNullOrEmpty(saved.id)) continue;
            var q = Find(saved.id);
            if (q == null) continue;
            q.current = Mathf.Clamp(saved.current, 0, q.target);
            q.done = saved.done || q.current >= q.target;
            q.unlocked = saved.unlocked || q.done;
            if (q.done) q.current = q.target;
        }

        // pojistka: první quest vždy odemčený
        if (quests.Count > 0) quests[0].unlocked = true;

        // odemkni další po posledním splněném
        for (int i = 0; i < quests.Count - 1; i++)
        {
            if (quests[i].done)
                quests[i + 1].unlocked = true;
        }

        lastCookieCount = -1; // ať SyncCookies znovu přepočítá
        UpdateProgressLabels();
        RefreshList();
    }

    // ============================================================ PUBLIC API

    public void NotifyTrade() => ProgressById("trade");
    public void NotifySell() => ProgressById("sell");
    public void NotifyBus() => ProgressById("bus");
    public void NotifyUnlockZone2() => ProgressById("zone2");
    public void NotifyFactoryStopped() => ProgressById("factory");
    public void NotifyCookies() => SyncCookies();

    private void SyncCookies()
    {
        var inv = InventoryManager.Instance;
        int count = inv != null ? inv.CountCookies() : 0;
        if (count == lastCookieCount) return;
        lastCookieCount = count;

        var q = Find("cookies");
        if (q == null || q.done) return;

        int prev = q.current;
        q.current = Mathf.Min(count, q.target);
        UpdateProgressLabels();
        RefreshList();

        if (q.current >= q.target && prev < q.target)
            CompleteQuest(q);
    }

    private void ProgressById(string id)
    {
        var q = Find(id);
        if (q == null || q.done || !q.unlocked) return;

        q.current = Mathf.Min(q.current + 1, q.target);
        UpdateProgressLabels();
        RefreshList();

        if (q.current >= q.target)
            CompleteQuest(q);
    }

    private Quest Find(string id)
    {
        foreach (var q in quests)
            if (q.id == id) return q;
        return null;
    }

    private void CompleteQuest(Quest q)
    {
        if (q.done) return;
        q.done = true;
        q.current = q.target;
        UpdateProgressLabels();

        PlaySfx(sfxQuestComplete, true);
        ShowToast("ÚKOL SPLNĚN", q.title, doneColor);

        // peněžní odměna za úkol
        float reward = RewardFor(q.id);
        if (reward > 0f)
        {
            var inv = InventoryManager.Instance;
            if (inv != null)
            {
                inv.AddMoney(reward);
                StartCoroutine(DelayedToast(0.45f, "ODMĚNA", $"+{reward:0}$", accentColor));
            }
        }

        int idx = quests.IndexOf(q);
        if (idx >= 0 && idx + 1 < quests.Count)
        {
            var next = quests[idx + 1];
            if (!next.unlocked)
            {
                next.unlocked = true;
                PlaySfx(sfxQuestUnlock, false);
                StartCoroutine(DelayedToast(0.9f, "NOVÝ ÚKOL", next.title, accentColor));
            }
        }
        RefreshList();
    }

    /// <summary>Kolik peněz dostane hráč za splnění úkolu. Uprav si podle chuti.</summary>
    private static float RewardFor(string id)
    {
        switch (id)
        {
            case "cookies":  return 20f;
            case "trade":    return 20f;
            case "sell":     return 25f;
            case "bus":      return 20f;
            case "zone2":    return 50f;
            case "factory":  return 100f;
            default:         return 20f;
        }
    }

    private IEnumerator DelayedToast(float delay, string title, string sub, Color c)
    {
        yield return new WaitForSecondsRealtime(delay);
        ShowToast(title, sub, c);
    }

    private void UpdateProgressLabels()
    {
        foreach (var q in quests)
        {
            if (q.target > 1)
                q.progressLabel = q.current + " / " + q.target;
            else
                q.progressLabel = q.done ? "hotovo" : "";
        }
    }

    // ============================================================ UI

    private void TogglePanel()
    {
        panelVisible = !panelVisible;
        if (panelGroup != null)
            StartCoroutine(FadeGroup(panelGroup, panelVisible ? 1f : 0f, 0.2f));
        PlaySfx(sfxPanelToggle, false);
    }

    private void BuildUI()
    {
        var canvasGo = new GameObject("QuestCanvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        var canvas = canvasGo.GetComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 50;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.GetComponent<GraphicRaycaster>().enabled = false;

        var root = NewUI("QuestRoot", canvasGo.transform);
        Stretch(root.GetComponent<RectTransform>());

        // --- panel VPRAVO DOLE ---
        var panel = NewUI("QuestPanel", root.transform);
        var panelRt = panel.GetComponent<RectTransform>();
        panelRt.anchorMin = new Vector2(1f, 0f);
        panelRt.anchorMax = new Vector2(1f, 0f);
        panelRt.pivot = new Vector2(1f, 0f);
        panelRt.anchoredPosition = new Vector2(-48f, 48f);
        panelRt.sizeDelta = new Vector2(420f, 280f);

        var panelImg = panel.AddComponent<Image>();
        panelImg.sprite = roundedSprite;
        panelImg.type = Image.Type.Sliced;
        panelImg.color = panelColor;
        panelImg.raycastTarget = false;

        panelGroup = panel.AddComponent<CanvasGroup>();
        panelGroup.blocksRaycasts = false;
        panelGroup.interactable = false;

        var vlg = panel.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(20, 20, 16, 14);
        vlg.spacing = 6;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        headerText = Text(panel.transform, "ÚKOLY", 22, accentColor, FontStyles.Bold, TextAlignmentOptions.MidlineLeft);
        headerText.characterSpacing = 3;
        headerText.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;

        var div = NewUI("Div", panel.transform);
        div.AddComponent<Image>().color = new Color(1, 1, 1, 0.12f);
        div.AddComponent<LayoutElement>().preferredHeight = 2;

        var listGo = NewUI("List", panel.transform);
        listGo.AddComponent<LayoutElement>().flexibleHeight = 1;
        var listV = listGo.AddComponent<VerticalLayoutGroup>();
        listV.spacing = 4;
        listV.childControlWidth = true;
        listV.childControlHeight = true;
        listV.childForceExpandWidth = true;
        listV.childForceExpandHeight = false;

        for (int i = 0; i < quests.Count; i++)
        {
            var row = NewUI("Q" + i, listGo.transform);
            row.AddComponent<LayoutElement>().preferredHeight = 32;
            var h = row.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 10;
            h.childAlignment = TextAnchor.MiddleLeft;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = false;
            h.childForceExpandHeight = true;

            var checkGo = NewUI("Check", row.transform);
            var cle = checkGo.AddComponent<LayoutElement>();
            cle.preferredWidth = cle.minWidth = 22;
            cle.preferredHeight = cle.minHeight = 22;
            var cImg = checkGo.AddComponent<Image>();
            cImg.sprite = checkSprite;
            cImg.color = mutedColor;
            cImg.raycastTarget = false;
            checkImgs.Add(cImg);

            var t = Text(row.transform, "", 18, textColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
            t.gameObject.AddComponent<LayoutElement>().flexibleWidth = 1;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.overflowMode = TextOverflowModes.Ellipsis;
            lineTexts.Add(t);
        }

        hintText = Text(panel.transform, "[Q] skrýt úkoly", 16, mutedColor, FontStyles.Normal, TextAlignmentOptions.MidlineLeft);
        hintText.gameObject.AddComponent<LayoutElement>().preferredHeight = 22;

        // --- toast nahoře uprostřed ---
        toastGo = NewUI("Toast", root.transform);
        var toastRt = toastGo.GetComponent<RectTransform>();
        toastRt.anchorMin = new Vector2(0.5f, 1f);
        toastRt.anchorMax = new Vector2(0.5f, 1f);
        toastRt.pivot = new Vector2(0.5f, 1f);
        toastRt.anchoredPosition = new Vector2(0f, -24f);
        toastRt.sizeDelta = new Vector2(520f, 90f);

        var toastImg = toastGo.AddComponent<Image>();
        toastImg.sprite = roundedSprite;
        toastImg.type = Image.Type.Sliced;
        toastImg.color = toastBg;
        toastImg.raycastTarget = false;

        toastGroup = toastGo.AddComponent<CanvasGroup>();
        toastGroup.alpha = 0f;
        toastGroup.blocksRaycasts = false;

        var toastV = toastGo.AddComponent<VerticalLayoutGroup>();
        toastV.padding = new RectOffset(24, 24, 14, 14);
        toastV.spacing = 2;
        toastV.childAlignment = TextAnchor.MiddleCenter;
        toastV.childControlWidth = true;
        toastV.childControlHeight = true;
        toastV.childForceExpandWidth = true;
        toastV.childForceExpandHeight = false;

        toastTitle = Text(toastGo.transform, "", 20, accentColor, FontStyles.Bold, TextAlignmentOptions.Center);
        toastTitle.characterSpacing = 2;
        toastSub = Text(toastGo.transform, "", 26, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
    }

    private void RefreshList()
    {
        for (int i = 0; i < quests.Count && i < lineTexts.Count; i++)
        {
            var q = quests[i];
            var t = lineTexts[i];
            var c = checkImgs[i];

            if (!q.unlocked && !q.done)
            {
                t.text = "<color=#5A5F66>??? · ještě neodemčeno</color>";
                c.color = new Color(1, 1, 1, 0.15f);
                continue;
            }

            if (q.done)
            {
                string prog = q.target > 1 ? $" <color=#6BE08A>({q.progressLabel})</color>" : "";
                t.text = $"<color=#6BE08A><s>{q.title}</s></color>{prog}";
                c.color = doneColor;
            }
            else
            {
                bool active = false;
                for (int j = 0; j < quests.Count; j++)
                {
                    if (quests[j].unlocked && !quests[j].done) { active = (j == i); break; }
                }

                string prog = q.target > 1 ? $"  <color=#F2B84B>{q.progressLabel}</color>" : "";
                if (active)
                    t.text = $"<color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>▶ {q.title}</color>{prog}";
                else
                    t.text = $"<color=#{ColorUtility.ToHtmlStringRGB(textColor)}>{q.title}</color>{prog}";
                c.color = active ? accentColor : mutedColor;
            }
        }
    }

    private void ShowToast(string title, string sub, Color titleColor)
    {
        if (toastRoutine != null) StopCoroutine(toastRoutine);
        toastTitle.text = title;
        toastTitle.color = titleColor;
        toastSub.text = sub;
        toastRoutine = StartCoroutine(ToastAnim());
    }

    private IEnumerator ToastAnim()
    {
        toastGroup.alpha = 0f;
        var rt = toastGo.GetComponent<RectTransform>();
        Vector2 end = new Vector2(0f, -24f);
        Vector2 start = new Vector2(0f, 40f);
        rt.anchoredPosition = start;

        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.35f;
            float e = EaseOutBack(Mathf.Clamp01(t));
            toastGroup.alpha = Mathf.Clamp01(t * 1.5f);
            rt.anchoredPosition = Vector2.LerpUnclamped(start, end, e);
            yield return null;
        }

        yield return new WaitForSecondsRealtime(2.2f);

        t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.3f;
            toastGroup.alpha = 1f - Mathf.Clamp01(t);
            rt.anchoredPosition = Vector2.Lerp(end, start, Mathf.Clamp01(t));
            yield return null;
        }

        toastGroup.alpha = 0f;
        toastRoutine = null;
    }

    private IEnumerator FadeGroup(CanvasGroup g, float target, float dur)
    {
        float start = g.alpha;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / Mathf.Max(0.01f, dur);
            g.alpha = Mathf.Lerp(start, target, Mathf.Clamp01(t));
            yield return null;
        }
        g.alpha = target;
    }

    private void PlaySfx(AudioClip clip, bool alsoTrySfxClass)
    {
        if (clip != null && audioSrc != null)
        {
            audioSrc.PlayOneShot(clip, sfxVolume);
            return;
        }
        if (!alsoTrySfxClass) return;
        try { SFX.Klik(); } catch { /* optional */ }
    }

    private static float EaseOutBack(float x)
    {
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        return 1f + c3 * Mathf.Pow(x - 1f, 3f) + c1 * Mathf.Pow(x - 1f, 2f);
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
                float a = Mathf.Clamp01(radius - dist + 0.5f);
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }

    private static Sprite CreateCheckSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        {
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01((r * 0.9f - d) * 2f);
                tex.SetPixel(x, y, new Color(1, 1, 1, a));
            }
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
    }
}
