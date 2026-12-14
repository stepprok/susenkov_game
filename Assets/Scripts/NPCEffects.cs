using System.Collections;
using UnityEngine;

/// <summary>Efekty pro NPC: výbuch po obchodu a zajetí do země po odmítnutí.</summary>
public class NPCEffects : MonoBehaviour
{
    // ---------- Výbuch ----------
    public static void Explode(GameObject npc)
    {
        Vector3 center = npc.transform.position + Vector3.up;
        Freeze(npc);
        foreach (Renderer r in npc.GetComponentsInChildren<Renderer>())
            r.enabled = false;

        // efekt běží na vlastním objektu, takže přežije smazání NPC
        var fx = new GameObject("NPCExplosion").AddComponent<NPCEffects>();
        fx.StartCoroutine(fx.Debris(center));
    }

    private IEnumerator Debris(Vector3 center)
    {
        const int count = 40;
        const float life = 1.2f;

        var parts = new Transform[count];
        var speed = new Vector3[count];
        var size = new float[count];
        var block = new MaterialPropertyBlock();

        for (int i = 0; i < count; i++)
        {
            GameObject cube = GameObject.CreatePrimitive(PrimitiveType.Cube);
            Destroy(cube.GetComponent<Collider>()); // ať nestrkají do hráče
            parts[i] = cube.transform;
            parts[i].SetParent(transform);
            parts[i].position = center + Random.insideUnitSphere * 0.3f;
            parts[i].rotation = Random.rotation;
            size[i] = Random.Range(0.08f, 0.25f);
            parts[i].localScale = Vector3.one * size[i];
            speed[i] = Random.onUnitSphere * Random.Range(3f, 7f) + Vector3.up * 3f;

            Color c = Color.Lerp(new Color(1f, 0.25f, 0f), new Color(1f, 0.9f, 0.2f), Random.value);
            block.SetColor("_BaseColor", c); // URP / HDRP
            block.SetColor("_Color", c);     // Built-in
            cube.GetComponent<Renderer>().SetPropertyBlock(block);
        }

        for (float t = 0f; t < life; t += Time.deltaTime)
        {
            for (int i = 0; i < count; i++)
            {
                speed[i] += Physics.gravity * Time.deltaTime;
                parts[i].position += speed[i] * Time.deltaTime;
                parts[i].Rotate(360f * Time.deltaTime, 200f * Time.deltaTime, 0f);
                parts[i].localScale = Vector3.one * size[i] * (1f - t / life);
            }
            yield return null;
        }
        Destroy(gameObject);
    }

    // ---------- Zajetí do země ----------
    public static void SinkDown(GameObject npc)
    {
        npc.AddComponent<NPCEffects>().StartCoroutine(Sink(npc));
    }

    private static IEnumerator Sink(GameObject npc)
    {
        yield return new WaitForSeconds(1.5f); // ať je vidět "Nemám zájem."
        Freeze(npc);

        const float time = 1.5f;
        const float depth = 3f;
        Vector3 start = npc.transform.position;

        for (float t = 0f; t < time; t += Time.deltaTime)
        {
            npc.transform.position = start + Vector3.down * depth * (t / time);
            yield return null;
        }
        Destroy(npc);
    }

    // zastaví chůzi a vypne kolize, ať na NPC nejde znovu kliknout
    private static void Freeze(GameObject npc)
    {
        NPCWander wander = npc.GetComponent<NPCWander>();
        if (wander != null) wander.enabled = false;

        Rigidbody rb = npc.GetComponent<Rigidbody>();
        if (rb != null) rb.isKinematic = true;

        foreach (Collider c in npc.GetComponentsInChildren<Collider>())
            c.enabled = false;
    }
}
