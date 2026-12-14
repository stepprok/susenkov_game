using System.IO;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem.UI;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Hlavní menu postavené celé z kódu (stejný styl jako HelpScreenUI / SettingsManager).
/// Stačí skript na prázdný objekt ve scéně – canvas, tlačítka i barvy se vytvoří samy.
///
/// Pokračovat se zobrazí jen když existuje save.
/// Nová hra je vždy dostupná.
/// </summary>
public class MainMenuManager : MonoBehaviour
{
    [Header("Scéna hry")]
    [Tooltip("Když je prázdné, načte se další scéna v Build Profiles.")]
    public string gameScene = "nastaveni";

    [Header("Účet")]
    [Tooltip("Když prázdné, najde se ve scéně.")]
    public AccountManager accountManager;
    [Tooltip("Bez přihlášení nejde Nová hra ani Pokračovat.")]
    public bool requireAccount = true;

    [Header("Volitelné staré panely (schovají se)")]
    public GameObject mainMenuCanvas;
    public GameObject settingsCanvas;

    [Header("Písmo")]
    [Tooltip("TMP font s českými znaky. Když prázdné, použije se výchozí.")]
    [SerializeField] private TMP_FontAsset font;

    [Header("Barvy (stejná paleta jako nápověda / nastavení)")]
    [SerializeField] private Color dimColor = new Color(0f, 0f, 0f, 0.55f);
    [SerializeField] private Color cardColor = new Color32(0x1B, 0x1D, 0x2A, 245);
    [SerializeField] private Color buttonColor = new Color32(0x2E, 0x32, 0x50, 255);
    [SerializeField] private Color buttonHover = new Color32(0x3C, 0x41, 0x66, 255);
    [SerializeField] private Color accentColor = new Color32(0xF2, 0xB8, 0x4B, 255);
    [SerializeField] private Color textColor = new Color32(0xE6, 0xE8, 0xF0, 255);
    [SerializeField] private Color mutedColor = new Color32(0x8D, 0x92, 0xAA, 255);
    [SerializeField] private Color darkText = new Color32(0x1B, 0x1D, 0x2A, 255);

    private GameObject rootCanvas;
    private GameObject continueBtnGo;
    private TextMeshProUGUI accountLabel;
    private Sprite rounded;

    private static string SavePath => PlayerProfile.SavePath;
    private static bool HasAnySave => File.Exists(SavePath) || File.Exists(SavePath + ".bak");

    private void Start()
    {
        PlayerProfile.LoadLast();
        Time.timeScale = 1f;
        Cursor.lockState = CursorLockMode.None;
        Cursor.visible = true;

        // staré canvas z scény schovej – menu kreslíme sami
        // mainMenuCanvas nech aktivní (pozadí / staré UI ze scény)
if (mainMenuCanvas != null) mainMenuCanvas.SetActive(true);
if (settingsCanvas != null) settingsCanvas.SetActive(false);

        if (accountManager == null) accountManager = FindFirstObjectByType<AccountManager>();

        EnsureEventSystem();
        rounded = CreateRoundedSprite(64, 16);
        Build();
        RefreshButtons();
    }

    private void OnEnable()
    {
        RefreshButtons();
    }

    // ------------------------------------------------ ÚČET

    public void OpenAccount()
    {
        if (accountManager == null)
        {
            accountManager = FindFirstObjectByType<AccountManager>();
            if (accountManager == null)
            {
                Debug.LogWarning("MainMenuManager: ve scéně chybí AccountManager.");
                return;
            }
        }
        if (PlayerProfile.IsSet) accountManager.OpenProfile();
        else accountManager.OpenPanel();
    }

    public void OpenLeaderboard()
    {
        if (accountManager == null) accountManager = FindFirstObjectByType<AccountManager>();
        if (accountManager != null) accountManager.OpenLeaderboard();
        else Debug.LogWarning("MainMenuManager: ve scéně chybí AccountManager.");
    }

