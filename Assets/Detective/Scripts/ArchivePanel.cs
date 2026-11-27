using TMPro;
using UnityEngine;

/// <summary>Архив: за карму можно поднять похожее старое дело и получить зацепку (новый факт).</summary>
public class ArchivePanel : PanelBase
{
    public TMP_Text infoText;
    public RectTransform entryList;
    public TMP_Text bodyText;

    protected override void OnOpen()
    {
        titleText.text = "Архив прокуратуры";
        bodyText.text = "Здесь хранятся старые дела прокуратуры, похожие на нынешнее. В них бывает зацепка, которой нет в материалах - новый факт для доски и допроса." +
                        "\n\nЗапрос в архив стоит кармы: её дают за верно раскрытые дела и снимают за ошибки." +
                        (GameManager.Instance.ArchiveFreeInTutorial ? "\n\n<color=#FFFFFF>Учебное дело: первый запрос - бесплатно.</color>" : "") +
                        "\n\nВыберите дело слева.";
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.Archive);
        Rebuild();
        ArchiveCabinetAnimator.NotifyEntryOpened(0);
    }

    void Rebuild()
    {
        var gm = GameManager.Instance;
        var pal = UIFactory.GetPalette(UIFactory.ObjectTheme.Archive);
        infoText.text = "Ваша карма: " + Progress.Karma;
        UIFactory.Clear(entryList);
        if (gm.Case.Archive.Count == 0)
            UIFactory.AddListText(entryList, "По этому делу в архиве ничего похожего нет.", pal.MutedColor);
        foreach (var e in gm.Case.Archive)
        {
            var entry = e;
            bool opened = gm.IsArchiveOpened(e.id);
            int cost = gm.ArchiveCost(e);
            string price = cost == 0 ? "бесплатно (учебное дело)" : cost + " кармы";
            string label = "<b>" + e.title + "</b>\n<size=20>" + (opened ? "<color=#A5A095>изучено</color>" : "поднять дело - " + price) + "</size>";
            var b = UIFactory.AddListButton(entryList, label, () => Select(entry));
            UIFactory.SetButtonSelected(b, false);
        }
    }

    void Select(ArchiveEntryData entry)
    {
        var gm = GameManager.Instance;
        bool wasOpened = gm.IsArchiveOpened(entry.id);
        int actualCost = gm.ArchiveCost(entry);
        if (!gm.OpenArchive(entry))
        {
            SoundManager.Play(Sfx.Wrong, 0.7f);
            bodyText.text = "Недостаточно кармы: нужно " + actualCost + ", у вас " + Progress.Karma + ".\n\nКарму дают за верно раскрытые дела.";
            return;
        }
        int entryIndex = Mathf.Max(0, gm.Case.IndexOfArchiveEntry(entry));
        ArchiveCabinetAnimator.NotifyEntryOpened(entryIndex);
        SoundManager.Play(Sfx.Paper, 0.9f);
        var fact = gm.Case.GetFact(entry.unlockFactId);
        bodyText.text = "<color=#FFFFFF>" + entry.title + "</color>\n\n" + entry.text +
                        (fact != null ? "\n\n<color=#FFFFFF>Зацепка:</color> " + fact.text : "");
        if (!wasOpened && UIManager.Instance != null)
        {
            if (actualCost > 0)
                UIManager.Instance.Toast("Запрос в архив: Карма −" + actualCost + "\nПолучена зацепка.");
            else
                UIManager.Instance.Toast("Запрос в архив выполнен (учебный доступ).\nПолучена зацепка.");
        }
        Rebuild();
    }

    protected override void OnClose()
    {
        ArchiveCabinetAnimator.NotifyArchiveClosed();
    }
}
