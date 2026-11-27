using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>Последствия вердикта, изменение кармы, переход к следующему делу и концовка (включая секретную концовку Автобазы №2).</summary>
public class ResultPanel : PanelBase
{
    public TMP_Text resultText;
    public Button nextButton;
    public TMP_Text nextButtonLabel;

    static readonly Color GoodColor = new Color(0.94f, 0.85f, 0.65f, 1f);
    static readonly Color BadColor = new Color(0.92f, 0.54f, 0.48f, 1f);

    string title;
    string body;
    bool win;
    int karmaDelta;
    bool showingEnding;

    public void SetResult(string resultTitle, string resultBody, bool isWin, int delta)
    {
        title = resultTitle;
        body = resultBody;
        win = isWin;
        karmaDelta = delta;
        showingEnding = false;
    }

    protected override void OnInit()
    {
        nextButton.onClick.AddListener(Next);
    }

    protected override void OnOpen()
    {
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.Interrogation);
        titleText.text = title;
        titleText.color = win ? GoodColor : BadColor;
        string sign = karmaDelta > 0 ? "+" + karmaDelta : karmaDelta.ToString();
        resultText.text = "<color=#F0D8A6>Последствия</color>\n" + body + "\n\nКарма: " + sign + " (теперь " + Progress.Karma + ")";
        nextButtonLabel.text = GameManager.Instance.IsLastCase ? "Итоги службы" : "Следующее дело";
    }

    void Next()
    {
        var gm = GameManager.Instance;
        if (!gm.IsLastCase)
        {
            gm.NextCase();
            return;
        }
        if (showingEnding)
        {
            gm.RestartGame();
            return;
        }
        showingEnding = true;
        ShowEnding(gm);
    }

    void ShowEnding(GameManager gm)
    {
        int karma = Progress.Karma;
        string stats = "\n\nРаскрыто дел: " + Progress.Solved + " из " + gm.CaseCount + ". Итоговая карма: " + karma + ".";

        if (win && gm.HasSecretConspiracy && Progress.NoInnocentsFramed)
        {
            GameSettings.MarkEndingUnlocked("Secret");
            titleText.text = "Секретная концовка: Вскрытие системы";
            titleText.color = GoodColor;
            resultText.text = "Ни одна нить не оборвалась зря. Сопоставив мелкие строчки «Зареченской правды» с бумагами Автобазы №2, " +
                              "вы вышли не просто на сына зампреда - вы вскрыли всю цепочку хищений от галереи и универмага до гаража горсовета.\n\n" +
                              "Диспетчер Ковалёв и зампред Самойлов сняты с должностей, в Зареченск выехала комиссия из Белограда. " +
                              "На двери вашего подвального кабинета впервые за три месяца прикрутили табличку с номером - «№ 1»." + stats;
        }
        else if (karma >= 4)
        {
            GameSettings.MarkEndingUnlocked("Best");
            titleText.text = "Концовка: следователь от бога";
            titleText.color = GoodColor;
            resultText.text = "К весне восемьдесят девятого о вас говорит весь Зареченск - шёпотом, как здесь говорят обо всём важном. Невиновные на свободе, виновные там, где им положено быть." +
                              "\n\nВас вызывают в Белоград, в Генеральную прокуратуру Республик. Говорят, в Комитете государственного порядка уже завели на вас папку - на всякий случай." + stats;
        }
        else if (karma >= 1)
        {
            GameSettings.MarkEndingUnlocked("Neutral");
            titleText.text = "Концовка: служба продолжается";
            titleText.color = UIFactory.Accent;
            resultText.text = "Где-то вы оказались правы, где-то - нет. Папки на столе не кончаются, чай в стакане остывает, а с портрета Председателя на стене смотрят всё так же строго." +
                              "\n\nВы остаётесь в Зареченске, в подвальном кабинете без номера. По ночам иногда вспоминаются лица - не все из них вам благодарны." + stats;
        }
        else
        {
            GameSettings.MarkEndingUnlocked("Bad");
            titleText.text = "Концовка: отстранён";
            titleText.color = BadColor;
            resultText.text = "Слишком много сломанных судеб. После очередной жалобы из Белограда приезжают люди из Комитета государственного порядка - вежливые и без фамилий." +
                              "\n\nВас отстраняют от следственной работы и переводят в Северный край «укреплять кадры». Кабинет без номера занимает кто-то другой." + stats;
        }
        nextButtonLabel.text = "Начать заново";
    }
}
