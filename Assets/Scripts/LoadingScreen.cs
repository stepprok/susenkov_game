using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Načítací obrazovka s točící se sušenkou. Použití odkudkoli:
///   LoadingScreen.Load("nastaveni");   // podle názvu scény
///   LoadingScreen.Load(1);             // podle indexu
/// Vytvoří se sama a přežije přechod mezi scénami.
/// Obrázky na pozadí: dej je do Assets/Resources/LoadingBackgrounds/
/// (když tam žádné nejsou, použijí se barevné přechody).
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    private static LoadingScreen inst;

    private CanvasGroup group;
    private RectTransform cookie;
    private Image barFill;
    private TextMeshProUGUI label;
    private float progress;
    private bool active;

    // --- délka a efekty (klidně si dolaď) ---
    private const float MinLoadTime = 8f;     // nejkratší doba načítání v sekundách
    private const float SlideTime = 3.5f;     // jak dlouho je vidět jeden obrázek
    private const float WipeTime = 0.7f;      // jak dlouho trvá přejezd /
    private const float TipTime = 3.5f;       // jak často se mění tip

    private static readonly string[] Tips =
    {
        "Kup si vysavač a sbírej sušenky rychleji.",
        "Sušenky prodávej u stánku. Odemkni si více zón pro více peněz.",
        "Sleduj burzu, násobič ceny se mění.",
        "Některé zóny se odemknou až od určitého levelu.",
        "Do některých domů můžeš vejít klávesou E.",
        "V parkouru tě Backspace vrátí na začátek.",
        "Na mizející dlaždici dlouho nestůj!",
        "Za úkoly dostaneš peníze – vyplatí se je plnit.",
        "F5 kdykoli uloží postup.",
        "Svítilna má nabíjení i náhradní baterie.",
        "Větší batoh = víc sušenek najednou k prodeji.",
        "Autobus jezdí podle tvého levelu – sleduj zastávky.",
        "Do továrny potřebuješ dost levelu i sebraných sušenek.",
        "V misi v domě sbírej sušenky stejně jako venku.",
        "Zónu 2 a 3 propojují lodě – vrať se lodí, ať nezůstaneš odříznutý.",
        "Upgrady kupuj postupně, každý level něco odemkne.",
        "Parkour má víc variant – každý dům může být jiný.",
        "Když spadneš do lávy v parkouru, začneš od checkpointu.",
        "Po dešti sušenek prohledej terén, ať nic nezůstane ležet.",
        "Cena sušenek na stánku není vždy stejná – prodej chytře.",
        "Bez volného místa v batohu další sušenku nevezmeš.",
        "V noci se bez svítilny hůř orientuješ.",
        "Nová hra archivuje starý save, nepřijdeš o něj nadobro.",
        "Přihlášení účtem drží postup odděleně podle profilu.",
    };

    private SlashImage back, front, stripe;
    private TextMeshProUGUI tipLabel;
    private CanvasGroup tipGroup;
    private Texture[] pictures;
    private int picture, tip;
    private float slideClock, tipClock;

    public static void Load(string sceneName) { if (!Ensure().active) inst.StartCoroutine(inst.Run(sceneName, -1)); }
    public static void Load(int sceneIndex) { if (!Ensure().active) inst.StartCoroutine(inst.Run(null, sceneIndex)); }

    private static LoadingScreen Ensure()
    {
        if (inst == null)
        {
            var go = new GameObject("LoadingScreen");
            inst = go.AddComponent<LoadingScreen>();
        }
        return inst;
    }

    private void Awake()
    {
        if (inst != null && inst != this) { Destroy(gameObject); return; }
        inst = this;
        DontDestroyOnLoad(gameObject);
        Build();
        group.alpha = 0f;
        group.gameObject.SetActive(false);
    }

    private void Update()
    {
        if (!active) return;
        float dt = Time.unscaledDeltaTime;
        cookie.Rotate(0f, 0f, -220f * dt);
        barFill.fillAmount = Mathf.MoveTowards(barFill.fillAmount, progress, dt * 1.5f);

        int dots = (int)(Time.unscaledTime * 2.5f) % 4;
        AnimateBackground(dt);
        AnimateTip(dt);
        label.text = "Načítání" + new string('.', dots) + $"   {Mathf.RoundToInt(barFill.fillAmount * 100f)} %";
    }

    private IEnumerator Run(string sceneName, int index)
    {
        Time.timeScale = 1f;
        active = true;
        progress = 0f;
        barFill.fillAmount = 0f;
        ResetShow();
        group.gameObject.SetActive(true);

        // fade in
        for (float t = 0f; t < 1f; t += Time.unscaledDeltaTime * 5f)
        {
            group.alpha = t;
            yield return null;
        }
        group.alpha = 1f;
        yield return null;

        AsyncOperation op = sceneName != null
            ? SceneManager.LoadSceneAsync(sceneName)
            : SceneManager.LoadSceneAsync(index);
        op.allowSceneActivation = false;

        // Unity dojede jen do 0.9, zbytek je aktivace scény.
        // Bar navíc nejede rychleji než MinLoadTime, ať si to hráč vychutná.
        float elapsed = 0f;
        while (op.progress < 0.9f || elapsed < MinLoadTime)
        {
            elapsed += Time.unscaledDeltaTime;
            progress = Mathf.Min(op.progress / 0.9f, elapsed / MinLoadTime);
            yield return null;
        }

        progress = 1f;
        while (barFill.fillAmount < 0.99f) yield return null; // ať bar dojede
        yield return new WaitForSecondsRealtime(0.25f);

        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        // chvíli počkej, aby se ve hře stihly spustit Awake/Start a načtení savu
        yield return new WaitForSecondsRealtime(0.6f);

        // fade out
        for (float t = 1f; t > 0f; t -= Time.unscaledDeltaTime * 3f)
        {
            group.alpha = t;
            yield return null;
        }

        group.alpha = 0f;
        group.gameObject.SetActive(false);
        active = false;
    }

    // ------------------------------------------------------------ pozadí a tipy

    private void ResetShow()
    {
        picture = Random.Range(0, pictures.Length);
        tip = Random.Range(0, Tips.Length);
        slideClock = tipClock = 0f;
        back.Show(pictures[picture], 1f);
        front.Show(pictures[(picture + 1) % pictures.Length], 0f);
        stripe.reveal = 0f;
        stripe.SetVerticesDirty();
        tipLabel.text = "TIP: " + Tips[tip];
        tipGroup.alpha = 1f;
    }

    private void AnimateBackground(float dt)
    {
        slideClock += dt;
        float wipe = Mathf.Clamp01((slideClock - SlideTime) / WipeTime);
        float smooth = Mathf.SmoothStep(0f, 1f, wipe);

        // pomalý posun do strany; nový obrázek se hýbe už během přejezdu
        back.pan = slideClock / (SlideTime + WipeTime);
        front.pan = (slideClock - SlideTime) / (SlideTime + WipeTime);
        front.reveal = smooth;
        stripe.reveal = smooth;

        if (wipe >= 1f)
        {
            picture = (picture + 1) % pictures.Length;
            back.Show(pictures[picture], 1f);
            back.pan = front.pan;
            front.Show(pictures[(picture + 1) % pictures.Length], 0f);
            stripe.reveal = 0f;
            slideClock = WipeTime; // naváže na posun, který už běžel
        }

        back.SetVerticesDirty();
        front.SetVerticesDirty();
        stripe.SetVerticesDirty();
    }

    private void AnimateTip(float dt)
    {
        tipClock += dt;
        if (tipClock >= TipTime)
        {
            tipClock = 0f;
            tip = (tip + 1) % Tips.Length;
            tipLabel.text = "TIP: " + Tips[tip];
        }
        // plynulé prolnutí na začátku a konci každého tipu
        tipGroup.alpha = Mathf.Clamp01(Mathf.Min(tipClock, TipTime - tipClock) / 0.3f);
    }

    private static Texture[] LoadPictures()
    {
        // Musí být: Assets/Resources/LoadingBackgrounds/  (přesně tato cesta)
        var list = new System.Collections.Generic.List<Texture>();

        // 1) Texture2D (Default / Default HDR)
        foreach (var t in Resources.LoadAll<Texture2D>("LoadingBackgrounds"))
            if (t != null && !list.Contains(t)) list.Add(t);

        // 2) Sprite (Texture Type = Sprite) – často se jako Texture2D nenačte
        foreach (var s in Resources.LoadAll<Sprite>("LoadingBackgrounds"))
            if (s != null && s.texture != null && !list.Contains(s.texture)) list.Add(s.texture);

        Debug.Log("[LoadingScreen] Nalezeno pozadí: " + list.Count + " (hledám Resources/LoadingBackgrounds)");

        // aspoň 2 snímky kvůli wipe efektu – když je jen 1, zdvoj
        if (list.Count == 1) list.Add(list[0]);

        if (list.Count == 0)
        {
            list.Add(MakeGradient(new Color32(0x3B, 0x1F, 0x5E, 255), new Color32(0x14, 0x15, 0x1F, 255)));
            list.Add(MakeGradient(new Color32(0x0F, 0x4C, 0x5C, 255), new Color32(0x14, 0x15, 0x1F, 255)));
            list.Add(MakeGradient(new Color32(0x7A, 0x3B, 0x12, 255), new Color32(0x1F, 0x14, 0x14, 255)));
        }
        return list.ToArray();
    }

    private static Texture2D MakeGradient(Color a, Color b)
    {
        var tex = new Texture2D(64, 36, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
        for (int y = 0; y < 36; y++)
            for (int x = 0; x < 64; x++)
                tex.SetPixel(x, y, Color.Lerp(b, a, (x / 63f + y / 35f) * 0.5f));
        tex.Apply();
        return tex;
    }

    // ------------------------------------------------------------ UI

    private void Build()
    {
        var canvasGo = new GameObject("Canvas");
        canvasGo.transform.SetParent(transform, false);
        var canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        group = canvasGo.AddComponent<CanvasGroup>();

        var bg = NewUI("Background", canvasGo.transform);
        Stretch(bg);
        bg.gameObject.AddComponent<Image>().color = new Color32(0x14, 0x15, 0x1F, 255);

        // obrázky na pozadí
        pictures = LoadPictures();
        back = NewSlash("PictureBack", bg);
        front = NewSlash("PictureFront", bg);
        stripe = NewSlash("Stripe", bg);
        stripe.stripeWidth = 28f;
        stripe.color = new Color32(0xF2, 0xB8, 0x4B, 255);

        // ztmavení, aby byla sušenka a text čitelné
        var shade = NewUI("Shade", bg);
        Stretch(shade);
        shade.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.4f);

        // tipy dole
        var tipBg = NewUI("TipPanel", bg);
        tipBg.anchorMin = new Vector2(0f, 0f);
        tipBg.anchorMax = new Vector2(1f, 0f);
        tipBg.pivot = new Vector2(0.5f, 0f);
        tipBg.sizeDelta = new Vector2(0f, 120f);
        tipBg.anchoredPosition = Vector2.zero;
        tipBg.gameObject.AddComponent<Image>().color = new Color(0f, 0f, 0f, 0.6f);

        var tipRt = NewUI("Tip", tipBg);
        Stretch(tipRt);
        tipGroup = tipRt.gameObject.AddComponent<CanvasGroup>();
        tipLabel = tipRt.gameObject.AddComponent<TextMeshProUGUI>();
        tipLabel.fontSize = 32;
        tipLabel.alignment = TextAlignmentOptions.Center;
        tipLabel.color = Color.white;
        tipLabel.raycastTarget = false;

        // sušenka
        var cookieGo = NewUI("Cookie", bg);
        cookie = cookieGo;
        cookie.anchorMin = cookie.anchorMax = new Vector2(0.5f, 0.5f);
        cookie.sizeDelta = new Vector2(200, 200);
        cookie.anchoredPosition = new Vector2(0, 60);
        var ci = cookieGo.gameObject.AddComponent<Image>();
        ci.sprite = MakeCookieSprite(256);
        ci.preserveAspect = true;

        // text
        var labelRt = NewUI("Label", bg);
        labelRt.anchorMin = labelRt.anchorMax = new Vector2(0.5f, 0.5f);
        labelRt.sizeDelta = new Vector2(700, 60);
        labelRt.anchoredPosition = new Vector2(0, -110);
        label = labelRt.gameObject.AddComponent<TextMeshProUGUI>();
        label.fontSize = 36;
        label.fontStyle = FontStyles.Bold;
        label.alignment = TextAlignmentOptions.Center;
        label.color = new Color32(0xF2, 0xB8, 0x4B, 255);
        label.raycastTarget = false;

        // progress bar
        var barBg = NewUI("Bar", bg);
        barBg.anchorMin = barBg.anchorMax = new Vector2(0.5f, 0.5f);
        barBg.sizeDelta = new Vector2(520, 14);
        barBg.anchoredPosition = new Vector2(0, -170);
        barBg.gameObject.AddComponent<Image>().color = new Color32(0x2E, 0x32, 0x50, 255);

        var fill = NewUI("Fill", barBg);
        Stretch(fill);
        barFill = fill.gameObject.AddComponent<Image>();
        barFill.color = new Color32(0xF2, 0xB8, 0x4B, 255);
        barFill.sprite = Sprite.Create(Texture2D.whiteTexture, new Rect(0, 0, 4, 4), new Vector2(0.5f, 0.5f));
        barFill.type = Image.Type.Filled;
        barFill.fillMethod = Image.FillMethod.Horizontal;
        barFill.fillAmount = 0f;
    }

    private static RectTransform NewUI(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static SlashImage NewSlash(string name, Transform parent)
    {
        var rt = NewUI(name, parent);
        Stretch(rt);
        var img = rt.gameObject.AddComponent<SlashImage>();
        img.raycastTarget = false;
        img.color = Color.white;
        return img;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    /// <summary>Sušenka s čokoládovými kousky kreslená kódem.</summary>
    private static Sprite MakeCookieSprite(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false)
        { filterMode = FilterMode.Bilinear, wrapMode = TextureWrapMode.Clamp };

        Vector2[] chips =
        {
            new Vector2(-0.35f, 0.30f), new Vector2(0.30f, 0.40f), new Vector2(0.05f, 0.05f),
            new Vector2(-0.40f, -0.25f), new Vector2(0.40f, -0.10f), new Vector2(-0.05f, -0.50f),
            new Vector2(0.28f, -0.48f)
        };
        float[] chipR = { 0.12f, 0.10f, 0.13f, 0.10f, 0.11f, 0.12f, 0.09f };

        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float u = ((x + 0.5f) / size) * 2f - 1f;
                float v = ((y + 0.5f) / size) * 2f - 1f;
                float d = Mathf.Sqrt(u * u + v * v);

                Color c = new Color(0, 0, 0, 0);
                if (d <= 0.95f)
                {
                    c = d > 0.85f ? new Color(0.72f, 0.45f, 0.18f) : new Color(0.87f, 0.62f, 0.30f);
                    for (int i = 0; i < chips.Length; i++)
                        if (Vector2.Distance(new Vector2(u, v), chips[i]) < chipR[i])
                            c = new Color(0.25f, 0.13f, 0.07f);
                    float edge = Mathf.Clamp01((0.95f - d) * size * 0.5f);
                    c.a = edge;
                }
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }
}
/// <summary>
/// Obrázek přes celou plochu, odkrývaný šikmým řezem "/". Se stripeWidth &gt; 0
/// kreslí jen proužek podél toho řezu.
/// </summary>
 [RequireComponent(typeof(CanvasRenderer))]
