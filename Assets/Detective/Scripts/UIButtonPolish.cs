using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Плавный отклик кнопок при наведении и нажатии на unscaled-времени.
/// </summary>
public class UIButtonPolish : MonoBehaviour, IPointerEnterHandler, IPointerExitHandler, IPointerDownHandler, IPointerUpHandler
{
    public bool stickyNoteMode;
    public TMP_Text stickyLabel;
    [Tooltip("Не подсвечивать текст (например на ползунках или элементах только с подсказкой)")]
    public bool customHoverBorderOnly;
    [Tooltip("Устаревшая ссылка на рамку (всегда остаётся скрытой)")]
    public GameObject hoverBorder;

    [Header("Подсказка при наведении (необязательно)")]
    public string hoverTooltipTitle;
    public string hoverTooltipDesc;
    public System.Action<string, string> customHoverHandler;

    static readonly Color StickyNormalInk = new Color(0.14f, 0.12f, 0.105f, 1f);
    static readonly Color StickyHoverInk = new Color(0.56f, 0.20f, 0.16f, 1f);
    static readonly Color BrightTextHover = new Color(1.0f, 0.96f, 0.84f, 1f);
    static readonly Color BrightTextPress = new Color(0.86f, 0.68f, 0.44f, 1f);
    static readonly Color DarkInkHover = new Color(0.56f, 0.20f, 0.16f, 1f);

    Selectable selectable;
    TMP_Text cachedLabel;
    Color baseLabelColor;
    bool baseColorCaptured;

    bool hovered;
    bool pressed;
    float targetScale = 1f;
    float currentScale = 1f;
    float targetHighlight;
    float currentHighlight;

    void Awake()
    {
        selectable = GetComponent<Selectable>();
        SuppressHoverBorder();
        ResolveLabel();
    }

    void OnEnable()
    {
        SuppressHoverBorder();
        ResolveLabel();
    }

    void SuppressHoverBorder()
    {
        if (hoverBorder != null && hoverBorder.activeSelf)
            hoverBorder.SetActive(false);
        var child = transform.Find("HoverBorder");
        if (child != null && child.gameObject.activeSelf)
            child.gameObject.SetActive(false);
    }

    void ResolveLabel()
    {
        if (stickyNoteMode)
        {
            cachedLabel = stickyLabel;
            return;
        }
        if (customHoverBorderOnly) return;
        if (cachedLabel == null)
        {
            var found = GetComponentInChildren<TMP_Text>(false);
            if (found != null && found.gameObject.activeInHierarchy)
                cachedLabel = found;
        }
        if (cachedLabel != null && !baseColorCaptured)
        {
            baseLabelColor = cachedLabel.color;
            baseColorCaptured = true;
        }
    }

    bool IsInteractable()
    {
        return selectable == null || selectable.IsInteractable();
    }

    public void OnPointerEnter(PointerEventData eventData)
    {
        ResolveLabel();
        if (cachedLabel != null && !stickyNoteMode && !customHoverBorderOnly && currentHighlight < 0.01f)
        {
            baseLabelColor = cachedLabel.color;
            baseColorCaptured = true;
        }
        hovered = IsInteractable();
        RefreshTarget();
        if (!string.IsNullOrEmpty(hoverTooltipTitle))
        {
            if (customHoverHandler != null) customHoverHandler(hoverTooltipTitle, hoverTooltipDesc);
            else if (UIManager.Instance != null) UIManager.Instance.SetHoverHint(hoverTooltipTitle, hoverTooltipDesc);
        }
    }

    public void OnPointerExit(PointerEventData eventData)
    {
        hovered = false;
        pressed = false;
        RefreshTarget();
        ClearTooltip();
    }

    void ClearTooltip()
    {
        if (string.IsNullOrEmpty(hoverTooltipTitle)) return;
        if (customHoverHandler != null) customHoverHandler("", "");
        else if (UIManager.Instance != null) UIManager.Instance.SetHoverHint("", "");
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (eventData.button != PointerEventData.InputButton.Left) return;
        if (!IsInteractable()) return;
        pressed = true;
        RefreshTarget();
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        pressed = false;
        RefreshTarget();
        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == gameObject)
            EventSystem.current.SetSelectedGameObject(null);
    }

    void OnDisable()
    {
        hovered = false;
        pressed = false;
        targetScale = 1f;
        currentScale = 1f;
        targetHighlight = 0f;
        currentHighlight = 0f;
        ApplyVisual(1f, 0f);
        SuppressHoverBorder();
        ClearTooltip();
    }

    void RefreshTarget()
    {
        if (!IsInteractable())
        {
            hovered = false;
            pressed = false;
            targetScale = 1f;
            targetHighlight = 0f;
            return;
        }
        if (pressed)
        {
            targetScale = 0.985f;
            targetHighlight = 1f;
        }
        else if (hovered)
        {
            targetScale = stickyNoteMode ? 1.045f : 1.018f;
            targetHighlight = 1f;
        }
        else
        {
            targetScale = 1f;
            targetHighlight = 0f;
        }
    }

    void Update()
    {
        if (!IsInteractable() && (hovered || pressed || !Mathf.Approximately(targetScale, 1f)))
            RefreshTarget();

        if (!hovered && !pressed && currentHighlight < 0.01f && cachedLabel != null && !stickyNoteMode && !customHoverBorderOnly)
        {
            baseLabelColor = cachedLabel.color;
            baseColorCaptured = true;
        }

        bool scaleDone = Mathf.Approximately(currentScale, targetScale);
        bool colorDone = Mathf.Approximately(currentHighlight, targetHighlight);
        if (scaleDone && colorDone) return;

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        float blend = Mathf.Clamp01(dt * 18f);

        currentScale = Mathf.Lerp(currentScale, targetScale, blend);
        if (Mathf.Abs(currentScale - targetScale) < 0.001f) currentScale = targetScale;

        currentHighlight = Mathf.Lerp(currentHighlight, targetHighlight, blend);
        if (Mathf.Abs(currentHighlight - targetHighlight) < 0.002f) currentHighlight = targetHighlight;

        ApplyVisual(currentScale, currentHighlight);
    }

    void ApplyVisual(float sc, float hi)
    {
        if (stickyNoteMode)
        {
            if (stickyLabel != null)
            {
                stickyLabel.rectTransform.localScale = Vector3.one * sc;
                stickyLabel.color = Color.Lerp(StickyNormalInk, StickyHoverInk, hi);
            }
            return;
        }

        transform.localScale = Vector3.one * sc;
        if (!customHoverBorderOnly && cachedLabel != null && baseColorCaptured)
        {
            float lum = baseLabelColor.r * 0.299f + baseLabelColor.g * 0.587f + baseLabelColor.b * 0.114f;
            Color targetCol = lum < 0.35f
                ? DarkInkHover
                : (pressed ? BrightTextPress : BrightTextHover);
            targetCol.a = baseLabelColor.a;
            cachedLabel.color = Color.Lerp(baseLabelColor, targetCol, hi);
        }
    }
}
