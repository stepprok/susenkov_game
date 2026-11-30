using UnityEngine;

public class BusStopTrigger : MonoBehaviour
{
    public BusStopInfo stopInfo;     // název + svět + spawn point této zastávky
    public bool requireKey = true;   // true = otevře se na E, false = hned po příchodu
    public KeyCode key = KeyCode.E;
    public GameObject promptUI;      // volitelně text "Stiskni E"
    public Transform busPoint;   // kde bus zastaví; modrá šipka = směr jízdy

    private bool playerInside;

    void OnTriggerEnter(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = true;
        if (promptUI) promptUI.SetActive(requireKey);
        if (!requireKey) BusStopManager.Instance.OpenMenu(this);
    }

    void OnTriggerExit(Collider other)
    {
        if (!other.CompareTag("Player")) return;
        playerInside = false;
        if (promptUI) promptUI.SetActive(false);
        BusStopManager.Instance.CloseMenu();
    }

    void Update()
    {
        if (playerInside && requireKey && Input.GetKeyDown(key))
            BusStopManager.Instance.OpenMenu(this);
    }
}