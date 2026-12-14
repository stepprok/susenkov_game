using UnityEngine;

/// <summary>
/// Loď mezi zónou 2 a zónou 3. Dej skript na prázdný objekt u lodi / přístaviště
/// (na obou březích jeden, každý s cílem na druhé straně).
/// Hráč, který stojí poblíž, stiskne E a loď ho převeze. Funguje jen s dostatečným levelem.
/// </summary>
public class BoatTrigger : MonoBehaviour
{
    [Header("Plavba")]
    [Tooltip("Kam se hráč přesune (prázdný objekt na druhém břehu; jeho natočení určí směr pohledu).")]
    public Transform destination;
    [Tooltip("Jak se cíl jmenuje v nápisu, např. 'Zóna 3'.")]
    public string destinationName = "Zóna 3";
    [Tooltip("Potřebný level hráče.")]
    public int requiredLevel = 15;
    public KeyCode key = KeyCode.E;

    [Header("Dosah")]
    [Tooltip("Do jaké vzdálenosti od lodi (v metrech, jen v rovině) jde plavbu použít.")]
    public float maxDistance = 4f;
    [Tooltip("Odkud se vzdálenost měří. Když prázdné, použije se tento objekt.")]
    public Transform distanceOrigin;

    private bool near;
    private bool warned;
    private GUIStyle style;

    private Vector3 Origin => distanceOrigin != null ? distanceOrigin.position : transform.position;
    private int CurrentLevel => LevelManager.Instance != null ? LevelManager.Instance.currentLevel : 0;
    private bool HasLevel => CurrentLevel >= requiredLevel;

    private void Update()
    {
        near = false;

        var mgr = BusStopManager.Instance;
        if (mgr == null || mgr.player == null) return;
        if (mgr.IsMenuOpen) return;                                   // jede se / je otevřené menu zastávky
        if (Time.timeScale <= 0f || Cursor.lockState != CursorLockMode.Locked) return;   // pauza, batoh, jiná okna

        Vector3 d = mgr.player.position - Origin;
        d.y = 0f;
        if (d.magnitude > maxDistance) return;

        near = true;

        if (HasLevel && Input.GetKeyDown(key))
        {
            if (destination == null)
            {
                if (!warned) { warned = true; Debug.LogWarning("BoatTrigger '" + name + "': není nastavený cíl (Destination)."); }
                return;
            }
            mgr.TravelToPoint(destination);
        }
    }

    private void OnGUI()
    {
        if (!near) return;

        if (style == null)
        {
            style = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, wordWrap = true };
        }
        style.fontSize = Mathf.Clamp(Mathf.RoundToInt(Screen.height / 45f), 16, 30);

        string text = HasLevel
            ? "[" + key + "]  Odplout lodí: " + destinationName
            : "Lodí do \"" + destinationName + "\" můžeš až od levelu " + requiredLevel + "  (tvůj level: " + CurrentLevel + ")";

        float w = Mathf.Min(Screen.width - 40f, 900f);
        float h = style.fontSize * 2.4f;
        GUI.Box(new Rect((Screen.width - w) * 0.5f, Screen.height - h - 140f, w, h), text, style);
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        Gizmos.DrawWireSphere(Origin, maxDistance);
        if (destination != null)
        {
            Gizmos.DrawLine(Origin, destination.position);
            Gizmos.DrawWireSphere(destination.position, 0.5f);
        }
    }
}
