using UnityEngine;

/// <summary>
/// Celkový počet SEBRANÝCH sušenek za celou hru (ruční sbírání i vysavač).
/// Ukládá se do savu přes SaveManager (pole cookiesCollected).
/// Cíl (Goal) čte HUD progress bar i Teleporter do továrny.
/// </summary>
public static class CookieProgress
{
    /// <summary>Kolik sebraných sušenek je potřeba pro vstup do továrny.</summary>
    public static int Goal = 10000;

    public static int Total { get; private set; }
    public static bool GoalReached => Total >= Goal;
    public static float Normalized => Goal <= 0 ? 1f : Mathf.Clamp01(Total / (float)Goal);

    public static void Add(int amount = 1) { if (amount > 0) Total += amount; }
    public static void Set(int value) { Total = Mathf.Max(0, value); }
    public static void Reset() { Total = 0; }

    /// <summary>1234567 -> "1 234 567" (obyčejná mezera, ať ji font zvládne).</summary>
    public static string Format(int n)
    {
        return n.ToString("N0", System.Globalization.CultureInfo.InvariantCulture).Replace(',', ' ');
    }
}
