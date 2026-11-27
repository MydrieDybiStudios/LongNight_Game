using System.Text;
using TMPro;
using UnityEngine;

/// <summary>
/// Крупная высококонтрастная машинописная расшифровка текущего документа, улики или показаний.
/// </summary>
public class DocumentTranscriptPanel : MonoBehaviour
{
    public GameObject root;
    public CanvasGroup group;
    public TMP_Text titleText;
    public TMP_Text bodyText;
    public UnityEngine.UI.Button closeButton;

    bool initialized;
    Coroutine animRoutine;

    public bool IsOpen { get { return root != null && root.activeSelf; } }

    public static DocumentTranscriptPanel EnsureOn(Transform canvas)
    {
        var existing = FindFirstObjectByType<DocumentTranscriptPanel>(FindObjectsInactive.Include);
        if (existing != null) return existing;
        return Build(canvas);
    }

    public static DocumentTranscriptPanel Build(Transform canvas)
    {
        var dim = UIFactory.MakePanel("TranscriptOverlay", canvas, new Color(0.06f, 0.048f, 0.038f, 0.84f));
        dim.raycastTarget = true;
        var comp = dim.gameObject.AddComponent<DocumentTranscriptPanel>();
        comp.root = dim.gameObject;
        comp.group = dim.gameObject.AddComponent<CanvasGroup>();

        var sheet = UIFactory.MakePanel("PaperSheet", dim.transform, Color.white);
        sheet.sprite = UIFactory.PaperVintage;
        sheet.type = UnityEngine.UI.Image.Type.Sliced;
        UIFactory.Place(sheet.rectTransform, 0.16f, 0.08f, 0.84f, 0.92f);

        var header = UIFactory.MakeText("Header", sheet.transform, "МАШИНОПИСНАЯ РАСШИФРОВКА ДОКУМЕНТА", 19, TextAlignmentOptions.Left, UIFactory.DangerColor);
        header.fontStyle = FontStyles.Bold;
        header.characterSpacing = 1.2f;
        header.textWrappingMode = TextWrappingModes.NoWrap;
        header.enableAutoSizing = true;
        header.fontSizeMin = 13f;
        header.fontSizeMax = 19f;
        header.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(header.rectTransform, 0.04f, 0.91f, 0.72f, 0.97f);

        comp.closeButton = UIFactory.MakeButton("Close", sheet.transform, "Закрыть", 0.76f, 0.90f, 0.97f, 0.975f, 20);

        comp.titleText = UIFactory.MakeText("DocTitle", sheet.transform, "", 28, TextAlignmentOptions.Left, UIFactory.InkColor);
        comp.titleText.fontStyle = FontStyles.Bold;
        comp.titleText.textWrappingMode = TextWrappingModes.NoWrap;
        comp.titleText.enableAutoSizing = true;
        comp.titleText.fontSizeMin = 16f;
        comp.titleText.fontSizeMax = 28f;
        comp.titleText.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(comp.titleText.rectTransform, 0.04f, 0.83f, 0.96f, 0.90f);

        var rule = UIFactory.MakePanel("Rule", sheet.transform, UIFactory.DangerColor);
        rule.raycastTarget = false;
        UIFactory.Place(rule.rectTransform, 0.04f, 0.822f, 0.96f, 0.826f);

        var scrollContent = UIFactory.MakeScrollList("ScrollBody", sheet.transform, 0.04f, 0.05f, 0.96f, 0.80f);
        // делаем лист расшифровки светлой бумагой с тёмными буквами для максимального контраста
        var scrollImg = scrollContent.parent.parent.GetComponent<UnityEngine.UI.Image>();
        if (scrollImg != null)
        {
            scrollImg.sprite = UIFactory.PaperVintage;
            scrollImg.type = UnityEngine.UI.Image.Type.Sliced;
            scrollImg.color = new Color(0.95f, 0.92f, 0.85f, 1f);
        }
        comp.bodyText = UIFactory.AddListText(scrollContent, "", UIFactory.InkColor);
        comp.bodyText.fontSize = 24;
        comp.bodyText.lineSpacing = 8f;
        comp.bodyText.textWrappingMode = TextWrappingModes.Normal;
        comp.bodyText.enableAutoSizing = false;
        comp.bodyText.overflowMode = TextOverflowModes.Overflow;

        dim.gameObject.SetActive(false);
        return comp;
    }

    public void ToggleForCurrentContext()
    {
        if (IsOpen)
        {
            Hide();
            return;
        }
        string docTitle;
        string docBody;
        if (!ResolveContextDocument(out docTitle, out docBody)) return;
        Show(docTitle, docBody);
    }

