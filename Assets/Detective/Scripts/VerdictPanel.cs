using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Панель вынесения обвинительного вердикта (подозреваемый, мотив, доказательство).
/// </summary>
public class VerdictPanel : PanelBase
{
    enum Slot { Motive, Proof }

    static readonly string[] SlotNames = { "Мотив", "Доказательство" };
    static readonly string[] SlotHints =
    {
        "Зачем ему это было нужно? Выберите факт или несостыковку, которые объясняют мотив.",
        "Чем это доказано? Несостыковка с доски или признание с допроса."
    };

    public RectTransform suspectList;
    public RectTransform candidateList;
    public Button[] slotButtons;
    public Button confirmButton;
    public Button acquitButton;
    public Button briefingButton;
    public TMP_Text summaryText;

    string suspectId;
    readonly string[] picks = new string[2];
    Slot slot = Slot.Motive;
    bool verdictSubmitted;

    protected override void OnInit()
    {
        confirmButton.onClick.AddListener(() => Confirm(false));
        EnsureAcquitButton();
        EnsureBriefingButton();
        for (int i = 0; i < slotButtons.Length; i++)
        {
            var s = (Slot)i;
            slotButtons[i].onClick.AddListener(() => { slot = s; Rebuild(); });
        }
    }

    void EnsureBriefingButton()
    {
        if (closeButton == null) return;
        var win = closeButton.transform.parent;
        if (win == null) return;

        if (briefingButton == null)
        {
            var existing = win.Find("BriefingButton");
            if (existing != null)
            {
                briefingButton = existing.GetComponent<Button>();
            }
            else
            {
                briefingButton = UIFactory.MakeButton("BriefingButton", win, "Материалы дела", 20);
                var rt = (RectTransform)briefingButton.transform;
                UIFactory.Place(rt, 1f, 1f, 1f, 1f);
                rt.offsetMin = new Vector2(-505f, -78f);
                rt.offsetMax = new Vector2(-276f, -18f);
            }
        }
        if (briefingButton != null)
        {
            var rt = (RectTransform)briefingButton.transform;
            UIFactory.Place(rt, 1f, 1f, 1f, 1f);
            rt.offsetMin = new Vector2(-505f, -78f);
            rt.offsetMax = new Vector2(-276f, -18f);
            var bt = briefingButton.GetComponentInChildren<TMP_Text>(true);
            if (bt != null)
            {
                bt.text = "Материалы дела";
                UIFactory.ApplyUnifiedFont(bt);
            }
            briefingButton.onClick.RemoveAllListeners();
            briefingButton.onClick.AddListener(() =>
            {
                SoundManager.Play(Sfx.Paper);
                if (UIManager.Instance != null && UIManager.Instance.casePanel != null)
                    UIManager.Instance.Open(UIManager.Instance.casePanel);
            });
        }
    }

    protected override void OnClose()
    {
        if (ScreenManager.Instance != null)
            ScreenManager.Instance.FocusCaseFolder(false);
    }

    void EnsureAcquitButton()
    {
        if (confirmButton != null)
        {
            var ct = confirmButton.GetComponentInChildren<TMP_Text>(true);
            if (ct != null) ct.text = "Штамп: «ВИНОВЕН»";
            UIFactory.Place((RectTransform)confirmButton.transform, 0.68f, 0f, 1f, 0.115f);
        }
        if (summaryText != null)
            UIFactory.Place(summaryText.rectTransform, 0f, 0f, 0.66f, 0.115f);

        if (acquitButton == null && confirmButton != null)
        {
            var parent = confirmButton.transform.parent;
            var existing = parent != null ? parent.Find("AcquitButton") : null;
            if (existing != null)
                acquitButton = existing.GetComponent<Button>();
        }
        if (acquitButton != null)
        {
            acquitButton.onClick.RemoveAllListeners();
            acquitButton.gameObject.SetActive(false);
        }
    }

