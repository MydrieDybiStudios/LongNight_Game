using UnityEngine;

/// <summary>
/// Настенные часы кабинета: при старте каждого дела выставляют случайное ночное время
/// (час с 11:00 до 04:00, минута 0..59) с учётом смещения часовой стрелки и тихим ходом стрелок.
/// Автоматически находит стрелки "hour"/"minut" внутри clock.fbx или по назначенным ссылкам.
/// </summary>
public class WallClockController : MonoBehaviour
{
    static readonly int[] NightHours = { 11, 12, 1, 2, 3, 4 };

    public static WallClockController Instance { get; private set; }

    [Header("Стрелки часов (если пусто - ищутся автоматически)")]
    public Transform hourHand;
    public Transform minuteHand;

    [Header("Настройка осей и направления")]
    public Vector3 localRotationAxis = Vector3.forward;
    public bool clockwise = true;
    public float hourAngleOffset;
    public float minuteAngleOffset;
    public bool tickRealTime = true;

    public int CurrentHour { get; private set; }
    public int CurrentMinute { get; private set; }

    Quaternion baseHourRot = Quaternion.identity;
    Quaternion baseMinuteRot = Quaternion.identity;
    bool baseCached;
    float elapsedSeconds;
    bool initializedTime;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        AutoBindHands();
    }

    /// <summary>Находит или создаёт контроллер на clock/DeskScene и выставляет случайное ночное время.</summary>
    public static void EnsureAndRandomizeForCase()
    {
        var ctrl = Instance != null ? Instance : FindFirstObjectByType<WallClockController>(FindObjectsInactive.Include);
        if (ctrl == null)
        {
            var host = GameObject.Find("clock");
            if (host == null) host = GameObject.Find("DeskScene");
            if (host == null) host = new GameObject("WallClockController");
            ctrl = host.GetComponent<WallClockController>();
            if (ctrl == null) ctrl = host.AddComponent<WallClockController>();
        }
        ctrl.RandomizeNightTime();
    }

    public void AutoBindHands()
    {
        if (hourHand == null || minuteHand == null)
        {
            Transform searchRoot = transform;
            if (FindDeepChild(searchRoot, "hour") == null && FindDeepChild(searchRoot, "HourHand") == null)
            {
                var clockGo = GameObject.Find("clock");
                if (clockGo != null) searchRoot = clockGo.transform;
            }

            if (hourHand == null)
            {
                hourHand = FindDeepChild(searchRoot, "hour");
                if (hourHand == null) hourHand = FindDeepChild(searchRoot, "HourHand");
            }
            if (minuteHand == null)
            {
                minuteHand = FindDeepChild(searchRoot, "minut");
                if (minuteHand == null) minuteHand = FindDeepChild(searchRoot, "minute");
                if (minuteHand == null) minuteHand = FindDeepChild(searchRoot, "MinuteHand");
            }
        }

        if (!baseCached)
        {
            if (hourHand != null) baseHourRot = hourHand.localRotation;
            if (minuteHand != null) baseMinuteRot = minuteHand.localRotation;
            baseCached = true;
        }
    }

    static Transform FindDeepChild(Transform root, string containsLower)
    {
        if (root == null) return null;
        string needle = containsLower.ToLowerInvariant();
        foreach (var t in root.GetComponentsInChildren<Transform>(true))
        {
            if (t == root) continue;
            if (t.name.ToLowerInvariant().Contains(needle)) return t;
        }
        return null;
    }

    /// <summary>Выставляет случайное ночное время (11:00..04:59) на стрелках часов.</summary>
    [ContextMenu("Randomize Night Time")]
    public void RandomizeNightTime()
    {
        AutoBindHands();
        CurrentHour = NightHours[Random.Range(0, NightHours.Length)];
        CurrentMinute = Random.Range(0, 60);
        elapsedSeconds = 0f;
        initializedTime = true;
        ApplyHands(CurrentHour, CurrentMinute, 0f);
    }

    void ApplyHands(int hour, int minute, float extraSeconds)
    {
        if (localRotationAxis.sqrMagnitude < 0.001f) localRotationAxis = Vector3.forward;
        Vector3 axis = localRotationAxis.normalized;
        float dir = clockwise ? -1f : 1f;

        float totalMinutes = minute + extraSeconds / 60f;
        float minuteDeg = dir * (totalMinutes * 6f) + minuteAngleOffset;
        float hourDeg = dir * (((hour % 12) + totalMinutes / 60f) * 30f) + hourAngleOffset;

        if (minuteHand != null)
            minuteHand.localRotation = baseMinuteRot * Quaternion.AngleAxis(minuteDeg, axis);
        if (hourHand != null)
            hourHand.localRotation = baseHourRot * Quaternion.AngleAxis(hourDeg, axis);
    }

    void Update()
    {
        if (!tickRealTime || !initializedTime) return;
        elapsedSeconds += Time.deltaTime;
        ApplyHands(CurrentHour, CurrentMinute, elapsedSeconds);
    }
}
