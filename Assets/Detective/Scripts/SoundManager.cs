using System;
using System.Collections.Generic;
using UnityEngine;

public enum Sfx
{
    Click,
    Type,
    Paper,
    PaperHover,
    Fact,
    Contradiction,
    Ring,
    PhoneUrgentRing,
    PhonePickup,
    PhoneHangup,
    Win,
    Lose,
    Wrong,
    Stamp,
    StampWindup,
    CarriageReturn,
    DoorKnock,
    DoorCreak,
    Footsteps,
    LampClick,
    Heartbeat,
    NewspaperSpin,
    CensorPencil,
    ToolSwitch,
    DeskSlam,
    DeskRattle,
    EvidenceDrop,
    TeaClink,
    UvHum,
    DialSpin,
    ArchiveSlide,
    ThreadStretch
}

/// <summary>
/// Набор пользовательских аудиоклипов в Инспекторе (SoundManager -> Custom Clips).
/// Реальные .wav/.ogg слоты имеют приоритет над процедурными фоллбэками.
/// </summary>
[Serializable]
public class SoundBank
{
    [Header("Интерфейс и бумага")]
    public AudioClip click;
    public AudioClip type;
    public AudioClip carriageReturn;
    public AudioClip paper;
    public AudioClip paperHover;
    public AudioClip toolSwitch;
    public AudioClip evidenceDrop;
    public AudioClip teaClink;
    public AudioClip uvHum;

    [Header("События следствия")]
    public AudioClip fact;
    public AudioClip contradiction;
    public AudioClip wrong;
    public AudioClip win;
    public AudioClip lose;
    public AudioClip threadStretch;

    [Header("Телефон и картотека")]
    public AudioClip ring;
    public AudioClip phoneUrgentRing;
    public AudioClip phonePickup;
    public AudioClip phoneHangup;
    public AudioClip dialSpin;
    public AudioClip archiveSlide;

    [Header("Допрос и сцена ввода")]
    public AudioClip doorKnock;
    public AudioClip doorCreak;
    public AudioClip footsteps;
    public AudioClip lampClick;
    public AudioClip heartbeat;
    public AudioClip deskSlam;
    public AudioClip deskRattle;
    public AudioClip clockTick;

    [Header("Штамп и газета")]
    public AudioClip stampWindup;
    public AudioClip stamp;
    public AudioClip newspaperSpin;
    public AudioClip censorPencil;

    [Header("Атмосфера кабинета 1988")]
    public AudioClip officeAmbient;
    public AudioClip lampHum;
    public AudioClip basementVentilation;
    public AudioClip distantPipes;
    public AudioClip uvLoop;

    public AudioClip Get(Sfx sfx)
    {
        switch (sfx)
        {
            case Sfx.Click: return click;
            case Sfx.Type: return type;
            case Sfx.Paper: return paper;
            case Sfx.PaperHover: return paperHover;
            case Sfx.Fact: return fact;
            case Sfx.Contradiction: return contradiction;
            case Sfx.Ring: return ring;
            case Sfx.PhoneUrgentRing: return phoneUrgentRing;
            case Sfx.PhonePickup: return phonePickup;
            case Sfx.PhoneHangup: return phoneHangup;
            case Sfx.Win: return win;
            case Sfx.Lose: return lose;
            case Sfx.Wrong: return wrong;
            case Sfx.Stamp: return stamp;
            case Sfx.StampWindup: return stampWindup;
            case Sfx.CarriageReturn: return carriageReturn;
            case Sfx.DoorKnock: return doorKnock;
            case Sfx.DoorCreak: return doorCreak;
            case Sfx.Footsteps: return footsteps;
            case Sfx.LampClick: return lampClick;
            case Sfx.Heartbeat: return heartbeat;
            case Sfx.NewspaperSpin: return newspaperSpin;
            case Sfx.CensorPencil: return censorPencil;
            case Sfx.ToolSwitch: return toolSwitch;
            case Sfx.DeskSlam: return deskSlam;
            case Sfx.DeskRattle: return deskRattle;
            case Sfx.EvidenceDrop: return evidenceDrop;
            case Sfx.TeaClink: return teaClink;
            case Sfx.UvHum: return uvHum;
            case Sfx.DialSpin: return dialSpin;
            case Sfx.ArchiveSlide: return archiveSlide;
            case Sfx.ThreadStretch: return threadStretch;
            default: return null;
        }
    }
}

/// <summary>
/// Трёхканальный аудиомикшер с плавными переходами и процедурными фоллбэками.
/// </summary>
public class SoundManager : MonoBehaviour
{
    const int Rate = 44100;
    const float Tau = Mathf.PI * 2f;

    static SoundManager instance;

    [Header("Пользовательские звуки (приоритет над процедурным фоллбэком)")]
    public SoundBank customClips = new SoundBank();

    [Header("Микшер атмосферного эмбиента")]
    [Range(0f, 0.6f)] public float officeAmbientVolume = 0.085f;
    [Range(0f, 0.5f)] public float lampHumVolume = 0.010f;
    [Range(0f, 0.5f)] public float ventilationVolume = 0.048f;
    [Range(0f, 0.6f)] public float distantPipesVolume = 0.10f;
    [Range(0f, 0.4f)] public float clockIdleVolume = 0.022f;
    [Range(0f, 0.4f)] public float clockInterrogationVolume = 0.092f;
    [Range(0f, 0.3f)] public float uvLoopVolume = 0.012f;
    [Tooltip("Интервал редких фоновых звуков труб подвала (секунды)")]
    public Vector2 pipesIntervalRange = new Vector2(16f, 28f);

    AudioSource sfxSource;
    AudioSource uiSource;
    AudioSource typeSource;
    AudioSource ambientSource;
    AudioSource lampHumSource;
    AudioSource ventilationSource;
    AudioSource clockTickSource;
    AudioSource uvLoopSource;

