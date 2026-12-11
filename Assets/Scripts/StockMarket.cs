using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// "Akcie" sušenkového trhu: násobek prodejní ceny ve stánku, který se každou minutu změní.
/// Např. základní cena 2 $ a akcie ×2 => prodej za 4 $.
/// Vytvoří se sám při startu hry, nic nemusíš dávat do scény.
/// </summary>
public class StockMarket : MonoBehaviour
{
    public static StockMarket Instance { get; private set; }

    [Tooltip("Jak často se akcie mění (sekundy herního času).")]
    public float changeInterval = 60f;
    public float minMultiplier = 0.5f;
    public float maxMultiplier = 3f;
    [Tooltip("Jak moc se může akcie změnit najednou (0.35 = až o ±35 %).")]
    public float volatility = 0.35f;
    [Tooltip("Kolik posledních hodnot si graf pamatuje.")]
    public int historyLength = 20;

    private readonly List<float> history = new List<float>();
    private float timer;

    /// <summary>Aktuální násobek ceny (1 = normální cena).</summary>
    public static float Multiplier => Instance != null && Instance.history.Count > 0
        ? Instance.history[Instance.history.Count - 1] : 1f;

    /// <summary>Předchozí hodnota (pro šipku nahoru/dolů).</summary>
    public static float Previous => Instance != null && Instance.history.Count > 1
        ? Instance.history[Instance.history.Count - 2] : Multiplier;

    public static IReadOnlyList<float> History => Instance != null ? Instance.history : (IReadOnlyList<float>)new float[] { 1f };

    /// <summary>Kolik sekund zbývá do další změny.</summary>
    public static float SecondsToNext => Instance != null ? Mathf.Max(0f, Instance.changeInterval - Instance.timer) : 0f;

    /// <summary>Zvýší se při každé změně (UI podle toho pozná, že má překreslit).</summary>
    public static int Version { get; private set; }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void AutoCreate()
    {
        if (Instance != null) return;
        var go = new GameObject("StockMarket");
        DontDestroyOnLoad(go);
        go.AddComponent<StockMarket>();
    }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;

        // trochu historie, ať graf není hned prázdný
        float v = 1f;
        for (int i = 0; i < historyLength; i++)
        {
            history.Add(v);
            v = NextValue(v);
        }
        Version++;
    }

    private void Update()
    {
        timer += Time.deltaTime; // při pauze (timeScale 0) se trh zastaví
        if (timer < changeInterval) return;
        timer = 0f;

        history.Add(NextValue(Multiplier));
        while (history.Count > historyLength) history.RemoveAt(0);
        Version++;
    }

    private float NextValue(float current)
    {
        // náhodná procházka + jemný tah zpět k 1×, aby to neuteklo
        float change = Random.Range(-volatility, volatility) - Mathf.Log(current) * 0.15f;
        float next = current * Mathf.Exp(change);
        next = Mathf.Clamp(next, minMultiplier, maxMultiplier);
        return Mathf.Round(next * 10f) / 10f; // hezká čísla: ×1.3, ×2.0 ...
    }
}
