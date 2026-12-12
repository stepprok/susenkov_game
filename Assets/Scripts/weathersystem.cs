using System;
using System.Collections;
using UnityEngine;
using UnityEngine.Rendering;

public enum WeatherType { Clear, LightRain, Rain, Fog, Storm }

/// <summary>
/// Weather: clear / light rain / rain / fog / storm.
/// Dynamic sky, procedural clouds, lightning bolts, thunder, rain, fog, wind.
/// Put it on an empty GameObject (one per scene) next to the ClockSystem.
/// Use WeatherSystem.Instance.SetWeather(WeatherType.Storm) from other scripts.
/// </summary>
public class WeatherSystem : MonoBehaviour
{
    public static WeatherSystem Instance { get; private set; }

    [Serializable]
    public class Profile
    {
        public WeatherType type;

        [Header("Gameplay")]
        [Range(0f, 1f)] public float rain;
        [Tooltip("Fog density (Exponential Squared). 0 = no fog. 0.02 = thick.")]
        public float fogDensity;
        [Tooltip("1 = full light, lower = darker overcast.")]
        [Range(0.1f, 1f)] public float light = 1f;
        [Range(0f, 1f)] public float wind;
        public bool lightning;
        [Tooltip("Random chance weight when the weather changes by itself.")]
        public float chance = 1f;

        [Header("Sky")]
        public Color skyTint = new Color(0.5f, 0.5f, 0.5f);
        public Color groundColor = new Color(0.37f, 0.35f, 0.34f);
        public Color fogColor = new Color(0.7f, 0.78f, 0.88f);
        [Range(0.1f, 2f)] public float skyExposure = 1.2f;
        [Tooltip("0 = thin / dark sky, 1 = normal, 5 = very thick.")]
        [Range(0f, 5f)] public float atmosphere = 1f;

        [Header("Clouds")]
        [Range(0f, 1f)] public float cloudCoverage = 0.4f;
        [Tooltip("0 = white clouds, 1 = almost black.")]
        [Range(0f, 1f)] public float cloudDarkness = 0f;
        [Tooltip("Cloud drift speed in meters per second.")]
        public float cloudSpeed = 6f;
    }

    private static Profile[] DefaultProfiles()
    {
        return new[]
        {
            new Profile { type = WeatherType.Clear, rain = 0f, fogDensity = 0f, light = 1f, wind = 0.1f, lightning = false, chance = 4f,
                skyTint = new Color(0.5f, 0.5f, 0.5f), groundColor = new Color(0.37f, 0.35f, 0.34f), fogColor = new Color(0.7f, 0.78f, 0.88f),
                skyExposure = 1.3f, atmosphere = 1f, cloudCoverage = 0.35f, cloudDarkness = 0f, cloudSpeed = 4f },

            new Profile { type = WeatherType.LightRain, rain = 0.35f, fogDensity = 0.002f, light = 0.8f, wind = 0.25f, lightning = false, chance = 2f,
                skyTint = new Color(0.38f, 0.4f, 0.43f), groundColor = new Color(0.3f, 0.3f, 0.32f), fogColor = new Color(0.55f, 0.6f, 0.65f),
                skyExposure = 0.9f, atmosphere = 0.7f, cloudCoverage = 0.75f, cloudDarkness = 0.45f, cloudSpeed = 8f },

            new Profile { type = WeatherType.Rain, rain = 0.7f, fogDensity = 0.005f, light = 0.6f, wind = 0.5f, lightning = false, chance = 2f,
                skyTint = new Color(0.28f, 0.3f, 0.33f), groundColor = new Color(0.25f, 0.25f, 0.27f), fogColor = new Color(0.42f, 0.46f, 0.5f),
                skyExposure = 0.7f, atmosphere = 0.5f, cloudCoverage = 0.92f, cloudDarkness = 0.65f, cloudSpeed = 14f },

            new Profile { type = WeatherType.Fog, rain = 0f, fogDensity = 0.02f, light = 0.7f, wind = 0.05f, lightning = false, chance = 1.5f,
                skyTint = new Color(0.6f, 0.62f, 0.64f), groundColor = new Color(0.5f, 0.5f, 0.5f), fogColor = new Color(0.7f, 0.72f, 0.74f),
                skyExposure = 0.9f, atmosphere = 0.4f, cloudCoverage = 0.6f, cloudDarkness = 0.15f, cloudSpeed = 2f },

            new Profile { type = WeatherType.Storm, rain = 1f, fogDensity = 0.008f, light = 0.4f, wind = 1f, lightning = true, chance = 1f,
                skyTint = new Color(0.15f, 0.16f, 0.2f), groundColor = new Color(0.15f, 0.15f, 0.17f), fogColor = new Color(0.28f, 0.31f, 0.36f),
                skyExposure = 0.45f, atmosphere = 0.3f, cloudCoverage = 1f, cloudDarkness = 0.92f, cloudSpeed = 30f },
        };
    }

