using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.UI;

/// <summary>Hudba v hlavnÌm menu. Se zmÏnou scÈny se sama vypne.</summary>
[RequireComponent(typeof(AudioSource))]
public class MainMenuMusic : MonoBehaviour
{
    [Tooltip("Hudba, kter· bude hr·t v menu.")]
    public AudioClip music;

    [Range(0f, 1f)]
    public float volume = 0.5f;

    [Tooltip("Za kolik sekund hudba postupnÏ zesÌlÌ.")]
    public float fadeInTime = 2f;

    [Header("Zvuk tlaËÌtek")]
    public AudioClip clickSound;
    [Range(0f, 1f)]
    public float clickVolume = 1f;

    private AudioSource source;
    private AudioSource clickSource;   // zvl·öù, aby ho neovlivnil fade hudby
    private readonly List<RaycastResult> hits = new List<RaycastResult>();

    private void Awake()
    {
        source = GetComponent<AudioSource>();
        source.playOnAwake = false;
        source.loop = true;
        source.spatialBlend = 0f;   // 2D zvuk
        source.volume = 0f;

        clickSource = gameObject.AddComponent<AudioSource>();
        clickSource.playOnAwake = false;
        clickSource.spatialBlend = 0f;
    }

    private void Start()
    {
        if (music == null)
        {
            Debug.LogWarning("MainMenuMusic: chybÌ AudioClip.");
            return;
        }
        source.clip = music;
        source.Play();
    }

    private void Update()
    {
        CheckButtonClick();

        // celkovou hlasitost z nastavenÌ ¯eöÌ AudioListener.volume
        if (fadeInTime <= 0f) source.volume = volume;
        else source.volume = Mathf.MoveTowards(source.volume, volume, volume / fadeInTime * Time.unscaledDeltaTime);
    }

    private void CheckButtonClick()
    {
        var pointer = Pointer.current;
        if (clickSound == null || EventSystem.current == null || pointer == null) return;
        if (!pointer.press.wasPressedThisFrame) return;

        var data = new PointerEventData(EventSystem.current) { position = pointer.position.ReadValue() };
        hits.Clear();
        EventSystem.current.RaycastAll(data, hits);
        if (hits.Count == 0) return;

        // jen nejvrchnÏjöÌ prvek pod kurzorem
        var button = hits[0].gameObject.GetComponentInParent<Button>();
        if (button != null && button.IsInteractable())
            clickSource.PlayOneShot(clickSound, clickVolume);
    }
}