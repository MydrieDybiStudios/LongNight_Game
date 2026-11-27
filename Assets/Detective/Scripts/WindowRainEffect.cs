using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Ночной дождь за окном на старте каждого дела (вероятность 30%).
/// </summary>
public class WindowRainEffect : MonoBehaviour
{
    public static WindowRainEffect Instance { get; private set; }

    [Header("Вероятность дождя на старте дела")]
    [Range(0f, 1f)] public float rainChance = 0.30f;

    [Header("Визуал и звук дождя по стеклу")]
    public ParticleSystem rainParticles;
    public Material rainMaterialOverride;
    public AudioSource rainAudioSource;
    [Tooltip("Зацикленный звук дождя, бьющегося о стекло (если пусто - используется мягкий процедурный звук)")]
    public AudioClip rainGlassClip;
    [Range(0f, 1f)] public float rainVolume = 0.26f;
    public Vector3 fallbackWindowPosition = new Vector3(-2.5f, 2.5f, 3.25f);

    public bool IsRaining { get; private set; }

    Texture2D runtimeDropTex;
    Material runtimeDropMat;
    AudioClip runtimeRainClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        EnsureSetup();
    }

    void OnDestroy()
    {
        if (runtimeDropMat != null) Destroy(runtimeDropMat);
        if (runtimeDropTex != null) Destroy(runtimeDropTex);
        if (runtimeRainClip != null) Destroy(runtimeRainClip);
    }

    /// <summary>Находит или создаёт компонент дождя и разыгрывает 30% шанс на старте дела.</summary>
    public static void EnsureAndRollForCase()
    {
        var eff = Instance != null ? Instance : FindFirstObjectByType<WindowRainEffect>(FindObjectsInactive.Include);
        if (eff == null)
        {
            var host = GameObject.Find("window");
            if (host == null) host = GameObject.Find("DeskScene");
            var go = new GameObject("WindowRainEffect");
            if (host != null) go.transform.SetParent(host.transform, false);
            eff = go.AddComponent<WindowRainEffect>();
        }
        eff.EnsureSetup();
        eff.RollForCaseStart();
    }

    public void EnsureSetup()
    {
        if (rainParticles == null)
        {
            var existing = transform.Find("RainParticles");
            if (existing != null) rainParticles = existing.GetComponent<ParticleSystem>();
        }
        if (rainParticles == null)
        {
            var psGo = new GameObject("RainParticles");
            psGo.transform.SetParent(transform, false);
            psGo.transform.position = ResolveWindowEmitPosition();
            rainParticles = psGo.AddComponent<ParticleSystem>();
        }

        ConfigureRainParticles(rainParticles);

        if (rainAudioSource == null)
        {
            rainAudioSource = GetComponent<AudioSource>();
            if (rainAudioSource == null) rainAudioSource = gameObject.AddComponent<AudioSource>();
        }
        rainAudioSource.playOnAwake = false;
        rainAudioSource.loop = true;
        rainAudioSource.spatialBlend = 0f;

        if (rainGlassClip == null)
        {
            if (runtimeRainClip == null) runtimeRainClip = CreateProceduralRainClip();
            rainAudioSource.clip = runtimeRainClip;
        }
        else
        {
            rainAudioSource.clip = rainGlassClip;
        }
    }

    Vector3 ResolveWindowEmitPosition()
    {
        var win = GameObject.Find("window");
        if (win != null)
        {
            var renderers = win.GetComponentsInChildren<Renderer>(true);
            if (renderers != null && renderers.Length > 0)
            {
                Bounds b = renderers[0].bounds;
                for (int i = 1; i < renderers.Length; i++)
                    if (renderers[i] != null) b.Encapsulate(renderers[i].bounds);
                return new Vector3(b.center.x, b.max.y + 0.35f, b.center.z + 0.18f);
            }
        }
        return fallbackWindowPosition;
    }

    void ConfigureRainParticles(ParticleSystem ps)
    {
        if (ps == null) return;

        var main = ps.main;
        main.loop = true;
        main.playOnAwake = false;
        main.useUnscaledTime = true;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.42f, 0.72f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(0.4f, 0.8f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.018f, 0.030f);
        main.gravityModifier = 0f;
        main.maxParticles = 320;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 160f;

        var shape = ps.shape;
        shape.enabled = true;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(2.4f, 0.3f, 0.45f);

        // Косой ночной ливень за стеклом
        var vel = ps.velocityOverLifetime;
        vel.enabled = true;
        vel.space = ParticleSystemSimulationSpace.World;
        vel.x = new ParticleSystem.MinMaxCurve(1.4f, 2.2f);
        vel.y = new ParticleSystem.MinMaxCurve(-9.0f, -7.2f);
        vel.z = new ParticleSystem.MinMaxCurve(-0.3f, 0.1f);

        var pr = ps.GetComponent<ParticleSystemRenderer>();
        if (pr != null)
        {
            pr.renderMode = ParticleSystemRenderMode.Stretch;
            pr.velocityScale = 0.065f;
            pr.lengthScale = 5.5f;
            pr.shadowCastingMode = ShadowCastingMode.Off;
            pr.receiveShadows = false;

            if (rainMaterialOverride != null)
            {
                pr.sharedMaterial = rainMaterialOverride;
            }
            else if (Application.isPlaying)
            {
                if (runtimeDropTex == null) runtimeDropTex = CreateSoftDropTexture(32);
                if (runtimeDropMat == null) runtimeDropMat = CreateProceduralDropMaterial(runtimeDropTex);
                pr.sharedMaterial = runtimeDropMat;
            }
        }
    }

    static Texture2D CreateSoftDropTexture(int size = 32)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = "RainDropPuff";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;

        var pixels = new Color32[size * size];
        float half = (size - 1) * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x - half) / half;
                float dy = (y - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float t = Mathf.Clamp01(1f - r);
                float alpha = t * t * (3f - 2f * t);
                pixels[y * size + x] = new Color32(255, 252, 245, (byte)Mathf.RoundToInt(Mathf.Clamp01(alpha) * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }

    static Material CreateProceduralDropMaterial(Texture2D dropTexture)
    {
        var shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Particles/Standard Unlit");
        if (shader == null) shader = Shader.Find("Sprites/Default");
        var mat = new Material(shader);
        mat.name = "RainDropRuntime";
        mat.mainTexture = dropTexture;
        if (mat.HasProperty("_BaseMap")) mat.SetTexture("_BaseMap", dropTexture);
        if (mat.HasProperty("_Color")) mat.SetColor("_Color", Color.white);
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", Color.white);
        if (mat.HasProperty("_Surface"))
        {
            mat.SetFloat("_Surface", 1f);
            mat.SetFloat("_Blend", 0f);
            mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            mat.SetFloat("_ZWrite", 0f);
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.renderQueue = (int)RenderQueue.Transparent;
        }
        return mat;
    }

    /// <summary>Разыгрывает 30% шанс дождя и включает/выключает частицы и звук стекла.</summary>
    public void RollForCaseStart()
    {
        EnsureSetup();
        IsRaining = Random.value <= Mathf.Clamp01(rainChance);
        ApplyRainState();
    }

    float rainFade;

    void ApplyRainState()
    {
        if (rainParticles != null)
        {
            if (IsRaining)
            {
                rainParticles.gameObject.SetActive(true);
                if (!rainParticles.isPlaying) rainParticles.Play();
            }
            else
            {
                rainParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        if (rainAudioSource != null)
        {
            if (IsRaining && rainAudioSource.clip != null)
            {
                rainFade = 0f;
                rainAudioSource.volume = 0f;
                if (!rainAudioSource.isPlaying) rainAudioSource.Play();
            }
            else
            {
                rainFade = 0f;
                rainAudioSource.Stop();
            }
        }
    }

    void Update()
    {
        if (rainAudioSource == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (IsRaining && rainAudioSource.isPlaying)
        {
            rainFade = Mathf.MoveTowards(rainFade, 1f, dt / 0.85f);
            rainAudioSource.volume = rainVolume * rainFade * SoundManager.AmbientEffectiveVolume;
        }
    }

    static AudioClip CreateProceduralRainClip()
    {
        const int sr = 22050;
        const float secs = 4.0f;
        int len = Mathf.RoundToInt(sr * secs);
        var data = new float[len];

        uint rng = 948213u;
        float NextRand()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return ((rng & 0xFFFF) / 32767.5f) - 1f;
        }

        // Фильтрованный розовый и коричневый шум для мягкого звука дождя за стеклом
        float b0 = 0f, b1 = 0f, b2 = 0f, b3 = 0f, b4 = 0f, b5 = 0f, b6 = 0f;
        float lp1 = 0f, lp2 = 0f, brown = 0f, dropBp = 0f, dropLp = 0f;
        float dropEnv = 0f;

        for (int i = 0; i < len; i++)
        {
            float w = NextRand();
            b0 = 0.99886f * b0 + w * 0.0555179f;
            b1 = 0.99332f * b1 + w * 0.0750759f;
            b2 = 0.96900f * b2 + w * 0.1538520f;
            b3 = 0.86650f * b3 + w * 0.3104856f;
            b4 = 0.55000f * b4 + w * 0.5329522f;
            b5 = -0.7616f * b5 - w * 0.0168980f;
            float pink = (b0 + b1 + b2 + b3 + b4 + b5 + b6 + w * 0.5362f) * 0.11f;
            b6 = w * 0.115926f;

            brown = (brown + 0.03f * w) / 1.03f;
            lp1 = lp1 * 0.68f + pink * 0.32f;
            lp2 = lp2 * 0.92f + lp1 * 0.08f;
            float hush = (lp1 - lp2 * 0.45f) * 0.40f + brown * 0.28f;

            if (dropEnv < 0.002f && Mathf.Abs(NextRand()) > 0.9975f)
                dropEnv = 0.12f + 0.08f * Mathf.Abs(NextRand());

            dropBp = dropBp * 0.72f + pink * 0.28f;
            dropLp = dropLp * 0.88f + dropBp * 0.12f;
            float tap = (dropBp - dropLp) * dropEnv * 1.4f;
            dropEnv *= 0.985f;

            float swell = 0.88f + 0.12f * Mathf.Cos((i / (float)len) * Mathf.PI * 2f);
            data[i] = Mathf.Clamp((hush + tap) * swell, -0.38f, 0.38f);
        }

        int fade = Mathf.RoundToInt(0.45f * sr);
        for (int i = 0; i < fade; i++)
        {
            float k = 0.5f - 0.5f * Mathf.Cos((i / (float)fade) * Mathf.PI);
            float mixed = Mathf.Lerp(data[len - fade + i], data[i], k);
            data[i] = mixed;
            data[len - fade + i] = mixed;
        }

        var clip = AudioClip.Create("ProceduralWindowRain", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