    AudioClip pipesClip;
    float nextPipeAt = 12f;
    bool lampHumActive = true;
    float lampHumTargetLevel = 1f;
    float lampHumFade = 1f;

    bool ambientStarted;
    float ambientMasterFade;

    bool interrogationDucked;
    float interrogationDuck = 1f;

    bool uvLoopActive;
    float uvLoopFade;

    readonly Dictionary<Sfx, AudioClip[]> synthPools = new Dictionary<Sfx, AudioClip[]>();
    readonly Dictionary<Sfx, int> lastPoolIndex = new Dictionary<Sfx, int>();
    readonly System.Random noise = new System.Random(1988);
    float pink0, pink1, pink2, pink3, pink4, pink5, pink6;
    float brownState;
    bool initialized;

    struct Biquad
    {
        float b0, b1, b2, a1, a2, z1, z2;

        public static Biquad LowPass(float cutoffHz, float q = 0.707f)
        {
            float w = Tau * Mathf.Clamp(cutoffHz, 40f, Rate * 0.45f) / Rate;
            float cosW = Mathf.Cos(w);
            float alpha = Mathf.Sin(w) / (2f * Mathf.Clamp(q, 0.25f, 1.8f));
            float norm = 1f / (1f + alpha);
            return new Biquad
            {
                b0 = (1f - cosW) * 0.5f * norm,
                b1 = (1f - cosW) * norm,
                b2 = (1f - cosW) * 0.5f * norm,
                a1 = (-2f * cosW) * norm,
                a2 = (1f - alpha) * norm
            };
        }

        public static Biquad HighPass(float cutoffHz, float q = 0.707f)
        {
            float w = Tau * Mathf.Clamp(cutoffHz, 30f, Rate * 0.45f) / Rate;
            float cosW = Mathf.Cos(w);
            float alpha = Mathf.Sin(w) / (2f * Mathf.Clamp(q, 0.25f, 1.8f));
            float norm = 1f / (1f + alpha);
            return new Biquad
            {
                b0 = (1f + cosW) * 0.5f * norm,
                b1 = -(1f + cosW) * norm,
                b2 = (1f + cosW) * 0.5f * norm,
                a1 = (-2f * cosW) * norm,
                a2 = (1f - alpha) * norm
            };
        }

        public static Biquad BandPass(float centerHz, float q = 1.2f)
        {
            float w = Tau * Mathf.Clamp(centerHz, 40f, Rate * 0.45f) / Rate;
            float cosW = Mathf.Cos(w);
            float alpha = Mathf.Sin(w) / (2f * Mathf.Clamp(q, 0.25f, 1.8f));
            float norm = 1f / (1f + alpha);
            return new Biquad
            {
                b0 = alpha * norm,
                b1 = 0f,
                b2 = -alpha * norm,
                a1 = (-2f * cosW) * norm,
                a2 = (1f - alpha) * norm
            };
        }

        public float Step(float x)
        {
            float y = b0 * x + z1;
            z1 = b1 * x - a1 * y + z2;
            z2 = b2 * x - a2 * y;
            return y;
        }
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        instance = null;
    }

    public static SoundManager Instance
    {
        get
        {
            if (instance == null)
            {
                instance = FindFirstObjectByType<SoundManager>();
                if (instance == null)
                {
                    var go = new GameObject("SoundManager");
                    DontDestroyOnLoad(go);
                    instance = go.AddComponent<SoundManager>();
                }
            }
            if (!instance.initialized) instance.Init();
            return instance;
        }
    }

    void Awake()
    {
        if (instance != null && instance != this)
        {
            Destroy(gameObject);
            return;
        }
        instance = this;
        if (transform.parent == null) DontDestroyOnLoad(gameObject);
        Init();
    }

    public static float Volume
    {
        get { return GameSettings.MasterVolume; }
        set
        {
            GameSettings.MasterVolume = value;
            ApplyVolumes();
        }
    }

    public static float InterrogationDuckFactor
    {
        get { return instance != null ? instance.interrogationDuck : 1f; }
    }

    public static float EffectsEffectiveVolume
    {
        get { return GameSettings.EffectsVolume; }
    }

    public static float AmbientEffectiveVolume
    {
        get { return GameSettings.EffectsVolume * InterrogationDuckFactor; }
    }

    public static float UiEffectiveVolume
    {
        get { return GameSettings.UiVolume; }
    }

    public static void ApplyVolumes()
    {
        AudioListener.volume = GameSettings.MasterVolume;
        if (instance != null && instance.initialized)
        {
            if (instance.typeSource != null)
                instance.typeSource.volume = 0.45f * GameSettings.UiVolume;
            if (instance.uiSource != null)
                instance.uiSource.volume = GameSettings.UiVolume;
            if (instance.sfxSource != null)
                instance.sfxSource.volume = GameSettings.EffectsVolume;
        }
    }

    public static void EnsureStarted()
    {
        var m = Instance;
        m.ambientStarted = true;
        if (m.ambientSource != null && !m.ambientSource.isPlaying && m.ambientSource.clip != null)
            m.ambientSource.Play();
        if (m.lampHumSource != null && !m.lampHumSource.isPlaying && m.lampHumSource.clip != null)
            m.lampHumSource.Play();
        if (m.ventilationSource != null && !m.ventilationSource.isPlaying && m.ventilationSource.clip != null)
            m.ventilationSource.Play();
        if (m.clockTickSource != null && !m.clockTickSource.isPlaying && m.clockTickSource.clip != null)
            m.clockTickSource.Play();
        ApplyVolumes();
    }

    public static void SetLampHumActive(bool on, float level = 1f)
    {
        var m = Instance;
        if (m == null) return;
        m.lampHumActive = on;
        m.lampHumTargetLevel = Mathf.Clamp01(level);
    }

    public static void SetInterrogationDuck(bool active)
    {
        var m = Instance;
        if (m == null) return;
        m.interrogationDucked = active;
    }

