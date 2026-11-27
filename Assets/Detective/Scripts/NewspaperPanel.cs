using System;
using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Утренняя газета «Зареченская правда» (после приговора и подшивка прошлых выпусков).
/// </summary>
public class NewspaperPanel : MonoBehaviour
{
    [Tooltip("Слой поверх окон и кнопок экранов")]
    public GameObject root;
    public RectTransform paper;
    public CanvasGroup paperGroup;
    public TMP_Text dateText;
    public TMP_Text headlineText;
    public TMP_Text articleText;
    public TMP_Text briefText;
    public Button closeButton;

    [Header("Цензура ГлавЛита (создаётся автоматически, если не назначено)")]
    public RectTransform[] censorBars;
    public CanvasGroup glavlitStampGroup;
    public Image briefHighlight;
    public GameObject archiveTabsRoot;
    public Button[] archiveTabButtons;

    [Header("Анимация")]
    public float spinDuration = 0.65f;
    public float honestHoldSeconds = 1.5f;

    Action onClosed;
    bool initialized;
    Coroutine animRoutine;

    struct ArchiveEntry
    {
        public string label;
        public string date;
        public NewspaperIssue issue;
        public bool scrubbed;
    }

    readonly List<ArchiveEntry> archiveEntries = new List<ArchiveEntry>();

    public bool IsOpen { get { return root != null && root.activeSelf; } }

    void EnsureInit()
    {
        if (initialized) return;
        initialized = true;
        if (closeButton != null) closeButton.onClick.AddListener(Close);
        EnsureCensorVisuals();
        EnsureArchiveTabs();
        ApplyUnifiedFontToNewspaper();
    }

    void ApplyUnifiedFontToNewspaper()
    {
        UIFactory.ApplyUnifiedFont(dateText);
        UIFactory.ApplyUnifiedFont(headlineText);
        UIFactory.ApplyUnifiedFont(articleText);
        if (articleText != null && articleText.linkedTextComponent != null)
            UIFactory.ApplyUnifiedFont(articleText.linkedTextComponent);
        UIFactory.ApplyUnifiedFont(briefText);
        if (root != null)
        {
            foreach (var txt in root.GetComponentsInChildren<TMP_Text>(true))
                UIFactory.ApplyUnifiedFont(txt);
        }
    }

    public void Show(NewspaperIssue issue, string date, Action closed)
    {
        EnsureInit();
        onClosed = closed;
        if (archiveTabsRoot != null) archiveTabsRoot.SetActive(false);

        dateText.text = date;
        bool hasHonest = !string.IsNullOrEmpty(issue.honestHeadline);
        headlineText.text = hasHonest ? issue.honestHeadline : issue.headline;
        articleText.text = hasHonest && !string.IsNullOrEmpty(issue.honestArticle) ? issue.honestArticle : issue.article;
        briefText.text = issue.brief;

        ResetCensorVisuals();
        ApplyUnifiedFontToNewspaper();
        root.SetActive(true);
        root.transform.SetAsLastSibling();

        SoundManager.Play(Sfx.NewspaperSpin, 0.95f);
        SoundManager.Play(Sfx.Paper, 0.7f);

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(SpinAndCensorRoutine(issue, hasHonest));
    }