    public void RefreshContinueButton() => RefreshButtons();

    public void RefreshButtons()
    {
        bool has = HasAnySave;
        if (continueBtnGo != null) continueBtnGo.SetActive(has);

        if (accountLabel != null)
            accountLabel.text = PlayerProfile.IsSet
                ? PlayerProfile.Nickname.ToUpperInvariant()
                : "PŘIHLÁSIT SE";
    }

    private bool CheckAccount()
    {
        if (!requireAccount || PlayerProfile.IsSet) return true;
        OpenAccount();
        return false;
    }

    // ------------------------------------------------ HRA

    /// <summary>Nová hra – archivuje starý save a začne od nuly.</summary>
    public void PlayGame()
    {
        if (!CheckAccount()) return;
        SaveManager.LoadOnStart = false;
        SaveManager.NewGameRequested = true;
        SaveManager.ArchiveSave();
        LoadGameScene();
    }

    public void NewGame() => PlayGame();

    public void ContinueGame()
    {
        if (!CheckAccount()) return;
        if (!HasAnySave) return;
        SaveManager.LoadOnStart = true;
        LoadGameScene();
    }

    private void LoadGameScene()
    {
        if (!string.IsNullOrEmpty(gameScene)) LoadingScreen.Load(gameScene);
        else LoadingScreen.Load(SceneManager.GetActiveScene().buildIndex + 1);
    }

    // ------------------------------------------------ NASTAVENÍ

    public void OpenSettings()
    {
        if (SettingsManager.Instance != null)
        {
            SettingsManager.Instance.mainMenuCanvas = rootCanvas != null ? rootCanvas : mainMenuCanvas;
            SettingsManager.Instance.settingsCanvas = settingsCanvas;
            SettingsManager.Instance.Open();
            return;
        }

        Debug.LogWarning("MainMenuManager: SettingsManager.Instance je null – přidej SettingsManager do scény.");
    }

    public void CloseSettings()
    {
        if (SettingsManager.Instance != null) SettingsManager.Instance.Close();
        if (rootCanvas != null) rootCanvas.SetActive(true);
        RefreshButtons();
    }

    public void QuitGame()
    {
        Debug.Log("Hra se ukončuje...");
        Application.Quit();
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#endif
    }

    // ==================================================================
    // UI – stavba (styl HelpScreenUI / SettingsManager)
    // ==================================================================

