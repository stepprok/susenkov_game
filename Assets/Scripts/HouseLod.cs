using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Schová domy, které jsou dál než "Domy v dálce" z nastavení.
/// Dej na rodiče všech domů ve scéně (nebo vyplň houseRoot).
/// Každý dům = jeden přímý potomek rodiče. Vzdálenost se měří ke středu domu.
/// </summary>
public class HouseLod : MonoBehaviour
{
    [Tooltip("Rodič domů. Když prázdné, použije se tento objekt.")]
    public Transform houseRoot;

    [Tooltip("Jak často se vzdálenosti kontrolují (s).")]
    public float checkInterval = 0.5f;

    [Tooltip("Rezerva proti blikání na hranici (m).")]
    public float hysteresis = 10f;

    private class House
    {
        public Renderer[] renderers;
        public Vector3 center;
        public bool visible = true;
    }

    private readonly List<House> houses = new List<House>();
    private float timer;

    void Start()
    {
        if (houseRoot == null) houseRoot = transform;

        foreach (Transform child in houseRoot)
        {
            var rs = child.GetComponentsInChildren<Renderer>(true);
            if (rs.Length == 0) continue;

            Bounds b = rs[0].bounds;
            for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);

            houses.Add(new House { renderers = rs, center = b.center });
        }

        Refresh();
    }

    void Update()
    {
        timer += Time.unscaledDeltaTime;
        if (timer < checkInterval) return;
        timer = 0f;
        Refresh();
    }

    private void Refresh()
    {
        var cam = Camera.main;
        if (cam == null) return;

        float dist = SettingsManager.HouseDistance;   // 0 = vždy vidět
        Vector3 p = cam.transform.position;

        float showSqr = dist * dist;
        float hideSqr = (dist + hysteresis) * (dist + hysteresis);

        foreach (var h in houses)
        {
            bool show;
            if (dist <= 0f) show = true;
            else
            {
                float d = (h.center - p).sqrMagnitude;
                show = h.visible ? d < hideSqr : d < showSqr;
            }

            if (show == h.visible) continue;
            h.visible = show;
            foreach (var r in h.renderers)
                if (r != null) r.enabled = show;
        }
    }
}
