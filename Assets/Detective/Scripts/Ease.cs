using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Кривые интерполяции и корутинный твиннер на unscaled-времени.
/// </summary>
public static class Ease
{
    public static float Linear(float t)
    {
        return Mathf.Clamp01(t);
    }

    public static float OutQuad(float t)
    {
        t = Mathf.Clamp01(t);
        return 1f - (1f - t) * (1f - t);
    }

    public static float OutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        float inv = 1f - t;
        return 1f - inv * inv * inv;
    }

    public static float InCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t * t * t;
    }

    public static float InOutCubic(float t)
    {
        t = Mathf.Clamp01(t);
        return t < 0.5f ? 4f * t * t * t : 1f - Mathf.Pow(-2f * t + 2f, 3f) / 2f;
    }

    public static float OutBack(float t)
    {
        t = Mathf.Clamp01(t);
        const float c1 = 1.70158f;
        const float c3 = c1 + 1f;
        float x = t - 1f;
        return 1f + c3 * x * x * x + c1 * x * x;
    }

    public static IEnumerator Tween(float duration, Action<float> apply, Func<float, float> ease = null, bool unscaled = true)
    {
        if (ease == null) ease = OutCubic;
        if (duration <= 0.0001f)
        {
            if (apply != null) apply(1f);
            yield break;
        }
        float t = 0f;
        while (t < 1f)
        {
            float dt = unscaled ? Mathf.Min(Time.unscaledDeltaTime, 0.05f) : Mathf.Min(Time.deltaTime, 0.05f);
            t += dt / duration;
            if (apply != null) apply(ease(Mathf.Clamp01(t)));
            yield return null;
        }
        if (apply != null) apply(1f);
    }
}