    private void Build()
    {
        rootCanvas = new GameObject("MainMenuCanvas");
        var canvas = rootCanvas.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 100;
        var scaler = rootCanvas.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        scaler.matchWidthOrHeight = 0.5f;
        rootCanvas.AddComponent<GraphicRaycaster>();

        // jemné zatemnění pozadí (scéna / skybox zůstane vidět)
        var dim = NewUI("Dim", rootCanvas.transform);
        Stretch(dim.GetComponent<RectTransform>());
        dim.AddComponent<Image>().color = dimColor;

        // karta vlevo
        var card = NewUI("Card", rootCanvas.transform);
        var cardRt = card.GetComponent<RectTransform>();
        cardRt.anchorMin = cardRt.anchorMax = cardRt.pivot = new Vector2(0f, 0.5f); // levý okraj
        cardRt.sizeDelta = new Vector2(760, 730);                                   // šířka, výška
        cardRt.anchoredPosition = new Vector2(120f, 0f);                            // mezera od okraje
        var cardImg = card.AddComponent<Image>();
        cardImg.sprite = rounded;
        cardImg.type = Image.Type.Sliced;
        cardImg.color = cardColor;

        var vlg = card.AddComponent<VerticalLayoutGroup>();
        vlg.padding = new RectOffset(40, 40, 36, 32);
        vlg.spacing = 14;
        vlg.childAlignment = TextAnchor.UpperCenter;
        vlg.childControlWidth = true;
        vlg.childControlHeight = true;
        vlg.childForceExpandWidth = true;
        vlg.childForceExpandHeight = false;

        // --- nadpis ---
        var title = Txt(card.transform, "SUŠENKOV", 52, accentColor, FontStyles.Bold, TextAlignmentOptions.Center);
        title.characterSpacing = 10;
        title.gameObject.AddComponent<LayoutElement>().preferredHeight = 64;

        var subtitle = Txt(card.transform, "Hlavní menu", 22, mutedColor, FontStyles.Normal, TextAlignmentOptions.Center);
        subtitle.gameObject.AddComponent<LayoutElement>().preferredHeight = 28;

        var divider = NewUI("Divider", card.transform);
        var divImg = divider.AddComponent<Image>();
        divImg.color = new Color(accentColor.r, accentColor.g, accentColor.b, 0.55f);
        divider.AddComponent<LayoutElement>().preferredHeight = 3;

        Spacer(card.transform, 8);

        // --- tlačítka ---
        // Pokračovat (jen když je save)
        continueBtnGo = MakeMenuButton(card.transform, "POKRAČOVAT", accentColor, darkText, ContinueGame);

        // Nová hra – vždy
        MakeMenuButton(card.transform, "NOVÁ HRA", buttonColor, textColor, PlayGame);

        // Nastavení
        MakeMenuButton(card.transform, "NASTAVENÍ", buttonColor, textColor, OpenSettings);

        // Účet
        var accBtn = MakeMenuButton(card.transform, PlayerProfile.IsSet
            ? PlayerProfile.Nickname.ToUpperInvariant()
            : "PŘIHLÁSIT SE", buttonColor, textColor, OpenAccount);
        accountLabel = accBtn.GetComponentInChildren<TextMeshProUGUI>();

        // Žebříček
        MakeMenuButton(card.transform, "ŽEBŘÍČEK", buttonColor, textColor, OpenLeaderboard);

        Spacer(card.transform, 6);

        // Konec
        MakeMenuButton(card.transform, "KONEC", new Color32(0x5A, 0x28, 0x2E, 255), textColor, QuitGame);

        Spacer(card.transform, 4);

        var hint = Txt(card.transform, "Uložení: F5 ve hře", 18, mutedColor, FontStyles.Italic, TextAlignmentOptions.Center);
        hint.gameObject.AddComponent<LayoutElement>().preferredHeight = 26;
    }

    private GameObject MakeMenuButton(Transform parent, string label, Color bg, Color labelColor, UnityEngine.Events.UnityAction onClick)
    {
        var go = NewUI("Btn_" + label, parent);
        var img = go.AddComponent<Image>();
        img.sprite = rounded;
        img.type = Image.Type.Sliced;
        img.color = bg;

        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = le.minHeight = 56;
        le.flexibleWidth = 1;

        var btn = go.AddComponent<Button>();
        btn.targetGraphic = img;
        var cb = btn.colors;
        cb.normalColor = Color.white;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.75f, 0.75f, 0.75f, 1f);
        cb.selectedColor = Color.white;
        btn.colors = cb;
        btn.onClick.AddListener(onClick);

        var t = Txt(go.transform, label, 26, labelColor, FontStyles.Bold, TextAlignmentOptions.Center);
        Stretch(t.rectTransform);

        return go;
    }

    private void Spacer(Transform parent, float height)
    {
        var go = NewUI("Spacer", parent);
        go.AddComponent<LayoutElement>().preferredHeight = height;
    }

    // ==================================================================
    // Helpers
    // ==================================================================

    private TextMeshProUGUI Txt(Transform parent, string txt, int size, Color color,
        FontStyles style, TextAlignmentOptions align)
    {
        var go = NewUI("Text", parent);
        var t = go.AddComponent<TextMeshProUGUI>();
        if (font != null) t.font = font;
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

    private static void EnsureEventSystem()
    {
        if (FindFirstObjectByType<EventSystem>() != null) return;
        var go = new GameObject("EventSystem");
        go.AddComponent<EventSystem>();
        go.AddComponent<InputSystemUIInputModule>();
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