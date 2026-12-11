using UnityEngine;

/// <summary>
/// Propojí InventoryManager s animací BackpackUI.
/// Přidej na stejný objekt jako InventoryManager (nebo kamkoliv ve scéně).
///
/// Otevření: stačí inventoryUI.SetActive(true) – bridge sám zavolá PlayOpen().
/// Zavření:  zavolej CloseAnimated() místo inventoryUI.SetActive(false).
/// </summary>
public class BackpackBridge : MonoBehaviour
{
    InventoryManager inv;
    BackpackUI backpack;
    bool wasOpen;

    void Start()
    {
        inv = FindFirstObjectByType<InventoryManager>();
        backpack = FindFirstObjectByType<BackpackUI>();
        if (inv == null || backpack == null)
        {
            Debug.LogWarning("BackpackBridge: chybí InventoryManager nebo BackpackUI.");
            enabled = false;
        }
    }

    void LateUpdate()
    {
        if (inv == null || inv.inventoryUI == null || backpack == null) return;

        bool isOpen = inv.inventoryUI.activeSelf;

        // právě se otevřel
        if (isOpen && !wasOpen)
            backpack.PlayOpen();

        wasOpen = isOpen;
    }

    /// <summary>
    /// Zavři batoh s animací. Zavolej místo inventoryUI.SetActive(false).
    /// Např. z InventoryManageru při stisku I.
    /// </summary>
    public void CloseAnimated()
    {
        if (inv == null || inv.inventoryUI == null) return;

        if (backpack != null)
            backpack.PlayClose(() => inv.inventoryUI.SetActive(false));
        else
            inv.inventoryUI.SetActive(false);

        wasOpen = false;
    }
}
