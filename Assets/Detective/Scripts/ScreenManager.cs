using System;
using System.Collections;
using UnityEngine;

public enum GameScreen { Desk, Interrogation, Board, Archive }

/// <summary>
/// Плавные перелёты одной камеры между зонами кабинета (Стол -> Телефон -> Допрос -> Доска -> Архив),
/// мягкое дыхание в покое и безопасное наложение CameraShaker без дрейфа.
/// </summary>
public class ScreenManager : MonoBehaviour
{
    public static ScreenManager Instance { get; private set; }

    public Camera cam;
    public Transform deskAnchor;
    public Transform interrogationAnchor;
    public Transform boardAnchor;
    public Transform archiveAnchor;

    [Header("Дополнительные крупные планы (необязательно - вычисляются автоматически)")]
    public Transform phoneAnchor;
    public Transform interrogationCloseAnchor;

    [Header("Параметры перелёта")]
    public float duration = 0.65f;
    public float defaultFov = 58f;
    public float interrogationCloseFov = 46f;
    public float phoneFov = 44f;
    public float boardFov = 54f;
    public float archiveFov = 56f;
    [Tooltip("Высота лёгкой дуги камеры при перелёте между зонами")]
    public float arcHeight = 0.12f;

    public GameScreen Current { get; private set; }
    public bool IsTransitioning { get; private set; }
    public event Action<GameScreen> Changed;

    Coroutine moveRoutine;
    Vector3 basePos;
    Quaternion baseRot;
    float baseFov;
    CameraShaker shaker;
    bool phoneFocused;
    bool interrogationFocused;
    bool folderFocused;
    bool doorGlanceFocused;

    void Awake()
    {
        Instance = this;
        Current = GameScreen.Desk;
        if (cam == null) cam = Camera.main;
        UpgradeLegacyCameraAnchorsIfNeeded();
        if (cam != null)
        {
            if (defaultFov <= 1f) defaultFov = 58f;
            baseFov = defaultFov;
            if (deskAnchor != null)
            {
                basePos = deskAnchor.position;
                baseRot = deskAnchor.rotation;
            }
            else
            {
                basePos = cam.transform.position;
                baseRot = cam.transform.rotation;
            }
            cam.transform.SetPositionAndRotation(basePos, baseRot);
            cam.fieldOfView = baseFov;
            shaker = CameraShaker.Ensure(cam);
        }
    }

    /// <summary>Выставляет обзорные точки камеры на уровне глаз сидящего следователя (без нависания в столешницу).</summary>
    public static void ApplyRecommendedAnchors(ScreenManager sm)
    {
        if (sm == null) return;
        sm.defaultFov = 58f;
        sm.interrogationCloseFov = 46f;
        sm.phoneFov = 44f;
        sm.boardFov = 54f;
        sm.archiveFov = 56f;
        sm.arcHeight = 0.12f;

        if (sm.deskAnchor != null)
            sm.deskAnchor.SetPositionAndRotation(new Vector3(0f, 2.22f, -2.45f), Quaternion.Euler(24f, 0f, 0f));
        if (sm.interrogationAnchor != null)
            sm.interrogationAnchor.SetPositionAndRotation(new Vector3(0f, 1.72f, -1.05f), Quaternion.Euler(10f, 0f, 0f));
        if (sm.interrogationCloseAnchor != null)
            sm.interrogationCloseAnchor.SetPositionAndRotation(new Vector3(0f, 1.62f, -0.35f), Quaternion.Euler(7f, 0f, 0f));
        if (sm.phoneAnchor != null)
            sm.phoneAnchor.SetPositionAndRotation(new Vector3(1.18f, 1.68f, -0.82f), Quaternion.Euler(40f, 22f, 0f));
        if (sm.boardAnchor != null)
            sm.boardAnchor.SetPositionAndRotation(new Vector3(1.25f, 1.68f, -0.20f), Quaternion.Euler(0f, 90f, 0f));
        if (sm.archiveAnchor != null)
            sm.archiveAnchor.SetPositionAndRotation(new Vector3(-1.15f, 1.52f, -0.20f), Quaternion.Euler(4f, -90f, 0f));
    }

