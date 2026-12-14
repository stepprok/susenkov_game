using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Networking;
using UnityEngine.UI;

public class AccountManager : MonoBehaviour
{
    [Header("Propojení")]
    public MainMenuManager mainMenu;   // když prázdné, najde se samo

    [Header("GitHub")]
    [Tooltip("Client ID z github.com/settings/developers (OAuth App, zapni Device Flow).")]
    public string githubClientId = "";

    [Header("Profil")]
    [Tooltip("Kolik vylepšení naplní kolo. Nastav stejně jako ve hře (UpgradeUI / LevelManager).")]
    public int upgradesPerLevel = 5;

    [Header("Vzhled")]
    public Color accent = new Color(1f, 0.78f, 0.1f);

    static readonly Color Dark = new Color(0.09f, 0.10f, 0.14f);
    static readonly Color Panel = new Color(0.14f, 0.15f, 0.21f);
    static readonly Color Field = new Color(0.07f, 0.08f, 0.11f);
    static readonly Color Grey = new Color(0.62f, 0.64f, 0.70f);

    // přihlašovací panel
    private GameObject root;
    private InputField nickInput, passInput;
    private Text statusText, currentText;
    private GameObject githubBtn, itchBtn, logoutBtn;

    // profil
    private GameObject profileRoot;
    private Text profileTitle, profileBody;
    private Image ringFill, avatarCircle;
    private RawImage avatarRaw;
    private Text avatarLetter, levelBadge, progressLabel;
    private Texture2D avatarTex;
    private string avatarTexUrl = "";
    private Coroutine ringAnim;
    private Sprite ringSprite, circleSprite;

    //leaderboard
    private GameObject corner, loginBtn, avatarBtn, lbBtn, lbRoot;
    private RectTransform lbBtnRt;
    private Image cornerCircle;
    private RawImage cornerRaw;
    private Text cornerLetter;
    private string loadingUrl = "";
    private int lbTab;
    private Image lbTabWinsBg, lbTabSpeedBg;
    private Text lbTabWinsTxt, lbTabSpeedTxt, lbBody;

    private Font font;
    private Coroutine running;

    public bool IsOpen => (root != null && root.activeSelf) || (profileRoot != null && profileRoot.activeSelf);

    [Serializable] class DeviceCode { public string device_code, user_code, verification_uri; public int expires_in, interval; }
    [Serializable] class TokenReply { public string access_token, error; }
    [Serializable] class GhUser { public string login, avatar_url; public long id; }
    [Serializable] class ItchUser { public long id; public string username, display_name; }
    [Serializable] class ItchReply { public ItchUser user; }

    void Awake()
    {
        PlayerProfile.LoadLast();
        font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (font == null) font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        BuildUI();
    }

    void Start()
    {
        if (mainMenu == null) mainMenu = FindFirstObjectByType<MainMenuManager>();
        if (PlayerProfile.IsSet) nickInput.text = PlayerProfile.Nickname;

        bool hasItch = !string.IsNullOrEmpty(Environment.GetEnvironmentVariable("ITCHIO_API_KEY"));
        itchBtn.SetActive(hasItch);
#if UNITY_WEBGL
        githubBtn.SetActive(false);   // GitHub nepovoluje CORS
#endif

        // ověření uloženého GitHub tokenu
        if (PlayerProfile.Provider == "github" && PlayerProfile.IsSet)
        {
            if (string.IsNullOrEmpty(PlayerProfile.Token)) PlayerProfile.Logout();   // staré přihlášení bez tokenu
            else StartCoroutine(ValidateToken());
        }

        Refresh();
    }

    // ================================================ UI
    void BuildUI()
    {
        if (FindFirstObjectByType<EventSystem>() == null)
        {
            var es = new GameObject("EventSystem");
            es.AddComponent<EventSystem>();
#if ENABLE_INPUT_SYSTEM
            es.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
#else
            es.AddComponent<StandaloneInputModule>();
#endif
        }

        var canvasGO = new GameObject("AccountCanvas");
        canvasGO.transform.SetParent(transform, false);
        var canvas = canvasGO.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 200;
        var scaler = canvasGO.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGO.AddComponent<GraphicRaycaster>();

        // ztmavené pozadí přes celou obrazovku (blokuje klikání do menu)
        root = New("Dim", canvasGO.transform);
        root.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
        Stretch(root.GetComponent<RectTransform>());

        var frame = New("Frame", root.transform);
        frame.AddComponent<Image>().color = accent;
        var frt = frame.GetComponent<RectTransform>();
        frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 0.5f);
        frt.sizeDelta = new Vector2(780, 1020);

        var panel = New("Panel", frame.transform);
        panel.AddComponent<Image>().color = Dark;
        var prt = panel.GetComponent<RectTransform>();
        Stretch(prt);
        prt.offsetMin = new Vector2(6, 6);
        prt.offsetMax = new Vector2(-6, -6);

        var vl = panel.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(40, 40, 30, 30);
        vl.spacing = 10;
        vl.childAlignment = TextAnchor.UpperCenter;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        var title = Label(panel.transform, "ÚČET", 54, TextAnchor.MiddleCenter, accent, 70);
        title.fontStyle = FontStyle.Bold;

        currentText = Label(panel.transform, "", 28, TextAnchor.MiddleCenter, Color.white, 40);

        Label(panel.transform, "Jméno / přezdívka (3 až 16 znaků)", 24, TextAnchor.MiddleLeft, Grey, 30);
        nickInput = MakeInput(panel.transform, 62);

