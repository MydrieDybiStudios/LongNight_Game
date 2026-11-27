using UnityEngine;

/// <summary>
/// Анимация настольного вентилятора: вращение крыльчатки, поворот корпуса и звук мотора.
/// </summary>
public class DeskFanAnimator : MonoBehaviour
{
    [Header("Крыльчатка и корпус поворотной головы")]
    public Transform bladesTransform;
    public Vector3 bladesLocalAxis = Vector3.forward;
    public float bladesRpm = 420f;

    [Header("Поворот головы влево-вправо")]
    public Transform oscillateHeadTransform;
    public Vector3 oscillateLocalAxis = Vector3.up;
    public bool oscillateEnabled = true;
    [Range(0f, 75f)] public float oscillateAngle = 32f;
    public float oscillateCyclesPerSec = 0.08f;

    [Header("Питание и звук мотора")]
    public bool isRunning = true;
    public float spinRampSeconds = 1.1f;
    public AudioSource motorAudioSource;
    [Tooltip("Зацикленный тихий гул мотора вентилятора (необязательно - если пусто, синтезируется мягкий фон)")]
    public AudioClip motorHumClip;
    [Range(0f, 0.5f)] public float motorVolume = 0.06f;

    float currentSpeedFactor;
    float oscPhase;
    Quaternion headBaseRot = Quaternion.identity;
    bool headBaseCached;
    AudioClip runtimeHumClip;

    void Awake()
    {
        AutoBindBlades();
        CacheBase();
        EnsureAudioSetup();
        currentSpeedFactor = (isRunning && HasAnyVisualTarget()) ? 1f : 0f;
    }

    /// <summary>Находит дочерний меш лопастей вентилятора (в т.ч. Куб.051 в fan.fbx).</summary>
    public void AutoBindBlades()
    {
        if (bladesTransform == null)
        {
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform) continue;
                if (string.Equals(t.name, "Куб.051", System.StringComparison.OrdinalIgnoreCase))
                {
                    bladesTransform = t;
                    break;
                }
            }
            if (bladesTransform == null)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t == transform) continue;
                    string low = t.name.ToLowerInvariant();
                    if (low.Contains("blade") || low.Contains("propeller") || low.Contains("лопаст"))
                    {
                        bladesTransform = t;
                        break;
                    }
                }
            }
        }
        if (bladesTransform != null && string.Equals(bladesTransform.name, "Куб.051", System.StringComparison.OrdinalIgnoreCase))
        {
            bladesLocalAxis = Vector3.forward;
            oscillateEnabled = false;
        }
    }

    void OnDestroy()
    {
        if (runtimeHumClip != null) Destroy(runtimeHumClip);
    }

    bool HasAnyVisualTarget()
    {
        return bladesTransform != null || oscillateHeadTransform != null;
    }

    void CacheBase()
    {
        if (oscillateHeadTransform != null && !headBaseCached)
        {
            headBaseRot = oscillateHeadTransform.localRotation;
            headBaseCached = true;
        }
    }

    void EnsureAudioSetup()
    {
        if (!HasAnyVisualTarget()) return;

        if (motorAudioSource == null)
        {
            motorAudioSource = GetComponent<AudioSource>();
            if (motorAudioSource == null) motorAudioSource = gameObject.AddComponent<AudioSource>();
        }
        motorAudioSource.playOnAwake = false;
        motorAudioSource.loop = true;
        motorAudioSource.spatialBlend = 0.25f;

        if (motorAudioSource.clip == null)
        {
            if (motorHumClip != null)
            {
                motorAudioSource.clip = motorHumClip;
            }
            else
            {
                if (runtimeHumClip == null) runtimeHumClip = CreateFanHumClip();
                motorAudioSource.clip = runtimeHumClip;
            }
        }
    }

    public void SetPower(bool on)
    {
        isRunning = on;
    }

    public void TogglePower()
    {
        isRunning = !isRunning;
    }

    void Update()
    {
        if (!HasAnyVisualTarget()) return;
        CacheBase();
        if (motorAudioSource == null) EnsureAudioSetup();

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float target = isRunning ? 1f : 0f;
        float rampRate = 1f / Mathf.Max(0.08f, spinRampSeconds);
        currentSpeedFactor = Mathf.MoveTowards(currentSpeedFactor, target, dt * rampRate);

        if (bladesTransform != null && currentSpeedFactor > 0.001f)
        {
            Vector3 bladeAxis = bladesLocalAxis.sqrMagnitude > 0.001f ? bladesLocalAxis.normalized : Vector3.forward;
            float degPerSec = (bladesRpm / 60f) * 360f * currentSpeedFactor;
            bladesTransform.Rotate(bladeAxis, degPerSec * dt, Space.Self);
        }

        if (oscillateHeadTransform != null && oscillateEnabled && headBaseCached)
        {
            oscPhase += dt * oscillateCyclesPerSec * Mathf.PI * 2f * currentSpeedFactor;
            Vector3 headAxis = oscillateLocalAxis.sqrMagnitude > 0.001f ? oscillateLocalAxis.normalized : Vector3.up;
            float yaw = Mathf.Sin(oscPhase) * oscillateAngle;
            oscillateHeadTransform.localRotation = headBaseRot * Quaternion.AngleAxis(yaw, headAxis);
        }

        if (motorAudioSource != null && motorAudioSource.clip != null)
        {
            float vol = motorVolume * currentSpeedFactor * SoundManager.AmbientEffectiveVolume;
            motorAudioSource.volume = vol;
            if (vol > 0.001f && !motorAudioSource.isPlaying)
                motorAudioSource.Play();
            else if (vol <= 0.001f && motorAudioSource.isPlaying)
                motorAudioSource.Stop();
        }
    }

    static AudioClip CreateFanHumClip()
    {
        const int sr = 22050;
        const float secs = 2.0f;
        int len = Mathf.RoundToInt(sr * secs);
        var data = new float[len];

        uint rng = 12041u;
        float NextRand()
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            return ((rng & 0xFFFF) / 32767.5f) - 1f;
        }

        float lp1 = 0f;
        float lp2 = 0f;
        for (int i = 0; i < len; i++)
        {
            lp1 = lp1 * 0.94f + NextRand() * 0.06f;
            lp2 = lp2 * 0.88f + lp1 * 0.12f;
            data[i] = Mathf.Clamp(lp2 * 0.42f, -0.35f, 0.35f);
        }

        var clip = AudioClip.Create("ProceduralFanAirflow", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
