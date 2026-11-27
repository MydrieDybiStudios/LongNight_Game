using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>
/// Освещение кабинета и управление настольной лампой (мерцание и блэкаут на допросе).
/// </summary>
public class OfficeAtmosphere : MonoBehaviour
{
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    public static OfficeAtmosphere Instance { get; private set; }

    [Header("Освещение кабинета")]
    public Light deskLampLight;
    public Renderer lampShadeRenderer;
    public Renderer lampBulbRenderer;
    public Light ceilingLight;
    public Light directionalLight;

    [Header("Постобработка")]
    public Volume globalVolume;

    [Header("Мерцание лампы")]
    public float baseIntensity = 8.0f;
    public float flickerAmplitude = 0.22f;

    float seed;
    DirectiveCallManager directive;
    bool lampBlackout;
    float externalFlickerMul = 1f;
    Color baseShadeEmission = new Color(0.14f, 0.72f, 0.36f);
    Color baseBulbEmission = new Color(1.0f, 0.86f, 0.52f) * 2.0f;
    MaterialPropertyBlock mpb;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        mpb = new MaterialPropertyBlock();
    }

    void Start()
    {
        seed = Random.Range(0f, 50f);
        ApplyAtmosphericSetup();
        directive = FindFirstObjectByType<DirectiveCallManager>(FindObjectsInactive.Include);
    }

    /// <summary>Полностью гасит или включает настольный светильник (свет + эмиссия + гул лампы).</summary>
    public static void SetLampBlackout(bool blackout)
    {
        if (Instance == null) return;
        Instance.ApplyBlackout(blackout);
    }

    /// <summary>Множитель яркости светильника при резких мерцаниях во время допроса (0..1.3).</summary>
    public static void SetLampFlickerFactor(float factor)
    {
        if (Instance == null) return;
        Instance.externalFlickerMul = Mathf.Clamp(factor, 0f, 1.5f);
        Instance.UpdateLampVisuals(Instance.lampBlackout ? 0f : Instance.externalFlickerMul);
    }

    void ApplyBlackout(bool blackout)
    {
        lampBlackout = blackout;
        if (deskLampLight != null)
            deskLampLight.enabled = !blackout;
        SoundManager.SetLampHumActive(!blackout, blackout ? 0f : 1f);
        UpdateLampVisuals(blackout ? 0f : externalFlickerMul);
    }

    void UpdateLampVisuals(float factor)
    {
        if (mpb == null) mpb = new MaterialPropertyBlock();
        if (deskLampLight != null && !lampBlackout)
            deskLampLight.intensity = Mathf.Max(0f, baseIntensity * factor);

        if (lampShadeRenderer != null)
        {
            lampShadeRenderer.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionId, baseShadeEmission * Mathf.Clamp01(factor));
            lampShadeRenderer.SetPropertyBlock(mpb);
        }
        if (lampBulbRenderer != null)
        {
            lampBulbRenderer.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionId, baseBulbEmission * Mathf.Clamp01(factor));
            lampBulbRenderer.SetPropertyBlock(mpb);
        }
    }

    /// <summary>Восстанавливает исходное освещение кабинета, Ambient и постобработку.</summary>
    public void ApplyAtmosphericSetup()
    {
        FindLightsAndRenderers();
        DisableExtraPatchLights();
        ConfigureLights();
        ConfigureFogAndAmbient();
        ConfigurePostProcessing();
        UpdateLampVisuals(lampBlackout ? 0f : externalFlickerMul);
    }

    void FindLightsAndRenderers()
    {
        if (deskLampLight == null)
        {
            var go = GameObject.Find("LampLight");
            if (go != null) deskLampLight = go.GetComponent<Light>();
        }
        if (lampShadeRenderer == null)
        {
            var lamp = GameObject.Find("Lamp");
            if (lamp != null)
            {
                var sh = lamp.transform.Find("Shade");
                if (sh != null) lampShadeRenderer = sh.GetComponent<Renderer>();
                var bulb = lamp.transform.Find("Bulb");
                if (bulb != null) lampBulbRenderer = bulb.GetComponent<Renderer>();
            }
        }
        if (ceilingLight == null)
        {
            var go = GameObject.Find("CeilingLight");
            if (go != null) ceilingLight = go.GetComponent<Light>();
        }
        if (directionalLight == null)
        {
            var go = GameObject.Find("Directional Light");
            if (go != null) directionalLight = go.GetComponent<Light>();
        }
        if (globalVolume == null)
        {
            globalVolume = FindFirstObjectByType<Volume>(FindObjectsInactive.Include);
        }
    }

    static void DisableExtraPatchLights()
    {
        string[] extraNames =
        {
            "DeskWarmBounce", "BoardFillLight", "ArchiveFillLight",
            "CabinetReflectionProbe", "CoolRimLight", "LampDustMotes"
        };
        foreach (var n in extraNames)
        {
            var go = GameObject.Find(n);
            if (go != null && go.activeSelf) go.SetActive(false);
        }
    }

    void ConfigureLights()
    {
        if (directionalLight != null)
        {
            directionalLight.color = new Color(1.0f, 0.96f, 0.88f);
            directionalLight.intensity = 2.0f;
            directionalLight.shadows = LightShadows.Soft;
        }

        if (ceilingLight != null)
        {
            ceilingLight.type = LightType.Point;
            ceilingLight.transform.position = new Vector3(0f, 3.6f, 0.2f);
            ceilingLight.color = new Color(1.0f, 0.94f, 0.84f);
            ceilingLight.intensity = 14.0f;
            ceilingLight.range = 12.0f;
            ceilingLight.shadows = LightShadows.None;
        }

        if (deskLampLight != null)
        {
            deskLampLight.type = LightType.Point;
            deskLampLight.color = new Color(1.0f, 0.82f, 0.52f);
            deskLampLight.range = 5.5f;
            deskLampLight.shadows = LightShadows.None;
            if (deskLampLight.transform.parent != null &&
                (deskLampLight.transform.parent.name == "Lamp" || deskLampLight.transform.parent.name == "LampLights"))
            {
                deskLampLight.transform.localPosition = new Vector3(0.5f, 0.75f, -0.4f);
            }
            baseIntensity = 8.0f;
            deskLampLight.intensity = baseIntensity;
        }
    }

    static void ConfigureFogAndAmbient()
    {
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientSkyColor = new Color(0.212f, 0.227f, 0.259f);
        RenderSettings.ambientEquatorColor = new Color(0.114f, 0.125f, 0.133f);
        RenderSettings.ambientGroundColor = new Color(0.047f, 0.043f, 0.035f);
        RenderSettings.fog = false;
    }

    void ConfigurePostProcessing()
    {
        var mainCam = Camera.main;
        if (mainCam != null)
        {
            var urpCam = mainCam.GetUniversalAdditionalCameraData();
            if (urpCam != null) urpCam.renderPostProcessing = true;
        }

        if (globalVolume == null) return;
        globalVolume.isGlobal = true;
        globalVolume.priority = 1f;
        globalVolume.weight = 1f;

        VolumeProfile profile = Application.isPlaying ? globalVolume.profile : globalVolume.sharedProfile;
        if (profile == null) return;

        Tonemapping tone;
        if (profile.TryGet(out tone))
        {
            tone.active = true;
            tone.mode.Override(TonemappingMode.Neutral);
        }

        Bloom bloom;
        if (profile.TryGet(out bloom))
        {
            bloom.active = true;
            bloom.threshold.Override(0.9f);
            bloom.intensity.Override(0.25f);
            bloom.scatter.Override(0.7f);
        }

        Vignette vig;
        if (profile.TryGet(out vig))
        {
            vig.active = true;
            vig.intensity.Override(0.20f);
            vig.smoothness.Override(0.40f);
        }

        ColorAdjustments colorAdj;
        if (profile.TryGet(out colorAdj))
            colorAdj.active = false;
    }

    void Update()
    {
        if (deskLampLight == null || lampBlackout) return;
        float t = Time.unscaledTime;
        float n = Mathf.PerlinNoise(t * 2.2f + seed, seed) - 0.5f;
        float fast = Mathf.PerlinNoise(t * 14f, seed * 2f) - 0.5f;

        float amp = flickerAmplitude;
        if (directive != null && directive.IsRinging)
            amp *= 2.4f;

        float jitter = (baseIntensity + n * amp + fast * (amp * 0.35f)) * externalFlickerMul;
        deskLampLight.intensity = Mathf.Max(0.4f, jitter);
    }

    /// <summary>Создаёт мягкую процедурную виньетку по краям экрана (raycastTarget = false).</summary>
    public static UnityEngine.UI.Image CreateVignette(Transform canvas)
    {
        var existing = canvas.Find("NoirVignette");
        if (existing != null) return existing.GetComponent<UnityEngine.UI.Image>();

        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((r - 0.62f) / 0.72f);
                a = a * a * 0.12f;
                pixels[y * size + x] = new Color32(6, 7, 10, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();

        var sprite = Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f));
        var img = UIFactory.MakePanel("NoirVignette", canvas, Color.white);
        img.sprite = sprite;
        img.raycastTarget = false;
        img.maskable = false;
        img.transform.SetAsFirstSibling();
        return img;
    }
}