        Label(panel.transform, "Heslo (jen pro účet, aspoň 4 znaky)", 24, TextAnchor.MiddleLeft, Grey, 30);
        passInput = MakeInput(panel.transform, 62);
        passInput.characterLimit = 32;
        passInput.contentType = InputField.ContentType.Password;
        ((Text)passInput.placeholder).text = "Heslo";

        var row = New("AccountRow", panel.transform);
        Height(row, 64);
        var hl = row.AddComponent<HorizontalLayoutGroup>();
        hl.spacing = 12;
        hl.childControlWidth = true; hl.childControlHeight = true;
        hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;
        MakeButton(row.transform, "PŘIHLÁSIT", accent, Dark, 64, LoginAccount);
        MakeButton(row.transform, "VYTVOŘIT ÚČET", accent, Dark, 64, RegisterAccount);

        MakeButton(panel.transform, "HRÁT BEZ HESLA POD PŘEZDÍVKOU", new Color(0.20f, 0.22f, 0.30f), Color.white, 58, PlayWithNickname);

        Label(panel.transform, "nebo se přihlas", 22, TextAnchor.MiddleCenter, Grey, 28);

        githubBtn = MakeButton(panel.transform, "PŘIHLÁSIT PŘES GITHUB", new Color(0.20f, 0.22f, 0.30f), Color.white, 58, LoginGitHub);
        itchBtn = MakeButton(panel.transform, "PŘIHLÁSIT PŘES ITCH.IO", new Color(0.98f, 0.36f, 0.36f), Color.white, 58, LoginItch);

        statusText = Label(panel.transform, "", 24, TextAnchor.MiddleCenter, Grey, 70);

        logoutBtn = MakeButton(panel.transform, "ODHLÁSIT", new Color(0.20f, 0.22f, 0.30f), Color.white, 52, Logout);
        MakeButton(panel.transform, "ZAVŘÍT", new Color(0.20f, 0.22f, 0.30f), Color.white, 52, ClosePanel);

        root.SetActive(false);

