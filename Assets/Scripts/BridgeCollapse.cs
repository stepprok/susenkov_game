using System.Collections;
using UnityEngine;
using TMPro;

public class BridgeCollapse : MonoBehaviour
{
    [Header("Pozadavky")]
    public int requiredLevel = 5;
    public string playerTag = "Player";

    [Header("Most (nepovinne)")]
    [Tooltip("Mesh mostu. Kdyz zustane prazdne, pouzije se objekt, na kterem je tento script.")]
    public GameObject bridgeMesh;

    [Header("Animace padu")]
    public float collapseDelay = 0.3f;
    public float shakeTime = 0.7f;
    public float shakeAmount = 0.05f;
    public float fallDistance = 15f;
    public float fallTime = 2.5f;
    public Vector3 tiltAngles = new Vector3(8f, 0f, 12f); // naklon behem padu

    [Header("Reset mostu")]
    public bool autoReset = false;
    public float resetDelay = 10f;

    [Header("UI (volitelne)")]
    public TextMeshProUGUI warningText;
    public string warningMessage = "Most se pod tebou propadl! Potrebujes level {0}.";
    public float warningDuration = 3f;

    [Header("Zvuk (volitelne)")]
    public AudioSource audioSource;
    public AudioClip collapseSound;

    private bool collapsed;
    private Transform bridge;
    private Vector3 startPos;
    private Quaternion startRot;
    private Collider[] colliders;
    private Renderer[] renderers;
    private bool[] colliderStates;

    private void Awake()
    {
        if (bridgeMesh == null) bridgeMesh = gameObject;
        bridge = bridgeMesh.transform;
        startPos = bridge.position;
        startRot = bridge.rotation;
        renderers = bridgeMesh.GetComponentsInChildren<Renderer>();
    }

    private void Start()
    {
        if (warningText != null) warningText.gameObject.SetActive(false);
    }

    // varianta 1: script je na trigger zone
    private void OnTriggerEnter(Collider other) { TryCollapse(other.gameObject); }

    // varianta 2: script je primo na mostu s Mesh Colliderem
    private void OnCollisionEnter(Collision collision) { TryCollapse(collision.gameObject); }

    private void TryCollapse(GameObject other)
    {
        if (collapsed) return;
        if (!other.CompareTag(playerTag) && !other.transform.root.CompareTag(playerTag)) return;

        int level = LevelManager.Instance != null ? LevelManager.Instance.currentLevel : 1;
        if (level >= requiredLevel) return; // mas dost vysoky level, most drzi

        StartCoroutine(CollapseRoutine());
    }

    private IEnumerator CollapseRoutine()
    {
        collapsed = true;

        if (warningText != null) StartCoroutine(ShowWarning());
        if (audioSource != null && collapseSound != null) audioSource.PlayOneShot(collapseSound);

        yield return new WaitForSeconds(collapseDelay);

        // trasení
        float t = 0f;
        while (t < shakeTime)
        {
            t += Time.deltaTime;
            bridge.position = startPos + Random.insideUnitSphere * shakeAmount;
            yield return null;
        }
        bridge.position = startPos;

        // vypnout kolize -> hrac propadne
        colliders = bridgeMesh.GetComponentsInChildren<Collider>();
        colliderStates = new bool[colliders.Length];
        for (int i = 0; i < colliders.Length; i++)
        {
            colliderStates[i] = colliders[i].enabled;
            // nevypinat trigger, na kterem bezi tento script
            if (colliders[i].gameObject == gameObject && colliders[i].isTrigger) continue;
            colliders[i].enabled = false;
        }

        // pad mostu (zrychlujici)
        Quaternion endRot = startRot * Quaternion.Euler(tiltAngles);
        t = 0f;
        while (t < fallTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Clamp01(t / fallTime);
            float eased = k * k; // zrychleni
            bridge.position = startPos + Vector3.down * fallDistance * eased;
            bridge.rotation = Quaternion.Slerp(startRot, endRot, eased);
            yield return null;
        }

        // schovat
        foreach (var r in renderers) if (r != null) r.enabled = false;

        if (autoReset)
        {
            yield return new WaitForSeconds(resetDelay);
            ResetBridge();
        }
    }

    public void ResetBridge()
    {
        bridge.position = startPos;
        bridge.rotation = startRot;
        foreach (var r in renderers) if (r != null) r.enabled = true;
        if (colliders != null)
            for (int i = 0; i < colliders.Length; i++)
                if (colliders[i] != null) colliders[i].enabled = colliderStates[i];
        collapsed = false;
    }

    private IEnumerator ShowWarning()
    {
        warningText.text = string.Format(warningMessage, requiredLevel);
        warningText.gameObject.SetActive(true);
        yield return new WaitForSeconds(warningDuration);
        if (warningText != null) warningText.gameObject.SetActive(false);
    }
}