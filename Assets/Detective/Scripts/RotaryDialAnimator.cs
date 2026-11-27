using System.Collections;
using UnityEngine;

/// <summary>
/// Анимация дискового телефона: поднятие и возврат трубки на время разговора,
/// прокрут диска вокруг своей оси и щелчки храповика при наборе номера.
/// </summary>
public class RotaryDialAnimator : MonoBehaviour
{
    public static RotaryDialAnimator Instance { get; private set; }

    [Header("Колесо номеронабирателя (если пусто - ищется Окружность.003 / DialRotor)")]
    public Transform dialWheel;
    public Vector3 localRotationAxis = new Vector3(0f, 0.342f, 0.940f);
    public bool clockwise = true;
    [Range(90f, 320f)] public float maxDigitAngle = 265f;
    public float windDuration = 0.22f;
    public float returnDegPerSec = 340f;
    public int defaultDialDigits = 3;

    [Header("Телефонная трубка (если пусто - ищется Куб.002 / Handset)")]
    public Transform handsetTransform;
    public Vector3 handsetLiftLocalOffset = new Vector3(0f, 0.125f, 0.045f);
    public Vector3 handsetLiftEuler = new Vector3(-18f, 16f, -24f);
    public float handsetAnimDuration = 0.30f;

    [Header("Звук трещётки")]
    public AudioSource audioSource;
    [Tooltip("Звук взвода диска по часовой стрелке (необязательно)")]
    public AudioClip dialWindClip;
    [Tooltip("Щелчок возврата храповика (если пусто - процедурный фильтрованный шум)")]
    public AudioClip dialReturnTickClip;
    [Range(0f, 1f)] public float sfxVolume = 0.68f;

    Vector3 dialRestPos;
    Quaternion dialRestRot = Quaternion.identity;
    Vector3 dialPivotInParent;
    bool dialCached;

    Vector3 handsetRestPos;
    Quaternion handsetRestRot = Quaternion.identity;
    Vector3 handsetPivotInParent;
    bool handsetCached;

    bool handsetTargetLifted;
    float handsetBlend;
    float dialCurrentAngle;

