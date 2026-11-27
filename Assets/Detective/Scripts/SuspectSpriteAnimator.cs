using UnityEngine;

/// <summary>
/// Анимация 2D-спрайта подозреваемого на допросе: покой (дыхание/моргание) и стресс (worry/тремор).
/// </summary>
public class SuspectSpriteAnimator : MonoBehaviour
{
    public SpriteRenderer spriteRenderer;
    public Sprite idleSprite;
    public Sprite blinkSprite;
    public Sprite worrySprite;

    [Header("Порог стресса и моргание")]
    [Range(0f, 100f)] public float stressThreshold = 65f;
    public Vector2 blinkIntervalRange = new Vector2(2.5f, 5.5f);
    public Vector2 blinkDurationRange = new Vector2(0.12f, 0.16f);
    [Range(0f, 1f)] public float doubleBlinkChance = 0.22f;
    public float doubleBlinkGap = 0.13f;

    [Header("Процедурное дыхание (в покое)")]
    public float breathSpeed = 1.65f;
    public float breathOffsetY = 0.0055f;
    public float breathScaleY = 0.009f;
    public float breathScaleX = 0.003f;

    [Header("Нервный тремор и вздрагивание")]
    public float tremorMinAmpX = 0.0028f;
    public float tremorMaxAmpX = 0.0095f;
    public float tremorMinAmpY = 0.0018f;
    public float tremorMaxAmpY = 0.0062f;
    public float slamFlinchDuration = 0.42f;

    [Header("Освещение и ориентация")]
    public Color litTint = new Color(0.92f, 0.89f, 0.85f, 1f);
    public Color dimTint = new Color(0.32f, 0.30f, 0.28f, 1f);
    public bool billboardToCamera = true;

    Vector3 baseLocalPos;
    Vector3 baseLocalScale = Vector3.one;
    bool baseCached;

    float currentStress;
    bool forceStressed;
    float lightingFactor = 1f;
    float shockTimer;
    float slamFlinchTimer;

    float animTime;
    float nextBlinkIn;
    float blinkPhaseTimer;
    float doubleBlinkWait;
    bool blinking;
    bool pendingDoubleBlink;
    float currentRollDeg;

    void Awake()
    {
        if (spriteRenderer == null)
            spriteRenderer = GetComponent<SpriteRenderer>();
        CacheBaseTransformIfNeeded();
    }

    void OnEnable()
    {
        CacheBaseTransformIfNeeded();
        if (nextBlinkIn <= 0f && !blinking)
            ScheduleNextBlink();
        ApplyCurrentSprite(false);
        ApplyLightingTint();
    }

    void CacheBaseTransformIfNeeded()
    {
        if (baseCached) return;
        baseLocalPos = transform.localPosition;
        baseLocalScale = transform.localScale == Vector3.zero ? Vector3.one : transform.localScale;
        baseCached = true;
    }

    public void Configure(
        SpriteRenderer renderer,
        Sprite idle,
        Sprite blink,
        Sprite worry,
        Vector3 localPos,
        Vector3 localScale)
    {
        spriteRenderer = renderer != null ? renderer : GetComponent<SpriteRenderer>();
        idleSprite = idle;
        blinkSprite = blink;
        worrySprite = worry;

        baseLocalPos = localPos;
        baseLocalScale = localScale == Vector3.zero ? Vector3.one : localScale;
        baseCached = true;

        transform.localPosition = baseLocalPos;
        transform.localScale = baseLocalScale;

        lightingFactor = 1f;
        ResetState();

        if (spriteRenderer != null)
        {
            spriteRenderer.enabled = true;
            ApplyCurrentSprite(false);
            ApplyLightingTint();
        }
    }

    public void SetStress(float stressPercent)
    {
        currentStress = Mathf.Clamp(stressPercent, 0f, 100f);
    }

    public void SetForceStressed(bool forced)
    {
        forceStressed = forced;
    }

