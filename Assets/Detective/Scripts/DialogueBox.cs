using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

/// <summary>
/// Основное окно диалога: табличка с именем говорящего и посимвольный вывод текста.
/// </summary>
public class DialogueBox : MonoBehaviour, IPointerClickHandler
{
    public const string Detective = "Следователь";

    public GameObject root;
    public GameObject namePlate;
    public TMP_Text nameText;
    public TMP_Text bodyText;
    public TMP_Text continueHint;
    [Header("Варианты ответа")]
    public GameObject choiceRoot;
    public RectTransform choiceList;
    [Tooltip("Доля ширины окна под текст, когда справа показаны варианты")]
    [Range(0.3f, 0.9f)] public float textWidthWithChoices = 0.54f;
    [Tooltip("Скорость печати, символов в секунду")]
    public float charsPerSecond = 40f;

    struct Line
    {
        public string speaker;
        public string text;
        public IList<string> options;
        public Action<int> onChoice;
        public int cancelIndex;
    }

    readonly Queue<Line> queue = new Queue<Line>();
    Action onComplete;
    Line current;
    float visible;
    int total;
    bool typing;
    bool choosing;
    UIFactory.ObjectTheme explicitTheme = UIFactory.ObjectTheme.Neutral;
    bool hasExplicitTheme;

    public bool IsOpen { get { return root != null && root.activeSelf; } }
    public bool IsTyping { get { return IsOpen && typing; } }
    public bool IsChoosing { get { return IsOpen && choosing; } }

    public void SetTheme(UIFactory.ObjectTheme theme)
    {
        explicitTheme = theme;
        hasExplicitTheme = theme != UIFactory.ObjectTheme.Neutral;
        ApplyActiveTheme();
    }

    UIFactory.ObjectTheme ResolveActiveTheme()
    {
        if (hasExplicitTheme) return explicitTheme;
        if (ScreenManager.Instance != null)
        {
            var cur = ScreenManager.Instance.Current;
            if (cur == GameScreen.Interrogation) return UIFactory.ObjectTheme.Interrogation;
            if (cur == GameScreen.Board) return UIFactory.ObjectTheme.Board;
            if (cur == GameScreen.Archive) return UIFactory.ObjectTheme.Archive;
        }
        return UIFactory.ObjectTheme.Interrogation;
    }

    void ApplyActiveTheme()
    {
        if (root != null)
            UIFactory.ApplyObjectTheme(root.transform, ResolveActiveTheme());
    }

    public void Say(string speaker, string text, Action done = null)
    {
        Play(new[] { speaker, text }, done);
    }

    public void Play(IList<string> speakerTextPairs, Action done = null)
    {
        for (int i = 0; i + 1 < speakerTextPairs.Count; i += 2)
        {
            string text = Clean(speakerTextPairs[i + 1]);
            if (text.Length > 0) queue.Enqueue(new Line { speaker = speakerTextPairs[i] ?? "", text = text, cancelIndex = -1 });
        }
        if (done != null) onComplete += done;
        OpenIfClosed();
    }

    public void Choose(string speaker, string text, IList<string> options, Action<int> onChoice, int cancelIndex = -1)
    {
        queue.Enqueue(new Line { speaker = speaker ?? "", text = Clean(text), options = options, onChoice = onChoice, cancelIndex = cancelIndex });
        OpenIfClosed();
    }

    public void Advance()
    {
        if (!IsOpen || choosing) return;
        if (typing) Finish();
        else ShowNext();
    }

    public void Back()
    {
        if (!IsOpen) return;
        if (choosing)
        {
            if (current.cancelIndex >= 0) Pick(current.cancelIndex);
            return;
        }
        Advance();
    }