        BuildProfileUI(canvasGO.transform);
        BuildLeaderboardUI(canvasGO.transform);
BuildCorner(canvasGO.transform);
    }

    GameObject New(string n, Transform parent)
    {
        var go = new GameObject(n, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go;
    }

    void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = rt.offsetMax = Vector2.zero;
    }

    void Height(GameObject go, float h)
    {
        var le = go.AddComponent<LayoutElement>();
        le.preferredHeight = h; le.minHeight = h;
    }

    Text Label(Transform parent, string txt, int size, TextAnchor a, Color c, float h)
    {
        var go = New("Text", parent);
        var t = go.AddComponent<Text>();
        t.font = font; t.text = txt; t.fontSize = size; t.alignment = a; t.color = c;
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Wrap;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        Height(go, h);
        return t;
    }

    GameObject MakeButton(Transform parent, string txt, Color bg, Color fg, float h, UnityEngine.Events.UnityAction onClick)
    {
        var go = New("Button", parent);
        var img = go.AddComponent<Image>();
        img.color = bg;
        var b = go.AddComponent<Button>();
        b.targetGraphic = img;
        var cb = b.colors;
        cb.highlightedColor = new Color(1.15f, 1.15f, 1.15f, 1f);
        cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
        b.colors = cb;
        b.onClick.AddListener(onClick);
        Height(go, h);

        var t = New("Label", go.transform).AddComponent<Text>();
        t.font = font; t.text = txt; t.fontSize = 28; t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter; t.color = fg; t.raycastTarget = false;
        Stretch(t.rectTransform);
        return go;
    }

    InputField MakeInput(Transform parent, float h)
    {
        var go = New("Input", parent);
        var img = go.AddComponent<Image>();
        img.color = Field;
        Height(go, h);

        var text = New("Text", go.transform).AddComponent<Text>();
        text.font = font; text.fontSize = 32; text.color = Color.white;
        text.alignment = TextAnchor.MiddleLeft; text.supportRichText = false;
        Stretch(text.rectTransform);
        text.rectTransform.offsetMin = new Vector2(18, 4);
        text.rectTransform.offsetMax = new Vector2(-18, -4);

        var ph = New("Placeholder", go.transform).AddComponent<Text>();
        ph.font = font; ph.fontSize = 32; ph.fontStyle = FontStyle.Italic;
        ph.color = new Color(1, 1, 1, 0.3f); ph.text = "Např. Franta";
        ph.alignment = TextAnchor.MiddleLeft; ph.raycastTarget = false;
        Stretch(ph.rectTransform);
        ph.rectTransform.offsetMin = new Vector2(18, 4);
        ph.rectTransform.offsetMax = new Vector2(-18, -4);

        var inp = go.AddComponent<InputField>();
        inp.targetGraphic = img;
        inp.textComponent = text;
        inp.placeholder = ph;
        inp.characterLimit = 16;
        return inp;
    }

    // ================================================ PROFIL (UI)
    void BuildProfileUI(Transform canvas)
    {
        ringSprite = MakeRing(256, 0.84f, 0.99f);
        circleSprite = MakeCircle(256);

        profileRoot = New("ProfileDim", canvas);
        profileRoot.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
        Stretch(profileRoot.GetComponent<RectTransform>());

        var frame = New("Frame", profileRoot.transform);
        frame.AddComponent<Image>().color = accent;
        var frt = frame.GetComponent<RectTransform>();
        frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 0.5f);
        frt.sizeDelta = new Vector2(780, 960);

        var panel = New("Panel", frame.transform);
        panel.AddComponent<Image>().color = Dark;
        var prt = panel.GetComponent<RectTransform>();
        Stretch(prt);
        prt.offsetMin = new Vector2(6, 6);
        prt.offsetMax = new Vector2(-6, -6);

        var vl = panel.AddComponent<VerticalLayoutGroup>();
        vl.padding = new RectOffset(40, 40, 24, 24);
        vl.spacing = 12;
        vl.childAlignment = TextAnchor.UpperCenter;
        vl.childControlWidth = true;
        vl.childControlHeight = true;
        vl.childForceExpandWidth = true;
        vl.childForceExpandHeight = false;

        profileTitle = Label(panel.transform, "PROFIL", 48, TextAnchor.MiddleCenter, accent, 64);
        profileTitle.fontStyle = FontStyle.Bold;

        // ---- kolo s levelem a avatar
        var ring = New("Ring", panel.transform);
        var rle = ring.AddComponent<LayoutElement>();
        rle.preferredHeight = rle.minHeight = 290;

        var holder = New("Holder", ring.transform);
        var hrt = holder.GetComponent<RectTransform>();
        hrt.anchorMin = hrt.anchorMax = hrt.pivot = new Vector2(0.5f, 0.5f);
        hrt.sizeDelta = new Vector2(280, 280);

        var track = New("Track", holder.transform);
        Stretch(track.GetComponent<RectTransform>());
        var timg = track.AddComponent<Image>();
        timg.sprite = ringSprite; timg.color = new Color(1, 1, 1, 0.12f); timg.raycastTarget = false;

        var fill = New("Fill", holder.transform);
        Stretch(fill.GetComponent<RectTransform>());
        ringFill = fill.AddComponent<Image>();
        ringFill.sprite = ringSprite; ringFill.color = accent;
        ringFill.type = Image.Type.Filled;
        ringFill.fillMethod = Image.FillMethod.Radial360;
        ringFill.fillOrigin = (int)Image.Origin360.Top;
        ringFill.fillClockwise = true;
        ringFill.fillAmount = 0f;
        ringFill.raycastTarget = false;

        // avatar (kruh s maskou)
        var av = New("Avatar", holder.transform);
        var art = av.GetComponent<RectTransform>();
        art.anchorMin = art.anchorMax = art.pivot = new Vector2(0.5f, 0.5f);
        art.sizeDelta = new Vector2(200, 200);
        avatarCircle = av.AddComponent<Image>();
        avatarCircle.sprite = circleSprite;
        avatarCircle.raycastTarget = false;
        av.AddComponent<Mask>().showMaskGraphic = true;

        var rawGO = New("Photo", av.transform);
        Stretch(rawGO.GetComponent<RectTransform>());
        avatarRaw = rawGO.AddComponent<RawImage>();
        avatarRaw.raycastTarget = false;
        avatarRaw.enabled = false;

        avatarLetter = New("Letter", av.transform).AddComponent<Text>();
        avatarLetter.font = font; avatarLetter.fontSize = 110; avatarLetter.fontStyle = FontStyle.Bold;
        avatarLetter.alignment = TextAnchor.MiddleCenter; avatarLetter.color = Color.white;
        avatarLetter.raycastTarget = false;
        Stretch(avatarLetter.rectTransform);

        // štítek s levelem dole na kruhu
        var badge = New("Badge", holder.transform);
        var brt = badge.GetComponent<RectTransform>();
        brt.anchorMin = brt.anchorMax = brt.pivot = new Vector2(0.5f, 0f);
        brt.sizeDelta = new Vector2(170, 48);
        brt.anchoredPosition = new Vector2(0, -8);
        badge.AddComponent<Image>().color = accent;
        levelBadge = New("Text", badge.transform).AddComponent<Text>();
        levelBadge.font = font; levelBadge.fontSize = 28; levelBadge.fontStyle = FontStyle.Bold;
        levelBadge.alignment = TextAnchor.MiddleCenter; levelBadge.color = Dark;
        levelBadge.raycastTarget = false;
        Stretch(levelBadge.rectTransform);

        progressLabel = Label(panel.transform, "", 22, TextAnchor.MiddleCenter, Grey, 34);

        // ---- statistiky
        var box = New("Box", panel.transform);
        box.AddComponent<Image>().color = Panel;
        var le = box.AddComponent<LayoutElement>();
        le.preferredHeight = 270; le.minHeight = 270;
        profileBody = New("Body", box.transform).AddComponent<Text>();
        profileBody.font = font; profileBody.fontSize = 26; profileBody.color = Color.white;
        profileBody.alignment = TextAnchor.UpperLeft; profileBody.raycastTarget = false;
        profileBody.horizontalOverflow = HorizontalWrapMode.Wrap;
        profileBody.verticalOverflow = VerticalWrapMode.Truncate;
        profileBody.lineSpacing = 1.1f;
        Stretch(profileBody.rectTransform);
        profileBody.rectTransform.offsetMin = new Vector2(24, 14);
        profileBody.rectTransform.offsetMax = new Vector2(-24, -14);

        MakeButton(panel.transform, "ODHLÁSIT", new Color(0.75f, 0.25f, 0.22f), Color.white, 62, () => { Logout(); CloseProfile(); });
        MakeButton(panel.transform, "ZAVŘÍT", new Color(0.20f, 0.22f, 0.30f), Color.white, 58, CloseProfile);

        profileRoot.SetActive(false);
    }

    // ================================================ PROFIL (data)
    SaveData ReadSave()
{
    // save je šifrovaný (SaveFile) – NE číst jako čistý JSON
    string path = PlayerProfile.SavePath;
    var d = SaveFile.Read(path);
    if (d != null) return d;

    // záloha
    d = SaveFile.Read(path + ".bak");
    if (d != null)
        Debug.LogWarning("[Účet] Hlavní save nejde, použita záloha.");
    return d;
}

    public void OpenProfile()
{
    if (!PlayerProfile.IsSet) { OpenPanel(); return; }

    SaveData d = ReadSave();
    int n = Mathf.Max(1, upgradesPerLevel);

    int level = 1;
    int total = 0;
    if (d != null)
    {
        // level z savu (LevelManager ukládá currentLevel + totalUpgradesBought)
        level = Mathf.Max(1, d.currentLevel);
        total = Mathf.Max(0, d.totalUpgradesBought);
        // pojistka: když je currentLevel starý/0, spočítej z vylepšení
        if (d.currentLevel <= 0 && total > 0)
            level = total / n + 1;
    }

    profileTitle.text = PlayerProfile.Nickname.ToUpperInvariant();
    levelBadge.text = "LEVEL " + level;
    progressLabel.text = (total % n) + " / " + n + " vylepšení do dalšího levelu";
    profileBody.text = BuildProfileText(d, level, total);
    SetupAvatar();

    profileRoot.SetActive(true);
    if (ringAnim != null) StopCoroutine(ringAnim);
    ringAnim = StartCoroutine(AnimateRing((total % n) / (float)n));
}

    public void CloseProfile() { profileRoot.SetActive(false); }

    IEnumerator AnimateRing(float target)
    {
        ringFill.fillAmount = 0f;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.unscaledDeltaTime / 0.9f;
            float k = 1f - Mathf.Pow(1f - Mathf.Clamp01(t), 3f);   // plynulé zpomalení
            ringFill.fillAmount = target * k;
            yield return null;
        }
        ringFill.fillAmount = target;
    }

    string BuildProfileText(SaveData d, int level, int totalUpgrades)
{
    string head = "Účet:  " + ProviderName() + "\n\n";
    if (d == null)
        return head + "Zatím žádný uložený postup.\nZačni hrát a postup se uloží pod tímto účtem.";

    var sb = new StringBuilder(head);
    sb.AppendLine("Level:  " + level);
    sb.AppendLine("Vylepšení celkem:  " + totalUpgrades);
    sb.AppendLine("Peníze:  " + d.money.ToString("F2") + " $");
    sb.AppendLine("Autobus, level:  " + d.busPlayerLevel);
    sb.AppendLine("Sušenky (postup):  " + d.cookiesCollected);
    if (d.hasClock) sb.AppendLine("Den:  " + d.day);
    sb.AppendLine("Uloženo:  " + (string.IsNullOrEmpty(d.savedAt) ? "—" : d.savedAt));
    sb.AppendLine();

    int count = d.items != null ? d.items.Count : 0;
    int cap = Mathf.Max(1, d.capacity);
    sb.AppendLine("Batoh  (" + count + " / " + cap + ")");
    if (count == 0)
    {
        sb.Append("  prázdný");
    }
    else
    {
        var counts = new Dictionary<string, int>();
        foreach (var it in d.items)
        {
            if (string.IsNullOrEmpty(it)) continue;
            counts[it] = counts.ContainsKey(it) ? counts[it] + 1 : 1;
        }
        var parts = new List<string>();
        foreach (var kv in counts)
            parts.Add(kv.Key + " ×" + kv.Value);
        sb.Append("  " + string.Join(",  ", parts));
    }
    return sb.ToString();
}

    // ================================================ AVATAR
    void SetupAvatar()
    {
        string nick = PlayerProfile.Nickname;
        int h = 17;
        foreach (char c in nick) h = h * 31 + c;
        float hue = Mathf.Abs(h % 360) / 360f;
        avatarCircle.color = Color.HSVToRGB(hue, 0.55f, 0.75f);
        avatarLetter.text = nick.Length > 0 ? nick.Substring(0, 1).ToUpperInvariant() : "?";
        avatarLetter.enabled = true;
        avatarRaw.enabled = false;

        string url = PlayerProfile.AvatarUrl;
        if (string.IsNullOrEmpty(url)) return;

        if (avatarTex != null && avatarTexUrl == url) { ShowPhoto(avatarTex); return; }
        StartCoroutine(LoadAvatar(url));
    }

    void ShowPhoto(Texture2D tex)
    {
        avatarRaw.texture = tex;
        avatarRaw.enabled = true;
        avatarLetter.enabled = false;
        avatarCircle.color = Color.white;
    }

    IEnumerator LoadAvatar(string url)
    {
        using (var req = UnityWebRequestTexture.GetTexture(url))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;   // zůstane písmeno
            avatarTex = DownloadHandlerTexture.GetContent(req);
            avatarTexUrl = url;
            if (PlayerProfile.AvatarUrl == url)
{
    if (profileRoot.activeSelf) ShowPhoto(avatarTex);
    RefreshCorner();
}
        }
    }

    static Sprite MakeCircle(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        float px = 2f / size;
        var p = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = ((x + 0.5f) / size) * 2f - 1f, v = ((y + 0.5f) / size) * 2f - 1f;
                float a = Mathf.Clamp01((1f - Mathf.Sqrt(u * u + v * v)) / px + 0.5f);
                p[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(p); tex.Apply();
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    static Sprite MakeRing(int size, float inner, float outer)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
        float px = 2f / size;
        var p = new Color32[size * size];
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = ((x + 0.5f) / size) * 2f - 1f, v = ((y + 0.5f) / size) * 2f - 1f;
                float r = Mathf.Sqrt(u * u + v * v);
                float a = Mathf.Clamp01((outer - r) / px + 0.5f) * Mathf.Clamp01((r - inner) / px + 0.5f);
                p[y * size + x] = new Color32(255, 255, 255, (byte)(a * 255));
            }
        tex.SetPixels32(p); tex.Apply();
        return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect);
    }

    // ================================================ STAV
    void Refresh()
    {
        currentText.text = PlayerProfile.IsSet
            ? "Hraješ jako:  " + PlayerProfile.Nickname + "  (" + ProviderName() + ")"
            : "Nejsi přihlášen";
        currentText.color = PlayerProfile.IsSet ? accent : Grey;
        logoutBtn.SetActive(PlayerProfile.IsSet);
        if (mainMenu) mainMenu.RefreshContinueButton();
        RefreshCorner();
    }

    void Status(string s) { if (statusText) statusText.text = s; }

    public void OpenPanel()
    {
        root.SetActive(true);
        passInput.text = "";
        if (PlayerProfile.IsSet) nickInput.text = PlayerProfile.Nickname;
        Status("");
        Refresh();
    }

    public void ClosePanel() { root.SetActive(false); }

    // ================================================ PŘEZDÍVKA
    public void PlayWithNickname()
    {
        string n = nickInput.text.Trim();
        if (!PlayerProfile.ValidNickname(n))
        {
            Status("Přezdívka musí mít 3 až 16 znaků (písmena, čísla, _ a -).");
            return;
        }
        if (LocalAccounts.Exists(n))
        {
            Status("Tohle jméno má účet s heslem. Zadej heslo a klikni na PŘIHLÁSIT.");
            return;
        }
        StopLogin();
        PlayerProfile.Set(PlayerProfile.Sanitize(n), "local");
        Status("Přezdívka nastavena.");
        Refresh();
        ClosePanel();
    }

    // ================================================ ÚČET SE JMÉNEM A HESLEM
    public void RegisterAccount()
    {
        string n = nickInput.text.Trim();
        string error = LocalAccounts.Register(n, passInput.text);
        if (error != null) { Status(error); return; }

        // postup nahraný dřív jen pod přezdívkou se převezme do nového účtu
        string name = PlayerProfile.Sanitize(n);
        SaveManager.MigrateProfile(name, "local", name, LocalAccounts.Provider);
        SignIn(name);
    }

    public void LoginAccount()
    {
        string n = nickInput.text.Trim();
        string error = LocalAccounts.Check(n, passInput.text);
        if (error != null) { Status(error); return; }
        SignIn(PlayerProfile.Sanitize(n));
    }

    void SignIn(string name)
    {
        StopLogin();
        PlayerProfile.Set(name, LocalAccounts.Provider);
        passInput.text = "";
        Refresh();
        ClosePanel();
    }

    // zruší rozběhnuté přihlašování přes GitHub / itch, ať později nepřepíše zvolený účet
    void StopLogin()
    {
        if (running != null) StopCoroutine(running);
        running = null;
    }

    static string ProviderName()
    {
        if (PlayerProfile.Provider == LocalAccounts.Provider) return "účet s heslem";
        if (PlayerProfile.Provider == "local") return "jen přezdívka";
        return PlayerProfile.Provider;
    }

    public void Logout()
    {
        StopLogin();
        passInput.text = "";
        PlayerProfile.Logout();
        nickInput.text = "";
        Status("Odhlášeno.");
        Refresh();
    }

    // ================================================ GITHUB (Device Flow + token)
    public void LoginGitHub()
    {
        if (string.IsNullOrEmpty(githubClientId)) { Status("Chybí GitHub Client ID v inspektoru."); return; }
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(GitHubFlow());
    }

    IEnumerator GitHubFlow()
    {
        Status("Kontaktuji GitHub...");
        var f = new WWWForm();
        f.AddField("client_id", githubClientId);
        using (var req = UnityWebRequest.Post("https://github.com/login/device/code", f))
        {
            req.SetRequestHeader("Accept", "application/json");
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Status("GitHub nedostupný: " + req.error); yield break; }

            var dc = JsonUtility.FromJson<DeviceCode>(req.downloadHandler.text);
            if (dc == null || string.IsNullOrEmpty(dc.device_code)) { Status("GitHub odmítl požadavek (zkontroluj Client ID a Device Flow)."); yield break; }

            Status("Otevři " + dc.verification_uri + " a zadej kód:\n" + dc.user_code);
            Application.OpenURL(dc.verification_uri);

            float deadline = Time.realtimeSinceStartup + dc.expires_in;
            float wait = Mathf.Max(5, dc.interval);

            while (Time.realtimeSinceStartup < deadline)
            {
                yield return new WaitForSecondsRealtime(wait);

                var pf = new WWWForm();
                pf.AddField("client_id", githubClientId);
                pf.AddField("device_code", dc.device_code);
                pf.AddField("grant_type", "urn:ietf:params:oauth:grant-type:device_code");
                using (var poll = UnityWebRequest.Post("https://github.com/login/oauth/access_token", pf))
                {
                    poll.SetRequestHeader("Accept", "application/json");
                    yield return poll.SendWebRequest();
                    if (poll.result != UnityWebRequest.Result.Success) continue;

                    var tr = JsonUtility.FromJson<TokenReply>(poll.downloadHandler.text);
                    if (tr == null) continue;
                    if (tr.error == "slow_down") { wait += 5; continue; }
                    if (tr.error == "authorization_pending") continue;
                    if (!string.IsNullOrEmpty(tr.error)) { Status("Přihlášení selhalo: " + tr.error); yield break; }

                    if (!string.IsNullOrEmpty(tr.access_token))
                    {
                        yield return GitHubUser(tr.access_token);
                        yield break;
                    }
                }
            }
            Status("Kód vypršel, zkus to znovu.");
        }
    }

    IEnumerator GitHubUser(string token)
    {
        using (var u = UnityWebRequest.Get("https://api.github.com/user"))
        {
            u.SetRequestHeader("Authorization", "Bearer " + token);
            u.SetRequestHeader("User-Agent", "Susenkov-Game");   // bez diakritiky!
            u.SetRequestHeader("Accept", "application/vnd.github+json");
            yield return u.SendWebRequest();
            if (u.result != UnityWebRequest.Result.Success) { Status("Nepodařilo se načíst profil: " + u.error); yield break; }

            var user = JsonUtility.FromJson<GhUser>(u.downloadHandler.text);
            if (user == null || string.IsNullOrEmpty(user.login)) { Status("Neplatná odpověď GitHubu."); yield break; }

            PlayerProfile.Set(user.login, "github", user.id.ToString(), token, user.avatar_url);
            DevAccess.OnGitHubVerified(user.login);   // developer menu (jen potvrzeny GitHub ucet)
            nickInput.text = user.login;
            Status("Přihlášen přes GitHub jako " + user.login);
            Refresh();
        }
    }

    // při startu ověří uložený token; když ho GitHub odmítne, odhlásí
    IEnumerator ValidateToken()
    {
        using (var u = UnityWebRequest.Get("https://api.github.com/user"))
        {
            u.SetRequestHeader("Authorization", "Bearer " + PlayerProfile.Token);
            u.SetRequestHeader("User-Agent", "Susenkov-Game");
            u.SetRequestHeader("Accept", "application/vnd.github+json");
            yield return u.SendWebRequest();

            if (u.responseCode == 401)
            {
                PlayerProfile.Logout();
                nickInput.text = "";
                Status("Přihlášení vypršelo, přihlas se znovu.");
                Refresh();
            }
            else if (u.result == UnityWebRequest.Result.Success)
            {
                var user = JsonUtility.FromJson<GhUser>(u.downloadHandler.text);
                if (user != null && !string.IsNullOrEmpty(user.login))
                {
                    // přejmenovaný GitHub účet: převést save na nové jméno, jinak by progres "zmizel"
                    if (PlayerProfile.Sanitize(user.login) != PlayerProfile.Sanitize(PlayerProfile.Nickname))
                        SaveManager.MigrateProfile(PlayerProfile.Nickname, "github", user.login, "github");
                    PlayerProfile.Set(user.login, "github", user.id.ToString(), PlayerProfile.Token, user.avatar_url);
                    DevAccess.OnGitHubVerified(user.login);   // developer menu (jen potvrzeny GitHub ucet)
                }
                Refresh();
            }
            // bez internetu zůstane přihlášený
        }
    }

    // ================================================ ITCH.IO
    public void LoginItch()
    {
        if (running != null) StopCoroutine(running);
        running = StartCoroutine(ItchFlow());
    }

    IEnumerator ItchFlow()
    {
        string key = Environment.GetEnvironmentVariable("ITCHIO_API_KEY");
        if (string.IsNullOrEmpty(key)) { Status("Spusť hru přes aplikaci itch.io, jinak přihlášení není k dispozici."); yield break; }

        Status("Ověřuji itch.io...");
        using (var req = UnityWebRequest.Get("https://itch.io/api/1/" + key + "/me"))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) { Status("itch.io nedostupné: " + req.error); yield break; }

            var r = JsonUtility.FromJson<ItchReply>(req.downloadHandler.text);
            if (r == null || r.user == null || string.IsNullOrEmpty(r.user.username)) { Status("itch.io nevrátilo uživatele."); yield break; }

            PlayerProfile.Set(r.user.username, "itch", r.user.id.ToString());
            nickInput.text = r.user.username;
            Status("Přihlášen přes itch.io jako " + r.user.username);
            Refresh();
        }
    }

    void Update()
{
    if (corner == null) return;
    bool show = mainMenu == null || mainMenu.mainMenuCanvas == null || mainMenu.mainMenuCanvas.activeInHierarchy;
    if (corner.activeSelf != show) corner.SetActive(show);
}