    /// <summary>Просмотр подшивки прошлых выпусков (Дело №3: на столе появляются газеты Дела №1 и Дела №2).</summary>
    public void ShowPastIssues(IReadOnlyList<CaseData> allCases, IReadOnlyList<int> pastOutcomes, bool noInnocentsFramed, Action closed)
    {
        EnsureInit();
        onClosed = closed;
        ResetCensorVisuals();

        archiveEntries.Clear();
        int count = Mathf.Min(2, allCases != null ? allCases.Count : 0);
        for (int i = 0; i < count; i++)
        {
            var c = allCases[i];
            int outcomeInt = (pastOutcomes != null && i < pastOutcomes.Count) ? pastOutcomes[i] : (int)VerdictOutcome.Win;
            var outcome = (VerdictOutcome)outcomeInt;
            NewspaperIssue issue = SelectIssue(c, outcome);
            archiveEntries.Add(new ArchiveEntry
            {
                label = "Выпуск по Делу №" + (i + 1),
                date = c.newsDate,
                issue = issue,
                scrubbed = !noInnocentsFramed
            });
        }

        if (archiveTabsRoot != null)
        {
            archiveTabsRoot.SetActive(archiveEntries.Count > 0);
            for (int i = 0; i < archiveTabButtons.Length; i++)
            {
                bool activeTab = i < archiveEntries.Count;
                archiveTabButtons[i].gameObject.SetActive(activeTab);
                if (activeTab)
                {
                    var lbl = archiveTabButtons[i].GetComponentInChildren<TMP_Text>();
                    if (lbl != null) lbl.text = archiveEntries[i].label;
                }
            }
        }

        if (archiveEntries.Count > 0) DisplayArchiveEntry(0);
        ApplyUnifiedFontToNewspaper();
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        SoundManager.Play(Sfx.Paper);

        if (animRoutine != null) StopCoroutine(animRoutine);
        animRoutine = StartCoroutine(QuickPopIn());
    }

    static NewspaperIssue SelectIssue(CaseData c, VerdictOutcome o)
    {
        switch (o)
        {
            case VerdictOutcome.Win:
            case VerdictOutcome.AcquittedInnocent:
                return c.newsWin;
            case VerdictOutcome.Weak: return c.newsWeak;
            case VerdictOutcome.NoProof: return c.newsNoProof;
            default: return c.newsWrong;
        }
    }

    void DisplayArchiveEntry(int index)
    {
        if (index < 0 || index >= archiveEntries.Count) return;
        var entry = archiveEntries[index];
        dateText.text = entry.date;
        headlineText.text = entry.issue.headline;
        articleText.text = entry.issue.article;
        string brief = entry.issue.brief ?? "";
        if (entry.scrubbed)
        {
            brief = brief.Replace("В. Ковалёв", "[вырезано ГлавЛитом]")
                         .Replace("Автобаза Горсовета №2", "[ведомство вычеркнуто]")
                         .Replace("Автобазой №2", "[вычеркнуто]")
                         .Replace("Автобаза №2", "[вычеркнуто]");
        }
        briefText.text = brief;
        if (briefHighlight != null) briefHighlight.color = new Color(0.86f, 0.72f, 0.25f, entry.scrubbed ? 0.08f : 0.22f);

        for (int i = 0; i < archiveTabButtons.Length; i++)
            UIFactory.SetButtonSelected(archiveTabButtons[i], i == index);
    }

    public string CurrentReadableText()
    {
        return "<b>" + (dateText != null ? dateText.text : "") + "</b>\n\n" +
               "<b>" + (headlineText != null ? headlineText.text : "") + "</b>\n\n" +
               (articleText != null ? articleText.text : "") + "\n\n" +
               "<b>КОРОТКО:</b>\n" + (briefText != null ? briefText.text : "");
    }

