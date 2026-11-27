using UnityEngine;

/// <summary>Метка на модели улики. Создаётся в рантайме из HotspotData; скрытая метка не видна и не нажимается.</summary>
public class Hotspot : MonoBehaviour
{
    public HotspotData data;
    public bool found;
    public bool hovered;
    public bool revealed = true;

    public const float BaseSize = 0.115f;

    Renderer rend;
    Collider col;
    float foundPulseTimer;

    void Awake()
    {
        rend = GetComponent<Renderer>();
        col = GetComponent<Collider>();
    }

    public void SetRevealed(bool on)
    {
        revealed = on;
        if (rend != null) rend.enabled = on;
        if (col != null) col.enabled = on;
    }

    public void PlayFoundPulse()
    {
        foundPulseTimer = 0.45f;
    }

    void Update()
    {
        float size = BaseSize;
        if (foundPulseTimer > 0f)
        {
            foundPulseTimer = Mathf.Max(0f, foundPulseTimer - Time.unscaledDeltaTime);
            float k = foundPulseTimer / 0.45f;
            size *= 1f + 0.65f * Mathf.Sin(k * Mathf.PI);
        }
        else if (hovered)
        {
            size *= 1.45f;
        }
        else if (!found && revealed)
        {
            size *= 1f + 0.18f * Mathf.Sin(Time.unscaledTime * 5f);
        }
        transform.localScale = Vector3.one * size;
    }
}
