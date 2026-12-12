using UnityEngine;

// Přidej na Cube. Voda teče z jeho přední strany (modrá šipka) až do řeky, tam je bílý kouř.
[ExecuteAlways]
[RequireComponent(typeof(ParticleSystem))]
public class Waterfall : MonoBehaviour
{
    public float width = 3f;                 // šířka vodopádu v metrech
    public float speed = 2f;                 // jak daleko stříká
    public float amount = 250f;              // kapek za sekundu (míň = rychlejší hra)
    public float mistAmount = 25f;           // obláčků kouře za sekundu
    public float mistSize = 1.5f;            // velikost kouře
    public Color color = new Color(0.6f, 0.82f, 1f, 0.7f);

    private static Material material;

    private void OnEnable() => Apply();

#if UNITY_EDITOR
    private void OnValidate()
    {
        // změny v Inspectoru se hned projeví
        UnityEditor.EditorApplication.delayCall += () => { if (this != null) Apply(); };
    }
#endif

    private void Apply()
    {
        float fallTime = FindRiver(out Vector3 hit);

        ParticleSystem ps = GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.scalingMode = ParticleSystemScalingMode.Shape;
        main.playOnAwake = true;
        main.duration = 5f;
        main.startLifetime = fallTime;
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.25f, 0.6f);
        main.startColor = color;
        main.gravityModifier = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.CeilToInt(amount * fallTime) + 10;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = amount;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        // Shape se násobí scalem kostky, tak ho vydělíme, ať width platí v metrech
        Vector3 s = transform.lossyScale;
        shape.scale = new Vector3(width / Mathf.Max(0.01f, Mathf.Abs(s.x)), 0.1f, 0.1f);
        shape.position = new Vector3(0f, 0f, 0.55f);

        // rychlost dopředu ve směru modré šipky
        var velocity = ps.velocityOverLifetime;
        velocity.enabled = true;
        velocity.space = ParticleSystemSimulationSpace.World;
        Vector3 v = transform.forward * speed;
        velocity.x = v.x;
        velocity.y = v.y;
        velocity.z = v.z;

        if (material == null) material = CreateMaterial();
        var r = GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Stretch; // protáhlé kapky
        r.velocityScale = 0.08f;
        r.lengthScale = 1.5f;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();

        ApplyMist(hit);
    }

    // Spočítá, kudy voda poletí, a kde narazí do řeky. Vrací dobu pádu.
    private float FindRiver(out Vector3 hit)
    {
        Vector3 start = transform.TransformPoint(0f, 0f, 0.55f);
        Vector3 velocity = transform.forward * speed;
        Vector3 previous = start;
        const float step = 0.05f;

        for (float t = step; t <= 6f; t += step)
        {
            Vector3 next = start + velocity * t + 0.5f * t * t * Physics.gravity;
            Vector3 segment = next - previous;

            foreach (RaycastHit h in Physics.RaycastAll(previous, segment.normalized, segment.magnitude,
                Physics.AllLayers, QueryTriggerInteraction.Collide))
            {
                for (Transform c = h.collider.transform; c != null; c = c.parent)
                {
                    if (c.name.StartsWith("River", System.StringComparison.OrdinalIgnoreCase))
                    {
                        hit = h.point;
                        return t;
                    }
                }
            }
            previous = next;
        }

        Debug.LogWarning("Waterfall: pod vodopádem jsem nenašel řeku (název River + Collider).", this);
        const float fallback = 1.5f;
        hit = start + velocity * fallback + 0.5f * fallback * fallback * Physics.gravity;
        return fallback;
    }

    // bílý kouř v místě dopadu
    private void ApplyMist(Vector3 position)
    {
        Transform child = transform.Find("Mist");
        if (child == null)
        {
            child = new GameObject("Mist", typeof(ParticleSystem)).transform;
            child.SetParent(transform, false);
        }
        child.position = position + Vector3.up * 0.2f;
        child.rotation = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);

        ParticleSystem ps = child.GetComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.loop = true;
        main.prewarm = true;
        main.playOnAwake = true;
        main.duration = 5f;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1f, 2f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(mistSize * 0.6f, mistSize * 1.4f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, 6.28f);
        main.startColor = new Color(1f, 1f, 1f, 0.35f);
        main.gravityModifier = -0.05f; // kouř lehce stoupá
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = Mathf.CeilToInt(mistAmount * 2f) + 10;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = mistAmount;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(width, 0.2f, 1f);

        // postupně se zvětší a zmizí
        var grow = ps.sizeOverLifetime;
        grow.enabled = true;
        grow.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.5f, 1f, 1.5f));

        var fade = ps.colorOverLifetime;
        fade.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.2f), new GradientAlphaKey(0f, 1f) });
        fade.color = g;

        var r = child.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        ps.Play();
    }

    // měkká kulatá kapka (žádné čtverečky)
    private static Material CreateMaterial()
    {
        const int size = 32;
        Texture2D tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.hideFlags = HideFlags.DontSave;

        for (int x = 0; x < size; x++)
            for (int y = 0; y < size; y++)
            {
                float d = Vector2.Distance(new Vector2(x, y), Vector2.one * 15.5f) / 15.5f;
                tex.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - d)));
            }
        tex.Apply();

        Material m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = tex;
        m.hideFlags = HideFlags.DontSave;
        return m;
    }
}