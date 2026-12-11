using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Dej na objekt řeky, který má Mesh Collider (Convex i Is Trigger vypnuté).</summary>
public class RiverDeath : MonoBehaviour
{
    [SerializeField] private Transform spawnPoint;   // když je prázdné, použije se místo, kde hráč začal
    [SerializeField] private float screenTime = 3f;
    [SerializeField] private Color waterColor = new Color32(20, 80, 190, 255);

    private Vector3 startPosition;
    private Quaternion startRotation;
    private GameObject screen;
    private bool drowning;

    private void Start()
    {
        var player = GameObject.FindGameObjectWithTag("Player");
        if (player != null)
        {
            startPosition = player.transform.position;
            startRotation = player.transform.rotation;
        }
        BuildScreen();
    }

    [SerializeField] private float touchDistance = 0.4f; // jak blízko nad hladinou už se topíš

    private MeshCollider river;
    private CharacterController playerController;
    private float nextLog;

    private void Update()
    {
        if (drowning) return;

        if (river == null)
        {
            // collider dostane stejný mesh, jaký je vidět
            river = GetComponent<MeshCollider>();
            var filter = GetComponent<MeshFilter>();
            if (river == null || filter == null) { Log("Chybí Mesh Collider nebo Mesh Filter"); return; }
            river.convex = false;
            river.sharedMesh = null;
            river.sharedMesh = filter.sharedMesh;
        }

        if (playerController == null)
        {
            var player = GameObject.FindGameObjectWithTag("Player");
            if (player == null) { Log("Nenašel jsem objekt s tagem Player"); return; }
            playerController = player.GetComponentInChildren<CharacterController>();
            if (playerController == null) { Log("Player nemá CharacterController: " + player.name); return; }
        }

        Bounds b = playerController.bounds;
        var ray = new Ray(new Vector3(b.center.x, b.min.y + 50f, b.center.z), Vector3.down);

        // trefí mesh i tehdy, když je otočený "naruby"
        bool oldBackfaces = Physics.queriesHitBackfaces;
        Physics.queriesHitBackfaces = true;
        bool overRiver = river.Raycast(ray, out RaycastHit hit, 200f);
        Physics.queriesHitBackfaces = oldBackfaces;

        if (!overRiver) { Log("Pod hráčem není řeka"); return; }

        float height = b.min.y - hit.point.y;
        if (height <= touchDistance) StartCoroutine(Drown(playerController.transform));
    }

    private void Log(string message)
    {
        if (Time.unscaledTime < nextLog) return;
        nextLog = Time.unscaledTime + 1f;
        Debug.Log("[Řeka] " + message, this);
    }

    private IEnumerator Drown(Transform player)
    {
        drowning = true;
        screen.SetActive(true);
        group.alpha = 1f;
        title.alpha = 0f;
        subtitle.alpha = 0f;
        foreach (var bubble in bubbles) ResetBubble(bubble, true);

        float time = 0f;
        bool respawned = false;
        const float riseTime = 0.9f, fadeTime = 0.8f;
        float end = riseTime + screenTime;

        while (time < end + fadeTime)
        {
            float dt = Time.unscaledDeltaTime;
            time += dt;

            // voda s vlnou vyjede zespodu
            float rise = Mathf.SmoothStep(0f, 1f, time / riseTime);
            water.anchoredPosition = new Vector2(0f, Mathf.Lerp(-1.25f, 0f, rise) * root.rect.height);
            AnimateWave(backWave, time * -90f);
            AnimateWave(frontWave, time * 140f);

            // teleport až když je obrazovka celá zakrytá
            if (!respawned && time >= riseTime)
            {
                ClearEverything();
                Respawn(player);
                respawned = true;
            }

            foreach (var bubble in bubbles) MoveBubble(bubble, time, dt);

            // nadpis vyskočí, potom se objeví druhý text
            float pop = Mathf.Clamp01((time - 0.7f) / 0.6f);
            float p = pop - 1f;
            title.alpha = pop;
            title.rectTransform.localScale = Vector3.one * (1f + 2.7f * p * p * p + 1.7f * p * p);
            title.rectTransform.anchoredPosition = new Vector2(0f, 60f + Mathf.Sin(time * 2f) * 10f);

            float sub = Mathf.SmoothStep(0f, 1f, (time - 1.3f) / 0.6f);
            subtitle.alpha = sub;
            subtitle.rectTransform.anchoredPosition = new Vector2(0f, -80f - (1f - sub) * 40f);

            group.alpha = 1f - Mathf.SmoothStep(0f, 1f, (time - end) / fadeTime);
            yield return null;
        }

        screen.SetActive(false);
        drowning = false;
    }

