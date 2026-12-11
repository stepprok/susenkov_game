using UnityEngine;
using UnityEngine.UI;

/// <summary>UI graf akcií (čára + výplň + čárkovaná linka na ×1). Kreslí se sám z StockMarket.History.</summary>
[RequireComponent(typeof(CanvasRenderer))]
public class StockGraph : MaskableGraphic
{
    public Color upColor = new Color32(0x6B, 0xE0, 0x8A, 255);
    public Color downColor = new Color32(0xFF, 0x5A, 0x4D, 255);
    public Color baselineColor = new Color(1f, 1f, 1f, 0.25f);
    public float thickness = 4f;

    private int lastVersion = -1;

    private void Update()
    {
        if (StockMarket.Version != lastVersion)
        {
            lastVersion = StockMarket.Version;
            SetVerticesDirty();
        }
    }

    protected override void OnPopulateMesh(VertexHelper vh)
    {
        vh.Clear();
        var h = StockMarket.History;
        if (h == null || h.Count < 2) return;

        Rect r = GetPixelAdjustedRect();
        float lo = 0.5f, hi = 3f;
        if (StockMarket.Instance != null) { lo = StockMarket.Instance.minMultiplier; hi = StockMarket.Instance.maxMultiplier; }

        Vector2 P(int i) => new Vector2(
            r.xMin + r.width * i / (h.Count - 1),
            r.yMin + r.height * Mathf.InverseLerp(lo, hi, h[i]));

        bool up = h[h.Count - 1] >= h[h.Count - 2];
        Color line = up ? upColor : downColor;
        Color fillTop = line; fillTop.a = 0.28f;
        Color fillBottom = line; fillBottom.a = 0f;

        // výplň pod čarou
        for (int i = 0; i < h.Count - 1; i++)
        {
            Vector2 a = P(i), b = P(i + 1);
            Quad(vh, new Vector2(a.x, r.yMin), a, b, new Vector2(b.x, r.yMin), fillBottom, fillTop, fillTop, fillBottom);
        }

        // čárkovaná linka ×1 (normální cena)
        float by = r.yMin + r.height * Mathf.InverseLerp(lo, hi, 1f);
        for (float x = r.xMin; x < r.xMax; x += 16f)
        {
            float x2 = Mathf.Min(x + 8f, r.xMax);
            Quad(vh, new Vector2(x, by - 1), new Vector2(x, by + 1), new Vector2(x2, by + 1), new Vector2(x2, by - 1),
                baselineColor, baselineColor, baselineColor, baselineColor);
        }

        // čára
        for (int i = 0; i < h.Count - 1; i++)
        {
            Vector2 a = P(i), b = P(i + 1);
            Vector2 n = Vector2.Perpendicular((b - a).normalized) * thickness * 0.5f;
            Quad(vh, a - n, a + n, b + n, b - n, line, line, line, line);
        }

        // tečka na poslední hodnotě
        Vector2 last = P(h.Count - 1);
        float d = thickness * 1.6f;
        Quad(vh, last + new Vector2(-d, -d), last + new Vector2(-d, d), last + new Vector2(d, d), last + new Vector2(d, -d),
            line, line, line, line);
    }

    private static void Quad(VertexHelper vh, Vector2 a, Vector2 b, Vector2 c, Vector2 d,
        Color ca, Color cb, Color cc, Color cd)
    {
        int i = vh.currentVertCount;
        vh.AddVert(a, ca, Vector4.zero);
        vh.AddVert(b, cb, Vector4.zero);
        vh.AddVert(c, cc, Vector4.zero);
        vh.AddVert(d, cd, Vector4.zero);
        vh.AddTriangle(i, i + 1, i + 2);
        vh.AddTriangle(i + 2, i + 3, i);
    }
}