    [Header("State")]
    public WeatherType startWeather = WeatherType.Clear;
    [Tooltip("Seconds to blend from one weather to the next.")]
    public float transitionSeconds = 12f;

    [Header("Random changes")]
    [Tooltip("ZAPNUTO = počasí je pořád jen startWeather: žádné náhodné změny a nenačte se ani uložené počasí ze savu. Volání SetWeather() z kódu funguje dál.")]
    public bool lockWeather = false;
    public bool autoChange = true;
    [Tooltip("Real minutes before the weather changes by itself (random between min and max).")]
    public Vector2 changeEveryMinutes = new Vector2(3f, 8f);

    [Header("Weather types")]
    public Profile[] profiles = DefaultProfiles();

    [Header("Wind")]
    [Tooltip("Direction the wind blows (X, Z). Clouds and rain follow it.")]
    public Vector2 windDirection = new Vector2(1f, 0.3f);

    [Header("Rain")]
    [Tooltip("X = width, Z = depth of the rain area (Y is ignored).")]
    public Vector3 rainArea = new Vector3(14f, 1f, 14f);
    [Tooltip("Player (or camera) the rain follows. If empty, the script looks for the Player tag, then Camera.main.")]
    public Transform player;
    [Tooltip("Height above the player where raindrops spawn.")]
    public float rainSpawnHeight = 6f;
    public int maxRainPerSecond = 6000;
    public Color rainColor = new Color(0.8f, 0.85f, 1f, 0.35f);
    [Tooltip("Optional. If empty a simple default material is created. In a BUILD, assign one here (the default shader can be stripped).")]
    public Material rainMaterial;

    [Header("Fog")]
    public bool controlFog = true;
    [Tooltip("Turn OFF if your ClockSystem already colors the fog.")]
    public bool controlFogColor = true;

    [Header("Sky")]
    [Tooltip("Weather changes the skybox. Works best with a Skybox/Procedural material (it is created if the scene has no skybox).")]
    public bool controlSky = true;

    [Header("Clouds")]
    public bool controlClouds = true;
    [Tooltip("Optional. If empty Sprites/Default is used. In a BUILD, assign a material using that (or any unlit transparent) shader.")]
    public Material cloudMaterial;
    public float highCloudHeight = 260f;
    public float lowCloudHeight = 190f;

    [Header("Lightning (storm)")]
    public Vector2 secondsBetweenLightning = new Vector2(6f, 18f);
    public float boltMinDistance = 80f;
    public float boltMaxDistance = 450f;
    public bool visibleBolts = true;

    [Header("Audio (optional)")]
    public AudioClip rainLoop;
    [Range(0f, 1f)] public float rainVolume = 0.6f;
    public AudioClip windLoop;
    [Range(0f, 1f)] public float windVolume = 0.5f;
    public AudioClip[] thunderClips;

