using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Vstup do továrny. Na objektu musí být BoxCollider s Is Trigger (používá se jen pro velikost zdi).
/// Hráč do boxu nikdy nevstoupí – vždy je tu neviditelná pevná zeď.
/// Když má splněný level + sušenky a přijde blízko, spustí se odpočet 5 s.
/// Po uplynutí se načte jiná scéna přes LoadingScreen. Stiskem E se odpočet zruší a hráč je odhozen pryč.
/// </summary>
public class Teleporter : MonoBehaviour
{
    [Header("Nastavení")]
    public int requiredLevel = 20;
    [Tooltip("Název scény, která se načte (musí být v Build Settings).")]
    public string targetScene = "tovarna";   // změň na název tvé scény
    public KeyCode interactKey = KeyCode.E;
    public string playerTag = "Player";
    [Tooltip("Za kolik sekund se hráč automaticky teleportuje, když stojí u vchodu.")]
    public float teleportDelay = 5f;
    [Tooltip("Jak daleko se hráč odhodí, když stiskne E (zrušení).")]
    public float ejectDistance = 3.5f;

    [Header("Zábrana")]
    [Tooltip("Zapni = hráč do boxu nikdy nevstoupí. Zeď se vytvoří automaticky podle velikosti BoxCollideru.")]
    public bool useBarrier = true;
    [Tooltip("Barva záblesku (alfa = jak silně svítí).")]
    public Color flashColor = new Color(1f, 0.1f, 0.1f, 0.55f);
    [Tooltip("Jak dlouho záblesk doznívá (sekundy).")]
    public float flashDuration = 0.7f;
    [Tooltip("Do jaké vzdálenosti od boxu se bere hráč jako 'u vchodu' (odpočet + nápis).")]
    public float nearDistance = 2.5f;

    private Transform playerRef;

    private Collider triggerCol;
    private Collider barrierCol;
    private Renderer barrierRend;
    private Material barrierMat;
    private bool wasNear;
    private bool promptVisible;
    private float flashLeft;

    // odpočet do teleportu (-1 = neběží)
    private float countdownLeft = -1f;
    private bool isLoading;

    private int CurrentLevel => LevelManager.Instance != null ? LevelManager.Instance.currentLevel : 0;

    private bool HasLevel => CurrentLevel >= requiredLevel;
    private bool HasCookies => CookieProgress.GoalReached;
    private bool CanEnter => HasLevel && HasCookies;

    void Awake()
    {
        triggerCol = GetComponent<Collider>();
        if (useBarrier) BuildBarrier();
    }

    void OnDestroy()
    {
        if (barrierMat != null) Destroy(barrierMat);
    }

    void BuildBarrier()
    {
        var box = triggerCol as BoxCollider;
        if (box == null)
        {
            Debug.LogWarning("Teleporter: zábrana potřebuje na objektu BoxCollider (Is Trigger). Zábrana vypnuta.");
            useBarrier = false;
            return;
        }

        GameObject b = GameObject.CreatePrimitive(PrimitiveType.Cube);
        b.name = "TeleporterBarrier";
        b.transform.SetParent(transform, false);
        b.transform.localPosition = box.center;
        b.transform.localRotation = Quaternion.identity;
        b.transform.localScale = box.size;

        barrierCol = b.GetComponent<Collider>();
        barrierCol.isTrigger = false;
        barrierCol.enabled = true;   // vždy zapnutá – hráč dovnitř nejde

        barrierRend = b.GetComponent<Renderer>();
        Shader sh = Shader.Find("Sprites/Default");
        if (sh != null) barrierMat = new Material(sh);
        else barrierMat = barrierRend.material;
        barrierMat.color = new Color(flashColor.r, flashColor.g, flashColor.b, 0f);
        barrierRend.sharedMaterial = barrierMat;
        barrierRend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        barrierRend.receiveShadows = false;
        barrierRend.enabled = false;
    }

    void Flash() { flashLeft = flashDuration; }