    public static void SetUvLoopActive(bool active)
    {
        var m = Instance;
        if (m == null) return;
        m.uvLoopActive = active;
        if (active && m.uvLoopSource != null && m.uvLoopSource.clip != null && !m.uvLoopSource.isPlaying)
            m.uvLoopSource.Play();
    }

    static bool IsUiCategory(Sfx sfx)
    {
        switch (sfx)
        {
            case Sfx.Click:
            case Sfx.Type:
            case Sfx.CarriageReturn:
            case Sfx.Paper:
            case Sfx.PaperHover:
            case Sfx.ToolSwitch:
            case Sfx.Fact:
            case Sfx.Contradiction:
            case Sfx.Wrong:
            case Sfx.Win:
            case Sfx.Lose:
            case Sfx.CensorPencil:
                return true;
            default:
                return false;
        }
    }

    public static void Play(Sfx sfx, float volume = 1f)
    {
        var m = Instance;
        AudioClip clip = m.ResolveClip(sfx);
        if (clip == null) return;

        float jitterVol = 0.90f + (float)m.noise.NextDouble() * 0.16f;
        float v = Mathf.Clamp01(volume * jitterVol);
        float naturalPitch = 0.90f + (float)m.noise.NextDouble() * 0.20f;

        if (sfx == Sfx.Type)
        {
            m.typeSource.volume = 0.45f * GameSettings.UiVolume;
            m.typeSource.pitch = naturalPitch;
            m.typeSource.PlayOneShot(clip, v);
            return;
        }

        bool isUi = IsUiCategory(sfx);
        AudioSource src = isUi ? m.uiSource : m.sfxSource;
        src.volume = isUi ? GameSettings.UiVolume : GameSettings.EffectsVolume;
        src.pitch = naturalPitch;
        src.PlayOneShot(clip, v);
    }

    public static void PlayClip(AudioClip clip, float volume = 1f, float pitchJitter = 0.10f, bool uiChannel = false)
    {
        if (clip == null) return;
        var m = Instance;
        if (m == null) return;
        AudioSource src = uiChannel ? m.uiSource : m.sfxSource;
        if (src == null) return;
        src.volume = uiChannel ? GameSettings.UiVolume : GameSettings.EffectsVolume;
        src.pitch = pitchJitter > 0.0001f
            ? 1f + ((float)m.noise.NextDouble() * 2f - 1f) * pitchJitter
            : 1f;
        src.PlayOneShot(clip, Mathf.Clamp01(volume));
    }

    void Update()
    {
        if (!initialized) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float t = Time.unscaledTime;

        AudioListener.volume = GameSettings.MasterVolume;

        if (ambientStarted)
            ambientMasterFade = Mathf.MoveTowards(ambientMasterFade, 1f, dt / 1.25f);

        float targetDuck = interrogationDucked ? 0.28f : 1f;
        interrogationDuck = Mathf.MoveTowards(interrogationDuck, targetDuck, dt / 0.85f);

        float targetLamp = lampHumActive ? lampHumTargetLevel : 0f;
        lampHumFade = Mathf.MoveTowards(lampHumFade, targetLamp, dt / 0.28f);

        float targetUv = uvLoopActive ? 1f : 0f;
        uvLoopFade = Mathf.MoveTowards(uvLoopFade, targetUv, dt / 0.18f);

        float effects = GameSettings.EffectsVolume;
        float bgGain = effects * ambientMasterFade * interrogationDuck;

        if (ambientSource != null)
            ambientSource.volume = officeAmbientVolume * bgGain;

        if (ventilationSource != null)
        {
            float breathe = 0.88f + 0.12f * Mathf.Cos(t * 0.30f);
            ventilationSource.volume = ventilationVolume * breathe * bgGain;
        }

        if (lampHumSource != null)
            lampHumSource.volume = lampHumVolume * lampHumFade * effects * ambientMasterFade;

        if (clockTickSource != null)
        {
            float tensionT = Mathf.InverseLerp(1f, 0.28f, interrogationDuck);
            float tickVol = Mathf.Lerp(clockIdleVolume, clockInterrogationVolume, tensionT);
            clockTickSource.volume = tickVol * effects * ambientMasterFade;
        }

        if (uvLoopSource != null)
        {
            uvLoopSource.volume = uvLoopVolume * uvLoopFade * effects;
            if (!uvLoopActive && uvLoopFade <= 0.001f && uvLoopSource.isPlaying)
                uvLoopSource.Pause();
        }

        if (pipesClip != null && distantPipesVolume > 0.001f && t >= nextPipeAt)
        {
            nextPipeAt = t + Mathf.Lerp(pipesIntervalRange.x, pipesIntervalRange.y, (float)noise.NextDouble());
            if (sfxSource != null && ambientStarted)
            {
                sfxSource.volume = effects;
                sfxSource.pitch = 0.90f + (float)noise.NextDouble() * 0.20f;
                sfxSource.PlayOneShot(pipesClip, distantPipesVolume * interrogationDuck);
            }
        }
    }

    AudioClip ResolveClip(Sfx sfx)
    {
        if (customClips != null)
        {
            var custom = customClips.Get(sfx);
            if (custom != null) return custom;
        }
        AudioClip[] pool;
        if (!synthPools.TryGetValue(sfx, out pool) || pool == null || pool.Length == 0)
            return null;
        if (pool.Length == 1) return pool[0];

        int prev = lastPoolIndex.TryGetValue(sfx, out prev) ? prev : -1;
        int next = noise.Next(pool.Length);
        if (next == prev) next = (next + 1 + noise.Next(pool.Length - 1)) % pool.Length;
        lastPoolIndex[sfx] = next;
        return pool[next];
    }

    void SetSingle(Sfx sfx, AudioClip clip)
    {
        synthPools[sfx] = new[] { clip };
    }