    public WeatherType Current { get; private set; }
    /// <summary>Current rain strength 0..1 (use it for gameplay, e.g. slippery ground).</summary>
    public float Rain01 => cur.rain;
    public float Wind01 => cur.wind;
    public bool IsRaining => cur.rain > 0.05f;
    public event Action<WeatherType> OnWeatherChanged;

    private struct Vals
    {
        public float rain, fog, light, wind, exposure, atmosphere, coverage, darkness, cloudSpeed;
        public Color skyTint, ground, fogColor;

        public static Vals Lerp(Vals a, Vals b, float k)
        {
            return new Vals
            {
                rain = Mathf.Lerp(a.rain, b.rain, k),
                fog = Mathf.Lerp(a.fog, b.fog, k),
                light = Mathf.Lerp(a.light, b.light, k),
                wind = Mathf.Lerp(a.wind, b.wind, k),
                exposure = Mathf.Lerp(a.exposure, b.exposure, k),
                atmosphere = Mathf.Lerp(a.atmosphere, b.atmosphere, k),
                coverage = Mathf.Lerp(a.coverage, b.coverage, k),
                darkness = Mathf.Lerp(a.darkness, b.darkness, k),
                cloudSpeed = Mathf.Lerp(a.cloudSpeed, b.cloudSpeed, k),
                skyTint = Color.Lerp(a.skyTint, b.skyTint, k),
                ground = Color.Lerp(a.ground, b.ground, k),
                fogColor = Color.Lerp(a.fogColor, b.fogColor, k),
            };
        }

        public static Vals From(Profile p)
        {
            return new Vals
            {
                rain = p.rain, fog = p.fogDensity, light = p.light, wind = p.wind,
                exposure = p.skyExposure, atmosphere = p.atmosphere,
                coverage = p.cloudCoverage, darkness = p.cloudDarkness, cloudSpeed = p.cloudSpeed,
                skyTint = p.skyTint, ground = p.groundColor, fogColor = p.fogColor,
            };
        }
    }

    private class CloudLayer
    {
        public Transform t;
        public Material mat;
        public float height, size, tiles, speedMul, alphaMul;
        public Vector2 scroll;
    }

    private Vals from, cur, target;
    private float blend = 1f, nextChange, nextLightning, flash, nextGi, nextSunSearch;
    private Profile targetProfile;

    private ParticleSystem rain;
    private Transform rainT;
    private AudioSource rainSrc, windSrc, thunderSrc;