    void Update()
    {
        if (isLoading) return;   // už se načítá scéna, nic dalšího nedělej

        if (playerRef == null)
        {
            GameObject go = GameObject.FindGameObjectWithTag(playerTag);
            if (go != null) playerRef = go.transform;
        }

        bool can = CanEnter;
        bool near = false;

        if (playerRef != null && triggerCol != null)
        {
            Bounds b = triggerCol.bounds;
            Vector3 p = playerRef.position;
            near = b.SqrDistance(p) <= nearDistance * nearDistance;
        }

        bool locked = !can;
        bool pressed = Input.GetKeyDown(interactKey);

        // --- zamčený vchod ---
        if (locked)
        {
            countdownLeft = -1f;

            if (near && !wasNear) Flash();
            if (near && pressed) Flash();
        }
        // --- odemčený vchod ---
        else
        {
            if (near)
            {
                if (!wasNear || countdownLeft < 0f)
                    countdownLeft = teleportDelay;

                if (pressed)
                {
                    EjectPlayer();
                    countdownLeft = -1f;
                }
                else if (countdownLeft > 0f)
                {
                    countdownLeft -= Time.deltaTime;
                    if (countdownLeft <= 0f)
                    {
                        countdownLeft = -1f;
                        LoadTargetScene();
                    }
                }
            }
            else
            {
                countdownLeft = -1f;
            }
        }

        wasNear = near;
        promptVisible = near;
        UpdateFlash();
    }

    void UpdateFlash()
    {
        if (barrierRend == null) return;

        if (flashLeft > 0f)
        {
            flashLeft -= Time.deltaTime;
            float k = Mathf.Clamp01(flashLeft / Mathf.Max(0.01f, flashDuration));
            Color c = flashColor;
            c.a = flashColor.a * k;
            barrierMat.color = c;
            barrierRend.enabled = true;
        }
        else if (barrierRend.enabled)
        {
            barrierRend.enabled = false;
        }
    }

    /// <summary>
    /// Načte cílovou scénu přes LoadingScreen (stejně jako MainMenuManager).
    /// </summary>
    void LoadTargetScene()
    {
        if (string.IsNullOrEmpty(targetScene))
        {
            Debug.LogWarning("Teleporter: není nastavená cílová scéna (targetScene).");
            return;
        }

        isLoading = true;

        // stejný způsob načítání jako v menu
        LoadingScreen.Load(targetScene);
    }

    /// <summary>
    /// Odhodí hráče pryč od vchodu (směrem od středu boxu).
    /// </summary>
    void EjectPlayer()
    {
        if (playerRef == null || triggerCol == null) return;

        Vector3 center = triggerCol.bounds.center;
        Vector3 dir = (playerRef.position - center);
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
            dir = -transform.forward;
        else
            dir.Normalize();

        Vector3 newPos = playerRef.position + dir * ejectDistance;

        CharacterController cc = playerRef.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;

        Rigidbody rb = playerRef.GetComponent<Rigidbody>();
        if (rb)
        {
            rb.linearVelocity = Vector3.zero;
            rb.position = newPos;
        }
        else
        {
            playerRef.position = newPos;
        }

        if (cc) cc.enabled = true;
    }

    void OnGUI()
    {
        if (!promptVisible || isLoading) return;

        string text;
        if (CanEnter)
        {
            if (countdownLeft > 0f)
            {
                int secs = Mathf.CeilToInt(countdownLeft);
                text = "Za " + secs + " sekund se teleportuješ do továrny\nE pro zrušení";
            }
            else
            {
                text = "Stůj u vchodu – za chvíli se teleportuješ do továrny";
            }
        }
        else
        {
            string need = "";
            if (!HasLevel)
                need += "level " + requiredLevel + " (máš " + CurrentLevel + ")";
            if (!HasCookies)
            {
                if (need.Length > 0) need += "  a  ";
                need += CookieProgress.Format(CookieProgress.Goal) + " sebraných sušenek ("
                        + CookieProgress.Format(CookieProgress.Total) + ")";
            }
            text = "Pro vstup potřebuješ: " + need;
        }

        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 24;
        style.alignment = TextAnchor.MiddleCenter;
        style.wordWrap = true;

        float w = Mathf.Min(Screen.width - 40f, 900f), h = 80f;
        Rect rect = new Rect((Screen.width - w) / 2f, Screen.height - 160f, w, h);
        GUI.Box(rect, text, style);
    }
}
