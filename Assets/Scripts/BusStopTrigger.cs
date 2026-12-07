using UnityEngine;

public class BusStopTrigger : MonoBehaviour
{
    public BusStopInfo stopInfo;     // název + svět + spawn point této zastávky
    public bool requireKey = true;   // true = otevře se na E, false = hned po příchodu
    public KeyCode key = KeyCode.E;
    public GameObject promptUI;      // volitelně text "Stiskni E"
    public Transform busPoint;       // kde bus zastaví; modrá šipka = směr jízdy

    [Header("Dosah")]
    [Tooltip("Maximální vzdálenost hráče od zastávky v metrech, kdy jde UI otevřít.")]
    public float maxDistance = 3f;
    [Tooltip("Odkud se vzdálenost měří. Když prázdné, použije se tento objekt.")]
    public Transform distanceOrigin;

    private bool playerInside;
    private Transform playerT;

    Vector3 Origin => distanceOrigin != null ? distanceOrigin.position : transform.position;

    // vzdálenost jen v rovině (výška se nepočítá)
    bool InRange()
    {
        if (playerT == null) return false;
        Vector3 d = playerT.position - Origin;
        d.y = 0f;
        return d.magnitude <= maxDistance;
    }

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerT = other.transform;
        playerInside = true;
        UpdatePrompt();
        if (!requireKey && InRange()) BusStopManager.Instance.OpenMenu(this);
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        Leave();
    }

    void Leave()
    {
        playerInside = false;
        playerT = null;
        if (promptUI) promptUI.SetActive(false);
        if (BusStopManager.Instance != null)
            BusStopManager.Instance.CloseIfStop(this);
    }

    void OnDisable()
    {
        playerInside = false;
        playerT = null;
        if (promptUI) promptUI.SetActive(false);
    }

    void UpdatePrompt()
    {
        if (promptUI) promptUI.SetActive(requireKey && playerInside && InRange());
    }

    void Update()
    {
        if (!playerInside) return;

        // hráč zmizel (teleport, zničen) nebo je pryč -> ukonči
        if (playerT == null) { Leave(); return; }

        bool inRange = InRange();
        UpdatePrompt();

        var mgr = BusStopManager.Instance;
        if (mgr == null) return;

        // menu otevřené z této zastávky, ale hráč je daleko -> zavřít
        if (!inRange)
        {
            mgr.CloseIfStop(this);
            return;
        }

        if (requireKey && !mgr.IsMenuOpen && Input.GetKeyDown(key))
            mgr.OpenMenu(this);
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(Origin, maxDistance);
    }
}