    void Init()
    {
        if (initialized) return;
        initialized = true;
        GameSettings.EnsureLoaded();

        sfxSource = gameObject.AddComponent<AudioSource>();
        sfxSource.playOnAwake = false;

        uiSource = gameObject.AddComponent<AudioSource>();
        uiSource.playOnAwake = false;

        typeSource = gameObject.AddComponent<AudioSource>();
        typeSource.playOnAwake = false;
        typeSource.volume = 0.45f * GameSettings.UiVolume;

        ambientSource = gameObject.AddComponent<AudioSource>();
        ambientSource.playOnAwake = false;
        ambientSource.loop = true;
        ambientSource.volume = 0f;

        lampHumSource = gameObject.AddComponent<AudioSource>();
        lampHumSource.playOnAwake = false;
        lampHumSource.loop = true;
        lampHumSource.volume = 0f;

        ventilationSource = gameObject.AddComponent<AudioSource>();
        ventilationSource.playOnAwake = false;
        ventilationSource.loop = true;
        ventilationSource.volume = 0f;

        clockTickSource = gameObject.AddComponent<AudioSource>();
        clockTickSource.playOnAwake = false;
        clockTickSource.loop = true;
        clockTickSource.volume = 0f;

        uvLoopSource = gameObject.AddComponent<AudioSource>();
        uvLoopSource.playOnAwake = false;
        uvLoopSource.loop = true;
        uvLoopSource.volume = 0f;

        synthPools[Sfx.Click] = new[]
        {
            MakeClickVariation(0.94f),
            MakeClickVariation(1.04f),
            MakeClickVariation(0.88f)
        };
        synthPools[Sfx.Type] = new[]
        {
            MakeTypewriterKey(0.93f),
            MakeTypewriterKey(1.03f),
            MakeTypewriterKey(0.88f),
            MakeTypewriterKey(1.09f)
        };
        synthPools[Sfx.Paper] = new[]
        {
            MakePaper(0.26f, 0.62f, 1750f),
            MakePaper(0.29f, 0.56f, 2050f),
            MakePaper(0.23f, 0.60f, 1550f)
        };
        synthPools[Sfx.PaperHover] = new[]
        {
            MakePaper(0.12f, 0.28f, 1900f),
            MakePaper(0.13f, 0.26f, 2150f),
            MakePaper(0.11f, 0.25f, 1680f)
        };
        synthPools[Sfx.DeskSlam] = new[]
        {
            MakeDeskSlam(1.0f),
            MakeDeskSlam(0.92f)
        };
        synthPools[Sfx.EvidenceDrop] = new[]
        {
            MakeEvidenceDrop(1.0f),
            MakeEvidenceDrop(1.08f)
        };
        synthPools[Sfx.DoorKnock] = new[]
        {
            MakeDoorKnock(1.0f),
            MakeDoorKnock(0.92f)
        };
        synthPools[Sfx.Footsteps] = new[]
        {
            MakeFootsteps(1.0f),
            MakeFootsteps(0.93f)
        };

        SetSingle(Sfx.CarriageReturn, MakeCarriageReturn());
        SetSingle(Sfx.ToolSwitch, MakeToolSwitch());
        SetSingle(Sfx.Fact, MakeNoteCue(false));
        SetSingle(Sfx.Contradiction, MakeNoteCue(true));
        SetSingle(Sfx.Win, MakeVerdictFoley(true));
        SetSingle(Sfx.Lose, MakeVerdictFoley(false));
        SetSingle(Sfx.Wrong, MakeWrongWood());

        SetSingle(Sfx.Ring, MakePhoneRing(false));
        SetSingle(Sfx.PhoneUrgentRing, MakePhoneRing(true));
        SetSingle(Sfx.PhonePickup, MakePhoneHandset(true));
        SetSingle(Sfx.PhoneHangup, MakePhoneHandset(false));

        SetSingle(Sfx.StampWindup, MakeStampWindup());
        SetSingle(Sfx.Stamp, MakeStamp());
        SetSingle(Sfx.DoorCreak, MakeDoorCreak());
        SetSingle(Sfx.LampClick, MakeLampSwitch());
        SetSingle(Sfx.Heartbeat, MakeHeartbeat());
        SetSingle(Sfx.NewspaperSpin, MakeNewspaperSpin());
        SetSingle(Sfx.CensorPencil, MakeCensorPencil());
        SetSingle(Sfx.DeskRattle, MakeDeskRattle());
        SetSingle(Sfx.TeaClink, MakeTeaClink());
        SetSingle(Sfx.UvHum, MakeUvClickBurst());
        SetSingle(Sfx.DialSpin, MakeDialSpin());
        SetSingle(Sfx.ArchiveSlide, MakeArchiveSlide());
        SetSingle(Sfx.ThreadStretch, MakeThreadStretch());

        ambientSource.clip = (customClips != null && customClips.officeAmbient != null)
            ? customClips.officeAmbient
            : MakeAmbient(6f);

        lampHumSource.clip = (customClips != null && customClips.lampHum != null)
            ? customClips.lampHum
            : MakeSoftAirLoop("LampAir", 4f, 210f);

        ventilationSource.clip = (customClips != null && customClips.basementVentilation != null)
            ? customClips.basementVentilation
            : MakeVentilation(5f);

        clockTickSource.clip = (customClips != null && customClips.clockTick != null)
            ? customClips.clockTick
            : MakeClockTick();

        uvLoopSource.clip = (customClips != null && customClips.uvLoop != null)
            ? customClips.uvLoop
            : MakeSoftAirLoop("UvAir", 2f, 260f);

        pipesClip = (customClips != null && customClips.distantPipes != null)
            ? customClips.distantPipes
            : MakeDistantPipes();

        nextPipeAt = 11f + (float)noise.NextDouble() * 8f;
        ApplyVolumes();
    }

    float Noise()
    {
        return (float)noise.NextDouble() * 2f - 1f;
    }

