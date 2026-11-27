using UnityEngine;

/// <summary>
/// Микро-тряска камеры (удар штампа, жёсткая улика, стук в дверь).
/// Смещение считается здесь, а применяется ScreenManager поверх текущей базы - без дрейфа и конфликтов с перелётами.
/// </summary>
public class CameraShaker : MonoBehaviour
{
    public static CameraShaker Instance { get; private set; }

    public Vector3 CurrentOffset { get; private set; }
    public Vector3 CurrentEulerOffset { get; private set; }

    float remaining;
    float totalDuration;
    float amplitude;
    float seed;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        seed = UnityEngine.Random.Range(0f, 100f);
    }

    public static CameraShaker Ensure(Camera cam)
    {
        if (Instance != null) return Instance;
        if (cam == null) cam = Camera.main;
        if (cam == null) return null;
        var s = cam.GetComponent<CameraShaker>();
        if (s == null) s = cam.gameObject.AddComponent<CameraShaker>();
        Instance = s;
        return s;
    }

    public static void Shake(float duration = 0.22f, float amplitude = 0.035f)
    {
        var s = Ensure(Camera.main);
        if (s == null) return;
        s.Trigger(duration, amplitude);
    }

    public void Trigger(float duration, float amp)
    {
        totalDuration = Mathf.Max(0.05f, duration);
        remaining = totalDuration;
        amplitude = Mathf.Max(amplitude, amp);
    }

    void Update()
    {
        if (remaining <= 0f)
        {
            CurrentOffset = Vector3.zero;
            CurrentEulerOffset = Vector3.zero;
            amplitude = 0f;
            return;
        }
        remaining = Mathf.Max(0f, remaining - Mathf.Min(Time.unscaledDeltaTime, 0.05f));
        float decay = remaining / Mathf.Max(0.001f, totalDuration);
        float k = decay * decay;
        float t = Time.unscaledTime * 55f + seed;
        float nx = (Mathf.PerlinNoise(t, 0f) - 0.5f) * 2f;
        float ny = (Mathf.PerlinNoise(0f, t) - 0.5f) * 2f;
        float nz = (Mathf.PerlinNoise(t, t) - 0.5f) * 2f;
        CurrentOffset = new Vector3(nx, ny, nz * 0.4f) * (amplitude * k);
        CurrentEulerOffset = new Vector3(ny * 0.8f, nx * 0.8f, nz * 1.6f) * (amplitude * 38f * k);
    }
}