static Color NickColor(string nick)
{
    int h = 17;
    foreach (char c in nick) h = h * 31 + c;
    return Color.HSVToRGB(Mathf.Abs(h % 360) / 360f, 0.55f, 0.75f);
}

RectTransform CornerChild(GameObject go, float w, float h)
{
    var rt = go.GetComponent<RectTransform>();
    rt.anchorMin = rt.anchorMax = rt.pivot = new Vector2(1, 0);
    rt.sizeDelta = new Vector2(w, h);
    return rt;
}

Button AddBtn(GameObject go, Graphic target, UnityEngine.Events.UnityAction a)
{
    var b = go.AddComponent<Button>();
    b.targetGraphic = target;
    var cb = b.colors;
    cb.highlightedColor = new Color(1.2f, 1.2f, 1.2f, 1f);
    cb.pressedColor = new Color(0.8f, 0.8f, 0.8f, 1f);
    b.colors = cb;
    b.onClick.AddListener(a);
    return b;
}

void BuildCorner(Transform canvas)
{
    corner = New("Corner", canvas);
    var crt = corner.GetComponent<RectTransform>();
    crt.anchorMin = crt.anchorMax = crt.pivot = new Vector2(1, 0);
    crt.anchoredPosition = new Vector2(-24, 24);
    crt.sizeDelta = new Vector2(10, 10);
    corner.transform.SetAsFirstSibling();   // pod ostatními panely

    Color woodDark = new Color(0.20f, 0.11f, 0.05f);
    Color wood = new Color(0.52f, 0.31f, 0.15f);

    // ---- žebříček (kulaté tlačítko s pohárem)
    lbBtn = New("LeaderboardBtn", corner.transform);
    lbBtnRt = CornerChild(lbBtn, 84, 84);
    var lbImg = lbBtn.AddComponent<Image>();
    lbImg.sprite = circleSprite; lbImg.color = woodDark;
    AddBtn(lbBtn, lbImg, OpenLeaderboard);
    var lbIn = New("Inner", lbBtn.transform);
    Stretch(lbIn.GetComponent<RectTransform>());
    lbIn.GetComponent<RectTransform>().offsetMin = new Vector2(5, 5);
    lbIn.GetComponent<RectTransform>().offsetMax = new Vector2(-5, -5);
    var lbIn2 = lbIn.AddComponent<Image>();
    lbIn2.sprite = circleSprite; lbIn2.color = wood; lbIn2.raycastTarget = false;
    var ic = New("Icon", lbIn.transform);
    var icrt = ic.GetComponent<RectTransform>();
    icrt.anchorMin = icrt.anchorMax = icrt.pivot = new Vector2(0.5f, 0.5f);
    icrt.sizeDelta = new Vector2(46, 46);
    var icImg = ic.AddComponent<Image>();
    icImg.sprite = MakeTrophy(128); icImg.preserveAspect = true; icImg.raycastTarget = false;

    // ---- tlačítko přihlásit (nepřihlášený)
    loginBtn = New("LoginBtn", corner.transform);
    var lrt = CornerChild(loginBtn, 230, 60);
    var limg = loginBtn.AddComponent<Image>();
    limg.color = woodDark;
    AddBtn(loginBtn, limg, OpenPanel);
    var lin = New("Inner", loginBtn.transform);
    Stretch(lin.GetComponent<RectTransform>());
    lin.GetComponent<RectTransform>().offsetMin = new Vector2(4, 4);
    lin.GetComponent<RectTransform>().offsetMax = new Vector2(-4, -4);
    var lin2 = lin.AddComponent<Image>();
    lin2.color = wood; lin2.raycastTarget = false;
    var lt = New("Label", lin.transform).AddComponent<Text>();
    lt.font = font; lt.text = "PŘIHLÁSIT SE"; lt.fontSize = 24; lt.fontStyle = FontStyle.Bold;
    lt.alignment = TextAnchor.MiddleCenter; lt.color = new Color(1f, 0.93f, 0.75f); lt.raycastTarget = false;
    Stretch(lt.rectTransform);

    // ---- avatar (přihlášený)
    avatarBtn = New("AvatarBtn", corner.transform);
    CornerChild(avatarBtn, 84, 84);
    var aimg = avatarBtn.AddComponent<Image>();
    aimg.sprite = circleSprite; aimg.color = accent;
    AddBtn(avatarBtn, aimg, () => OpenProfile());

    var ain = New("Circle", avatarBtn.transform);
    var airt = ain.GetComponent<RectTransform>();
    Stretch(airt); airt.offsetMin = new Vector2(5, 5); airt.offsetMax = new Vector2(-5, -5);
    cornerCircle = ain.AddComponent<Image>();
    cornerCircle.sprite = circleSprite; cornerCircle.raycastTarget = false;
    ain.AddComponent<Mask>().showMaskGraphic = true;

    var raw = New("Photo", ain.transform);
    Stretch(raw.GetComponent<RectTransform>());
    cornerRaw = raw.AddComponent<RawImage>();
    cornerRaw.raycastTarget = false; cornerRaw.enabled = false;

    cornerLetter = New("Letter", ain.transform).AddComponent<Text>();
    cornerLetter.font = font; cornerLetter.fontSize = 44; cornerLetter.fontStyle = FontStyle.Bold;
    cornerLetter.alignment = TextAnchor.MiddleCenter; cornerLetter.color = Color.white;
    cornerLetter.raycastTarget = false;
    Stretch(cornerLetter.rectTransform);
}