    Coroutine dialRoutine;
    AudioClip runtimeTickClip;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        AutoBindParts();
        EnsureSetup();
    }

    void OnDestroy()
    {
        if (runtimeTickClip != null) Destroy(runtimeTickClip);
    }

    public static void NotifyDialing(int digitsCount = -1)
    {
        var anim = Instance != null ? Instance : FindFirstObjectByType<RotaryDialAnimator>(FindObjectsInactive.Include);
        if (anim != null) anim.PlayDialSequence(digitsCount);
    }

    public static void NotifyHandsetPickup(bool lifted)
    {
        foreach (var anim in FindObjectsByType<RotaryDialAnimator>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (anim != null) anim.SetHandsetLifted(lifted);
        }
    }

    public void SetHandsetLifted(bool lifted)
    {
        AutoBindParts();
        EnsureSetup();
        handsetTargetLifted = lifted;
    }

    /// <summary>Автоматически находит дочерние меши диска и трубки (в т.ч. phone.fbx).</summary>
    public void AutoBindParts()
    {
        if (dialWheel == null)
        {
            dialWheel = FindChildExact("Окружность.003");
            if (dialWheel == null) dialWheel = FindChildContains("dialrotor");
            if (dialWheel == null) dialWheel = FindChildContains("dial");
            if (dialWheel != null && dialWheel.name == "Окружность.003")
                localRotationAxis = new Vector3(0f, 0.342f, 0.940f).normalized;
        }
        if (handsetTransform == null)
        {
            handsetTransform = FindChildExact("Куб.002");
            if (handsetTransform == null) handsetTransform = FindChildContains("handset");
            if (handsetTransform == null) handsetTransform = FindChildContains("трубк");
        }
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    Transform FindChildExact(string exactName)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t != transform && string.Equals(t.name, exactName, System.StringComparison.OrdinalIgnoreCase))
                return t;
        }
        return null;
    }

    Transform FindChildContains(string needle)
    {
        foreach (var t in GetComponentsInChildren<Transform>(true))
        {
            if (t != transform && t.name.ToLowerInvariant().Contains(needle))
                return t;
        }
        return null;
    }

    static Vector3 ComputePivotInParent(Transform t, Vector3 restPos, Quaternion restRot)
    {
        var mf = t.GetComponent<MeshFilter>();
        if (mf != null && mf.sharedMesh != null)
        {
            Vector3 meshCenter = mf.sharedMesh.bounds.center;
            return restPos + restRot * Vector3.Scale(meshCenter, t.localScale);
        }
        return restPos;
    }

    public void EnsureSetup()
    {
        AutoBindParts();

        if (dialWheel != null && !dialCached)
        {
            dialRestPos = dialWheel.localPosition;
            dialRestRot = dialWheel.localRotation;
            dialPivotInParent = ComputePivotInParent(dialWheel, dialRestPos, dialRestRot);
            dialCached = true;
        }

        if (handsetTransform != null && !handsetCached)
        {
            handsetRestPos = handsetTransform.localPosition;
            handsetRestRot = handsetTransform.localRotation;
            handsetPivotInParent = ComputePivotInParent(handsetTransform, handsetRestPos, handsetRestRot);
            handsetCached = true;
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        if (audioSource.spatialBlend < 0.01f) audioSource.spatialBlend = 0.35f;
    }

    void ApplyDialAngle(float angleDeg)
    {
        dialCurrentAngle = angleDeg;
        if (dialWheel == null || !dialCached) return;
        Vector3 axis = localRotationAxis.sqrMagnitude > 0.001f ? localRotationAxis.normalized : new Vector3(0f, 0.342f, 0.940f).normalized;
        float dir = clockwise ? 1f : -1f;
        Quaternion deltaRot = Quaternion.AngleAxis(dir * angleDeg, axis);
        dialWheel.localRotation = deltaRot * dialRestRot;
        dialWheel.localPosition = dialPivotInParent + deltaRot * (dialRestPos - dialPivotInParent);
    }

    void ApplyHandsetPose(float k)
    {
        if (handsetTransform == null || !handsetCached) return;
        float relScale = 1f;
        if (handsetTransform.parent != null && transform.lossyScale.y > 0.0001f)
            relScale = Mathf.Max(0.005f, handsetTransform.parent.lossyScale.y / transform.lossyScale.y);

        Vector3 scaledLift = handsetLiftLocalOffset / relScale;
        Vector3 liftOffset = scaledLift * k;
        Quaternion deltaRot = Quaternion.Slerp(Quaternion.identity, Quaternion.Euler(handsetLiftEuler), k);
        handsetTransform.localRotation = deltaRot * handsetRestRot;
        handsetTransform.localPosition = handsetPivotInParent + liftOffset + deltaRot * (handsetRestPos - handsetPivotInParent);
    }

    void Update()
    {
        if (handsetTransform == null || !handsetCached) return;
        float target = handsetTargetLifted ? 1f : 0f;
        if (Mathf.Approximately(handsetBlend, target)) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float dur = Mathf.Max(0.10f, handsetAnimDuration);
        handsetBlend = Mathf.MoveTowards(handsetBlend, target, dt / dur);
        float k = Ease.OutCubic(handsetBlend);
        ApplyHandsetPose(k);
    }

    /// <summary>Проигрывает серию из N случайных цифр набора (например при выборе контакта).</summary>
    public void PlayDialSequence(int count = -1)
    {
        int n = count > 0 ? count : Mathf.Max(1, defaultDialDigits);
        var digits = new int[n];
        for (int i = 0; i < n; i++)
            digits[i] = Random.Range(3, 10);
        DialNumber(digits);
    }

    /// <summary>По очереди набирает заданные цифры (1..9, 0 трактуется как 10).</summary>
    public void DialNumber(params int[] digits)
    {
        EnsureSetup();
        if (dialWheel == null || digits == null || digits.Length == 0) return;
        if (dialRoutine != null) StopCoroutine(dialRoutine);
        dialRoutine = StartCoroutine(DialSequenceRoutine(digits));
    }

    public void StopDialing()
    {
        if (dialRoutine != null)
        {
            StopCoroutine(dialRoutine);
            dialRoutine = null;
        }
        ApplyDialAngle(0f);
    }

    IEnumerator DialSequenceRoutine(int[] digits)
    {
        for (int d = 0; d < digits.Length; d++)
        {
            int pulses = Mathf.Clamp(digits[d] == 0 ? 10 : digits[d], 1, 10);
            float targetAngle = Mathf.Lerp(55f, maxDigitAngle, (pulses - 1) / 9f);

            if (dialWindClip != null && audioSource != null)
                audioSource.PlayOneShot(dialWindClip, sfxVolume * 0.7f * SoundManager.EffectsEffectiveVolume);
            else if (d == 0)
                SoundManager.Play(Sfx.DialSpin, sfxVolume * 0.65f);

            float t = 0f;
            float windDur = Mathf.Max(0.10f, windDuration);
            while (t < 1f)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / windDur;
                float angle = Mathf.Lerp(0f, targetAngle, Ease.OutCubic(Mathf.Clamp01(t)));
                ApplyDialAngle(angle);
                yield return null;
            }

            yield return new WaitForSecondsRealtime(0.05f);

            float curAngle = targetAngle;
            float stepPerPulse = targetAngle / pulses;
            float nextTickAt = targetAngle - stepPerPulse * 0.5f;
            float retSpeed = Mathf.Max(120f, returnDegPerSec);

            while (curAngle > 0.1f)
            {
                curAngle = Mathf.Max(0f, curAngle - retSpeed * Mathf.Min(Time.unscaledDeltaTime, 0.05f));
                ApplyDialAngle(curAngle);

                if (curAngle <= nextTickAt)
                {
                    PlayRatchetTick();
                    nextTickAt -= stepPerPulse;
                }
                yield return null;
            }

            ApplyDialAngle(0f);
            yield return new WaitForSecondsRealtime(0.08f);
        }

        dialRoutine = null;
    }

    void PlayRatchetTick()
    {
        if (audioSource == null) return;
        AudioClip c = dialReturnTickClip;
        if (c == null)
        {
            if (runtimeTickClip == null) runtimeTickClip = CreateRatchetTickClip();
            c = runtimeTickClip;
        }
        if (c != null)
        {
            audioSource.pitch = Random.Range(0.91f, 1.09f);
            audioSource.PlayOneShot(c, sfxVolume * SoundManager.EffectsEffectiveVolume);
        }
    }

    static AudioClip CreateRatchetTickClip()
    {
        const int sr = 22050;
        int len = Mathf.RoundToInt(sr * 0.022f);
        var data = new float[len];
        uint rng = 94731u;
        float lp = 0f;
        float hp = 0f;
        float prev = 0f;
        for (int i = 0; i < len; i++)
        {
            rng ^= rng << 13;
            rng ^= rng >> 17;
            rng ^= rng << 5;
            float white = ((rng & 0xFFFF) / 32767.5f) - 1f;
            hp = hp * 0.52f + (white - prev) * 0.48f;
            prev = white;
            lp = lp * 0.42f + hp * 0.58f;
            float t = i / (float)sr;
            float env = Mathf.Exp(-t * 210f);
            data[i] = Mathf.Clamp(lp * env * 1.15f, -0.6f, 0.6f);
        }
        var clip = AudioClip.Create("RotaryRatchetTick", len, 1, sr, false);
        clip.SetData(data, 0);
        return clip;
    }
}