    private void ClearEverything()
    {
        var inv = InventoryManager.Instance;
        if (inv == null) return;

        inv.SpendMoney(inv.money); // utratí všechny peníze
        inv.SendMessage("ClearInventory", SendMessageOptions.DontRequireReceiver); // vysype batoh
        inv.UpdateUI();
    }

    /// <summary>Přesune hráče na spawn (používá i tlačítko Respawn v pauze).</summary>
    public void Respawn(Transform player)
    {
        Vector3 position = spawnPoint != null ? spawnPoint.position : startPosition;
        Quaternion rotation = spawnPoint != null ? spawnPoint.rotation : startRotation;

        // CharacterController by jinak teleport přepsal
        var controller = player.GetComponent<CharacterController>();
        if (controller != null) controller.enabled = false;

        player.SetPositionAndRotation(position, rotation);

        var body = player.GetComponent<Rigidbody>();
        if (body != null && !body.isKinematic)
        {
            body.position = position;
            body.linearVelocity = Vector3.zero; // starší Unity než 6: body.velocity
            body.angularVelocity = Vector3.zero;
        }

        if (controller != null) controller.enabled = true;
    }

    private class Bubble
    {
        public RectTransform rect;
        public float x, y, speed, phase;
    }

    private CanvasGroup group;
    private RectTransform root, water;
    private RawImage backWave, frontWave;
    private TextMeshProUGUI title, subtitle;
    private readonly Bubble[] bubbles = new Bubble[70];

    private void BuildScreen()
    {
        screen = new GameObject("DrownScreen");
        var canvas = screen.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;

        var scaler = screen.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;

        group = screen.AddComponent<CanvasGroup>();
        root = screen.GetComponent<RectTransform>();

        water = NewRect("Water", screen.transform);
        Stretch(water);

        // přechod: dole tmavá hlubina, nahoře světlejší voda
        Color deep = waterColor * 0.15f; deep.a = 1f;
        Color light = Color.Lerp(waterColor, Color.cyan, 0.45f);
        var gradient = NewImage("Gradient", water, MakeTexture(4, 256, (u, v) =>
            v < 0.65f ? Color.Lerp(deep, waterColor, v / 0.65f) : Color.Lerp(waterColor, light, (v - 0.65f) / 0.35f)));
        Stretch(gradient.rectTransform);

        // dvě vlny na horní hraně
        Texture2D wave = MakeTexture(256, 64, (u, v) =>
            new Color(1f, 1f, 1f, Mathf.Clamp01((0.5f + 0.35f * Mathf.Sin(u * Mathf.PI * 2f) - v) * 64f)));
        wave.wrapModeU = TextureWrapMode.Repeat;
        backWave = NewWave("BackWave", wave, new Color(light.r, light.g, light.b, 0.5f), 150f);
        frontWave = NewWave("FrontWave", wave, light, 100f);

        // kulatá bublina s okrajem a odleskem
        Texture2D bubbleTexture = MakeTexture(128, 128, (u, v) =>
        {
            float d = Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 2f;
            float edge = Mathf.Clamp01((1f - d) * 30f);
            float rim = Mathf.Pow(Mathf.Clamp01(d), 4f) * 0.8f + 0.08f;
            float shine = Mathf.Clamp01(1f - Vector2.Distance(new Vector2(u, v), new Vector2(0.34f, 0.68f)) * 7f);
            return new Color(1f, 1f, 1f, Mathf.Clamp01(rim + shine) * edge);
        });
        for (int i = 0; i < bubbles.Length; i++)
        {
            var image = NewImage("Bubble", water, bubbleTexture);
            image.rectTransform.anchorMin = image.rectTransform.anchorMax = Vector2.zero;
            bubbles[i] = new Bubble { rect = image.rectTransform };
        }

        // ztmavené rohy
        var vignette = NewImage("Vignette", water, MakeTexture(128, 128, (u, v) =>
            new Color(0f, 0.02f, 0.08f, Mathf.SmoothStep(0f, 0.85f, Vector2.Distance(new Vector2(u, v), new Vector2(0.5f, 0.5f)) * 1.8f - 0.4f))));
        Stretch(vignette.rectTransform);

        title = NewText("Title", "Ty ses utopil.", 130f, Color.white);
        title.fontStyle = FontStyles.Bold;
        subtitle = NewText("Subtitle", "Vše v batohu se ti rozmočilo, i peníze", 50f, new Color32(190, 235, 255, 255));

        screen.SetActive(false);
    }

