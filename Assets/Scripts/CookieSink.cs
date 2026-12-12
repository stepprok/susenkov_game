using System;
using UnityEngine;

// Dej na prefab sušenky. Nad řekou spadne, potopí se a vybuchne.
public class CookieSink : MonoBehaviour
{
    public float fallGravity = 9.81f;
    public float sinkSpeed = 0.6f;       // rychlost potápění
    public float explodeDepth = 0.8f;    // jak hluboko vybuchne
    public int particles = 14;           // víc = hezčí, míň = rychlejší

    private static ParticleSystem fx;    // JEDEN společný efekt pro všechny sušenky
    private static readonly RaycastHit[] hits = new RaycastHit[16];

    private bool overWater;
    private float surfaceY, fallSpeed, nextCheck;
    private Vector3 lastChecked;

    private void Start()
    {
        nextCheck = Time.time + UnityEngine.Random.Range(0f, 0.2f); // rozloží kontroly v čase
        lastChecked = Vector3.positiveInfinity;
    }

    private void Update()
    {
        if (!overWater)
        {
            if (Time.time < nextCheck) return;
            nextCheck = Time.time + 0.2f;

            // ležící sušenka se znovu nekontroluje
            if ((transform.position - lastChecked).sqrMagnitude < 0.01f) return;
            lastChecked = transform.position;

            if (FindWater(out surfaceY)) StartSinking();
            return;
        }

        Vector3 p = transform.position;
        if (p.y > surfaceY)
        {
            fallSpeed += fallGravity * Time.deltaTime;
            p.y = Mathf.Max(surfaceY, p.y - fallSpeed * Time.deltaTime);
        }
        else
        {
            p.y -= sinkSpeed * Time.deltaTime;
            transform.Rotate(20f * Time.deltaTime, 45f * Time.deltaTime, 0f);
        }
        transform.position = p;

        if (p.y <= surfaceY - explodeDepth) Explode();
    }

    // Je nejvyšší věc pod sušenkou (nebo těsně nad ní) řeka?
    private bool FindWater(out float y)
    {
        y = 0f;
        int count = Physics.RaycastNonAlloc(transform.position + Vector3.up * 2f, Vector3.down, hits, 100f,
            Physics.AllLayers, QueryTriggerInteraction.Collide);

        int best = -1;
        for (int i = 0; i < count; i++)
        {
            if (hits[i].collider.transform.IsChildOf(transform)) continue;
            if (hits[i].collider.GetComponentInParent<CookieSink>() != null) continue;
            if (best < 0 || hits[i].point.y > hits[best].point.y) best = i;
        }
        if (best < 0) return false;

        for (Transform t = hits[best].collider.transform; t != null; t = t.parent)
        {
            if (t.name.StartsWith("River", StringComparison.OrdinalIgnoreCase) || t.tag == "River")
            {
                y = hits[best].point.y;
                return true;
            }
        }
        return false;
    }

    private void StartSinking()
    {
        overWater = true;

        Rigidbody rb = GetComponent<Rigidbody>();
        if (rb != null)
        {
            fallSpeed = Mathf.Max(0f, -rb.linearVelocity.y);
            rb.isKinematic = true;
        }

        // potápějící se sušenka už nejde sebrat
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = false;
    }

    private void Explode()
    {
        if (fx == null) CreateEffect();

        var emit = new ParticleSystem.EmitParams();
        Vector3 pos = new Vector3(transform.position.x, surfaceY + 0.05f, transform.position.z);

        for (int i = 0; i < particles; i++)
        {
            bool crumb = i % 2 == 0; // půlka drobky, půlka voda
            Vector3 v = UnityEngine.Random.insideUnitSphere * 2f;
            v.y = UnityEngine.Random.Range(2f, 5f);

            emit.position = pos;
            emit.velocity = v;
            emit.startColor = crumb ? new Color32(170, 105, 45, 255) : new Color32(150, 210, 255, 220);
            emit.startSize = UnityEngine.Random.Range(0.1f, 0.3f);
            emit.startLifetime = UnityEngine.Random.Range(0.4f, 0.8f);
            fx.Emit(emit, 1);
        }

        Destroy(gameObject);
    }

    private static void CreateEffect()
    {
        GameObject go = new GameObject("CookieExplosionFX");
        fx = go.AddComponent<ParticleSystem>();
        fx.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = fx.main;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.gravityModifier = 1f;
        main.maxParticles = 200; // pevný strop, i když vybuchne hodně sušenek najednou

        var emission = fx.emission;
        emission.enabled = false;
        var shape = fx.shape;
        shape.enabled = false;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = new Material(Shader.Find("Sprites/Default"));
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;

        fx.Play();
    }
}
