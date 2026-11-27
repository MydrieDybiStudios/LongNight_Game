using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Анимация картотечного шкафа: выдвижение и возврат металлических ящиков со звуком.
/// Поддерживает как несколько ящиков (Drawer_*), так и один дочерний меш (Плоскость.006 в archive.fbx).
/// </summary>
public class ArchiveCabinetAnimator : MonoBehaviour
{
    public static ArchiveCabinetAnimator Instance { get; private set; }

    [Header("Ящики шкафа (если пусто - ищутся Плоскость.006 / Drawer_*)")]
    public Transform[] drawers;
    public Vector3 openLocalOffset = new Vector3(-0.285f, 0f, 0f);
    public bool autoComputeOutwardOffset = true;
    public float worldPullOutDistance = 0.54f;
    public float slideDuration = 0.42f;

    public bool IsDrawerOpen { get { return activeDrawerIndex >= 0; } }

    [Header("Звук металла")]
    public AudioSource audioSource;
    [Tooltip("Звук выдвижения металлического ящика (если пусто - процедурный фолбэк)")]
    public AudioClip openMetalClip;
    [Tooltip("Звук задвигания ящика обратно")]
    public AudioClip closeMetalClip;
    [Range(0f, 1f)] public float sfxVolume = 0.72f;

    Vector3[] baseLocalPositions;
    bool baseCached;
    int activeDrawerIndex = -1;
    Coroutine slideRoutine;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        Instance = null;
    }

    void Awake()
    {
        Instance = this;
        AutoBindDrawers();
        EnsureSetup();
    }

    public static void NotifyEntryOpened(int entryIndex)
    {
        var anim = Instance != null ? Instance : FindFirstObjectByType<ArchiveCabinetAnimator>(FindObjectsInactive.Include);
        if (anim != null) anim.OpenDrawer(entryIndex);
    }

    public static void NotifyArchiveClosed()
    {
        var anim = Instance != null ? Instance : FindFirstObjectByType<ArchiveCabinetAnimator>(FindObjectsInactive.Include);
        if (anim != null) anim.CloseActiveDrawer();
    }

    bool HasValidDrawers()
    {
        if (drawers == null || drawers.Length == 0) return false;
        for (int i = 0; i < drawers.Length; i++)
        {
            if (drawers[i] != null) return true;
        }
        return false;
    }

    /// <summary>Находит выдвижной ящик архива (в первую очередь Плоскость.006 из archive.fbx).</summary>
    public void AutoBindDrawers()
    {
        if (!HasValidDrawers())
        {
            var found = new List<Transform>();
            foreach (var t in GetComponentsInChildren<Transform>(true))
            {
                if (t == transform) continue;
                if (string.Equals(t.name, "Плоскость.006", System.StringComparison.OrdinalIgnoreCase))
                    found.Add(t);
            }
            if (found.Count == 0)
            {
                foreach (var t in GetComponentsInChildren<Transform>(true))
                {
                    if (t == transform) continue;
                    string low = t.name.ToLowerInvariant();
                    if (low.Contains("drawer") || low.Contains("ящик")) found.Add(t);
                }
            }
            drawers = found.ToArray();
            baseCached = false;
        }
        if (audioSource == null)
            audioSource = GetComponent<AudioSource>();
    }

    public void EnsureSetup()
    {
        AutoBindDrawers();

        if (!baseCached && drawers != null)
        {
            baseLocalPositions = new Vector3[drawers.Length];
            for (int i = 0; i < drawers.Length; i++)
                baseLocalPositions[i] = drawers[i] != null ? drawers[i].localPosition : Vector3.zero;
            baseCached = true;
        }

        if (audioSource == null)
        {
            audioSource = GetComponent<AudioSource>();
            if (audioSource == null) audioSource = gameObject.AddComponent<AudioSource>();
        }
        audioSource.playOnAwake = false;
        audioSource.loop = false;
        if (audioSource.spatialBlend < 0.01f) audioSource.spatialBlend = 0.4f;
    }

    Vector3 GetOpenLocalOffset(Transform drawer)
    {
        if (autoComputeOutwardOffset && drawer != null)
        {
            var r = drawer.GetComponent<Renderer>();
            if (r == null) r = drawer.GetComponentInChildren<Renderer>();
            if (r != null && drawer.parent != null)
            {
                float cx = r.bounds.center.x;
                Vector3 worldDir = cx < 0f ? Vector3.right : Vector3.left;
                Vector3 v = drawer.parent.InverseTransformVector(worldDir * Mathf.Max(0.15f, worldPullOutDistance));
                if (v.sqrMagnitude > 0.0001f) return v;
            }
        }
        return openLocalOffset;
    }

    /// <summary>Плавно выдвигает ящик с номером index (остальные ящики предварительно задвигаются).</summary>
    public void OpenDrawer(int index = 0)
    {
        EnsureSetup();
        if (drawers == null || drawers.Length == 0) return;
        int targetIdx = ((index % drawers.Length) + drawers.Length) % drawers.Length;
        if (targetIdx == activeDrawerIndex) return;

        int prevIdx = activeDrawerIndex;
        activeDrawerIndex = targetIdx;

        if (!gameObject.activeInHierarchy)
        {
            if (prevIdx >= 0 && prevIdx < drawers.Length && drawers[prevIdx] != null)
                drawers[prevIdx].localPosition = baseLocalPositions[prevIdx];
            if (drawers[targetIdx] != null)
                drawers[targetIdx].localPosition = baseLocalPositions[targetIdx] + GetOpenLocalOffset(drawers[targetIdx]);
            return;
        }

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(SlideTransitionRoutine(prevIdx, targetIdx));
    }

    /// <summary>Плавно задвигает текущий открытый ящик обратно со звуком металла.</summary>
    public void CloseActiveDrawer()
    {
        EnsureSetup();
        if (activeDrawerIndex < 0) return;
        int prevIdx = activeDrawerIndex;
        activeDrawerIndex = -1;

        if (!gameObject.activeInHierarchy)
        {
            if (prevIdx < drawers.Length && drawers[prevIdx] != null)
                drawers[prevIdx].localPosition = baseLocalPositions[prevIdx];
            return;
        }

        if (slideRoutine != null) StopCoroutine(slideRoutine);
        slideRoutine = StartCoroutine(SlideTransitionRoutine(prevIdx, -1));
    }

    public void CloseAllDrawers()
    {
        EnsureSetup();
        activeDrawerIndex = -1;
        if (slideRoutine != null)
        {
            StopCoroutine(slideRoutine);
            slideRoutine = null;
        }
        if (drawers == null || baseLocalPositions == null) return;
        for (int i = 0; i < drawers.Length; i++)
        {
            if (drawers[i] != null) drawers[i].localPosition = baseLocalPositions[i];
        }
    }

    IEnumerator SlideTransitionRoutine(int closeIdx, int openIdx)
    {
        float dur = Mathf.Max(0.12f, slideDuration);

        if (closeIdx >= 0 && closeIdx < drawers.Length && drawers[closeIdx] != null)
        {
            PlayMetalClip(false);
            Vector3 fromPos = drawers[closeIdx].localPosition;
            Vector3 toPos = baseLocalPositions[closeIdx];
            float t = 0f;
            while (t < 1f)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / (dur * 0.85f);
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                if (drawers[closeIdx] != null)
                    drawers[closeIdx].localPosition = Vector3.Lerp(fromPos, toPos, k);
                yield return null;
            }
            if (drawers[closeIdx] != null) drawers[closeIdx].localPosition = toPos;
        }

        if (openIdx >= 0 && openIdx < drawers.Length && drawers[openIdx] != null)
        {
            PlayMetalClip(true);
            Vector3 fromPos = drawers[openIdx].localPosition;
            Vector3 toPos = baseLocalPositions[openIdx] + GetOpenLocalOffset(drawers[openIdx]);
            float t = 0f;
            while (t < 1f)
            {
                t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / dur;
                float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t));
                if (drawers[openIdx] != null)
                    drawers[openIdx].localPosition = Vector3.Lerp(fromPos, toPos, k);
                yield return null;
            }
            if (drawers[openIdx] != null) drawers[openIdx].localPosition = toPos;
        }

        slideRoutine = null;
    }

    void PlayMetalClip(bool opening)
    {
        if (audioSource == null) return;
        AudioClip clip = opening ? openMetalClip : closeMetalClip;
        if (clip == null)
        {
            SoundManager.Play(Sfx.ArchiveSlide, sfxVolume);
            return;
        }
        audioSource.pitch = opening ? Random.Range(0.96f, 1.04f) : Random.Range(0.84f, 0.92f);
        audioSource.PlayOneShot(clip, sfxVolume * SoundManager.EffectsEffectiveVolume);
    }
}