    void UpgradeLegacyCameraAnchorsIfNeeded()
    {
        if (deskAnchor == null) return;
        float pitch = Mathf.DeltaAngle(0f, deskAnchor.eulerAngles.x);
        bool isLegacy = deskAnchor.position.y > 2.65f || deskAnchor.position.z > -1.95f || pitch > 38f || defaultFov < 54f;
        if (isLegacy)
            ApplyRecommendedAnchors(this);
    }

    Transform AnchorFor(GameScreen screen)
    {
        switch (screen)
        {
            case GameScreen.Interrogation: return interrogationAnchor;
            case GameScreen.Board: return boardAnchor;
            case GameScreen.Archive: return archiveAnchor;
            default: return deskAnchor;
        }
    }

    public void GoTo(GameScreen screen)
    {
        if (screen == Current && !phoneFocused && !interrogationFocused && !folderFocused && !doorGlanceFocused) return;
        if (phoneFocused)
        {
            RotaryDialAnimator.NotifyHandsetPickup(false);
        }
        phoneFocused = false;
        folderFocused = false;
        doorGlanceFocused = false;
        if (screen != GameScreen.Interrogation) interrogationFocused = false;

        bool changed = screen != Current;
        Current = screen;
        if (changed && Changed != null) Changed(screen);

        var target = AnchorFor(screen);
        if (target == null) return;
        float targetFov = FovFor(screen);
        StartGlide(target.position, target.rotation, targetFov, duration);
    }

    float FovFor(GameScreen screen)
    {
        switch (screen)
        {
            case GameScreen.Interrogation: return interrogationFocused ? interrogationCloseFov : defaultFov;
            case GameScreen.Board: return boardFov > 1f ? boardFov : defaultFov;
            case GameScreen.Archive: return archiveFov > 1f ? archiveFov : defaultFov;
            default: return defaultFov;
        }
    }

    /// <summary>Плавный наезд на телефон на столе и возврат к общему плану стола.</summary>
    public void FocusPhone(bool on)
    {
        phoneFocused = on;
        folderFocused = false;
        if (on)
        {
            Current = GameScreen.Desk;
            if (phoneAnchor != null)
            {
                StartGlide(phoneAnchor.position, phoneAnchor.rotation, phoneFov, 0.45f);
            }
            else
            {
                Vector3 pos = new Vector3(1.18f, 1.68f, -0.82f);
                Quaternion rot = Quaternion.Euler(40f, 22f, 0f);
                StartGlide(pos, rot, phoneFov, 0.45f);
            }
        }
        else
        {
            RotaryDialAnimator.NotifyHandsetPickup(false);
            if (Current == GameScreen.Desk && deskAnchor != null)
            {
                StartGlide(deskAnchor.position, deskAnchor.rotation, defaultFov, 0.45f);
            }
        }
    }

    /// <summary>Плавный наезд на папку дела на левом краю стола при вынесении вердикта.</summary>
    public void FocusCaseFolder(bool on)
    {
        folderFocused = on;
        phoneFocused = false;
        if (on)
        {
            Current = GameScreen.Desk;
            Vector3 pos = new Vector3(-1.12f, 1.56f, -0.78f);
            Quaternion rot = Quaternion.Euler(38f, -14f, 0f);
            StartGlide(pos, rot, 44f, 0.34f);
        }
        else if (Current == GameScreen.Desk && deskAnchor != null)
        {
            StartGlide(deskAnchor.position, deskAnchor.rotation, defaultFov, 0.38f);
        }
    }