    public void Show(string docTitle, string docBody)
    {
        if (!initialized)
        {
            initialized = true;
            if (closeButton != null) closeButton.onClick.AddListener(Hide);
        }
        titleText.text = docTitle;
        bodyText.text = docBody;
        UIFactory.ApplyObjectTheme(root.transform, UIFactory.ObjectTheme.Paper);
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        SoundManager.Play(Sfx.Paper);

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(Ease.Tween(0.18f, k =>
        {
            if (group != null) group.alpha = k;
        }, Ease.OutCubic));
    }

    public void Hide()
    {
        if (!IsOpen) return;
        SoundManager.Play(Sfx.Paper);
        if (animRoutine != null) StopCoroutine(animRoutine);
        root.SetActive(false);
    }

    bool ResolveContextDocument(out string docTitle, out string docBody)
    {
        var ui = UIManager.Instance;
        var gm = GameManager.Instance;
        if (ui == null || gm == null || gm.Case == null)
        {
            docTitle = ""; docBody = "";
            return false;
        }

        if (ui.evidencePanel != null && ui.evidencePanel.gameObject.activeInHierarchy && ui.evidencePanel.CurrentEvidence != null)
        {
            var ev = ui.evidencePanel.CurrentEvidence;
            docTitle = "Вещественное доказательство: " + ev.displayName;
            var sb = new StringBuilder();
            if (!string.IsNullOrEmpty(ev.transcript)) sb.Append(ev.transcript);
            else sb.Append(ev.description);

            sb.Append("\n\n<b>ЗАФИКСИРОВАННЫЕ ПРИЗНАКИ:</b>");
            int count = 0;
            foreach (var h in ev.hotspots)
            {
                if (gm.HasFact(h.factId))
                {
                    sb.Append("\n• ").Append(h.label);
                    count++;
                }
            }
            if (count == 0) sb.Append("\n<i>Детали ещё не зафиксированы. Осмотрите объект инструментами.</i>");
            docBody = sb.ToString();
            return true;
        }

        if (ui.casePanel != null && ui.casePanel.gameObject.activeInHierarchy)
        {
            docTitle = gm.Case.caseTitle;
            docBody = gm.Case.briefing;
            return true;
        }

        if (ui.newspaper != null && ui.newspaper.IsOpen)
        {
            docTitle = "ГАЗЕТА «ЗАРЕЧЕНСКАЯ ПРАВДА»";
            docBody = ui.newspaper.CurrentReadableText();
            return true;
        }

        if (ui.archivePanel != null && ui.archivePanel.gameObject.activeInHierarchy)
        {
            docTitle = "АРХИВ ПРОКУРАТУРЫ";
            docBody = ui.archivePanel.bodyText != null ? ui.archivePanel.bodyText.text : "";
            return true;
        }

        if (ui.interrogation != null && ui.interrogation.SessionActive && gm.ActiveInterrogation != null)
        {
            var s = gm.ActiveInterrogation;
            docTitle = "ПРОТОКОЛ ДОПРОСА: " + s.Suspect.displayName;
            var sb = new StringBuilder();
            sb.Append("Подозреваемый: ").Append(s.Suspect.displayName).Append(" (").Append(s.Suspect.role).Append(")\n\n");
            foreach (var e in s.Protocol)
            {
                if (e.kind == ProtocolEntry.Kind.Statement) sb.Append("Показания:\n").Append(e.answer).Append("\n\n");
                else if (e.kind == ProtocolEntry.Kind.Question) sb.Append("Вопрос: ").Append(gm.LabelFor(e.presentedId)).Append("\nОтвет: ").Append(e.answer).Append("\n\n");
                else if (e.kind == ProtocolEntry.Kind.Break) sb.Append("Срыв:\n").Append(e.answer).Append("\n\n");
            }
            docBody = sb.ToString();
            return true;
        }

        // По умолчанию (на столе / у доски) - крупная сводка собранных фактов по делу
        docTitle = "МАТЕРИАЛЫ ДЕЛА: " + gm.Case.caseTitle;
        var def = new StringBuilder();
        def.Append(string.IsNullOrEmpty(gm.Case.typewriterSummary) ? gm.Case.briefing : gm.Case.typewriterSummary);
        def.Append("\n\n<b>СОБРАННЫЕ ФАКТЫ (").Append(gm.KnownFacts.Count).Append("):</b>");
        foreach (var id in gm.KnownFacts) def.Append("\n• ").Append(gm.LabelFor(id));
        if (gm.FoundContradictions.Count > 0)
        {
            def.Append("\n\n<b>НЕСОСТЫКОВКИ (").Append(gm.FoundContradictions.Count).Append("):</b>");
            foreach (var id in gm.FoundContradictions) def.Append("\n• ").Append(gm.LabelFor(id));
        }
        docBody = def.ToString();
        return true;
    }
}