    protected override void OnOpen()
    {
        titleText.text = "Вердикт";
        suspectId = null;
        for (int i = 0; i < picks.Length; i++) picks[i] = null;
        slot = Slot.Motive;
        var gm = GameManager.Instance;
        verdictSubmitted = gm != null && gm.IsVerdictEvaluated;
        if (confirmButton != null) confirmButton.interactable = !verdictSubmitted;
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.CaseFolder);
        Rebuild();
    }

    void Rebuild()
    {
        var gm = GameManager.Instance;
        var pal = UIFactory.GetPalette(UIFactory.ObjectTheme.CaseFolder);

        UIFactory.Clear(suspectList);
        foreach (var s in gm.Case.Suspects)
        {
            string key = s.id;
            var record = gm.GetInterrogation(s.id);
            string status;
            if (record == null)
            {
                status = "не допрошен";
            }
            else
            {
                status = "стресс на допросе " + record.stress + "%";
                if (record.falseConfession || (record.broke && s.confessesOnBreak)) status += ", подписал(а) признание";
                else if (record.refusedSilence) status += ", отказ от показаний";
                else if (record.broke) status += ", сорвался";
            }
            var b = UIFactory.AddListButton(suspectList, "<b>" + s.displayName + "</b>, " + s.role + "\n<size=20>" + status + "</size>",
                () => { suspectId = key; Rebuild(); });
            UIFactory.SetButtonSelected(b, suspectId == s.id);
        }

        for (int i = 0; i < slotButtons.Length; i++)
        {
            UIFactory.SetButtonSelected(slotButtons[i], i == (int)slot);
            var label = slotButtons[i].GetComponentInChildren<TMP_Text>();
            label.text = SlotNames[i] + (picks[i] != null ? " · есть" : "");
        }

        UIFactory.Clear(candidateList);
        UIFactory.AddListText(candidateList, SlotHints[(int)slot], pal.MutedColor);
        var candidates = Candidates(gm, slot);
        string chosen = picks[(int)slot];
        if (chosen != null && candidates.Remove(chosen)) candidates.Insert(0, chosen);
        if (candidates.Count == 0)
            UIFactory.AddListText(candidateList, slot == Slot.Proof
                ? "Доказательств нет. Найдите несостыковку на доске или добейтесь признания на допросе."
                : "Пока нечего выбрать. Соберите факты: улики, звонки, допросы, архив.", pal.MutedColor);
        foreach (var id in candidates)
        {
            string key = id;
            int si = (int)slot;
            string label = gm.LabelFor(id);
            for (int j = 0; j < picks.Length; j++)
                if (j != si && picks[j] == id) label += "\n<size=18>- сейчас: " + SlotNames[j].ToLowerInvariant() + "</size>";
            var b = UIFactory.AddListButton(candidateList, label, () => Pick(si, key));
            UIFactory.SetButtonSelected(b, picks[si] == id);
        }

        var suspect = suspectId != null ? gm.Case.GetSuspect(suspectId) : null;
        summaryText.text = "Фигурант: " + (suspect != null ? suspect.displayName : "не выбран") +
                           "\nМотив: " + Mark(0) + "  ·  Доказательство: " + Mark(1);
    }

    string Mark(int i)
    {
        return picks[i] != null ? "есть" : "нет";
    }

    void Pick(int slotIndex, string id)
    {
        if (picks[slotIndex] == id)
        {
            picks[slotIndex] = null;
        }
        else
        {
            for (int j = 0; j < picks.Length; j++) if (picks[j] == id) picks[j] = null;
            picks[slotIndex] = id;
        }
        Rebuild();
    }

    static List<string> Candidates(GameManager gm, Slot slot)
    {
        if (slot == Slot.Proof) return gm.Proofs();
        var list = new List<string>(gm.FoundContradictions);
        list.AddRange(gm.KnownFacts);
        return list;
    }

    void Confirm(bool acquit)
    {
        acquit = false;
        if (verdictSubmitted) return;
        var gm = GameManager.Instance;
        if (gm == null || gm.IsVerdictEvaluated) return;
        if (suspectId == null)
        {
            summaryText.text = "Сначала выберите фигуранта в списке слева.";
            return;
        }
        var ui = UIManager.Instance;
        if (ui.stamp != null && ui.stamp.Playing) return;
        var data = gm.Case;
        var accusation = new Accusation
        {
            suspectId = suspectId,
            motiveId = picks[(int)Slot.Motive],
            proofId = picks[(int)Slot.Proof],
            acquit = false
        };
        var suspect = data.GetSuspect(suspectId);
        if (suspect == null)
        {
            suspectId = null;
            Rebuild();
            return;
        }
        verdictSubmitted = true;
        if (confirmButton != null) confirmButton.interactable = false;
        string accused = suspect.displayName;
        int delta;
        var outcome = gm.Evaluate(accusation, out delta);
        string stampWord = "ВИНОВЕН";
        if (ui.stamp != null)
            ui.stamp.Play(accused, stampWord, false, transform.Find("Window") as RectTransform, () => ShowOutcome(outcome, data, accusation, accused, delta));
        else
            ShowOutcome(outcome, data, accusation, accused, delta);
    }

    void ShowOutcome(VerdictOutcome outcome, CaseData data, Accusation a, string accused, int delta)
    {
        var ui = UIManager.Instance;
        switch (outcome)
        {
            case VerdictOutcome.Win:
                ui.ShowResult("Дело раскрыто", data.winText, true, delta, data.newsWin);
                break;
            case VerdictOutcome.Weak:
                string gap = a.motiveId == null ? "мотив не назван" : "мотив не убедил суд";
                ui.ShowResult("Дело вернули на доследование", data.weakText + "\n\nЗамечание суда: " + gap + ".", false, delta, data.newsWeak);
                break;
            case VerdictOutcome.NoProof:
                ui.ShowResult("Дело развалилось", data.noProofText, false, delta, data.newsNoProof);
                break;
            case VerdictOutcome.WrongWithConfession:
                ui.ShowResult("Ложный самооговор вскрылся",
                    data.loseText + "\n\nСудебная проверка установила: " + accused + " не совершал(а) преступления и подписал(а) самооговор из страха на допросе.",
                    false, delta, data.newsWrong);
                break;
            case VerdictOutcome.AcquittedInnocent:
                var acquitIssue = new NewspaperIssue
                {
                    honestHeadline = "ОБВИНЕНИЯ СНЯТЫ: " + accused.ToUpperInvariant() + " ОПРАВДАН",
                    honestArticle = "Прокуратура Зареченска сняла обвинения с гражданина (" + accused + ") после проверки улик. Невиновный человек отпущен; расследование по настоящим фигурантам продолжается.",
                    headline = "ДЕЛО НАПРАВЛЕНО НА ДОСЛЕДОВАНИЕ",
                    article = "В интересах законности прокуратура города Зареченска освободила задержанного (" + accused + ") ввиду непричастности. Материалы по делу переданы в следственную группу.",
                    brief = data.newsWin != null && !string.IsNullOrEmpty(data.newsWin.brief)
                        ? data.newsWin.brief
                        : "В протоколах проверки упоминается Автобаза Горсовета №2."
                };
                ui.ShowResult("Невиновный оправдан",
                    "Вы поставили штамп «ОПРАВДАТЬ»: " + accused + " освобождён. Невиновный не пострадал от поспешного обвинения, а ваша репутация честного следователя сохранена.",
                    true, delta, acquitIssue);
                break;
            case VerdictOutcome.AcquittedGuilty:
                ui.ShowResult("Преступник оправдан",
                    "Вы поставили штамп «ОПРАВДАТЬ» настоящему виновнику (" + accused + "). Виновный ушёл от ответственности.\n\n" + data.loseText,
                    false, delta, data.newsWrong);
                break;
            default:
                ui.ShowResult("Ошибка следствия", data.loseText, false, delta, data.newsWrong);
                break;
        }
    }
}
