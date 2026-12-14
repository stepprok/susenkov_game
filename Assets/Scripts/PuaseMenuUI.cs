using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.SceneManagement;
using UnityEngine.UI;
#if ENABLE_INPUT_SYSTEM
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;
#endif

public class PauseMenuUI : MonoBehaviour
{
    [Header("Scény")]
    [Tooltip("Název scény hlavního menu. Když je prázdné, použije se scéna s indexem 0.")]
    [SerializeField] private string mainMenuScene = "";

    [Header("Barvy")]
    [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.75f);
    [SerializeField] private Color cardColor = new Color32(0x1B, 0x1D, 0x2A, 248);
    [SerializeField] private Color rowColor = new Color32(0x2E, 0x32, 0x50, 255);
    [SerializeField] private Color accentColor = new Color32(0xF2, 0xB8, 0x4B, 255);
    [SerializeField] private Color textColor = new Color32(0xE6, 0xE8, 0xF0, 255);
    [SerializeField] private Color mutedColor = new Color32(0x8D, 0x92, 0xAA, 255);
    [SerializeField] private Color darkText = new Color32(0x1B, 0x1D, 0x2A, 255);

    public static bool IsPaused { get; private set; }

    private GameObject overlay, card;
    private Sprite rounded;
    private readonly List<Image> rowImages = new List<Image>();
    private readonly List<TextMeshProUGUI> rowTexts = new List<TextMeshProUGUI>();
    private readonly List<System.Action> actions = new List<System.Action>();
    private int selected;
    private bool menuWasOpenLastFrame, settingsWasOpenLastFrame;
    private float prevTimeScale = 1f;
    private CursorLockMode prevLock;
    private bool prevVisible;

    private void Awake()
    {
        rounded = CreateRoundedSprite(64, 16);
        EnsureEventSystem();
        Build();
        overlay.SetActive(false);
        IsPaused = false;
    }

    private Vector3 playerStartPos;
    private Quaternion playerStartRot;
    private bool hasPlayerStart;

