using UnityEngine;

public class Teleporter : MonoBehaviour
{
    [Header("Nastavení")]
    public int requiredLevel = 20;
    public Transform target;                 // sem v Inspectoru přetáhni cube
    public KeyCode interactKey = KeyCode.E;
    public string playerTag = "Player";

    private bool playerInside;
    private Transform player;

    // Aktuální level čteme přímo z LevelManageru
    private int CurrentLevel => LevelManager.Instance != null ? LevelManager.Instance.currentLevel : 0;

    void OnTriggerEnter(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            playerInside = true;
            player = other.transform;
        }
    }

    void OnTriggerExit(Collider other)
    {
        if (other.CompareTag(playerTag))
        {
            playerInside = false;
            player = null;
        }
    }

    void Update()
    {
        if (!playerInside || CurrentLevel < requiredLevel) return;

        if (Input.GetKeyDown(interactKey))
        {
            Teleport();
        }
    }

    void Teleport()
    {
        if (target == null)
        {
            Debug.LogWarning("Teleporter: není nastavený cíl (target).");
            return;
        }

        CharacterController cc = player.GetComponent<CharacterController>();
        if (cc) cc.enabled = false;

        Rigidbody rb = player.GetComponent<Rigidbody>();
        if (rb)
        {
            rb.linearVelocity = Vector3.zero;   // u starších verzí Unity: rb.velocity
            rb.position = target.position;
        }
        else
        {
            player.position = target.position;
        }

        if (cc) cc.enabled = true;
    }

    void OnGUI()
    {
        if (!playerInside) return;

        string text = CurrentLevel < requiredLevel
            ? "Pro vstup lvl " + requiredLevel
            : "E pro vstup ('Tímto zahájíte konec hry')";

        GUIStyle style = new GUIStyle(GUI.skin.box);
        style.fontSize = 24;
        style.alignment = TextAnchor.MiddleCenter;

        float w = 520f, h = 50f;
        Rect rect = new Rect((Screen.width - w) / 2f, Screen.height - 140f, w, h);
        GUI.Box(rect, text, style);
    }
}