    private void ResetBubble(Bubble bubble, bool start)
    {
        float size = Mathf.Lerp(12f, 90f, Random.value * Random.value);
        bubble.rect.sizeDelta = new Vector2(size, size);
        bubble.x = Random.value;
        bubble.y = start ? Random.Range(-1f, 0.6f) : -0.1f;
        bubble.speed = 0.15f + size / 250f; // větší stoupají rychleji
        bubble.phase = Random.value * 10f;
    }

    private void MoveBubble(Bubble bubble, float time, float dt)
    {
        bubble.y += bubble.speed * dt;
        if (bubble.y > 1.05f) ResetBubble(bubble, false);
        bubble.rect.anchoredPosition = new Vector2(
            bubble.x * root.rect.width + Mathf.Sin(time * 3f + bubble.phase) * 18f,
            bubble.y * root.rect.height);
    }

    private RawImage NewWave(string name, Texture2D texture, Color color, float height)
    {
        var image = NewImage(name, water, texture);
        image.color = color;
        var rect = image.rectTransform;
        rect.anchorMin = new Vector2(0f, 1f);
        rect.anchorMax = Vector2.one;
        rect.pivot = new Vector2(0.5f, 0f);
        rect.sizeDelta = new Vector2(0f, height);
        rect.anchoredPosition = new Vector2(0f, -2f);
        return image;
    }

    private void AnimateWave(RawImage wave, float pixels)
    {
        wave.uvRect = new Rect(pixels / 600f, 0f, root.rect.width / 600f, 1f);
    }

    private TextMeshProUGUI NewText(string name, string content, float size, Color color)
    {
        var rect = NewRect(name, screen.transform);
        rect.sizeDelta = new Vector2(1600f, 180f);
        var text = rect.gameObject.AddComponent<TextMeshProUGUI>();
        text.text = content;
        text.fontSize = size;
        text.color = color;
        text.alignment = TextAlignmentOptions.Center;
        return text;
    }

    private static RectTransform NewRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.transform.SetParent(parent, false);
        return go.GetComponent<RectTransform>();
    }

    private static RawImage NewImage(string name, Transform parent, Texture2D texture)
    {
        var image = NewRect(name, parent).gameObject.AddComponent<RawImage>();
        image.texture = texture;
        return image;
    }

    private static Texture2D MakeTexture(int width, int height, System.Func<float, float, Color> pixel)
    {
        var texture = new Texture2D(width, height, TextureFormat.RGBA32, false);
        texture.wrapMode = TextureWrapMode.Clamp;
        for (int y = 0; y < height; y++)
            for (int x = 0; x < width; x++)
                texture.SetPixel(x, y, pixel((x + 0.5f) / width, (y + 0.5f) / height));
        texture.Apply();
        return texture;
    }

    private static void Stretch(RectTransform rect)
    {
        rect.anchorMin = Vector2.zero;
        rect.anchorMax = Vector2.one;
        rect.offsetMin = Vector2.zero;
        rect.offsetMax = Vector2.zero;
    }
}