    /// <summary>Поворот камеры в сторону входа при шагах и открытии двери на допросе.</summary>
    public void GlanceDoorForEntrance(bool towardDoor)
    {
        doorGlanceFocused = towardDoor;
        if (Current != GameScreen.Interrogation) return;
        if (towardDoor)
        {
            Vector3 anchorPos = interrogationAnchor != null ? interrogationAnchor.position : new Vector3(0f, 1.72f, -1.05f);
            StartGlide(anchorPos + new Vector3(-0.08f, 0.02f, -0.05f), Quaternion.Euler(8f, -56f, 0f), 52f, 0.48f);
        }
        else
        {
            FocusInterrogationSuspect(true);
        }
    }

    /// <summary>Приближение камеры к стулу подозреваемого при начале допроса и отъезд после окончания.</summary>
    public void FocusInterrogationSuspect(bool on)
    {
        interrogationFocused = on;
        doorGlanceFocused = false;
        if (Current != GameScreen.Interrogation) return;
        if (on)
        {
            if (interrogationCloseAnchor != null)
            {
                StartGlide(interrogationCloseAnchor.position, interrogationCloseAnchor.rotation, interrogationCloseFov, 0.65f);
            }
            else if (interrogationAnchor != null)
            {
                Vector3 pos = interrogationAnchor.position + interrogationAnchor.forward * 0.42f + Vector3.down * 0.04f;
                StartGlide(pos, interrogationAnchor.rotation, interrogationCloseFov, 0.65f);
            }
        }
        else if (interrogationAnchor != null)
        {
            StartGlide(interrogationAnchor.position, interrogationAnchor.rotation, defaultFov, 0.55f);
        }
    }

    void StartGlide(Vector3 targetPos, Quaternion targetRot, float targetFov, float glideDuration)
    {
        if (moveRoutine != null) StopCoroutine(moveRoutine);
        float speedMul = Mathf.Clamp(GameSettings.CameraSmoothness, 0.5f, 1.5f);
        float effectiveDuration = Mathf.Max(0.12f, glideDuration / speedMul);
        moveRoutine = StartCoroutine(MoveRoutine(targetPos, targetRot, targetFov, effectiveDuration));
    }

    IEnumerator MoveRoutine(Vector3 targetPos, Quaternion targetRot, float targetFov, float glideDuration)
    {
        IsTransitioning = true;
        Vector3 fromPos = basePos;
        Quaternion fromRot = baseRot;
        float fromFov = baseFov;
        float arc = Vector3.Distance(fromPos, targetPos) > 0.8f ? arcHeight : 0f;

        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / glideDuration;
            float raw = Mathf.Clamp01(t);
            float k = Ease.InOutCubic(raw);
            Vector3 p = Vector3.Lerp(fromPos, targetPos, k);
            p.y += Mathf.Sin(raw * Mathf.PI) * arc;
            basePos = p;
            baseRot = Quaternion.Slerp(fromRot, targetRot, k);
            baseFov = Mathf.Lerp(fromFov, targetFov, k);
            yield return null;
        }

        basePos = targetPos;
        baseRot = targetRot;
        baseFov = targetFov;
        IsTransitioning = false;
        moveRoutine = null;
    }

    void LateUpdate()
    {
        if (cam == null) return;
        float time = Time.unscaledTime;
        float swayScale = Mathf.Clamp(GameSettings.CameraSmoothness, 0.5f, 1.5f);
        Vector3 breathPos = new Vector3(
            Mathf.Sin(time * 0.42f) * 0.004f * swayScale,
            Mathf.Sin(time * 0.88f) * 0.007f * swayScale,
            0f);
        float swayX = Mathf.Sin(time * 0.55f) * 0.11f * swayScale;
        float swayY = Mathf.Cos(time * 0.42f) * 0.09f * swayScale;
        Vector3 shakePos = shaker != null ? shaker.CurrentOffset : Vector3.zero;
        Vector3 shakeRot = shaker != null ? shaker.CurrentEulerOffset : Vector3.zero;

        cam.transform.SetPositionAndRotation(
            basePos + breathPos + shakePos,
            baseRot * Quaternion.Euler(swayX + shakeRot.x, swayY + shakeRot.y, shakeRot.z));
        cam.fieldOfView = baseFov;
    }
}