    private void Start()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            playerStartPos = player.transform.position;
            playerStartRot = player.transform.rotation;
            hasPlayerStart = true;
        }
    }

    private void RespawnPlayer()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player == null) return;

        var river = FindFirstObjectByType<RiverDeath>();
        if (river != null) river.Respawn(player.transform);
        else if (hasPlayerStart)
        {
            var cc = player.GetComponent<CharacterController>();
            if (cc != null) cc.enabled = false;
            player.transform.SetPositionAndRotation(playerStartPos, playerStartRot);
            var rb = player.GetComponent<Rigidbody>();
            if (rb != null && !rb.isKinematic) { rb.position = playerStartPos; rb.linearVelocity = Vector3.zero; }
            if (cc != null) cc.enabled = true;
        }
        Close();
    }

    private void OnDestroy()
    {
        if (IsPaused) { Time.timeScale = 1f; IsPaused = false; }
    }

    private bool AnyOtherMenuOpen()
    {
        if (SettingsManager.IsOpen) return true;
        if (TraderUI.IsOpen) return true;
        if (HelpScreenUI.IsOpen) return true;
        if (BusStopManager.Instance != null && BusStopManager.Instance.IsMenuOpen) return true;

        var inv = InventoryManager.Instance;
        if (inv != null && inv.inventoryUI != null && inv.inventoryUI.activeInHierarchy) return true;

        var um = FindFirstObjectByType<UpgradeManager>();
        if (um != null && um.upgradeUI != null && um.upgradeUI.activeInHierarchy) return true;

        return false;
    }

    private void Update()
    {
        bool esc, up, down, enter;
#if ENABLE_INPUT_SYSTEM
        var kb = Keyboard.current;
        if (kb == null) return;
        esc = kb.escapeKey.wasPressedThisFrame;
        up = kb.upArrowKey.wasPressedThisFrame || kb.wKey.wasPressedThisFrame;
        down = kb.downArrowKey.wasPressedThisFrame || kb.sKey.wasPressedThisFrame;
        enter = kb.enterKey.wasPressedThisFrame || kb.numpadEnterKey.wasPressedThisFrame || kb.spaceKey.wasPressedThisFrame;
#else
        esc = Input.GetKeyDown(KeyCode.Escape);
        up = Input.GetKeyDown(KeyCode.UpArrow) || Input.GetKeyDown(KeyCode.W);
        down = Input.GetKeyDown(KeyCode.DownArrow) || Input.GetKeyDown(KeyCode.S);
        enter = Input.GetKeyDown(KeyCode.Return) || Input.GetKeyDown(KeyCode.KeypadEnter) || Input.GetKeyDown(KeyCode.Space);
#endif

        if (!IsPaused)
        {
            bool menuOpen = AnyOtherMenuOpen();
            if (esc && !menuOpen && !menuWasOpenLastFrame) Open();
            menuWasOpenLastFrame = menuOpen;
            return;
        }

        // Každý frame vynutit volný kurzor – FPC / jiné skripty ho jinak znovu zamknou
        ForceFreeCursor();

        if (SettingsManager.IsOpen)
        {
            settingsWasOpenLastFrame = true;
            return;
        }

        if (settingsWasOpenLastFrame)
        {
            settingsWasOpenLastFrame = false;
            if (overlay != null) overlay.SetActive(true);
            ForceFreeCursor();
            Select(selected);
            return;
        }

        if (esc) { Close(); return; }
        if (down) Select((selected + 1) % actions.Count);
        if (up) Select((selected - 1 + actions.Count) % actions.Count);
        if (enter) actions[selected]?.Invoke();
    }

    private void LateUpdate()
    {
        // Až po FirstPersonController.Update – jinak FPC kurzor znovu zamkne
        if (IsPaused || SettingsManager.IsOpen)
            ForceFreeCursor();
    }

    private static void ForceFreeCursor()
    {
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;
    }

    private void Open()
    {
        IsPaused = true;
        settingsWasOpenLastFrame = false;
        if (card != null) card.SetActive(true);
        prevTimeScale = Time.timeScale;
        Time.timeScale = 0f;
        prevLock = Cursor.lockState;
        prevVisible = Cursor.visible;
        ForceFreeCursor();
        EnsureEventSystem(); // pojistka: Input System UI modul
        if (overlay != null) overlay.SetActive(true);
        Select(0);
    }

    private void Close()
    {
        IsPaused = false;
        if (card != null) card.SetActive(true);
        Time.timeScale = prevTimeScale <= 0f ? 1f : prevTimeScale;
        Cursor.lockState = CursorLockMode.Locked;
        Cursor.visible = false;
        if (overlay != null) overlay.SetActive(false);
        menuWasOpenLastFrame = true;
    }

    private void OpenSettings()
    {
        var sm = SettingsManager.Instance;
        if (sm == null) sm = FindFirstObjectByType<SettingsManager>();
        if (sm == null)
        {
            var go = new GameObject("SettingsManager");
            sm = go.AddComponent<SettingsManager>();
        }

        // celé pauzové menu schovat, jinak překrývá nastavení a blokuje myš
        if (overlay != null) overlay.SetActive(false);
        ForceFreeCursor();

        try
        {
            sm.Open();
        }
        catch (System.Exception e)
        {
            Debug.LogError("[Pause] OpenSettings selhalo: " + e);
            if (overlay != null) overlay.SetActive(true);
            return;
        }

        if (!SettingsManager.IsOpen)
        {
            Debug.LogWarning("[Pause] Settings se neotevřelo, vracím kartu pauzy.");
            if (overlay != null) overlay.SetActive(true);
        }
    }

    private void SaveGame()
    {
        if (SaveManager.Instance != null) SaveManager.Instance.Save();
        StartCoroutine(ShowSavedFeedback());
    }

    private System.Collections.IEnumerator ShowSavedFeedback()
    {
        const int saveRow = 1;
        if (saveRow >= rowTexts.Count) yield break;

        rowTexts[saveRow].text = "Uloženo ✓";
        yield return new WaitForSecondsRealtime(1.2f);
        rowTexts[saveRow].text = "Uložit hru";
    }

    private void GoToMainMenu()
    {
        if (SaveManager.Instance != null) SaveManager.Instance.Save();

        Time.timeScale = 1f;
        IsPaused = false;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        if (!string.IsNullOrEmpty(mainMenuScene)) LoadingScreen.Load(mainMenuScene);
        else LoadingScreen.Load(0);
    }

    private void QuitGame()
    {
        if (SaveManager.Instance != null) SaveManager.Instance.Save();

        Time.timeScale = 1f;
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }

    private void Select(int i)
    {
        selected = i;
        for (int k = 0; k < rowImages.Count; k++)
        {
            bool sel = k == i;
            rowImages[k].color = sel ? accentColor : rowColor;
            rowTexts[k].color = sel ? darkText : textColor;
        }
    }

    // ---------------- UI ----------------

    private void Build()
    {
        var canvasGo = new GameObject("PauseCanvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 900;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();

        overlay = NewUI("PauseOverlay", canvasGo.transform);
        Stretch(overlay.GetComponent<RectTransform>());
        overlay.AddComponent<Image>().color = dimColor;

        BuildRespawnButton(overlay.transform);

        card = NewUI("Card", overlay.transform);
        var crt = card.GetComponent<RectTransform>();
        crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(660, 740);
        var cimg = card.AddComponent<Image>();
        cimg.sprite = rounded; cimg.type = Image.Type.Sliced; cimg.color = cardColor;

        var vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(42, 42, 34, 28);
        vlg.spacing = 16;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        var title = Text(card.transform, "PAUZA", 52, accentColor, FontStyles.Bold, TextAlignmentOptions.Center);
        title.characterSpacing = 10;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 70;

        var line = NewUI("Line", card.transform);
        line.AddComponent<Image>().color = accentColor;
        line.AddComponent<LayoutElement>().preferredHeight = 3;

        AddRow(card.transform, "Pokračovat", Close);
        AddRow(card.transform, "Uložit hru", SaveGame);
        AddRow(card.transform, "Nastavení", OpenSettings);
        AddRow(card.transform, "Hlavní menu", GoToMainMenu);
        AddRow(card.transform, "Ukončit hru", QuitGame);

        var hint = Text(card.transform,
            $"<color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>[W/S]</color> výběr    " +
            $"<color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>[Enter]</color> potvrdit    " +
            $"<color=#{ColorUtility.ToHtmlStringRGB(accentColor)}>[Esc]</color> zpět    " +
            $"<color=#{ColorUtility.ToHtmlStringRGB(mutedColor)}>myš = klik</color>",
            20, mutedColor, FontStyles.Normal, TextAlignmentOptions.Center);
        hint.gameObject.AddComponent<LayoutElement>().preferredHeight = 34;
    }

    private void BuildRespawnButton(Transform parent)
    {
        var go = NewUI("RespawnButton", parent);
        var rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1f, 1f);
        rt.sizeDelta = new Vector2(190, 52);
        rt.anchoredPosition = new Vector2(-28f, -28f);

        var outline = go.AddComponent<Outline>();
        outline.effectColor = new Color(1f, 1f, 1f, 0.14f);
        outline.effectDistance = new Vector2(1f, -1f);

        var img = go.AddComponent<Image>();
        img.sprite = rounded;
        img.type = Image.Type.Sliced;
        img.color = new Color32(0x24, 0x27, 0x3A, 185);

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var nav = btn.navigation; nav.mode = Navigation.Mode.None; btn.navigation = nav;
        var cb = btn.colors;
        cb.normalColor = new Color(1f, 1f, 1f, 0.85f);
        cb.highlightedColor = new Color(1f, 1f, 1f, 1f);
        cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 0.9f);
        btn.colors = cb;
        btn.onClick.AddListener(RespawnPlayer);

        var t = Text(go.transform, "RESPAWN", 21, mutedColor, FontStyles.Bold, TextAlignmentOptions.Center);
        t.characterSpacing = 3;
        Stretch(t.rectTransform);
    }

    private void AddRow(Transform parent, string label, System.Action action)
    {
        int index = actions.Count;
        var row = NewUI("Row", parent);
        var img = row.AddComponent<Image>();
        img.sprite = rounded; img.type = Image.Type.Sliced; img.color = rowColor;
        img.raycastTarget = true;
        row.AddComponent<LayoutElement>().preferredHeight = 80;

        var btn = row.AddComponent<Button>();
        btn.targetGraphic = img;
        btn.transition = Selectable.Transition.None;
        btn.interactable = true;
        btn.onClick.AddListener(() => action());

        var et = row.AddComponent<EventTrigger>();
        var e = new EventTrigger.Entry { eventID = EventTriggerType.PointerEnter };
        e.callback.AddListener(_ => Select(index));
        et.triggers.Add(e);

        var t = Text(row.transform, label, 32, textColor, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(t.rectTransform);

        rowImages.Add(img);
        rowTexts.Add(t);
        actions.Add(action);
    }

    private TextMeshProUGUI Text(Transform parent, string txt, int size, Color color, FontStyles style, TextAlignmentOptions align)
    {
        var go = NewUI("Text", parent);
        var t = go.AddComponent<TextMeshProUGUI>();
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

    /// <summary>
    /// EventSystem + Input System UI modul (nebo starý Standalone).
    /// Když EventSystem existuje bez správného modulu, myš nekliká.
    /// </summary>
    private static void EnsureEventSystem()
    {
        var es = FindFirstObjectByType<EventSystem>();
        if (es == null)
        {
            var go = new GameObject("EventSystem");
            es = go.AddComponent<EventSystem>();
        }

#if ENABLE_INPUT_SYSTEM
        // Odstranit starý Standalone, pokud by blokoval
        var old = es.GetComponent<StandaloneInputModule>();
        if (old != null) Destroy(old);

        if (es.GetComponent<InputSystemUIInputModule>() == null)
            es.gameObject.AddComponent<InputSystemUIInputModule>();
#else
        if (es.GetComponent<StandaloneInputModule>() == null)
            es.gameObject.AddComponent<StandaloneInputModule>();
#endif
    }

    private static Sprite CreateRoundedSprite(int size, int radius)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        var pixels = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float cx = Mathf.Clamp(x + 0.5f, radius, size - radius);
                float cy = Mathf.Clamp(y + 0.5f, radius, size - radius);
                float dist = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(cx, cy));
                pixels[y * size + x] = new Color32(255, 255, 255, (byte)(Mathf.Clamp01(radius - dist + 0.5f) * 255));
            }
        tex.SetPixels32(pixels);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0,
            SpriteMeshType.FullRect, new Vector4(radius, radius, radius, radius));
    }
}
