using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Затемнение экрана для переходов: плавно в чёрный, на чёрном - подпись (название дела), действие
/// (например, загрузка сцены), затем плавно обратно. Живёт поверх всего и не пропадает при перезагрузке сцены.
/// </summary>
public class ScreenFader : MonoBehaviour
{
    const float FadeOutTime = 0.6f;
    const float HoldTime = 1.3f;
    const float FadeInTime = 0.7f;

    static ScreenFader instance;

    CanvasGroup group;
    TextMeshProUGUI caption;
    bool busy;

    /// <summary>Идёт переход - ввод в игре игнорируется.</summary>
    public static bool Busy { get { return instance != null && instance.busy; } }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatic()
    {
        instance = null;
    }

    static ScreenFader Instance
    {
        get
        {
            if (instance == null) Create();
            return instance;
        }
    }

    /// <summary>Затемнить, показать подпись, на чёрном выполнить atBlack, затем проявить картинку и вызвать done.</summary>
    public static void Transition(string captionText, Action atBlack, Action done = null)
    {
        var f = Instance;
        if (f.busy) return;
        f.StartCoroutine(f.Run(captionText, atBlack, done));
    }

    static void Create()
    {
        var go = new GameObject("ScreenFader");
        DontDestroyOnLoad(go);
        var canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        var scaler = go.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        go.AddComponent<GraphicRaycaster>();

        instance = go.AddComponent<ScreenFader>();
        instance.group = go.AddComponent<CanvasGroup>();
        instance.group.alpha = 0f;
        instance.group.blocksRaycasts = false;

        var black = UIFactory.MakePanel("Black", go.transform, Color.black);
        black.raycastTarget = true;
        instance.caption = UIFactory.MakeText("Caption", go.transform, "", 46, TextAlignmentOptions.Center, new Color(0.92f, 0.90f, 0.84f));
        UIFactory.ApplyUnifiedFont(instance.caption);
        UIFactory.Pad(instance.caption.rectTransform, 160, 0, 160, 0);
    }

    IEnumerator Run(string text, Action atBlack, Action done)
    {
        busy = true;
        group.blocksRaycasts = true;
        caption.text = "";
        yield return Fade(group.alpha, 1f, FadeOutTime);

        caption.text = text;
        caption.alpha = 0f;
        if (atBlack != null) atBlack();
        // загрузка сцены завершается в конце кадра; ждём, пока новая сцена проснётся
        yield return null;
        yield return null;

        float t = 0f;
        while (t < HoldTime)
        {
            t += Time.unscaledDeltaTime;
            caption.alpha = Mathf.Clamp01(t / 0.35f) * Mathf.Clamp01((HoldTime - t) / 0.35f + 0.0001f);
            yield return null;
        }
        caption.alpha = 0f;

        yield return Fade(1f, 0f, FadeInTime);
        caption.text = "";
        group.blocksRaycasts = false;
        busy = false;
        if (done != null) done();
    }

    IEnumerator Fade(float from, float to, float time)
    {
        float t = 0f;
        while (t < time)
        {
            // шаг ограничен: кадр загрузки сцены бывает долгим, а переход должен остаться плавным
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            group.alpha = Mathf.Lerp(from, to, Mathf.SmoothStep(0f, 1f, t / time));
            yield return null;
        }
        group.alpha = to;
    }
}
