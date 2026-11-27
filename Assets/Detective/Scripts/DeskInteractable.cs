using System.Collections.Generic;
using UnityEngine;

public enum DeskKind { CaseFolder, Evidence, Phone, Notebook, Archive, OldNewspapers, InterrogationChair }

/// <summary>
/// Интерактивный 3D-предмет на столе и в кабинете: плавный вертикальный подъём при наведении,
/// отклик при ударе по столу и вибрация телефона.
/// </summary>
public class DeskInteractable : MonoBehaviour
{
    static readonly List<DeskInteractable> Active = new List<DeskInteractable>();

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Active.Clear();
    }

    public DeskKind kind;
    public string displayName;
    [Tooltip("Подсказка действия при наведении курсора")]
    public string actionHint;
    [Tooltip("Экран, на котором предмет можно нажать")]
    public GameScreen screen = GameScreen.Desk;
    [Tooltip("Только для kind = Evidence. Заполняется DeskSetup из текущего дела.")]
    public string evidenceId;

    public string GetHoverHint()
    {
        if (kind == DeskKind.CaseFolder && (string.IsNullOrEmpty(actionHint) || actionHint == "Открыть папку дела"))
            return "Открыть папку для вынесения приговора";
        if (!string.IsNullOrEmpty(actionHint)) return actionHint;
        switch (kind)
        {
            case DeskKind.CaseFolder: return "Открыть папку для вынесения приговора";
            case DeskKind.Evidence:
                string low = string.IsNullOrEmpty(displayName) ? "" : displayName.ToLowerInvariant();
                if (low.Contains("витрин") || low.Contains("слепок") || low.Contains("отпечат") ||
                    low.Contains("канистр") || low.Contains("замок") || low.Contains("осколк") || low.Contains("час"))
                    return "Осмотреть вещдок";
                return "Осмотреть документ";
            case DeskKind.Phone: return "Позвонить";
            case DeskKind.Notebook: return "Открыть блокнот";
            case DeskKind.Archive: return "Архив";
            case DeskKind.OldNewspapers: return "Прочесть подшивку газет";
            case DeskKind.InterrogationChair: return "Вызвать на допрос";
            default: return "Осмотреть";
        }
    }

    Vector3 basePos;
    Quaternion baseRot;
    Vector3 baseScale;
    bool transformCached;

    bool highlighted;
    bool urgentRinging;

    float hoverBlend;
    float pickupImpulse;
    float slamTimer;
    float slamDuration = 0.34f;
    float slamStrength = 1f;
    float slamSeed;

    void OnEnable()
    {
        if (!Active.Contains(this)) Active.Add(this);
    }

    void OnDisable()
    {
        Active.Remove(this);
        if (transformCached)
        {
            hoverBlend = 0f;
            pickupImpulse = 0f;
            slamTimer = 0f;
            transform.localPosition = basePos;
            transform.localRotation = baseRot;
            transform.localScale = baseScale;
        }
    }

    public static void JoltDeskObjects(float strength = 1f)
    {
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            var item = Active[i];
            if (item == null || !item.gameObject.activeInHierarchy) continue;
            if (item.screen != GameScreen.Desk || item.kind == DeskKind.Archive) continue;
            item.PlaySlamJolt(strength);
        }
    }

    public void RefreshBaseTransform()
    {
        transformCached = true;
        basePos = transform.localPosition;
        baseRot = transform.localRotation;
        baseScale = transform.localScale;
    }

    void CacheTransform()
    {
        if (transformCached) return;
        RefreshBaseTransform();
    }

    public void SetHighlight(bool on)
    {
        CacheTransform();
        if (on && !highlighted)
        {
            if (kind == DeskKind.CaseFolder || kind == DeskKind.Evidence || kind == DeskKind.Notebook || kind == DeskKind.OldNewspapers)
                SoundManager.Play(Sfx.PaperHover, 0.50f);
        }
        highlighted = on;
    }

    public void PlayPickupImpulse()
    {
        if (kind == DeskKind.Archive || kind == DeskKind.InterrogationChair) return;
        CacheTransform();
        pickupImpulse = 1f;
    }

    public void PlaySlamJolt(float strength = 1f)
    {
        if (kind == DeskKind.Archive || kind == DeskKind.InterrogationChair || !gameObject.activeInHierarchy) return;
        CacheTransform();
        slamDuration = 0.34f;
        slamTimer = slamDuration;
        slamStrength = Mathf.Clamp(strength, 0.25f, 2f);
        slamSeed = Random.Range(0f, 30f);
    }

    public void SetPulse(bool on)
    {
    }

    public void SetUrgentRing(bool on)
    {
        CacheTransform();
        urgentRinging = on;
    }

    void Update()
    {
        CacheTransform();
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);

        bool canHoverLift = highlighted && kind != DeskKind.Archive && kind != DeskKind.InterrogationChair;
        float targetHover = canHoverLift ? 1f : 0f;
        hoverBlend = Mathf.Lerp(hoverBlend, targetHover, 1f - Mathf.Exp(-dt * 14f));
        if (!canHoverLift && hoverBlend < 0.0005f) hoverBlend = 0f;

        pickupImpulse = Mathf.MoveTowards(pickupImpulse, 0f, dt * 4.5f);

        float liftAmount = (kind == DeskKind.Archive || kind == DeskKind.InterrogationChair)
            ? 0f
            : (kind == DeskKind.Phone ? 0.022f : 0.032f);
        float impulseLift = (kind == DeskKind.Archive || kind == DeskKind.InterrogationChair)
            ? 0f
            : Mathf.Sin(pickupImpulse * Mathf.PI) * 0.028f;
        float lift = hoverBlend * liftAmount + impulseLift;

        Vector3 ringJitter = Vector3.zero;
        if (urgentRinging)
        {
            float buzz = Mathf.Sin(Time.unscaledTime * 58f);
            ringJitter = new Vector3(buzz * 0.014f, Mathf.Abs(buzz) * 0.008f, 0f);
        }

        float slamHop = 0f;
        float slamTiltX = 0f;
        float slamTiltZ = 0f;
        if (slamTimer > 0f)
        {
            slamTimer = Mathf.Max(0f, slamTimer - dt);
            float u = 1f - slamTimer / Mathf.Max(0.01f, slamDuration);
            float env = (1f - u) * (1f - u);
            float bounce = Mathf.Abs(Mathf.Sin(u * Mathf.PI * 2.2f));
            float heavyMul = kind == DeskKind.Phone ? 0.55f : 1f;
            slamHop = bounce * env * 0.044f * slamStrength * heavyMul;
            slamTiltX = Mathf.Sin(u * 38f + slamSeed) * env * 2.8f * slamStrength * heavyMul;
            slamTiltZ = Mathf.Cos(u * 44f + slamSeed * 1.7f) * env * 3.4f * slamStrength * heavyMul;
        }

        transform.localPosition = basePos + new Vector3(0f, lift + slamHop, 0f) + ringJitter;
        transform.localRotation = baseRot * Quaternion.Euler(slamTiltX, 0f, slamTiltZ);
        transform.localScale = baseScale;
    }
}