    private Material skyMat;
    private CloudLayer[] layers;
    private LineRenderer bolt;
    private Light sun;
    private float sunHeight = 0.6f, daylight = 1f;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(this); return; }
        Instance = this;

        BuildRain();
        BuildSky();
        BuildClouds();
        BuildBolt();

        rainSrc = gameObject.AddComponent<AudioSource>();
        rainSrc.clip = rainLoop; rainSrc.loop = true; rainSrc.spatialBlend = 0f; rainSrc.volume = 0f; rainSrc.playOnAwake = false;
        windSrc = gameObject.AddComponent<AudioSource>();
        windSrc.clip = windLoop; windSrc.loop = true; windSrc.spatialBlend = 0f; windSrc.volume = 0f; windSrc.playOnAwake = false;
        thunderSrc = gameObject.AddComponent<AudioSource>();
        thunderSrc.spatialBlend = 0f; thunderSrc.playOnAwake = false;

        SetWeather(startWeather, true);
        ScheduleNextChange();
    }

    private void OnDestroy()
    {
        if (rainT != null) Destroy(rainT.gameObject);
        if (bolt != null) Destroy(bolt.gameObject);
        if (layers != null) foreach (var l in layers) if (l.t != null) Destroy(l.t.gameObject);
        if (skyMat != null) Destroy(skyMat);
        if (Instance == this) Instance = null;
        if (ClockSystem.Instance != null) { ClockSystem.Instance.LightMultiplier = 1f; ClockSystem.Instance.LightningFlash = 0f; }
    }

    private Profile Get(WeatherType t)
    {
        foreach (var p in profiles) if (p.type == t) return p;
        return profiles.Length > 0 ? profiles[0] : new Profile { type = t };
    }

    /// <summary>Change the weather. instant = no blending.</summary>
    public void SetWeather(WeatherType t, bool instant = false)
    {
        var p = Get(t);
        targetProfile = p;
        target = Vals.From(p);
        from = cur;
        blend = instant || transitionSeconds <= 0f ? 1f : 0f;
        if (blend >= 1f) cur = target;
        bool changed = Current != t;
        Current = t;
        nextLightning = UnityEngine.Random.Range(secondsBetweenLightning.x, secondsBetweenLightning.y) * 0.5f;
        if (changed) OnWeatherChanged?.Invoke(t);
    }

    /// <summary>Pro načtení savu: při lockWeather se uložené počasí ignoruje a zůstane startWeather.</summary>
    public void RestoreWeather(WeatherType t)
    {
        if (lockWeather) return;
        SetWeather(t, true);
    }

    private void ScheduleNextChange()
    {
        nextChange = Time.time + UnityEngine.Random.Range(changeEveryMinutes.x, changeEveryMinutes.y) * 60f;
    }

    private void PickRandomWeather()
    {
        float total = 0f;
        foreach (var p in profiles) if (p.type != Current) total += Mathf.Max(0f, p.chance);
        if (total <= 0f) return;
        float r = UnityEngine.Random.value * total;
        foreach (var p in profiles)
        {
            if (p.type == Current) continue;
            r -= Mathf.Max(0f, p.chance);
            if (r <= 0f) { SetWeather(p.type); return; }
        }
    }

    private void Update()
    {
        float dt = Time.deltaTime;

        if (autoChange && !lockWeather && Time.time >= nextChange) { PickRandomWeather(); ScheduleNextChange(); }

        if (blend < 1f)
        {
            blend = Mathf.Min(1f, blend + dt / Mathf.Max(0.01f, transitionSeconds));
            cur = Vals.Lerp(from, target, Mathf.SmoothStep(0f, 1f, blend));
        }

        if (targetProfile != null && targetProfile.lightning && cur.rain > 0.5f)
        {
            nextLightning -= dt;
            if (nextLightning <= 0f)
            {
                nextLightning = UnityEngine.Random.Range(secondsBetweenLightning.x, secondsBetweenLightning.y);
                StartCoroutine(Lightning());
            }
        }

        UpdateSun();
        ApplyRain();
        ApplyFog();
        ApplySky();
        ApplyClouds(dt);
        ApplyAudio();
        if (ClockSystem.Instance != null) ClockSystem.Instance.LightMultiplier = cur.light;
    }

    // ---------------------------------------------------------------- Helpers

    private Transform Anchor
    {
        get
        {
            if (Camera.main != null) return Camera.main.transform;
            return player;
        }
    }

    private void UpdateSun()
    {
        if (sun == null && Time.time >= nextSunSearch)
        {
            nextSunSearch = Time.time + 2f;
            sun = RenderSettings.sun;
            if (sun == null)
                foreach (var l in FindObjectsByType<Light>(FindObjectsSortMode.None))
                    if (l.type == LightType.Directional) { sun = l; break; }
        }
        sunHeight = sun != null ? Vector3.Dot(-sun.transform.forward, Vector3.up) : 0.6f;
        daylight = Mathf.Clamp01(sunHeight * 3f + 0.25f);
    }

    // ---------------------------------------------------------------- Rain

    private void BuildRain()
    {
        var go = new GameObject("Rain");
        go.transform.SetParent(null);
        rainT = go.transform;
        rain = go.AddComponent<ParticleSystem>();
        rain.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = rain.main;
        main.loop = true;
        main.playOnAwake = false;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = 0.5f;
        main.startSpeed = 28f;
        main.startSize = 0.03f;
        main.startColor = rainColor;
        main.maxParticles = 10000;

        var shape = rain.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(rainArea.x, rainArea.z, 0.1f);

        var em = rain.emission;
        em.rateOverTime = 0f;

        var r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Stretch;
        r.lengthScale = 3f;
        r.velocityScale = 0.02f;
        r.shadowCastingMode = ShadowCastingMode.Off;
        r.receiveShadows = false;
        r.sharedMaterial = rainMaterial != null ? rainMaterial : DefaultUnlitMaterial();

        rain.Play();
    }

    private static Material DefaultUnlitMaterial()
    {
        string[] shaders = { "Sprites/Default", "Particles/Standard Unlit", "Universal Render Pipeline/Particles/Unlit" };
        foreach (var n in shaders)
        {
            var sh = Shader.Find(n);
            if (sh != null) return new Material(sh);
        }
        Debug.LogWarning("WeatherSystem: no default unlit shader found - assign Rain / Cloud materials.");
        return null;
    }

    private void ApplyRain()
    {
        if (player == null)
        {
            var p = GameObject.FindWithTag("Player");
            if (p != null) player = p.transform;
            else if (Camera.main != null) player = Camera.main.transform;
        }
        if (player != null)
        {
            Vector2 wd = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : Vector2.right;
            float yaw = Mathf.Atan2(wd.x, wd.y) * Mathf.Rad2Deg;
            rainT.position = player.position + Vector3.up * rainSpawnHeight;
            rainT.rotation = Quaternion.Euler(0f, yaw, 0f) * Quaternion.Euler(90f - cur.wind * 18f, 0f, 0f);
        }

        var shape = rain.shape;
        shape.scale = new Vector3(rainArea.x, rainArea.z, 0.1f);

        var em = rain.emission;
        em.rateOverTime = maxRainPerSecond * cur.rain;
    }

    // ---------------------------------------------------------------- Fog

    private void ApplyFog()
    {
        if (!controlFog) return;
        bool on = cur.fog > 0.0001f;
        RenderSettings.fog = on;
        if (!on) return;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = cur.fog;
        if (controlFogColor)
        {
            Color c = cur.fogColor * Mathf.Lerp(0.04f, 1f, daylight);
            c = Color.Lerp(c, new Color(0.8f, 0.85f, 1f), flash * 0.4f);
            c.a = 1f;
            RenderSettings.fogColor = c;
        }
    }

    // ---------------------------------------------------------------- Sky

    private void BuildSky()
    {
        if (!controlSky) return;
        var src = RenderSettings.skybox;
        if (src == null)
        {
            var sh = Shader.Find("Skybox/Procedural");
            if (sh == null) { Debug.LogWarning("WeatherSystem: Skybox/Procedural not found, sky control disabled."); controlSky = false; return; }
            src = new Material(sh);
        }
        skyMat = new Material(src);
        RenderSettings.skybox = skyMat;
    }

    private void SetCol(string n, Color c) { if (skyMat.HasProperty(n)) skyMat.SetColor(n, c); }
    private void SetFlt(string n, float v) { if (skyMat.HasProperty(n)) skyMat.SetFloat(n, v); }

    /// <summary>True = obloha (skybox) je řízená tímhle skriptem, ClockSystem jí pak jas nenastavuje.</summary>
    public bool ControlsSky => controlSky && skyMat != null;

    private void ApplySky()
    {
        if (!controlSky || skyMat == null) return;

        // ClockSystem si mohl udělat vlastní kopii oblohy a nasadit ji místo naší
        if (RenderSettings.skybox != skyMat) RenderSettings.skybox = skyMat;

        // den/noc: jas z hodin (stejná křivka jako dřív v ClockSystem), bez hodin podle výšky slunce
        float day = ClockSystem.Instance != null ? ClockSystem.Instance.SkyDayFactor : daylight;
        float night = 1f - Mathf.Clamp01(day);

        // západ / východ slunce: slunce u obzoru -> oranžová obloha (mraky ji tlumí)
        float sunset = Mathf.Clamp01(1f - Mathf.Abs(sunHeight) * 4f) * (1f - cur.coverage * 0.6f);

        Color tint = cur.skyTint;
        tint = Color.Lerp(tint, new Color(0.75f, 0.42f, 0.28f), sunset * 0.6f);   // oranžový západ/východ
        tint = Color.Lerp(tint, new Color(0.08f, 0.1f, 0.22f), night);             // noc: tmavě modrá
        tint = Color.Lerp(tint, new Color(0.8f, 0.85f, 1f), flash * 0.6f);
        SetCol("_SkyTint", tint);
        SetCol("_Tint", tint);
        SetCol("_GroundColor", Color.Lerp(cur.ground, cur.ground * 0.05f, night));
        SetFlt("_Exposure", Mathf.Max(0.04f, cur.exposure * day) + flash * 1.5f);
        SetFlt("_AtmosphereThickness", cur.atmosphere + sunset * 0.8f);            // hustší atmosféra = červenější obzor
        SetFlt("_SunSize", 0.04f * (1f - Mathf.Clamp01(cur.coverage * 1.1f - 0.1f)));

        // refresh ambient light from the sky while it is changing
        bool changing = blend < 1f || flash > 0.01f;
        if (changing && Time.time >= nextGi && RenderSettings.ambientMode == AmbientMode.Skybox)
        {
            nextGi = Time.time + 1f;
            DynamicGI.UpdateEnvironment();
        }
    }

    // ---------------------------------------------------------------- Clouds

    private void BuildClouds()
    {
        if (!controlClouds) return;

        var high = MakeLayer("Clouds_High", highCloudHeight, 1400f, 3f, 1f, 0.8f, 11f);
        var low = MakeLayer("Clouds_Low", lowCloudHeight, 1400f, 2f, 1.7f, 1f, 73f);
        if (high == null || low == null) { controlClouds = false; return; }
        layers = new[] { high, low };
    }

    private CloudLayer MakeLayer(string name, float height, float size, float tiles, float speedMul, float alphaMul, float seed)
    {
        Material mat = cloudMaterial != null ? new Material(cloudMaterial) : DefaultUnlitMaterial();
        if (mat == null) return null;
        mat.mainTexture = MakeCloudTexture(256, seed);

        var go = new GameObject(name);
        go.transform.SetParent(null);
        go.AddComponent<MeshFilter>().sharedMesh = BuildDisc(size, 24, tiles);
        var mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        mr.receiveShadows = false;

        return new CloudLayer { t = go.transform, mat = mat, height = height, size = size, tiles = tiles, speedMul = speedMul, alphaMul = alphaMul };
    }

    // Grid mesh whose vertex alpha fades to 0 at the edge (soft horizon).
    private static Mesh BuildDisc(float size, int n, float tiles)
    {
        int vc = (n + 1) * (n + 1);
        var verts = new Vector3[vc];
        var uvs = new Vector2[vc];
        var cols = new Color[vc];
        var tris = new int[n * n * 6];

        for (int y = 0; y <= n; y++)
            for (int x = 0; x <= n; x++)
            {
                int i = y * (n + 1) + x;
                float fx = (float)x / n, fy = (float)y / n;
                verts[i] = new Vector3((fx - 0.5f) * size, 0f, (fy - 0.5f) * size);
                uvs[i] = new Vector2(fx * tiles, fy * tiles);
                float r = new Vector2(fx - 0.5f, fy - 0.5f).magnitude * 2f;
                cols[i] = new Color(1f, 1f, 1f, 1f - Mathf.SmoothStep(0.4f, 1f, r));
            }

        int t = 0;
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                int i = y * (n + 1) + x;
                tris[t++] = i; tris[t++] = i + n + 1; tris[t++] = i + 1;
                tris[t++] = i + 1; tris[t++] = i + n + 1; tris[t++] = i + n + 2;
            }

        var m = new Mesh { name = "CloudDisc" };
        m.vertices = verts; m.uv = uvs; m.colors = cols; m.triangles = tris;
        m.bounds = new Bounds(Vector3.zero, new Vector3(size, 100f, size));
        return m;
    }

    // Tileable fractal noise -> soft cloud texture (white, alpha = density).
    private static Texture2D MakeCloudTexture(int size, float seed)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true);
        tex.wrapMode = TextureWrapMode.Repeat;
        tex.filterMode = FilterMode.Bilinear;
        var px = new Color[size * size];

        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float u = (float)x / size, v = (float)y / size;
                float sum = 0f, amp = 0.5f, norm = 0f;
                for (int o = 0; o < 5; o++)
                {
                    float f = 4f * (1 << o);
                    sum += amp * TilePerlin(u * f, v * f, f, f, 200f + seed + o * 37f);
                    norm += amp;
                    amp *= 0.5f;
                }
                float n = sum / norm;
                float d = Mathf.SmoothStep(0.36f, 0.78f, n);
                float shade = Mathf.Lerp(1f, 0.7f, d * d);
                px[y * size + x] = new Color(shade, shade, shade, d);
            }

        tex.SetPixels(px);
        tex.Apply(true);
        return tex;
    }

    private static float TilePerlin(float x, float y, float w, float h, float off)
    {
        float a = Mathf.PerlinNoise(x + off, y + off);
        float b = Mathf.PerlinNoise(x - w + off, y + off);
        float c = Mathf.PerlinNoise(x - w + off, y - h + off);
        float d = Mathf.PerlinNoise(x + off, y - h + off);
        return (a * (w - x) * (h - y) + b * x * (h - y) + c * x * y + d * (w - x) * y) / (w * h);
    }

    private void ApplyClouds(float dt)
    {
        if (!controlClouds || layers == null) return;
        Transform a = Anchor;
        if (a == null) return;

        Vector2 wd = windDirection.sqrMagnitude > 0.001f ? windDirection.normalized : Vector2.right;

        // brightness: day / night, sunset glow, lightning flash
        float bright = Mathf.Lerp(0.06f, 1f, daylight);
        Color baseCol = Color.Lerp(Color.white, new Color(0.22f, 0.23f, 0.27f), cur.darkness) * bright;
        float sunset = Mathf.Clamp01(1f - Mathf.Abs(sunHeight) * 5f) * (1f - cur.darkness * 0.7f);
        baseCol = Color.Lerp(baseCol, new Color(1f, 0.5f, 0.28f) * Mathf.Max(bright, 0.35f), sunset * 0.65f);
        baseCol = Color.Lerp(baseCol, new Color(0.85f, 0.9f, 1f), flash * 0.7f);

        foreach (var l in layers)
        {
            float uvPerMeter = l.tiles / l.size;
            l.scroll += wd * (cur.cloudSpeed * l.speedMul * dt * uvPerMeter);

            l.t.position = new Vector3(a.position.x, a.position.y + l.height, a.position.z);
            // keep clouds fixed in the world while the quad follows the player
            Vector2 off = new Vector2(a.position.x, a.position.z) * uvPerMeter - l.scroll;
            l.mat.mainTextureOffset = off;

            Color c = baseCol;
            c.a = Mathf.Clamp01(cur.coverage * l.alphaMul);
            l.mat.color = c;
        }
    }

    // ---------------------------------------------------------------- Lightning bolt

    private void BuildBolt()
    {
        if (!visibleBolts) return;
        var mat = DefaultUnlitMaterial();
        if (mat == null) { visibleBolts = false; return; }
        mat.color = new Color(0.88f, 0.92f, 1f, 1f);

        var go = new GameObject("LightningBolt");
        go.transform.SetParent(null);
        bolt = go.AddComponent<LineRenderer>();
        bolt.sharedMaterial = mat;
        bolt.useWorldSpace = true;
        bolt.numCornerVertices = 2;
        bolt.shadowCastingMode = ShadowCastingMode.Off;
        bolt.receiveShadows = false;
        bolt.widthCurve = new AnimationCurve(new Keyframe(0f, 1f), new Keyframe(1f, 0.3f));
        bolt.enabled = false;
    }

    // builds a jagged bolt, returns distance from the player
    private float MakeBolt()
    {
        Transform a = Anchor;
        Vector3 c = a != null ? a.position : Vector3.zero;

        float dist = UnityEngine.Random.Range(boltMinDistance, boltMaxDistance);
        Vector2 d = UnityEngine.Random.insideUnitCircle.normalized * dist;
        Vector3 end = c + new Vector3(d.x, 0f, d.y);
        if (Physics.Raycast(end + Vector3.up * 1000f, Vector3.down, out RaycastHit hit, 2000f)) end = hit.point;
        else end.y = c.y;

        Vector3 start = new Vector3(end.x + UnityEngine.Random.Range(-40f, 40f), c.y + lowCloudHeight - 10f, end.z + UnityEngine.Random.Range(-40f, 40f));

        if (bolt != null)
        {
            int n = 24;
            bolt.positionCount = n;
            for (int i = 0; i < n; i++)
            {
                float t = i / (n - 1f);
                Vector3 p = Vector3.Lerp(start, end, t);
                float jitter = Mathf.Sin(t * Mathf.PI) * 14f;
                if (i > 0 && i < n - 1)
                    p += new Vector3(UnityEngine.Random.Range(-jitter, jitter), 0f, UnityEngine.Random.Range(-jitter, jitter));
                bolt.SetPosition(i, p);
            }
            bolt.widthMultiplier = Mathf.Lerp(0.8f, 5f, Mathf.InverseLerp(boltMinDistance, boltMaxDistance, dist));
        }
        return dist;
    }

    // ---------------------------------------------------------------- Audio + lightning

    private void ApplyAudio()
    {
        if (rainLoop != null)
        {
            rainSrc.volume = rainVolume * cur.rain;
            if (cur.rain > 0.02f && !rainSrc.isPlaying) rainSrc.Play();
            else if (cur.rain <= 0.02f && rainSrc.isPlaying) rainSrc.Stop();
        }
        if (windLoop != null)
        {
            windSrc.volume = windVolume * cur.wind;
            if (cur.wind > 0.05f && !windSrc.isPlaying) windSrc.Play();
            else if (cur.wind <= 0.05f && windSrc.isPlaying) windSrc.Stop();
        }
    }

    private void SetFlash(float v)
    {
        flash = v;
        if (ClockSystem.Instance != null) ClockSystem.Instance.LightningFlash = v;
    }

    private void SetBolt(bool on) { if (bolt != null) bolt.enabled = on && visibleBolts; }

    private IEnumerator Lightning()
    {
        float dist = MakeBolt();
        float power = Mathf.Lerp(1f, 0.45f, Mathf.InverseLerp(boltMinDistance, boltMaxDistance, dist));
        StartCoroutine(Thunder(dist));

        SetBolt(true);  SetFlash(power);
        yield return new WaitForSeconds(0.07f);
        SetBolt(false); SetFlash(0.2f * power);
        yield return new WaitForSeconds(0.06f);
        SetBolt(true);  SetFlash(0.9f * power);
        yield return new WaitForSeconds(0.08f);
        SetBolt(false);

        float t = 0f;
        while (t < 0.35f)
        {
            t += Time.deltaTime;
            SetFlash(Mathf.Lerp(0.9f * power, 0f, t / 0.35f));
            yield return null;
        }
        SetFlash(0f);
    }

    private IEnumerator Thunder(float dist)
    {
        yield return new WaitForSeconds(dist / 343f); // speed of sound
        if (thunderClips != null && thunderClips.Length > 0)
        {
            float vol = Mathf.Lerp(1f, 0.5f, Mathf.InverseLerp(boltMinDistance, boltMaxDistance, dist));
            thunderSrc.PlayOneShot(thunderClips[UnityEngine.Random.Range(0, thunderClips.Length)], vol);
        }
    }
}