    public void SetLightingFactor(float factor01)
    {
        lightingFactor = Mathf.Clamp01(factor01);
        ApplyLightingTint();
    }

    public void TriggerStressShock(float durationSeconds = 2.6f)
    {
        shockTimer = Mathf.Max(shockTimer, Mathf.Max(0.1f, durationSeconds));
        CancelBlink();
    }

    public void TriggerTableSlam(float stressHoldSeconds = 3.0f)
    {
        slamFlinchTimer = Mathf.Max(0.05f, slamFlinchDuration);
        shockTimer = Mathf.Max(shockTimer, Mathf.Max(0.1f, stressHoldSeconds));
        CancelBlink();
    }

    public void ResetState()
    {
        currentStress = 0f;
        forceStressed = false;
        shockTimer = 0f;
        slamFlinchTimer = 0f;
        animTime = 0f;
        currentRollDeg = 0f;
        CancelBlink();
        ScheduleNextBlink();
        ApplyCurrentSprite(false);
        ApplyLightingTint();
    }

    void CancelBlink()
    {
        blinking = false;
        pendingDoubleBlink = false;
        blinkPhaseTimer = 0f;
        doubleBlinkWait = 0f;
    }

    void ScheduleNextBlink()
    {
        float minI = Mathf.Min(blinkIntervalRange.x, blinkIntervalRange.y);
        float maxI = Mathf.Max(blinkIntervalRange.x, blinkIntervalRange.y);
        nextBlinkIn = Random.Range(Mathf.Max(0.4f, minI), Mathf.Max(0.5f, maxI));
    }

    float NextBlinkDuration()
    {
        float minD = Mathf.Min(blinkDurationRange.x, blinkDurationRange.y);
        float maxD = Mathf.Max(blinkDurationRange.x, blinkDurationRange.y);
        return Random.Range(Mathf.Max(0.05f, minD), Mathf.Max(0.08f, maxD));
    }

    void ApplyLightingTint()
    {
        if (spriteRenderer == null) return;
        Color c = Color.Lerp(dimTint, litTint, lightingFactor);
        c.a = 1f;
        spriteRenderer.color = c;
    }

    void ApplyCurrentSprite(bool stressed)
    {
        if (spriteRenderer == null) return;
        Sprite target;
        if (stressed)
        {
            target = worrySprite != null
                ? worrySprite
                : (idleSprite != null ? idleSprite : blinkSprite);
        }
        else if (blinking && blinkSprite != null)
        {
            target = blinkSprite;
        }
        else
        {
            target = idleSprite != null
                ? idleSprite
                : (worrySprite != null ? worrySprite : blinkSprite);
        }

        if (target != null && spriteRenderer.sprite != target)
            spriteRenderer.sprite = target;
    }