public class SlashImage : MaskableGraphic
{
    public float reveal = 1f;   // 0 = nic, 1 = celý obrázek
    public float pan;           // 0..1 posun do strany
    public float stripeWidth;

    private Texture picture;

    public override Texture mainTexture => picture != null ? picture : Texture2D.whiteTexture;

    public void Show(Texture tex, float amount)
    {
        picture = tex;
        reveal = amount;
        pan = 0f;
        // důležité: přiřadit texturu na CanvasRenderer (bez toho UI často nic nevykreslí)
        if (canvasRenderer != null && picture != null)
            canvasRenderer.SetTexture(picture);
        SetMaterialDirty();
        SetVerticesDirty();
    }

    protected override void UpdateMaterial()
    {
        base.UpdateMaterial();
        Texture tex = mainTexture;
        if (tex != null)
            canvasRenderer.SetTexture(tex);
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        if (reveal <= 0f || (stripeWidth > 0f && reveal >= 1f)) return;

        Rect r = rectTransform.rect;
        // než se stihne layout, rect umí být 0 – přeskoč frame
        if (r.width < 1f || r.height < 1f) return;

        float slant = r.height * 0.35f;
        float edge = r.xMin - slant + reveal * (r.width + slant);

        var poly = new List<Vector2>
        {
            new Vector2(r.xMin, r.yMin), new Vector2(r.xMax, r.yMin),
            new Vector2(r.xMax, r.yMax), new Vector2(r.xMin, r.yMax)
        };
        poly = Clip(poly, r, slant, edge, 1f);
        if (stripeWidth > 0f) poly = Clip(poly, r, slant, edge - stripeWidth, -1f);
        if (poly.Count < 3) return;

        Texture tex = mainTexture;
        float texAspect = tex != null && tex.height > 0
            ? (float)tex.width / tex.height
            : 16f / 9f;
        float w = Mathf.Max(r.width, r.height * texAspect) * 1.12f;
        float h = w / texAspect;
        float shift = (Mathf.Clamp01(pan) - 0.5f) * (w - r.width);

        Color32 c32 = color;
        foreach (Vector2 p in poly)
        {
            var uv = new Vector2(
                0.5f + (p.x - r.center.x + shift) / w,
                0.5f + (p.y - r.center.y) / h);
            vh.AddVert(p, c32, uv);
        }
        for (int i = 1; i < poly.Count - 1; i++)
            vh.AddTriangle(0, i, i + 1);
    }

    private static List<Vector2> Clip(List<Vector2> input, Rect r, float slant, float edge, float keep)
    {
        var output = new List<Vector2>();
        for (int i = 0; i < input.Count; i++)
        {
            Vector2 a = input[i], b = input[(i + 1) % input.Count];
            float da = (edge + slant * (a.y - r.yMin) / r.height - a.x) * keep;
            float db = (edge + slant * (b.y - r.yMin) / r.height - b.x) * keep;
            if (da >= 0f) output.Add(a);
            if ((da >= 0f) != (db >= 0f))
            {
                float t = da / (da - db);
                output.Add(Vector2.Lerp(a, b, t));
            }
        }
        return output;
    }
}
