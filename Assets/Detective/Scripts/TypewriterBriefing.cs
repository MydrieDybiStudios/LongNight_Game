using System;
using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;

/// <summary>
/// Вводная сводка при старте дела в стиле советской печатной машинки:
/// экран затемняется, сверху выезжает бланк сводки, текст печатается посимвольно
/// со звуками клавиш и звонком каретки в конце абзаца (ускоряется/пропускается по клику или Пробелу).
/// </summary>
public class TypewriterBriefing : MonoBehaviour, IPointerClickHandler
{
    public GameObject root;
    public CanvasGroup dimGroup;
    public RectTransform formSheet;
    public TMP_Text stampHeaderText;
    public TMP_Text titleText;
    public TMP_Text metaText;
    public TMP_Text bodyText;
    public TMP_Text continueHintText;
    public UnityEngine.UI.Button proceedButton;

    [Header("Анимация")]
    public float charsPerSecond = 44f;
    public float slideDuration = 0.52f;

    Action onDone;
    Coroutine playRoutine;
    string fullBody = "";
    int totalChars;
    bool typing;
    bool readyToClose;
    bool closing;
    bool initialized;

    public bool IsOpen { get { return root != null && root.activeSelf; } }

    public static TypewriterBriefing EnsureOn(Transform canvas)
    {
        var existing = FindFirstObjectByType<TypewriterBriefing>(FindObjectsInactive.Include);
        if (existing != null) return existing;
        return Build(canvas);
    }

    public static TypewriterBriefing Build(Transform canvas)
    {
        var rootRt = UIFactory.MakeRect("TypewriterBriefing", canvas);
        var dimImg = rootRt.gameObject.AddComponent<UnityEngine.UI.Image>();
        dimImg.color = new Color(0.05f, 0.04f, 0.032f, 0.86f);
        dimImg.raycastTarget = true;

        var comp = rootRt.gameObject.AddComponent<TypewriterBriefing>();
        comp.root = rootRt.gameObject;
        comp.dimGroup = rootRt.gameObject.AddComponent<CanvasGroup>();

        var sheet = UIFactory.MakePanel("SummaryForm", rootRt, Color.white);
        sheet.sprite = UIFactory.PaperVintage;
        sheet.type = UnityEngine.UI.Image.Type.Sliced;
        UIFactory.Place(sheet.rectTransform, 0.21f, 0.11f, 0.79f, 0.89f);
        comp.formSheet = sheet.rectTransform;

        var inner = UIFactory.MakeRect("Inner", sheet.transform);
        UIFactory.Pad(inner, 54, 34, 54, 36);

        comp.stampHeaderText = UIFactory.MakeText("Header", inner,
            "ПРОКУРАТУРА Г. ЗАРЕЧЕНСКА · ОПЕРАТИВНАЯ СВОДКА", 22, TextAlignmentOptions.Left, UIFactory.DangerColor);
        comp.stampHeaderText.fontStyle = FontStyles.Bold;
        comp.stampHeaderText.characterSpacing = 3f;
        UIFactory.Place(comp.stampHeaderText.rectTransform, 0f, 0.91f, 1f, 1f);

        var line = UIFactory.MakePanel("TopRule", inner, UIFactory.InkColor);
        line.raycastTarget = false;
        UIFactory.Place(line.rectTransform, 0f, 0.895f, 1f, 0.90f);

        comp.titleText = UIFactory.MakeText("CaseTitle", inner, "", 34, TextAlignmentOptions.Left, UIFactory.InkColor);
        comp.titleText.fontStyle = FontStyles.Bold;
        UIFactory.Place(comp.titleText.rectTransform, 0f, 0.79f, 1f, 0.885f);

        comp.metaText = UIFactory.MakeText("Meta", inner, "", 22, TextAlignmentOptions.Left, new Color(0.28f, 0.24f, 0.20f, 1f));
        UIFactory.Place(comp.metaText.rectTransform, 0f, 0.71f, 1f, 0.785f);

        var midRule = UIFactory.MakePanel("MidRule", inner, new Color(0.2f, 0.18f, 0.16f, 0.35f));
        midRule.raycastTarget = false;
        UIFactory.Place(midRule.rectTransform, 0f, 0.695f, 1f, 0.698f);

        comp.bodyText = UIFactory.MakeText("Body", inner, "", 25, TextAlignmentOptions.TopLeft, UIFactory.InkColor);
        comp.bodyText.lineSpacing = 8f;
        UIFactory.Place(comp.bodyText.rectTransform, 0f, 0.16f, 1f, 0.675f);

        comp.continueHintText = UIFactory.MakeText("SkipHint", inner, "ЛКМ - пропустить печать", 20, TextAlignmentOptions.BottomLeft, new Color(0.35f, 0.31f, 0.27f, 1f));
        UIFactory.Place(comp.continueHintText.rectTransform, 0f, 0.01f, 0.56f, 0.11f);

        var btn = UIFactory.MakeButton("Proceed", inner, "ПРИСТУПИТЬ К ДЕЛУ", 0.58f, 0.01f, 1f, 0.12f, 24);
        comp.proceedButton = btn;

        rootRt.gameObject.SetActive(false);
        return comp;
    }

