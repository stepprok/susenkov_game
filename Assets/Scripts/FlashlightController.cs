using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>Svítilna s bateriemi. T = zapnout/vypnout. Model a svìtlo se vytvoøí kódem a pøilepí ke kameøe.</summary>
public class FlashlightController : MonoBehaviour
{
    public static FlashlightController Instance;

    public Key toggleKey = Key.T;
    public float batterySeconds = 180f;
    public float lightRange = 30f;
    public float spotAngle = 50f;
    public float lightIntensity = 4f;   // v URP/HDRP klidnì zvyš
    public Vector3 modelLocalPos = new Vector3(-0.3f, -0.28f, 0.55f);

    public int SpareBatteries { get; private set; }
    public float Charge { get; private set; }
    public bool IsOn { get; private set; }

    private Transform model;
    private Light spot;
    private GUIStyle style;

    private void Awake()
    {
        if (Instance == null) Instance = this;
        else { Destroy(this); return; }
    }

    private void OnDestroy() { if (Instance == this) Instance = null; }

    public void AddBattery()
    {
        SpareBatteries++;
        TrySwap();
    }

    /// <summary>Používá SaveManager.</summary>
    public void Restore(float charge, int spare)
    {
        Charge = Mathf.Max(0f, charge);
        SpareBatteries = Mathf.Max(0, spare);
    }

    private void TrySwap()
    {
        if (Charge <= 0f && SpareBatteries > 0) { SpareBatteries--; Charge = batterySeconds; }
    }

    private void Update()
    {
        var um = UpgradeManager.Instance;
        if (um == null || !um.HasFlashlight) { SetOn(false); return; }

        bool playing = Cursor.lockState == CursorLockMode.Locked && Time.timeScale > 0f;
        if (playing && Keyboard.current != null && Keyboard.current[toggleKey].wasPressedThisFrame)
        {
            TrySwap();
            SetOn(!IsOn && Charge > 0f);
        }

        if (IsOn)
        {
            Charge -= Time.deltaTime;
            if (Charge <= 0f)
            {
                Charge = 0f;
                TrySwap();                 // automaticky vymìní baterii
                if (Charge <= 0f) SetOn(false);
            }
        }
    }

    private void SetOn(bool on)
    {
        if (on && model == null) Build();
        IsOn = on;
        if (model != null) model.gameObject.SetActive(on);
    }

    private void Build()
    {
        var cam = Camera.main;
        if (cam == null) return;

        model = new GameObject("FlashlightModel").transform;
        model.SetParent(cam.transform, false);
        model.localPosition = modelLocalPos;

        var dark = new Color(0.15f, 0.15f, 0.18f);
        var metal = new Color(0.7f, 0.72f, 0.75f);
        CookieVacuum.MakePart(PrimitiveType.Cylinder, model, "Body", Vector3.zero, new Vector3(90, 0, 0), new Vector3(0.05f, 0.14f, 0.05f), dark);
        CookieVacuum.MakePart(PrimitiveType.Cylinder, model, "Head", new Vector3(0, 0, 0.16f), new Vector3(90, 0, 0), new Vector3(0.08f, 0.04f, 0.08f), metal);

        var lg = new GameObject("Spot");
        lg.transform.SetParent(model, false);
        lg.transform.localPosition = new Vector3(0, 0, 0.22f);
        spot = lg.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.range = lightRange;
        spot.spotAngle = spotAngle;
        spot.intensity = lightIntensity;
        spot.color = new Color(1f, 0.96f, 0.85f);
        spot.shadows = LightShadows.None;
    }

    // Jednoduchý indikátor vlevo dole
    private void OnGUI()
    {
        var um = UpgradeManager.Instance;
        if (um == null || !um.HasFlashlight || Time.timeScale <= 0f) return;
        if (style == null) style = new GUIStyle(GUI.skin.label) { fontSize = 20, fontStyle = FontStyle.Bold };

        int m = (int)(Charge / 60f), s = (int)(Charge % 60f);
        style.normal.textColor = Charge < 20f ? new Color(1f, 0.4f, 0.4f) : Color.white;
        GUI.Label(new Rect(20, Screen.height - 50, 500, 30),
            $"Svítilna [T]: {(IsOn ? "ZAP" : "VYP")}  {m}:{s:00}  |  baterie: {SpareBatteries}", style);
    }
}