    IEnumerator QuickPopIn()
    {
        closeButton.interactable = true;
        paperGroup.alpha = 0f;
        paper.localScale = Vector3.one * 0.9f;
        paper.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.22f;
            float k = Ease.OutCubic(t);
            paperGroup.alpha = k;
            paper.localScale = Vector3.one * Mathf.Lerp(0.9f, 1f, k);
            yield return null;
        }
        paperGroup.alpha = 1f;
        paper.localScale = Vector3.one;
    }

    IEnumerator SpinAndCensorRoutine(NewspaperIssue issue, bool hasHonest)
    {
        closeButton.interactable = false;

        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / Mathf.Max(0.2f, spinDuration);
            float k = Ease.OutCubic(t);
            float spin = Mathf.Lerp(-720f, -1.2f, k);
            float sc = k < 0.85f ? Mathf.Lerp(0.08f, 1.04f, k / 0.85f) : Mathf.Lerp(1.04f, 1f, (k - 0.85f) / 0.15f);
            paper.localScale = Vector3.one * sc;
            paper.localRotation = Quaternion.Euler(0, 0, spin);
            paperGroup.alpha = Mathf.Clamp01(k * 2.2f);
            yield return null;
        }
        paper.localScale = Vector3.one;
        paper.localRotation = Quaternion.Euler(0, 0, -1.2f);
        paperGroup.alpha = 1f;

        if (!hasHonest)
        {
            closeButton.interactable = true;
            animRoutine = null;
            yield break;
        }

        yield return new WaitForSecondsRealtime(honestHoldSeconds);

        Vector2 paperBasePos = paper.anchoredPosition;
        for (int i = 0; i < censorBars.Length; i++)
        {
            var bar = censorBars[i];
            if (bar == null) continue;
            bar.gameObject.SetActive(true);
            bar.pivot = new Vector2(0f, 0.5f);
            bar.localScale = new Vector3(0f, 1f, 1f);
            SoundManager.Play(Sfx.CensorPencil, 0.85f);

            float bt = 0f;
            while (bt < 1f)
            {
                bt += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.19f;
                bar.localScale = new Vector3(Ease.OutCubic(bt), 1f, 1f);
                paper.anchoredPosition = paperBasePos + new Vector2(Mathf.Sin(bt * Mathf.PI) * 5f, Mathf.Cos(bt * 12f) * 2f);
                yield return null;
            }
            paper.anchoredPosition = paperBasePos;
            bar.localScale = Vector3.one;
            yield return new WaitForSecondsRealtime(0.06f);
        }

        if (glavlitStampGroup != null)
        {
            glavlitStampGroup.gameObject.SetActive(true);
            glavlitStampGroup.alpha = 0f;
            SoundManager.Play(Sfx.Stamp, 0.65f);
            yield return Ease.Tween(0.18f, k => glavlitStampGroup.alpha = k, Ease.OutCubic);
        }

        yield return new WaitForSecondsRealtime(0.35f);

        headlineText.text = issue.headline;
        articleText.text = issue.article;

        yield return Ease.Tween(0.32f, k =>
        {
            foreach (var bar in censorBars)
            {
                if (bar == null) continue;
                var img = bar.GetComponent<Image>();
                if (img != null) img.color = new Color(0.75f, 0.11f, 0.10f, Mathf.Lerp(0.92f, 0f, k));
            }
            if (briefHighlight != null)
                briefHighlight.color = new Color(0.85f, 0.70f, 0.25f, Mathf.Sin(k * Mathf.PI) * 0.28f + 0.12f * k);
        }, Ease.OutCubic);

        foreach (var bar in censorBars) if (bar != null) bar.gameObject.SetActive(false);
        closeButton.interactable = true;
        animRoutine = null;
    }

    void ResetCensorVisuals()
    {
        if (censorBars != null)
        {
            foreach (var bar in censorBars)
            {
                if (bar == null) continue;
                bar.gameObject.SetActive(false);
                var img = bar.GetComponent<Image>();
                if (img != null) img.color = new Color(0.75f, 0.11f, 0.10f, 0.92f);
            }
        }
        if (glavlitStampGroup != null)
        {
            glavlitStampGroup.alpha = 0f;
            glavlitStampGroup.gameObject.SetActive(false);
        }
        if (briefHighlight != null)
            briefHighlight.color = new Color(0.85f, 0.70f, 0.25f, 0f);
    }

    void EnsureCensorVisuals()
    {
        if (paper == null) return;
        var page = paper.Find("Page") as RectTransform;
        if (page == null) page = paper;

        if (censorBars == null || censorBars.Length == 0)
        {
            var list = new List<RectTransform>();
            var specs = new[]
            {
                new { n = "CensorHeadline", y0 = 0.72f, y1 = 0.755f, x1 = 0.98f, rot = -1.6f },
                new { n = "CensorArt1", y0 = 0.34f, y1 = 0.365f, x1 = 0.62f, rot = 1.1f },
                new { n = "CensorArt2", y0 = 0.25f, y1 = 0.275f, x1 = 0.63f, rot = -1.2f },
                new { n = "CensorArt3", y0 = 0.16f, y1 = 0.185f, x1 = 0.60f, rot = 0.9f }
            };
            foreach (var sp in specs)
            {
                var img = UIFactory.MakePanel(sp.n, page, new Color(0.75f, 0.11f, 0.10f, 0.92f));
                img.raycastTarget = false;
                UIFactory.Place(img.rectTransform, 0.02f, sp.y0, sp.x1, sp.y1);
                img.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sp.rot);
                img.gameObject.SetActive(false);
                list.Add(img.rectTransform);
            }
            censorBars = list.ToArray();
        }

        if (glavlitStampGroup == null)
        {
            var st = UIFactory.MakePanel("GlavlitStamp", page, new Color(0f, 0f, 0f, 0f));
            st.raycastTarget = false;
            UIFactory.Place(st.rectTransform, 0.38f, 0.56f, 0.66f, 0.66f);
            st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 9f);
            UIFactory.AddBorder(st.rectTransform, new Color(0.74f, 0.12f, 0.10f, 0.85f), 3f);
            var txt = UIFactory.MakeText("Label", st.transform, "ГЛАВЛИТ · ИСПРАВЛЕНО", 19, TextAlignmentOptions.Center, new Color(0.74f, 0.12f, 0.10f, 0.9f));
            txt.fontStyle = FontStyles.Bold;
            glavlitStampGroup = st.gameObject.AddComponent<CanvasGroup>();
            glavlitStampGroup.blocksRaycasts = false;
            st.gameObject.SetActive(false);
        }

        if (briefHighlight == null)
        {
            var hl = UIFactory.MakePanel("BriefHighlight", page, new Color(0.85f, 0.70f, 0.25f, 0f));
            hl.raycastTarget = false;
            UIFactory.Place(hl.rectTransform, 0.68f, 0.10f, 1f, 0.675f);
            hl.transform.SetAsFirstSibling();
            briefHighlight = hl;
        }
    }

    void EnsureArchiveTabs()
    {
        if (paper == null) return;
        if (archiveTabsRoot == null)
        {
            var page = paper.Find("Page") as RectTransform;
            if (page == null) page = paper;
            var bar = UIFactory.MakeRect("ArchiveTabs", page);
            UIFactory.Place(bar, 0.01f, 0.01f, 0.30f, 0.068f);
            var h = bar.gameObject.AddComponent<HorizontalLayoutGroup>();
            h.spacing = 8;
            h.childControlWidth = true;
            h.childControlHeight = true;
            h.childForceExpandWidth = true;
            h.childForceExpandHeight = true;
            var b0 = UIFactory.MakeButton("Tab0", bar, "Выпуск №1", 18);
            var b1 = UIFactory.MakeButton("Tab1", bar, "Выпуск №2", 18);
            archiveTabsRoot = bar.gameObject;
            archiveTabButtons = new[] { b0, b1 };
            bar.gameObject.SetActive(false);
        }
        if (archiveTabButtons != null)
        {
            for (int i = 0; i < archiveTabButtons.Length; i++)
            {
                int idx = i;
                archiveTabButtons[i].onClick.AddListener(() => DisplayArchiveEntry(idx));
            }
        }
    }

    void Close()
    {
        if (!IsOpen) return;
        if (animRoutine != null) { StopCoroutine(animRoutine); animRoutine = null; }
        SoundManager.Play(Sfx.Paper);
        root.SetActive(false);
        var callback = onClosed;
        onClosed = null;
        if (callback != null) callback();
    }
}