    void Update()
    {
        CacheBaseTransformIfNeeded();
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        animTime += dt;

        if (shockTimer > 0f) shockTimer = Mathf.Max(0f, shockTimer - dt);
        if (slamFlinchTimer > 0f) slamFlinchTimer = Mathf.Max(0f, slamFlinchTimer - dt);

        bool stressed = forceStressed || currentStress >= stressThreshold || shockTimer > 0f || slamFlinchTimer > 0f;

        Vector3 offset;
        Vector3 scaleMul;

        if (stressed)
        {
            CancelBlink();

            float k = forceStressed
                ? 1f
                : Mathf.Clamp01((currentStress - stressThreshold) / Mathf.Max(1f, 100f - stressThreshold));
            if (shockTimer > 0f || slamFlinchTimer > 0f)
                k = Mathf.Max(k, 0.45f);

            float ampX = Mathf.Lerp(tremorMinAmpX, tremorMaxAmpX, k);
            float ampY = Mathf.Lerp(tremorMinAmpY, tremorMaxAmpY, k);

            float tx = (Mathf.Sin(animTime * 47f) * 0.62f + Mathf.Cos(animTime * 71f) * 0.38f) * ampX;
            float ty = (Mathf.Sin(animTime * 53f + 0.9f) * 0.60f + Mathf.Cos(animTime * 79f) * 0.40f) * ampY;

            float anxiousRate = Mathf.Lerp(4.2f, 6.8f, k);
            float anxiousBreath = Mathf.Sin(animTime * anxiousRate);

            offset = new Vector3(tx, ty + anxiousBreath * 0.003f, 0f);
            scaleMul = new Vector3(
                1f - anxiousBreath * 0.002f,
                1f + anxiousBreath * Mathf.Lerp(0.008f, 0.014f, k),
                1f);
            currentRollDeg = Mathf.Sin(animTime * 36f) * Mathf.Lerp(0.25f, 0.95f, k);
        }
        else
        {
            UpdateBlinkState(dt);

            float b = Mathf.Sin(animTime * breathSpeed);
            offset = new Vector3(0f, b * breathOffsetY, 0f);
            scaleMul = new Vector3(1f + b * breathScaleX, 1f + b * breathScaleY, 1f);
            currentRollDeg = 0f;
        }

        if (slamFlinchTimer > 0f)
        {
            float dur = Mathf.Max(0.01f, slamFlinchDuration);
            float u = 1f - slamFlinchTimer / dur;
            float env = (1f - u) * (1f - u);
            float jump = Mathf.Sin(Mathf.Min(u * 2.4f, 1f) * Mathf.PI) * env;

            offset += new Vector3(
                Mathf.Sin(u * 46f) * 0.022f * env,
                jump * 0.048f,
                jump * 0.045f);
            scaleMul.x *= 1f + jump * 0.025f;
            scaleMul.y *= 1f - jump * 0.032f;
            currentRollDeg += Mathf.Sin(u * 38f) * 2.2f * env;
        }

        ApplyCurrentSprite(stressed);

        transform.localPosition = baseLocalPos + offset;
        transform.localScale = new Vector3(
            baseLocalScale.x * scaleMul.x,
            baseLocalScale.y * scaleMul.y,
            baseLocalScale.z);
    }

    void UpdateBlinkState(float dt)
    {
        if (blinkSprite == null)
        {
            blinking = false;
            return;
        }

        if (blinking)
        {
            blinkPhaseTimer -= dt;
            if (blinkPhaseTimer <= 0f)
            {
                blinking = false;
                if (pendingDoubleBlink)
                {
                    pendingDoubleBlink = false;
                    doubleBlinkWait = Mathf.Max(0.05f, doubleBlinkGap);
                }
                else
                {
                    ScheduleNextBlink();
                }
            }
        }
        else if (doubleBlinkWait > 0f)
        {
            doubleBlinkWait -= dt;
            if (doubleBlinkWait <= 0f)
            {
                blinking = true;
                blinkPhaseTimer = NextBlinkDuration();
            }
        }
        else
        {
            nextBlinkIn -= dt;
            if (nextBlinkIn <= 0f)
            {
                blinking = true;
                blinkPhaseTimer = NextBlinkDuration();
                pendingDoubleBlink = Random.value < doubleBlinkChance;
            }
        }
    }

    void LateUpdate()
    {
        if (!billboardToCamera) return;
        Camera cam = Camera.main;
        if (cam == null && ScreenManager.Instance != null)
            cam = ScreenManager.Instance.cam;
        if (cam == null) return;

        // Лицевая сторона SpriteRenderer смотрит вдоль -forward, поэтому +Z направляем ОТ камеры (без зеркалирования).
        Vector3 away = transform.position - cam.transform.position;
        away.y = 0f;
        if (away.sqrMagnitude > 0.0001f)
            transform.rotation = Quaternion.LookRotation(away.normalized, Vector3.up) * Quaternion.Euler(0f, 0f, currentRollDeg);
    }
}
