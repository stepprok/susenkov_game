using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// Křeček v main menu: přehrává snímky žvýkání, jemně se kolébá
// a po kliknutí se krátce zakymácí.
// Dej na UI Image (ideálně jako dítě mainMenuCanvas, aby se schoval se settings).
[RequireComponent(typeof(Image))]
public class HamsterMenuAnimator : MonoBehaviour, IPointerClickHandler
{
    [Header("Snímky žvýkání (přetáhni hamster_00 až hamster_06 v pořadí)")]
    public Sprite[] frames;
    [Min(1f)] public float fps = 30f;

    [Header("Pohyb")]
    [Tooltip("O kolik pixelů se nahoru/dolů kolíbá.")]
    public float bobAmplitude = 6f;
    public float bobSpeed = 2f;

    [Header("Klik")]
    [Tooltip("Maximální náklon při kliknutí ve stupních.")]
    public float wiggleAngle = 12f;
    public float wiggleDuration = 0.5f;

    private Image image;
    private RectTransform rt;
    private Vector2 basePos;
    private float frameTimer;
    private int frameIndex;
    private float wiggleTimer = -1f;

    private void Awake()
    {
        image = GetComponent<Image>();
        rt = (RectTransform)transform;
    }

    private void Start()
    {
        basePos = rt.anchoredPosition;
        image.preserveAspect = true;
        if (frames != null && frames.Length > 0) image.sprite = frames[0];
    }

    private void Update()
    {
        // Žvýkání
        if (frames != null && frames.Length > 1)
        {
            frameTimer += Time.unscaledDeltaTime;
            float step = 1f / fps;
            while (frameTimer >= step)
            {
                frameTimer -= step;
                frameIndex = (frameIndex + 1) % frames.Length;
            }
            image.sprite = frames[frameIndex];
        }

        // Kolébání nahoru/dolů
        float bob = Mathf.Sin(Time.unscaledTime * bobSpeed) * bobAmplitude;

        // Náklon po kliknutí (tlumená vlna)
        float angle = 0f;
        if (wiggleTimer >= 0f)
        {
            wiggleTimer += Time.unscaledDeltaTime;
            float t = wiggleTimer / Mathf.Max(0.01f, wiggleDuration);
            if (t >= 1f) wiggleTimer = -1f;
            else angle = Mathf.Sin(t * Mathf.PI * 3f) * wiggleAngle * (1f - t);
        }

        rt.anchoredPosition = basePos + new Vector2(0f, bob);
        rt.localRotation = Quaternion.Euler(0f, 0f, angle);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        wiggleTimer = 0f;
    }
}