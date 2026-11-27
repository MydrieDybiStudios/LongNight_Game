using TMPro;
using UnityEngine;

/// <summary>Блокнот: журнал собранных фактов, несостыковок и признаний. Связывать факты нужно на доске.</summary>
public class NotebookPanel : PanelBase
{
    public RectTransform factList;
    public RectTransform proofList;

    protected override void OnOpen()
    {
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.Notebook);
        var gm = GameManager.Instance;
        var pal = UIFactory.GetPalette(UIFactory.ObjectTheme.Notebook);
        titleText.text = "Блокнот";

        UIFactory.Clear(factList);
        if (gm.KnownFacts.Count == 0)
            UIFactory.AddListText(factList, "Фактов пока нет. Осмотрите улики, позвоните по телефону, допросите подозреваемых.", pal.MutedColor);
        foreach (var id in gm.KnownFacts)
            UIFactory.AddListText(factList, "• " + gm.LabelFor(id), pal.TextColor);

        UIFactory.Clear(proofList);
        var proofs = gm.Proofs();
        if (proofs.Count == 0)
            UIFactory.AddListText(proofList, "Пока пусто. Несостыковки находят на доске, признания - на допросе.", pal.MutedColor);
        foreach (var id in proofs)
            UIFactory.AddListText(proofList, "• " + gm.LabelFor(id), pal.AccentColor);
    }
}