    /// <summary>Закрыть без вызова колбэков (например, при показе итогов дела).</summary>
    public void CloseImmediately()
    {
        queue.Clear();
        onComplete = null;
        typing = false;
        choosing = false;
        hasExplicitTheme = false;
        explicitTheme = UIFactory.ObjectTheme.Neutral;
        if (root != null) root.SetActive(false);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) Advance();
    }

    void Update()
    {
        if (!typing) return;
        visible += Mathf.Min(Time.unscaledDeltaTime, 0.1f) * charsPerSecond;
        int shown = Mathf.Min((int)visible, total);
        if (shown / 3 > bodyText.maxVisibleCharacters / 3 && shown < total) SoundManager.Play(Sfx.Type);
        bodyText.maxVisibleCharacters = shown;
        if (visible >= total) Finish();
    }

    void OpenIfClosed()
    {
        ApplyActiveTheme();
        if (IsOpen) return;
        root.SetActive(true);
        ShowNext();
    }

    void ShowNext()
    {
        if (queue.Count == 0)
        {
            Close();
            return;
        }
        current = queue.Dequeue();
        bool named = !string.IsNullOrEmpty(current.speaker);
        namePlate.SetActive(named);
        nameText.text = current.speaker;
        bodyText.fontStyle = named ? FontStyles.Normal : FontStyles.Italic;
        SetChoicesVisible(false);
        bool hasChoices = current.options != null && current.options.Count > 0;
        bodyText.rectTransform.anchorMax = new Vector2(hasChoices ? textWidthWithChoices : 1f, 1f);
        bodyText.text = current.text;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        total = bodyText.textInfo.characterCount;
        visible = 0f;
        typing = true;
        choosing = false;
        continueHint.gameObject.SetActive(false);
    }

    void Finish()
    {
        typing = false;
        bodyText.maxVisibleCharacters = 99999;
        if (current.options != null && current.options.Count > 0)
        {
            ShowChoices();
            return;
        }
        continueHint.text = queue.Count > 0 ? "ЛКМ - дальше" : "ЛКМ - закрыть";
        continueHint.gameObject.SetActive(true);
    }

    void ShowChoices()
    {
        choosing = true;
        ApplyActiveTheme();
        UIFactory.Clear(choiceList);
        var listLayout = choiceList.GetComponent<VerticalLayoutGroup>();
        if (listLayout != null)
        {
            listLayout.padding = new RectOffset(6, 6, 6, 6);
            listLayout.spacing = 4;
        }
        for (int i = 0; i < current.options.Count; i++)
        {
            int index = i;
            var b = UIFactory.AddListButton(choiceList, current.options[i], () => Pick(index));
            var le = b.GetComponent<LayoutElement>();
            if (le != null) le.minHeight = 38;
            var row = b.GetComponent<HorizontalLayoutGroup>();
            if (row != null) row.padding = new RectOffset(16, 16, 5, 5);
            var label = b.GetComponentInChildren<TMP_Text>();
            if (label != null)
            {
                label.fontSize = 22;
                string optText = current.options[i];
                if (!string.IsNullOrEmpty(optText) && !optText.Contains("\n") && optText.Length <= 34)
                {
                    label.textWrappingMode = TextWrappingModes.NoWrap;
                    label.enableAutoSizing = true;
                    label.fontSizeMin = 16;
                    label.fontSizeMax = 22;
                }
            }
        }
        SetChoicesVisible(true);
    }

    void Pick(int index)
    {
        if (!choosing) return;
        var handler = current.onChoice;
        choosing = false;
        SetChoicesVisible(false);
        queue.Clear();
        Close();
        if (handler != null) handler(index);
    }

    void SetChoicesVisible(bool on)
    {
        if (choiceRoot != null) choiceRoot.SetActive(on);
        if (blocker == null) blocker = root.GetComponent<Image>();
        if (blocker != null) blocker.raycastTarget = !on;
    }

    Image blocker;

    void Close()
    {
        typing = false;
        choosing = false;
        root.SetActive(false);
        var callback = onComplete;
        onComplete = null;
        if (callback == null)
        {
            hasExplicitTheme = false;
            explicitTheme = UIFactory.ObjectTheme.Neutral;
        }
        if (callback != null) callback();
    }

    static string Clean(string text)
    {
        if (string.IsNullOrEmpty(text)) return "";
        text = text.Trim();
        if (text.StartsWith("- ") || text.StartsWith("\u2014 ")) text = text.Substring(2);
        return text;
    }
}