void RefreshCorner()
{
    if (corner == null) return;
    bool logged = PlayerProfile.IsSet;
    avatarBtn.SetActive(logged);
    loginBtn.SetActive(!logged);
    lbBtnRt.anchoredPosition = new Vector2(logged ? -98 : -244, logged ? 0 : 12);
    if (!logged) return;

    string nick = PlayerProfile.Nickname;
    cornerCircle.color = NickColor(nick);
    cornerLetter.text = nick.Substring(0, 1).ToUpperInvariant();
    cornerLetter.enabled = true;
    cornerRaw.enabled = false;

    string url = PlayerProfile.AvatarUrl;
    if (string.IsNullOrEmpty(url)) return;

    if (avatarTex != null && avatarTexUrl == url)
    {
        cornerRaw.texture = avatarTex;
        cornerRaw.enabled = true;
        cornerLetter.enabled = false;
        cornerCircle.color = Color.white;
    }
    else if (loadingUrl != url)
    {
        loadingUrl = url;
        StartCoroutine(LoadAvatar(url));
    }
}

// ================================================ ŽEBŘÍČEK
void BuildLeaderboardUI(Transform canvas)
{
    lbRoot = New("LeaderboardDim", canvas);
    lbRoot.AddComponent<Image>().color = new Color(0, 0, 0, 0.75f);
    Stretch(lbRoot.GetComponent<RectTransform>());

    var frame = New("Frame", lbRoot.transform);
    frame.AddComponent<Image>().color = accent;
    var frt = frame.GetComponent<RectTransform>();
    frt.anchorMin = frt.anchorMax = frt.pivot = new Vector2(0.5f, 0.5f);
    frt.sizeDelta = new Vector2(780, 820);

    var panel = New("Panel", frame.transform);
    panel.AddComponent<Image>().color = Dark;
    var prt = panel.GetComponent<RectTransform>();
    Stretch(prt); prt.offsetMin = new Vector2(6, 6); prt.offsetMax = new Vector2(-6, -6);

    var vl = panel.AddComponent<VerticalLayoutGroup>();
    vl.padding = new RectOffset(40, 40, 28, 28);
    vl.spacing = 14;
    vl.childAlignment = TextAnchor.UpperCenter;
    vl.childControlWidth = true; vl.childControlHeight = true;
    vl.childForceExpandWidth = true; vl.childForceExpandHeight = false;

    var title = Label(panel.transform, "ŽEBŘÍČEK", 50, TextAnchor.MiddleCenter, accent, 72);
    title.fontStyle = FontStyle.Bold;

    var tabs = New("Tabs", panel.transform);
    Height(tabs, 64);
    var hl = tabs.AddComponent<HorizontalLayoutGroup>();
    hl.spacing = 12;
    hl.childControlWidth = true; hl.childControlHeight = true;
    hl.childForceExpandWidth = true; hl.childForceExpandHeight = true;

    var b1 = MakeButton(tabs.transform, "VÝHRY", accent, Dark, 64, () => SetLbTab(0));
    var b2 = MakeButton(tabs.transform, "SPEEDRUN", accent, Dark, 64, () => SetLbTab(1));
    lbTabWinsBg = b1.GetComponent<Image>(); lbTabWinsTxt = b1.GetComponentInChildren<Text>();
    lbTabSpeedBg = b2.GetComponent<Image>(); lbTabSpeedTxt = b2.GetComponentInChildren<Text>();

    var box = New("Box", panel.transform);
    box.AddComponent<Image>().color = Panel;
    var le = box.AddComponent<LayoutElement>();
    le.preferredHeight = 460; le.minHeight = 460;
    lbBody = New("Body", box.transform).AddComponent<Text>();
    lbBody.font = font; lbBody.fontSize = 28; lbBody.color = Grey;
    lbBody.alignment = TextAnchor.UpperCenter; lbBody.raycastTarget = false;
    lbBody.lineSpacing = 1.2f;
    Stretch(lbBody.rectTransform);
    lbBody.rectTransform.offsetMin = new Vector2(24, 24);
    lbBody.rectTransform.offsetMax = new Vector2(-24, -24);

    MakeButton(panel.transform, "ZAVŘÍT", new Color(0.20f, 0.22f, 0.30f), Color.white, 60, CloseLeaderboard);

    lbRoot.SetActive(false);
}