    public void Play(CaseData data, Action done)
    {
        if (data == null)
        {
            if (done != null) done();
            return;
        }
        EnsureInit();
        onDone = done;
        closing = false;
        typing = false;
        readyToClose = false;

        titleText.text = data.caseTitle;
        string dateLine = string.IsNullOrEmpty(data.caseDate) ? "Октябрь–декабрь 1988 г." : data.caseDate;
        string locLine = string.IsNullOrEmpty(data.caseLocation) ? "г. Зареченск, ОРБ" : data.caseLocation;
        metaText.text = "<b>Дата:</b> " + dateLine + "\n<b>Место:</b> " + locLine;

        fullBody = !string.IsNullOrEmpty(data.typewriterSummary) ? data.typewriterSummary : data.briefing;
        bodyText.text = fullBody;
        bodyText.maxVisibleCharacters = 0;
        bodyText.ForceMeshUpdate();
        totalChars = bodyText.textInfo.characterCount;

        if (proceedButton != null) proceedButton.gameObject.SetActive(false);
        if (continueHintText != null) continueHintText.text = "ЛКМ - допечатать сразу";

        UIFactory.ApplyObjectTheme(root.transform, UIFactory.ObjectTheme.Paper);
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        if (playRoutine != null) StopCoroutine(playRoutine);
        playRoutine = StartCoroutine(RunSequence());
    }

    void EnsureInit()
    {
        if (initialized) return;
        initialized = true;
        if (proceedButton != null) proceedButton.onClick.AddListener(CloseAndContinue);
    }

    public void OnPointerClick(PointerEventData eventData)
    {
        if (eventData.button == PointerEventData.InputButton.Left) HandleSkipOrAdvance();
    }

    void Update()
    {
        if (!IsOpen || closing) return;
        if (Input.GetKeyDown(KeyCode.Space) || Input.GetKeyDown(KeyCode.Return))
            HandleSkipOrAdvance();
    }

    public void HandleSkipOrAdvance()
    {
        if (closing) return;
        if (typing)
        {
            typing = false;
            bodyText.maxVisibleCharacters = 999999;
            SoundManager.Play(Sfx.CarriageReturn, 0.7f);
            EnterReadyState();
            return;
        }
        if (readyToClose) CloseAndContinue();
    }

    IEnumerator RunSequence()
    {
        dimGroup.alpha = 0f;
        formSheet.anchoredPosition = new Vector2(0f, 920f);
        SoundManager.Play(Sfx.Paper);

        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / slideDuration;
            float k = Ease.OutCubic(t);
            dimGroup.alpha = Mathf.Clamp01(k * 1.15f);
            formSheet.anchoredPosition = new Vector2(0f, Mathf.Lerp(920f, 0f, k));
            yield return null;
        }
        dimGroup.alpha = 1f;
        formSheet.anchoredPosition = Vector2.zero;

        typing = true;
        float visible = 0f;
        int prevShown = 0;
        var textInfo = bodyText.textInfo;

        while (typing && prevShown < totalChars)
        {
            visible += Mathf.Min(Time.unscaledDeltaTime, 0.05f) * charsPerSecond;
            int shown = Mathf.Min(Mathf.FloorToInt(visible), totalChars);
            if (shown > prevShown)
            {
                for (int i = prevShown; i < shown; i++)
                {
                    if (i < textInfo.characterInfo.Length)
                    {
                        char ch = textInfo.characterInfo[i].character;
                        if (ch == '\n') SoundManager.Play(Sfx.CarriageReturn, 0.65f);
                        else if (!char.IsWhiteSpace(ch) && i % 2 == 0) SoundManager.Play(Sfx.Type, 0.85f);
                    }
                }
                prevShown = shown;
                bodyText.maxVisibleCharacters = shown;
            }
            yield return null;
        }

        if (typing)
        {
            typing = false;
            bodyText.maxVisibleCharacters = 999999;
            SoundManager.Play(Sfx.CarriageReturn, 0.75f);
            EnterReadyState();
        }
        playRoutine = null;
    }

    void EnterReadyState()
    {
        readyToClose = true;
        if (proceedButton != null) proceedButton.gameObject.SetActive(true);
        if (continueHintText != null) continueHintText.text = "Нажмите «Приступить к делу»";
    }

    void CloseAndContinue()
    {
        if (closing) return;
        closing = true;
        readyToClose = false;
        SoundManager.Play(Sfx.Paper);
        if (playRoutine != null) StopCoroutine(playRoutine);
        playRoutine = StartCoroutine(HideRoutine());
    }

    IEnumerator HideRoutine()
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.32f;
            float k = Ease.InCubic(t);
            dimGroup.alpha = 1f - k;
            formSheet.anchoredPosition = new Vector2(0f, Mathf.Lerp(0f, -860f, k));
            yield return null;
        }
        root.SetActive(false);
        closing = false;
        var cb = onDone;
        onDone = null;
        if (cb != null) cb();
    }
}