    float PinkNoise()
    {
        float w = Noise();
        pink0 = 0.99886f * pink0 + w * 0.0555179f;
        pink1 = 0.99332f * pink1 + w * 0.0750759f;
        pink2 = 0.96900f * pink2 + w * 0.1538520f;
        pink3 = 0.86650f * pink3 + w * 0.3104856f;
        pink4 = 0.55000f * pink4 + w * 0.5329522f;
        pink5 = -0.7616f * pink5 - w * 0.0168980f;
        float pink = (pink0 + pink1 + pink2 + pink3 + pink4 + pink5 + pink6 + w * 0.5362f) * 0.11f;
        pink6 = w * 0.115926f;
        return pink;
    }

    float BrownNoise()
    {
        brownState = (brownState + 0.032f * Noise()) / 1.032f;
        return Mathf.Clamp(brownState * 2.8f, -1f, 1f);
    }

    static float SmoothAttackRelease(int i, int totalSamples, float attackSec, float releaseSec)
    {
        int atk = Mathf.Max(8, Mathf.RoundToInt(attackSec * Rate));
        int rel = Mathf.Max(8, Mathf.RoundToInt(releaseSec * Rate));
        float env = 1f;
        if (i < atk)
            env *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (i / (float)atk));
        int rem = totalSamples - 1 - i;
        if (rem < rel)
            env *= 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (rem / (float)rel));
        return env;
    }

    static float PulseEnvelope(float t, float start, float attackSec, float decayRate)
    {
        if (t < start) return 0f;
        float x = t - start;
        float atk = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * Mathf.Clamp01(x / Mathf.Max(0.003f, attackSec)));
        return atk * Mathf.Exp(-x * decayRate);
    }

    static float BellWindow(float u)
    {
        float c = Mathf.Clamp01(u);
        return 0.5f - 0.5f * Mathf.Cos(Tau * c);
    }

    static AudioClip BuildSample(string name, float seconds, float attackSec, float releaseSec, Func<float, int, float> generator)
    {
        int n = Mathf.Max(16, Mathf.CeilToInt(seconds * Rate));
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float env = SmoothAttackRelease(i, n, attackSec, releaseSec);
            data[i] = Mathf.Clamp(generator(i / (float)Rate, i) * env, -0.92f, 0.92f);
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    static AudioClip CrossfadeLoop(string name, float seconds, float[] raw)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        int fade = Mathf.Min(n / 3, Mathf.RoundToInt(0.45f * Rate));
        var data = new float[n];
        for (int i = 0; i < n; i++)
        {
            float v = raw[i];
            if (i < fade)
            {
                float k = 0.5f - 0.5f * Mathf.Cos(Mathf.PI * (i / (float)fade));
                v = Mathf.Lerp(raw[n + i], raw[i], k);
            }
            data[i] = Mathf.Clamp(v, -0.82f, 0.82f);
        }
        var clip = AudioClip.Create(name, n, 1, Rate, false);
        clip.SetData(data, 0);
        return clip;
    }

    float WoodKnockBurst(float t, float start, float decay, Biquad lpLow, Biquad bpWood)
    {
        float envLow = PulseEnvelope(t, start, 0.0045f, decay);
        float envSnap = PulseEnvelope(t, start, 0.0035f, decay * 2.1f);
        if (envLow <= 0.0001f && envSnap <= 0.0001f) return 0f;
        float b = lpLow.Step(BrownNoise()) * envLow * 0.85f;
        float p = bpWood.Step(PinkNoise()) * envSnap * 0.55f;
        return b + p;
    }

    AudioClip MakeClickVariation(float pitchScale)
    {
        var hp = Biquad.HighPass(140f, 0.7f);
        var bp = Biquad.BandPass(860f * pitchScale, 1.3f);
        var lp = Biquad.LowPass(2100f, 0.8f);
        return BuildSample("Click", 0.048f, 0.0035f, 0.020f, (t, idx) =>
        {
            float p = hp.Step(PinkNoise());
            return lp.Step(bp.Step(p)) * Mathf.Exp(-t * 115f) * 0.55f;
        });
    }

    AudioClip MakeTypewriterKey(float pitchScale)
    {
        var bpStrike = Biquad.BandPass(2050f * pitchScale, 1.35f);
        var bpPlaten = Biquad.BandPass(340f * pitchScale, 1.2f);
        var lp = Biquad.LowPass(2900f, 0.75f);
        return BuildSample("Type", 0.072f, 0.0035f, 0.026f, (t, idx) =>
        {
            float p = PinkNoise();
            float b = BrownNoise();
            float hammer = lp.Step(bpStrike.Step(p)) * Mathf.Exp(-t * 110f) * 0.72f;
            float platen = bpPlaten.Step(b) * Mathf.Exp(-t * 58f) * 0.58f;
            float rebound = lp.Step(bpStrike.Step(p)) * PulseEnvelope(t, 0.020f, 0.0035f, 130f) * 0.20f;
            return (hammer + platen + rebound) * 0.65f;
        });
    }

    AudioClip MakeCarriageReturn()
    {
        var lp = Biquad.LowPass(2400f, 0.75f);
        var bpSlide = Biquad.BandPass(840f, 1.2f);
        var bpLatch = Biquad.BandPass(1520f, 1.4f);
        return BuildSample("CarriageReturn", 0.42f, 0.014f, 0.14f, (t, idx) =>
        {
            float p = PinkNoise();
            float zip = lp.Step(bpSlide.Step(p)) * BellWindow(t / 0.34f) * 0.42f;
            float stop = bpLatch.Step(p) * PulseEnvelope(t, 0.28f, 0.004f, 65f) * 0.45f;
            return zip + stop;
        });
    }

    AudioClip MakePaper(float seconds, float gain, float bandHz)
    {
        var hp = Biquad.HighPass(320f, 0.7f);
        var bp = Biquad.BandPass(bandHz, 0.95f);
        var lp = Biquad.LowPass(3300f, 0.75f);
        var modLp = Biquad.LowPass(12f, 0.7f);
        return BuildSample("Paper", seconds, 0.020f, seconds * 0.38f, (t, idx) =>
        {
            float tex = 0.65f + 0.35f * Mathf.Abs(modLp.Step(BrownNoise()));
            float p = lp.Step(bp.Step(hp.Step(PinkNoise())));
            float env = BellWindow(t / seconds);
            return p * env * tex * gain;
        });
    }

    AudioClip MakeToolSwitch()
    {
        var bpLatch = Biquad.BandPass(1280f, 1.4f);
        var lpBody = Biquad.LowPass(340f, 0.8f);
        return BuildSample("ToolSwitch", 0.085f, 0.0035f, 0.032f, (t, idx) =>
        {
            float latch = bpLatch.Step(PinkNoise()) * Mathf.Exp(-t * 92f) * 0.50f;
            float body = lpBody.Step(BrownNoise()) * Mathf.Exp(-t * 54f) * 0.48f;
            return latch + body;
        });
    }

    AudioClip MakeEvidenceDrop(float scale)
    {
        var lp = Biquad.LowPass(360f * scale, 0.8f);
        var bp = Biquad.BandPass(620f * scale, 1.1f);
        return BuildSample("EvidenceDrop", 0.25f, 0.005f, 0.09f, (t, idx) =>
        {
            float main = WoodKnockBurst(t, 0.004f, 24f, lp, bp);
            float settle = bp.Step(PinkNoise()) * PulseEnvelope(t, 0.055f, 0.006f, 34f) * 0.20f;
            return main + settle;
        });
    }

    AudioClip MakeDeskSlam(float scale)
    {
        var lpSub = Biquad.LowPass(175f * scale, 0.8f);
        var bpWood = Biquad.BandPass(250f * scale, 1.1f);
        var lpPalm = Biquad.LowPass(950f, 0.75f);
        return BuildSample("DeskSlam", 0.44f, 0.005f, 0.16f, (t, idx) =>
        {
            float b = BrownNoise();
            float p = PinkNoise();
            float thud = lpSub.Step(b) * Mathf.Exp(-t * 14f) * 0.95f;
            float wood = bpWood.Step(p) * Mathf.Exp(-t * 22f) * 0.65f;
            float palm = lpPalm.Step(p) * Mathf.Exp(-t * 48f) * 0.35f;
            return thud + wood + palm;
        });
    }

    AudioClip MakeDeskRattle()
    {
        var lpWood = Biquad.LowPass(280f, 0.8f);
        var bpClink = Biquad.BandPass(1720f, 1.4f);
        return BuildSample("DeskRattle", 0.40f, 0.006f, 0.14f, (t, idx) =>
        {
            float n = PinkNoise();
            float wood = lpWood.Step(BrownNoise()) * (PulseEnvelope(t, 0.005f, 0.005f, 22f) * 0.55f + PulseEnvelope(t, 0.10f, 0.005f, 26f) * 0.32f);
            float tap1 = bpClink.Step(n) * PulseEnvelope(t, 0.015f, 0.004f, 65f) * 0.28f;
            float tap2 = bpClink.Step(n) * PulseEnvelope(t, 0.115f, 0.004f, 75f) * 0.18f;
            return wood + tap1 + tap2;
        });
    }

    AudioClip MakeTeaClink()
    {
        var bpPorcelain = Biquad.BandPass(1950f, 1.5f);
        var lpSoft = Biquad.LowPass(2600f, 0.75f);
        return BuildSample("TeaClink", 0.24f, 0.004f, 0.09f, (t, idx) =>
        {
            float n = PinkNoise();
            float c1 = lpSoft.Step(bpPorcelain.Step(n)) * PulseEnvelope(t, 0.005f, 0.0035f, 72f) * 0.36f;
            float c2 = lpSoft.Step(bpPorcelain.Step(n)) * PulseEnvelope(t, 0.075f, 0.0035f, 82f) * 0.22f;
            return c1 + c2;
        });
    }

    AudioClip MakeDoorKnock(float scale)
    {
        var lp1 = Biquad.LowPass(210f * scale, 0.8f);
        var bp1 = Biquad.BandPass(240f * scale, 1.2f);
        var lp2 = Biquad.LowPass(195f * scale, 0.8f);
        var bp2 = Biquad.BandPass(230f * scale, 1.2f);
        var lp3 = Biquad.LowPass(205f * scale, 0.8f);
        var bp3 = Biquad.BandPass(245f * scale, 1.2f);
        return BuildSample("DoorKnock", 0.62f, 0.005f, 0.14f, (t, idx) =>
            WoodKnockBurst(t, 0.02f, 28f, lp1, bp1) * 0.72f +
            WoodKnockBurst(t, 0.21f, 28f, lp2, bp2) * 0.78f +
            WoodKnockBurst(t, 0.39f, 28f, lp3, bp3) * 0.74f);
    }

    AudioClip MakeFootsteps(float scale)
    {
        var lp = Biquad.LowPass(240f * scale, 0.85f);
        var bp = Biquad.BandPass(170f * scale, 1.15f);
        return BuildSample("Footsteps", 0.96f, 0.008f, 0.18f, (t, idx) =>
            WoodKnockBurst(t, 0.05f, 26f, lp, bp) * 0.46f +
            WoodKnockBurst(t, 0.38f, 26f, lp, bp) * 0.42f +
            WoodKnockBurst(t, 0.70f, 26f, lp, bp) * 0.38f);
    }

    AudioClip MakeDoorCreak()
    {
        var lp = Biquad.LowPass(760f, 0.7f);
        var bp = Biquad.BandPass(275f, 1.45f);
        var envLp = Biquad.LowPass(16f, 0.7f);
        return BuildSample("DoorCreak", 0.48f, 0.045f, 0.16f, (t, idx) =>
        {
            float n = lp.Step(bp.Step(PinkNoise()));
            float rub = (0.55f + 0.45f * Mathf.Abs(envLp.Step(BrownNoise()))) * BellWindow(t / 0.48f);
            return n * rub * 0.65f;
        });
    }

    AudioClip MakeLampSwitch()
    {
        var bpSnap = Biquad.BandPass(1380f, 1.4f);
        var lpBody = Biquad.LowPass(380f, 0.8f);
        return BuildSample("LampClick", 0.085f, 0.0035f, 0.032f, (t, idx) =>
        {
            float spring = bpSnap.Step(PinkNoise()) * Mathf.Exp(-t * 92f) * 0.56f;
            float bakelite = lpBody.Step(BrownNoise()) * Mathf.Exp(-t * 68f) * 0.42f;
            return spring + bakelite;
        });
    }

    AudioClip MakePhoneRing(bool urgent)
    {
        var bpBell = Biquad.BandPass(urgent ? 1280f : 680f, 1.45f);
        var lp = Biquad.LowPass(1850f, 0.75f);
        var lpFlutter = Biquad.LowPass(38f, 0.7f);
        float len = urgent ? 1.05f : 1.15f;
        return BuildSample(urgent ? "PhoneUrgentRing" : "Ring", len, 0.025f, 0.09f, (t, idx) =>
        {
            bool firstBurst = t < 0.42f;
            bool secondBurst = t > 0.62f && t < 1.02f;
            if (!firstBurst && !secondBurst) return 0f;
            float local = firstBurst ? t : t - 0.62f;
            float burstLen = firstBurst ? 0.42f : 0.40f;
            float hammer = 0.45f + 0.55f * Mathf.Clamp01(Mathf.Abs(lpFlutter.Step(BrownNoise())) * 2.2f);
            float win = BellWindow(local / burstLen);
            return lp.Step(bpBell.Step(PinkNoise())) * hammer * win * (urgent ? 0.42f : 0.28f);
        });
    }

    AudioClip MakePhoneHandset(bool pickup)
    {
        var bpBody = Biquad.BandPass(pickup ? 310f : 240f, 1.25f);
        var bpClack = Biquad.BandPass(880f, 1.4f);
        var lp = Biquad.LowPass(1600f, 0.75f);
        return BuildSample(pickup ? "PhonePickup" : "PhoneHangup", 0.22f, 0.005f, 0.08f, (t, idx) =>
        {
            float body = bpBody.Step(BrownNoise()) * Mathf.Exp(-t * 28f) * 0.62f;
            float hook = lp.Step(bpClack.Step(PinkNoise())) * PulseEnvelope(t, 0.032f, 0.004f, 68f) * 0.36f;
            return body + hook;
        });
    }

    AudioClip MakeDialSpin()
    {
        var bp = Biquad.BandPass(1420f, 1.4f);
        var lp = Biquad.LowPass(2200f, 0.8f);
        return BuildSample("DialSpin", 0.28f, 0.004f, 0.06f, (t, idx) =>
        {
            float n = lp.Step(bp.Step(PinkNoise()));
            return n * (PulseEnvelope(t, 0.015f, 0.0035f, 105f) * 0.45f +
                        PulseEnvelope(t, 0.095f, 0.0035f, 105f) * 0.48f +
                        PulseEnvelope(t, 0.175f, 0.0035f, 105f) * 0.42f);
        });
    }

    AudioClip MakeArchiveSlide()
    {
        var lp = Biquad.LowPass(1250f, 0.7f);
        var bp = Biquad.BandPass(420f, 1.25f);
        return BuildSample("ArchiveSlide", 0.36f, 0.020f, 0.09f, (t, idx) =>
        {
            float n = lp.Step(bp.Step(PinkNoise()));
            float env = BellWindow(t / 0.36f);
            float latch = lp.Step(BrownNoise()) * PulseEnvelope(t, 0.27f, 0.004f, 45f) * 0.30f;
            return n * env * 0.55f + latch;
        });
    }

    AudioClip MakeThreadStretch()
    {
        var lp = Biquad.LowPass(320f, 0.8f);
        var bp = Biquad.BandPass(1550f, 1.2f);
        return BuildSample("ThreadStretch", 0.20f, 0.006f, 0.08f, (t, idx) =>
        {
            float pin = WoodKnockBurst(t, 0.005f, 42f, lp, bp) * 0.44f;
            float rub = bp.Step(PinkNoise()) * PulseEnvelope(t, 0.02f, 0.015f, 24f) * 0.28f;
            return pin + rub;
        });
    }

    AudioClip MakeNoteCue(bool contradiction)
    {
        var bpPaper = Biquad.BandPass(1480f, 1.1f);
        var bpPin = Biquad.BandPass(520f, 1.2f);
        var lp = Biquad.LowPass(2600f, 0.75f);
        float len = contradiction ? 0.34f : 0.24f;
        return BuildSample(contradiction ? "Contradiction" : "Fact", len, 0.010f, 0.09f, (t, idx) =>
        {
            float n = lp.Step(bpPaper.Step(PinkNoise()));
            float stroke = n * PulseEnvelope(t, 0.01f, 0.012f, 18f) * 0.42f;
            float pin = contradiction ? bpPin.Step(BrownNoise()) * PulseEnvelope(t, 0.09f, 0.005f, 28f) * 0.48f : 0f;
            return stroke + pin;
        });
    }

    AudioClip MakeVerdictFoley(bool win)
    {
        var lpThud = Biquad.LowPass(220f, 0.8f);
        var bpFolio = Biquad.BandPass(1320f, 1.1f);
        return BuildSample(win ? "Win" : "Lose", 0.52f, 0.018f, 0.18f, (t, idx) =>
        {
            float b = lpThud.Step(BrownNoise()) * PulseEnvelope(t, 0.02f, 0.012f, win ? 16f : 11f) * 0.62f;
            float p = bpFolio.Step(PinkNoise()) * BellWindow(t / 0.44f) * (win ? 0.34f : 0.16f);
            return b + p;
        });
    }

    AudioClip MakeWrongWood()
    {
        var lp = Biquad.LowPass(210f, 0.8f);
        var bp = Biquad.BandPass(165f, 1.25f);
        return BuildSample("Wrong", 0.34f, 0.008f, 0.12f, (t, idx) =>
            WoodKnockBurst(t, 0.01f, 32f, lp, bp) * 0.52f +
            WoodKnockBurst(t, 0.13f, 34f, lp, bp) * 0.40f);
    }

    AudioClip MakeStampWindup()
    {
        var bp = Biquad.BandPass(640f, 1.1f);
        return BuildSample("StampWindup", 0.16f, 0.022f, 0.06f, (t, idx) =>
            bp.Step(PinkNoise()) * BellWindow(t / 0.16f) * 0.24f);
    }

    AudioClip MakeStamp()
    {
        var lp = Biquad.LowPass(260f, 0.8f);
        var bpFelt = Biquad.BandPass(480f, 1.1f);
        return BuildSample("Stamp", 0.38f, 0.004f, 0.13f, (t, idx) =>
            WoodKnockBurst(t, 0.004f, 22f, lp, bpFelt) * 0.78f);
    }

    AudioClip MakeHeartbeat()
    {
        var lp = Biquad.LowPass(125f, 0.85f);
        var bpChest = Biquad.BandPass(150f, 1.0f);
        return BuildSample("Heartbeat", 0.50f, 0.012f, 0.12f, (t, idx) =>
            WoodKnockBurst(t, 0.01f, 22f, lp, bpChest) * 0.65f +
            WoodKnockBurst(t, 0.17f, 20f, lp, bpChest) * 0.48f);
    }

    AudioClip MakeNewspaperSpin()
    {
        var bp = Biquad.BandPass(1500f, 1.05f);
        var lp = Biquad.LowPass(3000f, 0.75f);
        var lpThud = Biquad.LowPass(220f, 0.8f);
        return BuildSample("NewspaperSpin", 0.56f, 0.024f, 0.16f, (t, idx) =>
        {
            float n = lp.Step(bp.Step(PinkNoise()));
            float swoosh = BellWindow(t / 0.56f) * n * 0.56f;
            float thud = WoodKnockBurst(t, 0.02f, 26f, lpThud, bp) * 0.24f;
            return swoosh + thud;
        });
    }

    AudioClip MakeCensorPencil()
    {
        var bp = Biquad.BandPass(2050f, 1.25f);
        var modLp = Biquad.LowPass(24f, 0.7f);
        return BuildSample("CensorPencil", 0.22f, 0.016f, 0.06f, (t, idx) =>
        {
            float tex = 0.72f + 0.28f * Mathf.Abs(modLp.Step(BrownNoise()));
            return bp.Step(PinkNoise()) * BellWindow(t / 0.22f) * tex * 0.40f;
        });
    }

    AudioClip MakeUvClickBurst()
    {
        var bp = Biquad.BandPass(1120f, 1.4f);
        var lp = Biquad.LowPass(420f, 0.8f);
        return BuildSample("UvHum", 0.14f, 0.004f, 0.05f, (t, idx) =>
            bp.Step(PinkNoise()) * Mathf.Exp(-t * 42f) * 0.40f +
            lp.Step(BrownNoise()) * Mathf.Exp(-t * 50f) * 0.28f);
    }

    AudioClip MakeAmbient(float seconds)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        int fade = Mathf.RoundToInt(0.5f * Rate);
        var raw = new float[n + fade];
        var lp = Biquad.LowPass(210f, 0.65f);
        var bp = Biquad.BandPass(320f, 0.7f);
        for (int i = 0; i < raw.Length; i++)
            raw[i] = lp.Step(BrownNoise()) * 0.42f + bp.Step(PinkNoise()) * 0.18f;
        return CrossfadeLoop("OfficeAmbient", seconds, raw);
    }

    AudioClip MakeSoftAirLoop(string clipName, float seconds, float cutoffHz)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        int fade = Mathf.RoundToInt(0.45f * Rate);
        var raw = new float[n + fade];
        var lp = Biquad.LowPass(cutoffHz, 0.7f);
        for (int i = 0; i < raw.Length; i++)
            raw[i] = lp.Step(BrownNoise()) * 0.25f;
        return CrossfadeLoop(clipName, seconds, raw);
    }

    AudioClip MakeVentilation(float seconds)
    {
        int n = Mathf.CeilToInt(seconds * Rate);
        int fade = Mathf.RoundToInt(0.5f * Rate);
        var raw = new float[n + fade];
        var bp = Biquad.BandPass(175f, 0.85f);
        var lp = Biquad.LowPass(310f, 0.7f);
        for (int i = 0; i < raw.Length; i++)
            raw[i] = lp.Step(bp.Step(PinkNoise())) * 0.52f;
        return CrossfadeLoop("BasementVent", seconds, raw);
    }

    AudioClip MakeClockTick()
    {
        var bp1 = Biquad.BandPass(1250f, 1.45f);
        var bp2 = Biquad.BandPass(1040f, 1.45f);
        var lp = Biquad.LowPass(1750f, 0.75f);
        return BuildSample("ClockTick", 2.0f, 0.0035f, 0.04f, (t, idx) =>
        {
            float s1 = WoodKnockBurst(t, 0.04f, 65f, lp, bp1) * 0.46f;
            float s2 = WoodKnockBurst(t, 1.04f, 65f, lp, bp2) * 0.36f;
            return s1 + s2;
        });
    }

    AudioClip MakeDistantPipes()
    {
        var lp = Biquad.LowPass(280f, 0.75f);
        var bp = Biquad.BandPass(160f, 1.15f);
        return BuildSample("DistantPipes", 1.30f, 0.04f, 0.35f, (t, idx) =>
        {
            float flow = lp.Step(BrownNoise()) * BellWindow(t / 1.30f) * 0.34f;
            float k1 = WoodKnockBurst(t, 0.08f, 34f, lp, bp) * 0.28f;
            float k2 = WoodKnockBurst(t, 0.42f, 34f, lp, bp) * 0.20f;
            return flow + k1 + k2;
        });
    }
}
