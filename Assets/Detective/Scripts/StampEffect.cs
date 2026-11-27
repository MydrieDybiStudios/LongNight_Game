using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Штамп при вынесении приговора с анимацией удара, звуком и проявлением оттиска.
/// </summary>
public class StampEffect : MonoBehaviour
{
    [Tooltip("Слой поверх окон; включается только на время штампа и перехватывает клики")]
    public GameObject root;
    public RectTransform stamp;
    public CanvasGroup stampGroup;
    public TMP_Text nameText;
    public TMP_Text stampWordText;
    public Graphic[] inkGraphics;

    [Header("Анимация")]
    public float windUp = 0.22f;
    public float slam = 0.13f;
    public float soakTime = 0.20f;
    public float shakeTime = 0.26f;
    public float shakeAmplitude = 15f;
    public float hold = 1.15f;
    public float startScale = 2.6f;
    public float tilt = -9f;

    static readonly Color GuiltyInk = new Color(0.68f, 0.10f, 0.08f, 0.94f);
    static readonly Color AcquitInk = new Color(0.11f, 0.42f, 0.28f, 0.94f);

    public bool Playing { get; private set; }

    public void Play(string accusedName, RectTransform shakeTarget, Action done)
    {
        Play(accusedName, "ВИНОВЕН", false, shakeTarget, done);
    }

    public void Play(string subjectName, string word, bool acquitStyle, RectTransform shakeTarget, Action done)
    {
        if (Playing) return;
        StartCoroutine(Run(subjectName, word, acquitStyle, shakeTarget, done));
    }

    IEnumerator Run(string subjectName, string word, bool acquitStyle, RectTransform shakeTarget, Action done)
    {
        Playing = true;
        EnsureStampGraphics();
        if (nameText != null) nameText.text = (subjectName ?? "").ToUpperInvariant();
        if (stampWordText != null) stampWordText.text = string.IsNullOrEmpty(word) ? "ВИНОВЕН" : word;

        Color inkCol = acquitStyle ? AcquitInk : GuiltyInk;
        ApplyInkColor(inkCol, 0.15f);

        stamp.localRotation = Quaternion.Euler(0, 0, tilt - 5f);
        stamp.localScale = Vector3.one * (startScale * 0.85f);
        stampGroup.alpha = 0f;
        root.SetActive(true);
        root.transform.SetAsLastSibling();

        SoundManager.Play(Sfx.StampWindup, 0.8f);
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.05f, windUp);
            float k = Ease.OutCubic(t);
            stamp.localScale = Vector3.one * Mathf.Lerp(startScale * 0.85f, startScale * 1.12f, k);
            stamp.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(tilt - 5f, tilt + 4f, k));
            stampGroup.alpha = Mathf.Lerp(0f, 0.72f, k);
            yield return null;
        }

        t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.04f, slam);
            float eased = Ease.InCubic(t);
            stamp.localScale = Vector3.one * Mathf.Lerp(startScale * 1.12f, 1f, eased);
            stamp.localRotation = Quaternion.Euler(0, 0, Mathf.Lerp(tilt + 4f, tilt, eased));
            stampGroup.alpha = Mathf.Lerp(0.72f, 1f, eased);
            yield return null;
        }
        stamp.localScale = Vector3.one;
        stamp.localRotation = Quaternion.Euler(0, 0, tilt);
        stampGroup.alpha = 1f;

        SoundManager.Play(Sfx.Stamp, 1f);
        CameraShaker.Shake(0.24f, 0.045f);

        Vector2 basePos = shakeTarget != null ? shakeTarget.anchoredPosition : Vector2.zero;
        float elapsed = 0f;
        float totalImpact = Mathf.Max(shakeTime, soakTime);
        while (elapsed < totalImpact)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float shakeFade = 1f - Mathf.Clamp01(elapsed / shakeTime);
            if (shakeTarget != null && elapsed < shakeTime)
                shakeTarget.anchoredPosition = basePos + UnityEngine.Random.insideUnitCircle * (shakeAmplitude * shakeFade);
            stamp.localScale = Vector3.one * (1f + 0.04f * shakeFade);

            float soakK = Ease.OutCubic(Mathf.Clamp01(elapsed / soakTime));
            ApplyInkColor(inkCol, Mathf.Lerp(0.45f, inkCol.a, soakK));
            yield return null;
        }
        if (shakeTarget != null) shakeTarget.anchoredPosition = basePos;
        stamp.localScale = Vector3.one;
        ApplyInkColor(inkCol, inkCol.a);

        yield return new WaitForSecondsRealtime(hold);

        root.SetActive(false);
        Playing = false;
        if (done != null) done();
    }

    void EnsureStampGraphics()
    {
        if (stamp == null) return;
        if (stampWordText == null)
        {
            var g = stamp.Find("Guilty");
            if (g != null) stampWordText = g.GetComponent<TMP_Text>();
        }
        if (inkGraphics == null || inkGraphics.Length == 0)
            inkGraphics = stamp.GetComponentsInChildren<Graphic>(true);
    }

    void ApplyInkColor(Color c, float alpha)
    {
        if (inkGraphics == null) return;
        c.a = alpha;
        foreach (var g in inkGraphics)
        {
            if (g != null) g.color = c;
        }
    }
}
