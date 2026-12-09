using UnityEngine;
using UnityEngine.InputSystem;

public class Stall : MonoBehaviour
{
    public float interactDistance = 4.0f;
    public Key interactKey = Key.E;

    private void Update()
    {
        // Stánek se otevírá klávesou E (když se díváš na stánek)
        if (Keyboard.current == null || !Keyboard.current[interactKey].wasPressedThisFrame) return;
        if (StallManager.IsOpen || PauseMenuUI.IsPaused) return;

        TryInteract();
    }

    private void TryInteract()
    {
        if (Camera.main == null) return;

        // Vystřelí paprsek přesně ze středu kamery (tam, kam se dívá křížek)
        Ray ray = Camera.main.ViewportPointToRay(new Vector3(0.5f, 0.5f, 0f));

        if (Physics.Raycast(ray, out RaycastHit hit, interactDistance))
        {
            // Pokud paprsek trefil tento stánek (nebo některou z jeho částí)
            if (hit.transform == transform || hit.transform.IsChildOf(transform))
            {
                if (StallManager.Instance != null)
                {
                    SFX.Klik();
                    StallManager.Instance.OpenStall();
                }
            }
        }
    }
}