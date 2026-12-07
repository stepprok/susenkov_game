using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Naèítací obrazovka s toèící se sušenkou. Použití odkudkoli:
///   LoadingScreen.Load("nastaveni");   // podle názvu scény
///   LoadingScreen.Load(1);             // podle indexu
/// Vytvoøí se sama a pøežije pøechod mezi scénami.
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

    public static void Load(string sceneName) { Ensure().StartCoroutine(inst.Run(sceneName, -1)); }
    public static void Load(int sceneIndex) { Ensure().StartCoroutine(inst.Run(null, sceneIndex)); }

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
        label.text = "Naèítání" + new string('.', dots) + $"   {Mathf.RoundToInt(barFill.fillAmount * 100f)} %";
    }

    private IEnumerator Run(string sceneName, int index)
    {
        Time.timeScale = 1f;
        active = true;
        progress = 0f;
        barFill.fillAmount = 0f;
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

        // Unity dojede jen do 0.9, zbytek je aktivace scény
        while (op.progress < 0.9f)
        {
            progress = Mathf.Clamp01(op.progress / 0.9f) * 0.9f;
            yield return null;
        }

        progress = 1f;
        while (barFill.fillAmount < 0.99f) yield return null; // a bar dojede
        yield return new WaitForSecondsRealtime(0.25f);

        op.allowSceneActivation = true;
        while (!op.isDone) yield return null;

        // chvíli poèkej, aby se ve høe stihly spustit Awake/Start a naètení savu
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

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero; rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero; rt.offsetMax = Vector2.zero;
    }

    /// <summary>Sušenka s èokoládovými kousky kreslená kódem.</summary>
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