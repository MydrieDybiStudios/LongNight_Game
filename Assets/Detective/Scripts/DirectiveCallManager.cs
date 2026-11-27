using TMPro;
using UnityEngine;

/// <summary>
/// Управляет входящим звонком «Директива сверху» в Деле №2 и Деле №3:
/// телефон на столе вибрирует, мигает тревожным светом и звонит, а сверху справа мигает плашка.
/// Отказ снижает Карму на 1, но открывает жёсткую ветку допроса.
/// </summary>
public class DirectiveCallManager : MonoBehaviour
{
    public GameObject bannerRoot;
    public UnityEngine.UI.Button answerButton;
    public TMP_Text bannerText;

    bool armed;
    bool ringing;
    bool inCall;
    float triggerAt;
    float nextRingAt;
    DeskInteractable deskPhone;

    public bool IsRinging { get { return ringing; } }
    public bool InCall { get { return inCall; } }

    public static DirectiveCallManager EnsureOn(Transform canvas)
    {
        var existing = FindFirstObjectByType<DirectiveCallManager>(FindObjectsInactive.Include);
        if (existing != null) return existing;
        return Build(canvas);
    }

    public static DirectiveCallManager Build(Transform canvas)
    {
        var root = UIFactory.MakePanel("DirectiveBanner", canvas, Color.white);
        root.sprite = UIFactory.BtnDanger;
        root.type = UnityEngine.UI.Image.Type.Sliced;
        UIFactory.Place(root.rectTransform, 0.67f, 0.80f, 0.985f, 0.90f);

        var mgr = root.gameObject.AddComponent<DirectiveCallManager>();
        mgr.bannerRoot = root.gameObject;

        var btn = root.gameObject.AddComponent<UnityEngine.UI.Button>();
        btn.targetGraphic = root;
        btn.transition = UnityEngine.UI.Selectable.Transition.None;
        root.gameObject.AddComponent<UIHoverCursor>();
        root.gameObject.AddComponent<UIButtonPolish>();
        mgr.answerButton = btn;

        mgr.bannerText = UIFactory.MakeText("Text", root.transform,
            "☎ ПРЯМОЙ ПРОВОД: ЗВОНОК СВЕРХУ\n<size=19><color=#F0D8A6>Нажмите здесь или снимите трубку на столе</color></size>",
            22, TextAlignmentOptions.Center, UIFactory.Accent);
        UIFactory.Pad(mgr.bannerText.rectTransform, 14, 6, 14, 6);

        root.gameObject.SetActive(false);
        return mgr;
    }

    void Start()
    {
        if (answerButton != null) answerButton.onClick.AddListener(AnswerCall);
        foreach (var d in FindObjectsByType<DeskInteractable>(FindObjectsSortMode.None))
        {
            if (d.kind == DeskKind.Phone)
            {
                deskPhone = d;
                break;
            }
        }
    }

    /// <summary>Взводит таймер звонка после закрытия вводной сводки.</summary>
    public void ArmAfterIntro()
    {
        var gm = GameManager.Instance;
        if (gm == null || !gm.ShouldTriggerDirective) return;
        armed = true;
        triggerAt = Time.unscaledTime + 3.0f;
    }

    void Update()
    {
        var gm = GameManager.Instance;
        var ui = UIManager.Instance;
        if (gm == null || ui == null) return;

        if (!gm.ShouldTriggerDirective)
        {
            if (ringing) StopRingingVisuals();
            return;
        }

        if (armed && !ringing && !inCall && Time.unscaledTime >= triggerAt)
        {
            if (ScreenManager.Instance != null && ScreenManager.Instance.Current == GameScreen.Desk && !ui.AnyPanelOpen)
                StartRinging();
        }

        if (ringing)
        {
            if (Time.unscaledTime >= nextRingAt && !ui.AnyPanelOpen)
            {
                SoundManager.Play(Sfx.PhoneUrgentRing, 0.95f);
                nextRingAt = Time.unscaledTime + 3.6f;
            }
            if (bannerRoot != null && bannerRoot.activeSelf)
            {
                float pulse = 0.85f + 0.15f * Mathf.Sin(Time.unscaledTime * 7f);
                bannerRoot.transform.localScale = Vector3.one * (0.98f + 0.03f * pulse);
            }
        }
    }

    void StartRinging()
    {
        ringing = true;
        nextRingAt = Time.unscaledTime + 3.6f;
        SoundManager.Play(Sfx.PhoneUrgentRing, 1f);
        if (deskPhone != null) deskPhone.SetUrgentRing(true);
        if (bannerRoot != null)
        {
            var d = GameManager.Instance.Case.directive;
            string who = d != null && !string.IsNullOrEmpty(d.callerTitle) ? d.callerTitle : "Директива сверху";
            bannerText.text = "<b>☎ ЗВОНИТ ПРЯМОЙ ПРОВОД: " + who + "</b>\n<size=19><color=#F0D8A6>Снимите трубку или нажмите сюда</color></size>";
            bannerRoot.SetActive(true);
            bannerRoot.transform.SetAsLastSibling();
        }
    }

    void StopRingingVisuals()
    {
        ringing = false;
        if (deskPhone != null) deskPhone.SetUrgentRing(false);
        if (bannerRoot != null) bannerRoot.SetActive(false);
    }

    public void AnswerCall()
    {
        var gm = GameManager.Instance;
        var ui = UIManager.Instance;
        if (gm == null || ui == null || inCall || !gm.ShouldTriggerDirective) return;

        var d = gm.Case.directive;
        StopRingingVisuals();
        inCall = true;
        ui.CloseAll();
        SoundManager.Play(Sfx.PhonePickup);
        RotaryDialAnimator.NotifyHandsetPickup(true);
        if (ScreenManager.Instance != null) ScreenManager.Instance.FocusPhone(true);

        var options = new[] { d.complyOption, d.refuseOption };
        ui.dialogue.SetTheme(UIFactory.ObjectTheme.Phone);
        ui.dialogue.Choose(d.callerName, d.openingLine, options, index =>
        {
            bool refused = index == 1;
            gm.ResolveDirective(refused);
            string closing = refused ? d.refuseResponse : d.complyResponse;
            ui.dialogue.SetTheme(UIFactory.ObjectTheme.Phone);
            ui.dialogue.Say(d.callerName, closing, () =>
            {
                SoundManager.Play(Sfx.PhoneHangup);
                RotaryDialAnimator.NotifyHandsetPickup(false);
                inCall = false;
                ui.dialogue.SetTheme(UIFactory.ObjectTheme.Neutral);
                if (ScreenManager.Instance != null) ScreenManager.Instance.FocusPhone(false);
                if (refused)
                    ui.Toast("Директива отклонена (Карма −" + d.refuseKarmaPenalty + ").\nОткрыта жёсткая ветка допроса!");
                else
                    ui.Toast("Вы согласились с директивой сверху.\nКарма сохранена.");
            });
        });
    }
}
