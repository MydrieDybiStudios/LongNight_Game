using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Папка с делом: описание, сведения о подозреваемых, переход к допросам и вердикту.</summary>
public class CasePanel : PanelBase
{
    public TMP_Text briefingText;
    public RectTransform suspectList;
    public Button interrogateButton;
    public Button verdictButton;

    TMP_Text pencilProgressText;

    protected override void OnInit()
    {
        interrogateButton.onClick.AddListener(() =>
        {
            UIManager.Instance.CloseAll();
            ScreenManager.Instance.GoTo(GameScreen.Interrogation);
        });
        if (verdictButton != null)
            verdictButton.gameObject.SetActive(false);
        EnsurePencilProgressNote();
    }

    void EnsurePencilProgressNote()
    {
        if (pencilProgressText != null || titleText == null) return;
        var headerParent = titleText.transform.parent;
        if (headerParent == null) return;
        var existing = headerParent.Find("PencilProgressNote");
        if (existing != null)
        {
            pencilProgressText = existing.GetComponent<TMP_Text>();
            return;
        }
        pencilProgressText = UIFactory.MakeText("PencilProgressNote", headerParent, "", 17, TextAlignmentOptions.Right, new Color(82f / 255f, 64f / 255f, 42f / 255f, 0.92f));
        pencilProgressText.fontStyle = FontStyles.Italic;
        pencilProgressText.enableAutoSizing = true;
        pencilProgressText.fontSizeMin = 13;
        pencilProgressText.fontSizeMax = 18;
        pencilProgressText.raycastTarget = false;
        UIFactory.Place(pencilProgressText.rectTransform, 0.48f, 0.918f, 0.855f, 0.985f);
        pencilProgressText.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -1.2f);
        UIFactory.ApplyUnifiedFont(pencilProgressText);
    }

    protected override void OnOpen()
    {
        EnsurePencilProgressNote();
        var pal = UIFactory.GetPalette(UIFactory.ObjectTheme.CaseFolder);
        var gm = GameManager.Instance;
        var data = gm.Case;
        titleText.text = data.caseTitle;
        briefingText.text = data.briefing;

        if (pencilProgressText != null)
        {
            int foundClues, totalClues, inspectedItems, totalItems;
            gm.GetEvidenceProgress(out foundClues, out totalClues, out inspectedItems, out totalItems);
            string ready = gm.HasKeyClueForInterrogation()
                ? "можно вызывать на допрос"
                : "соберите улики до вызова";
            pencilProgressText.text = "Изучено улик: " + foundClues + " / " + totalClues + " (" + ready + ")";
            UIFactory.ApplyUnifiedFont(pencilProgressText);
        }

        UIFactory.Clear(suspectList);
        foreach (var s in data.Suspects)
        {
            var record = gm.GetInterrogation(s.id);
            string status = record == null ? "не допрошен" : "допрошен, стресс " + record.stress + "%" + (record.broke ? ", сорвался" : "");
            UIFactory.AddListText(suspectList,
                "<b>" + s.displayName + "</b>, " + s.role + "\n<size=21>" + s.about + "</size>\n<size=20><color=#52402A>" + status + "</color></size>",
                pal.TextColor);
        }
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.CaseFolder);
    }
}
