using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Базовый класс UI-панели с плавным появлением через CanvasGroup.</summary>
public class PanelBase : MonoBehaviour
{
    public TMP_Text titleText;
    public Button closeButton;

    bool initialized;
    CanvasGroup canvasGroup;
    RectTransform windowRect;
    Coroutine showRoutine;

    public void Show()
    {
        gameObject.SetActive(true);
        if (!initialized)
        {
            initialized = true;
            if (closeButton != null)
            {
                closeButton.onClick.AddListener(() => UIManager.Instance.Back());
                var lbl = closeButton.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null && lbl.text.Contains("ПКМ")) lbl.text = "Назад";
            }
            canvasGroup = GetComponent<CanvasGroup>();
            if (canvasGroup == null) canvasGroup = gameObject.AddComponent<CanvasGroup>();
            var win = transform.Find("Window");
            if (win != null) windowRect = win as RectTransform;
            OnInit();
        }
        OnOpen();

        if (showRoutine != null) StopCoroutine(showRoutine);
        showRoutine = StartCoroutine(AnimateIn());
    }

    public void Hide()
    {
        if (showRoutine != null)
        {
            StopCoroutine(showRoutine);
            showRoutine = null;
        }
        OnClose();
        gameObject.SetActive(false);
    }

    IEnumerator AnimateIn()
    {
        if (canvasGroup == null) yield break;
        canvasGroup.alpha = 0f;
        if (windowRect != null) windowRect.localScale = Vector3.one * 0.965f;

        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.17f;
            float k = Ease.OutCubic(t);
            canvasGroup.alpha = k;
            if (windowRect != null) windowRect.localScale = Vector3.one * Mathf.Lerp(0.965f, 1f, k);
            yield return null;
        }
        canvasGroup.alpha = 1f;
        if (windowRect != null) windowRect.localScale = Vector3.one;
        showRoutine = null;
    }

    protected virtual void OnInit() { }
    protected virtual void OnOpen() { }
    protected virtual void OnClose() { }
}