public void OpenLeaderboard() { SetLbTab(lbTab); lbRoot.SetActive(true); }
public void CloseLeaderboard() { lbRoot.SetActive(false); }

void SetLbTab(int t)
{
    lbTab = t;
    Color off = new Color(0.20f, 0.22f, 0.30f);
    lbTabWinsBg.color = t == 0 ? accent : off;
    lbTabWinsTxt.color = t == 0 ? Dark : Color.white;
    lbTabSpeedBg.color = t == 1 ? accent : off;
    lbTabSpeedTxt.color = t == 1 ? Dark : Color.white;

    string head = t == 0
        ? "Tady bude, kdo vyhrál nejvíckrát."
        : "Tady budou nejrychlejší průchody hrou.";
    lbBody.text = head + "\n\nZatím není hotovo, brzy!\n\n"
        + "1.   ---\n2.   ---\n3.   ---\n4.   ---\n5.   ---";
}

static Sprite MakeTrophy(int size)
{
    var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };
    var gold = new Color32(250, 196, 60, 255);
    var dark = new Color32(200, 140, 30, 255);
    var p = new Color32[size * size];
    for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float u = ((x + 0.5f) / size) * 2f - 1f, v = ((y + 0.5f) / size) * 2f - 1f;
            float au = Mathf.Abs(u);
            Color32 c = new Color32(0, 0, 0, 0);
            bool bowl = (v >= 0.15f && v <= 0.7f && au <= 0.5f) || (v < 0.15f && u * u + (v - 0.15f) * (v - 0.15f) <= 0.25f);
            float hd = Mathf.Sqrt((au - 0.62f) * (au - 0.62f) + (v - 0.4f) * (v - 0.4f));
            bool handle = au > 0.45f && hd < 0.2f && hd > 0.1f;
            bool stem = au <= 0.1f && v >= -0.6f && v < -0.2f;
            bool baseP = au <= 0.42f && v >= -0.8f && v < -0.6f;
            if (bowl) c = gold;
            else if (handle || stem) c = dark;
            else if (baseP) c = dark;
            p[y * size + x] = c;
        }
    tex.SetPixels32(p); tex.Apply();
    return Sprite.Create(tex, new UnityEngine.Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
}
}
