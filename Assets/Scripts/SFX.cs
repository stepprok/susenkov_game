using UnityEngine;

/// <summary>Všechny zvukové efekty na jednom místě. Použití: SFX.Klik();</summary>
public class SFX : MonoBehaviour
{
    private static SFX instance;

    public AudioClip klik, nakupProdej, upgrade, skok, crouch, obycejnaSusenka;
    [Range(0f, 1f)] public float volume = 1f;

    private AudioSource source;

    private void Awake()
    {
        instance = this;
        source = gameObject.AddComponent<AudioSource>();
        source.playOnAwake = false;
        source.spatialBlend = 0f;
        source.ignoreListenerPause = true;   // hraje i v pozastavených menu
    }

    private static void Play(AudioClip clip)
    {
        if (instance != null && clip != null) instance.source.PlayOneShot(clip, instance.volume);
    }

    public static void Klik() => Play(instance != null ? instance.klik : null);
    public static void NakupProdej() => Play(instance != null ? instance.nakupProdej : null);
    public static void Upgrade() => Play(instance != null ? instance.upgrade : null);
    public static void Skok() => Play(instance != null ? instance.skok : null);
    public static void Crouch() => Play(instance != null ? instance.crouch : null);
    public static void Susenka() => Play(instance != null ? instance.obycejnaSusenka : null);
}