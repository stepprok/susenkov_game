using UnityEngine;

/// <summary>Prolíná ambience mìsta a parku a v pozadí hraje chill hudbu.</summary>
public class GameAudio : MonoBehaviour
{
    [Header("Hráè a parky")]
    public Transform player;
    [Tooltip("Nepovinné ruèní parky (Box Collider s Is Trigger).")]
    public BoxCollider[] parkZones;

    [Header("Automatické rozpoznání podle domù")]
    [Tooltip("Vrstva, na které jsou domy.")]
    public LayerMask buildingLayers;
    public float checkRadius = 30f;
    [Tooltip("Když je v okruhu nejvýš tolik domù, hraje park.")]
    public int maxBuildingsForPark = 2;

    private readonly Collider[] found = new Collider[512];
    private float nextCheck;
    private bool fewBuildings;

    [Header("Ambience")]
    public AudioClip cityAmbience;
    public AudioClip parkAmbience;
    [Range(0f, 1f)] public float ambienceVolume = 0.5f;
    [Tooltip("Délka prolnutí v sekundách.")]
    public float fadeTime = 3f;

    [Header("Hudba")]
    public AudioClip[] music;
    [Range(0f, 1f)] public float musicVolume = 0.25f;

    private AudioSource city, park, song;
    private int lastSong = -1;

    private void Start()
    {
        if (player == null)
        {
            var p = GameObject.FindGameObjectWithTag("Player");
            if (p != null) player = p.transform;
        }
        city = NewSource(cityAmbience, true);
        park = NewSource(parkAmbience, true);
        song = NewSource(null, false);
        song.volume = musicVolume;
    }

    private AudioSource NewSource(AudioClip clip, bool loop)
    {
        var s = gameObject.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        s.volume = 0f;
        if (clip != null) s.Play();
        return s;
    }

    private void Update()
    {
        // domy se poèítají jen 2x za sekundu kvùli výkonu
        if (Time.time >= nextCheck)
        {
            nextCheck = Time.time + 0.5f;
            CheckBuildings();
        }
        bool inPark = IsInPark() || fewBuildings;
        float step = ambienceVolume / Mathf.Max(0.01f, fadeTime) * Time.deltaTime;
        city.volume = Mathf.MoveTowards(city.volume, inPark ? 0f : ambienceVolume, step);
        park.volume = Mathf.MoveTowards(park.volume, inPark ? ambienceVolume : 0f, step);

        song.volume = musicVolume;
        // pøi ztrátì fokusu isPlaying vrací false, proto kontrola isFocused
        if (Application.isFocused && !AudioListener.pause && !song.isPlaying) PlayNextSong();
    }

    private void CheckBuildings()
    {
        // bez nastavené vrstvy se automatika nepoužije
        if (player == null || buildingLayers.value == 0) { fewBuildings = false; return; }

        int hits = Physics.OverlapSphereNonAlloc(player.position, checkRadius, found,
            buildingLayers, QueryTriggerInteraction.Ignore);

        // dùm s více collidery se poèítá jednou (podle nejvyššího objektu na stejné vrstvì)
        var houses = new System.Collections.Generic.HashSet<Transform>();
        for (int i = 0; i < hits; i++)
        {
            var t = found[i].transform;
            while (t.parent != null && (buildingLayers.value & (1 << t.parent.gameObject.layer)) != 0)
                t = t.parent;
            houses.Add(t);
        }

        // rezerva jednoho domu, aby se zvuk na hranici nepøepínal sem a tam
        int limit = fewBuildings ? maxBuildingsForPark + 1 : maxBuildingsForPark;
        fewBuildings = houses.Count <= limit;
    }

    private bool IsInPark()
    {
        if (player == null || parkZones == null) return false;
        foreach (var zone in parkZones)
        {
            // ClosestPoint vrátí stejný bod, když je hráè uvnitø (funguje i s otoèeným boxem)
            if (zone != null && (zone.ClosestPoint(player.position) - player.position).sqrMagnitude < 0.0001f)
                return true;
        }
        return false;
    }

    private void PlayNextSong()
    {
        if (music == null || music.Length == 0) return;

        int next = Random.Range(0, music.Length);
        if (music.Length > 1 && next == lastSong) next = (next + 1) % music.Length;
        lastSong = next;

        song.clip = music[next];
        song.Play();
    }
}