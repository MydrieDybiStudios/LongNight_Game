using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

/// <summary>
/// Подсказки-обучение в первом деле. Прячутся во время машинописной вводной, газеты, расшифровки и звонков.
/// Аккуратно подсвечивают спрайтовые или обычные кнопки навигации тёплым золотым отблеском.
/// </summary>
public class TutorialGuide : MonoBehaviour
{
    public GameObject root;
    public TMP_Text titleText;
    public TMP_Text bodyText;

    class Step
    {
        public Func<string> text;
        public Func<bool> done;
        public Func<DeskInteractable, bool> deskTarget;
        public int navIndex = -1;
    }

    readonly List<Step> steps = new List<Step>();
    DeskInteractable[] deskItems;
    int pulsingNav = -1;
    bool boardVisited;
    string shownTitle;
    string shownBody;

    GameManager GM { get { return GameManager.Instance; } }

    void Start()
    {
        var config = GM.Config;
        if (Progress.CaseIndex != config.tutorialCaseIndex || config.tutorialSteps.Count == 0)
        {
            root.SetActive(false);
            enabled = false;
            return;
        }
        deskItems = FindObjectsByType<DeskInteractable>(FindObjectsSortMode.None);
        foreach (var stepData in config.tutorialSteps)
        {
            if (stepData.goal == TutorialGoal.OpenArchive && GM.Case.Archive.Count == 0) continue;
            steps.Add(MakeStep(stepData));
        }
        if (steps.Count == 0)
        {
            root.SetActive(false);
            enabled = false;
        }
    }

    Step MakeStep(TutorialStepData d)
    {
        var data = GM.Case;
        Func<int> doneCount = () => 0;
        int total = 0;
        Func<bool> done;
        switch (d.goal)
        {
            case TutorialGoal.CloseCaseFolder:
                done = () => GM.IntroPlayed;
                break;
            case TutorialGoal.InspectAllEvidence:
                doneCount = InspectedCount; total = data.Evidence.Count;
                done = () => InspectedCount() >= data.Evidence.Count;
                break;
            case TutorialGoal.CallAllContacts:
                doneCount = CalledCount; total = data.Contacts.Count;
                done = () => CalledCount() >= data.Contacts.Count;
                break;
            case TutorialGoal.OpenArchive:
                done = () => GM.AnyArchiveOpened || InterrogatedCount() >= data.Suspects.Count;
                break;
            case TutorialGoal.VisitBoard:
                done = () => GM.FoundContradictions.Count > 0 || !GM.CanLink || InterrogatedCount() >= data.Suspects.Count ||
                             (boardVisited && ScreenManager.Instance.Current != GameScreen.Board);
                break;
            case TutorialGoal.InterrogateAll:
                doneCount = InterrogatedCount; total = data.Suspects.Count;
                done = () => InterrogatedCount() >= data.Suspects.Count && GM.ActiveInterrogation == null;
                break;
            default:
                done = () => false;
                break;
        }

        Func<DeskInteractable, bool> deskTarget = null;
        int navIndex = -1;
        switch (d.highlight)
        {
            case TutorialTarget.CaseFolder: deskTarget = item => item.kind == DeskKind.CaseFolder; break;
            case TutorialTarget.PendingEvidence: deskTarget = item => item.kind == DeskKind.Evidence && !EvidenceDone(item.evidenceId); break;
            case TutorialTarget.Phone: deskTarget = item => item.kind == DeskKind.Phone; break;
            case TutorialTarget.ArchiveCabinet:
                deskTarget = item => item.kind == DeskKind.Archive;
                if (d.alsoNavButton) navIndex = (int)GameScreen.Archive;
                break;
            case TutorialTarget.BoardScreen: navIndex = (int)GameScreen.Board; break;
            case TutorialTarget.InterrogationScreen: navIndex = (int)GameScreen.Interrogation; break;
        }

        string template = d.text ?? "";
        return new Step
        {
            text = () => template.Replace("{done}", doneCount().ToString()).Replace("{total}", total.ToString()),
            done = done,
            deskTarget = deskTarget,
            navIndex = navIndex
        };
    }

    bool EvidenceDone(string evidenceId)
    {
        var ev = GM.Case.GetEvidence(evidenceId);
        if (ev == null) return true;
        foreach (var h in ev.hotspots)
            if (!GM.HasFact(h.factId)) return false;
        return true;
    }

    int InspectedCount()
    {
        int n = 0;
        foreach (var ev in GM.Case.Evidence) if (EvidenceDone(ev.id)) n++;
        return n;
    }

    int CalledCount()
    {
        int n = 0;
        foreach (var c in GM.Case.Contacts) if (GM.WasCalled(c.id)) n++;
        return n;
    }

    int InterrogatedCount()
    {
        int n = 0;
        foreach (var s in GM.Case.Suspects) if (GM.GetInterrogation(s.id) != null) n++;
        return n;
    }

    void Update()
    {
        var ui = UIManager.Instance;
        bool hidden = ui.mainMenu.IsOpen || ScreenFader.Busy || ui.IsLocked ||
                      (ui.typewriterBriefing != null && ui.typewriterBriefing.IsOpen) ||
                      (ui.transcriptPanel != null && ui.transcriptPanel.IsOpen) ||
                      (ui.newspaper != null && ui.newspaper.IsOpen) ||
                      ui.verdictPanel.gameObject.activeInHierarchy || ui.casePanel.gameObject.activeInHierarchy ||
                      ui.evidencePanel.gameObject.activeInHierarchy || ui.notebookPanel.gameObject.activeInHierarchy;
        if (ScreenManager.Instance.Current == GameScreen.Board) boardVisited = true;

        int current = steps.Count - 1;
        for (int i = 0; i < steps.Count; i++)
        {
            if (!steps[i].done()) { current = i; break; }
        }
        var step = steps[current];

        root.SetActive(!hidden);
        string title = "Подсказка · шаг " + (current + 1) + " из " + steps.Count;
        string body = step.text();
        if (title != shownTitle) titleText.text = shownTitle = title;
        if (body != shownBody) bodyText.text = shownBody = body;

        ApplyTargets(hidden ? null : step);
    }

    void ApplyTargets(Step step)
    {
        foreach (var item in deskItems)
        {
            if (item == null) continue;
            item.SetPulse(step != null && step.deskTarget != null && step.deskTarget(item));
        }

        var ui = UIManager.Instance;
        int nav = step != null && step.navIndex >= 0 && (int)ScreenManager.Instance.Current != step.navIndex ? step.navIndex : -1;
        if (nav != pulsingNav)
        {
            pulsingNav = nav;
            ui.RefreshNavColors();
        }
        if (nav >= 0 && nav < ui.navButtons.Length && ui.navButtons[nav] != null)
        {
            float k = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 4f);
            bool hasSprite = ui.GetNavSprite(nav, false) != null;
            if (hasSprite)
                ui.navButtons[nav].image.color = Color.Lerp(Color.white, new Color(1f, 0.85f, 0.45f, 1f), k);
            else
                ui.navButtons[nav].image.color = Color.Lerp(UIFactory.ButtonColor, new Color(0.75f, 0.62f, 0.35f), k);
        }
    }

    void OnDisable()
    {
        if (deskItems == null) return;
        foreach (var item in deskItems) if (item != null) item.SetPulse(false);
    }
}
