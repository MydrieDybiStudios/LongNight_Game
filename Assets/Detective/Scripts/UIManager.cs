using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Управление панелями, экранами кабинета, диалогами, газетами и уведомлениями.
/// </summary>
public class UIManager : MonoBehaviour
{
    public static UIManager Instance { get; private set; }

    [Header("Панели")]
    public CasePanel casePanel;
    public EvidencePanel evidencePanel;
    public PhonePanel phonePanel;
    public NotebookPanel notebookPanel;
    public ArchivePanel archivePanel;
    public VerdictPanel verdictPanel;
    public ResultPanel resultPanel;

    [Header("Экраны и оверлеи")]
    public InterrogationScreen interrogation;
    public BoardScreen board;
    public DialogueBox dialogue;
    public MainMenu mainMenu;
    public SettingsPanel settingsPanel;
    public StampEffect stamp;
    public NewspaperPanel newspaper;
    public TypewriterBriefing typewriterBriefing;
    public DocumentTranscriptPanel transcriptPanel;
    public DirectiveCallManager directiveManager;

    [Header("Навигация и спрайты кнопок")]
    public Button menuButton;
    public Sprite menuNormalSprite;
    public Sprite menuSelectedSprite;
    public GameObject navRoot;
    [Tooltip("Порядок: Стол, Допрос, Доска, Архив")]
    public Button[] navButtons;
    public Sprite[] navNormalSprites;
    public Sprite[] navSelectedSprites;

    [Header("Единая тема 1988 года (9-sliced спрайты)")]
    public Sprite skinBtnNormal;
    public Sprite skinBtnFramed;
    public Sprite skinBtnDanger;
    public Sprite skinPanelDark;
    public Sprite skinBoxDark;
    public Sprite skinPaperVintage;
    public Sprite skinPanelMatte;
    public Sprite skinBoxMatte;

    [Header("HUD")]
    public TMP_Text statusText;
    public TMP_Text hoverLabel;
    public GameObject toastRoot;
    public TMP_Text toastText;

    const float HoverFadeDuration = 0.15f;

    readonly Stack<PanelBase> stack = new Stack<PanelBase>();
    bool locked;
    bool prevRightButton;
    float toastUntil;
    TMP_Text karmaPopupText;
    float karmaPopupUntil;
    Vector2 karmaPopupBaseAnchorMin;
    Vector2 karmaPopupBaseAnchorMax;
    Image hoverPillBg;
    CanvasGroup hoverPillGroup;
    TMP_Text hoverSubLabel;
    bool hoverVisible;
    float hoverAlpha;

    public bool AnyPanelOpen
    {
        get
        {
            return locked || stack.Count > 0 || dialogue.IsOpen || mainMenu.IsOpen || ScreenFader.Busy ||
                   (settingsPanel != null && settingsPanel.IsOpen) ||
                   (typewriterBriefing != null && typewriterBriefing.IsOpen) ||
                   (transcriptPanel != null && transcriptPanel.IsOpen) ||
                   (newspaper != null && newspaper.IsOpen) ||
                   (stamp != null && stamp.Playing);
        }
    }

    string pendingIntro;
    Coroutine archiveOpenRoutine;

    void Awake()
    {
        Instance = this;
        UIFactory.ConfigureSkin(skinBtnNormal, skinBtnFramed, skinBtnDanger, skinPanelDark, skinBoxDark, skinPaperVintage, skinPanelMatte, skinBoxMatte);
        TMP_Text btnSample = FindButtonFontSample();
        var gm = GameManager.Instance;
        UIFactory.InitUnifiedFont(gm != null && gm.Config != null ? gm.Config.uiFont : null, btnSample);
        UIFactory.ApplyUnifiedFontToAll();
        UIFactory.PolishAllButtonsInScene();
    }

    TMP_Text FindButtonFontSample()
    {
        TMP_Text[] priorityTexts =
        {
            mainMenu != null ? mainMenu.newGameLabel : null,
            mainMenu != null ? mainMenu.continueLabel : null,
            mainMenu != null && mainMenu.quitButton != null ? mainMenu.quitButton.GetComponentInChildren<TMP_Text>(true) : null,
            mainMenu != null && mainMenu.newGameButton != null ? mainMenu.newGameButton.GetComponentInChildren<TMP_Text>(true) : null,
            mainMenu != null && mainMenu.continueButton != null ? mainMenu.continueButton.GetComponentInChildren<TMP_Text>(true) : null
        };
        foreach (var t in priorityTexts)
        {
            if (t != null && t.font != null && !t.font.name.StartsWith("LiberationSans"))
                return t;
        }

        Button[] candidates =
        {
            casePanel != null ? casePanel.interrogateButton : null,
            casePanel != null ? casePanel.verdictButton : null,
            verdictPanel != null ? verdictPanel.confirmButton : null,
            resultPanel != null ? resultPanel.nextButton : null,
            menuButton
        };
        foreach (var b in candidates)
        {
            if (b == null) continue;
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null && t.font != null && !t.font.name.StartsWith("LiberationSans"))
                return t;
        }
        foreach (var b in FindObjectsByType<Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b == null) continue;
            var t = b.GetComponentInChildren<TMP_Text>(true);
            if (t != null && t.font != null && !t.font.name.StartsWith("LiberationSans"))
                return t;
        }
        return casePanel != null && casePanel.interrogateButton != null
            ? casePanel.interrogateButton.GetComponentInChildren<TMP_Text>(true)
            : null;
    }

    void Start()
    {
        var canvas = FindMainCanvasTransform();
        if (typewriterBriefing == null && canvas != null) typewriterBriefing = TypewriterBriefing.EnsureOn(canvas);
        if (transcriptPanel == null && canvas != null) transcriptPanel = DocumentTranscriptPanel.EnsureOn(canvas);
        if (directiveManager == null && canvas != null) directiveManager = DirectiveCallManager.EnsureOn(canvas);
        if (canvas != null) settingsPanel = SettingsPanel.EnsureOn(canvas);
        if (settingsPanel != null) settingsPanel.ApplyCleanSlateStyle();

        if (statusText != null)
            UIFactory.Place(statusText.rectTransform, 0.012f, 0.855f, 0.22f, 0.985f);

        for (int i = 0; i < navButtons.Length; i++)
        {
            var screen = (GameScreen)i;
            navButtons[i].onClick.AddListener(() =>
            {
                var sm = ScreenManager.Instance;
                if (dialogue.IsChoosing)
                {
                    if (screen == sm.Current) return;
                    dialogue.CloseImmediately();
                }
                CloseAll();
                sm.GoTo(screen);
            });
        }
        ScreenManager.Instance.Changed += OnScreenChanged;
        OnScreenChanged(ScreenManager.Instance.Current);

        var gm = GameManager.Instance;
        gm.FactAdded += OnFactAdded;
        gm.ContradictionFound += OnContradictionFound;
        gm.LinkFailed += OnLinkFailed;
        gm.ConfidenceExhausted += OnConfidenceExhausted;
        Progress.Changed += RefreshStatus;
        Progress.KarmaChanged += OnKarmaChanged;
        dialogue.charsPerSecond = gm.Config.typingCharsPerSecond;

        RefreshStatus();
        SoundManager.EnsureStarted();
        RemoveQuickVerdictButton();
        EnsureCornerControls();
        AttachNavTooltips();
        EnsureInterrogationChairInteractable();
        UIFactory.ApplyUnifiedFontToAll();
        UIFactory.PolishAllButtonsInScene();
        UIFactory.FixAllTextLayoutsInScene();
        UIFactory.SanitizeAllCanvasRaycastsAndButtons();

        if (Progress.ShowMainMenu)
        {
            SetGameplayHudVisible(false);
            mainMenu.ShowStart(() =>
            {
                Progress.HideMainMenu();
                SetGameplayHudVisible(true);
                BeginCase();
            });
        }
        else
        {
            SetGameplayHudVisible(true);
            BeginCase();
        }
    }

    Transform FindMainCanvasTransform()
    {
        if (navRoot != null && navRoot.GetComponentInParent<Canvas>() != null)
            return navRoot.GetComponentInParent<Canvas>().transform;
        var c = FindFirstObjectByType<Canvas>();
        return c != null ? c.transform : null;
    }

    void BeginCase()
    {
        WindowRainEffect.EnsureAndRollForCase();
        WallClockController.EnsureAndRandomizeForCase();

        var gm = GameManager.Instance;
        if (gm.Restored && gm.IntroPlayed)
        {
            Toast("Игра продолжена.\n" + gm.Case.caseTitle);
            if (directiveManager != null) directiveManager.ArmAfterIntro();
            return;
        }
        var intro = gm.Case.introMonologue;
        pendingIntro = string.IsNullOrEmpty(intro) || gm.IntroPlayed ? null : intro;
        if (!gm.Restored) gm.Save();

        if (typewriterBriefing != null)
        {
            typewriterBriefing.Play(gm.Case, () =>
            {
                Open(casePanel);
            });
        }
        else
        {
            Open(casePanel);
        }
    }

    void PlayIntroIfCaseClosed()
    {
        if (pendingIntro == null || stack.Contains(casePanel)) return;
        var intro = pendingIntro;
        pendingIntro = null;
        GameManager.Instance.MarkIntroPlayed();
        dialogue.Say(DialogueBox.Detective, intro, () =>
        {
            if (directiveManager != null) directiveManager.ArmAfterIntro();
        });
    }

    public bool IsLocked { get { return locked; } }

    public void RefreshNavColors()
    {
        var current = ScreenManager.Instance != null ? ScreenManager.Instance.Current : GameScreen.Desk;
        for (int i = 0; i < navButtons.Length; i++)
        {
            if (navButtons[i] == null) continue;
            bool sel = i == (int)current;
            Sprite sp = GetNavSprite(i, sel);
            if (sp != null)
            {
                navButtons[i].image.sprite = sp;
                navButtons[i].image.color = Color.white;
            }
            else
            {
                navButtons[i].image.color = sel ? UIFactory.SelectedColor : UIFactory.ButtonColor;
            }
        }
        if (menuButton != null && menuNormalSprite != null)
        {
            menuButton.image.sprite = mainMenu != null && mainMenu.IsPause && menuSelectedSprite != null ? menuSelectedSprite : menuNormalSprite;
            menuButton.image.color = Color.white;
        }
    }

    public Sprite GetNavSprite(int index, bool selected)
    {
        if (selected && navSelectedSprites != null && index < navSelectedSprites.Length && navSelectedSprites[index] != null)
            return navSelectedSprites[index];
        if (!selected && navNormalSprites != null && index < navNormalSprites.Length && navNormalSprites[index] != null)
            return navNormalSprites[index];
        return null;
    }

    void OnDestroy()
    {
        if (ScreenManager.Instance != null) ScreenManager.Instance.Changed -= OnScreenChanged;
        Progress.Changed -= RefreshStatus;
        Progress.KarmaChanged -= OnKarmaChanged;
        var gm = GameManager.Instance;
        if (gm == null) return;
        gm.FactAdded -= OnFactAdded;
        gm.ContradictionFound -= OnContradictionFound;
        gm.LinkFailed -= OnLinkFailed;
        gm.ConfidenceExhausted -= OnConfidenceExhausted;
    }

    void OnFactAdded(FactData fact)
    {
        Toast(GameManager.Instance.Config.newFactToast + "\n" + fact.text);
        SoundManager.Play(Sfx.Fact);
        RefreshStatus();
    }

    void OnContradictionFound(ContradictionData rule)
    {
        SoundManager.Play(Sfx.Contradiction);
        dialogue.Say(DialogueBox.Detective, GameManager.Instance.Config.contradictionPrefix + rule.text);
        RefreshStatus();
    }

    void OnLinkFailed(int confidenceLeft)
    {
        SoundManager.Play(Sfx.Wrong);
    }

    void OnConfidenceExhausted()
    {
        dialogue.Say(DialogueBox.Detective, GameManager.Instance.Config.confidenceExhaustedLine);
    }

    void Update()
    {
        bool right = Input.GetMouseButton(1);
        if (right && !prevRightButton && !ScreenFader.Busy && !(stamp != null && stamp.Playing))
        {
            if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.Hide(true);
            else if (transcriptPanel != null && transcriptPanel.IsOpen) transcriptPanel.Hide();
            else if (mainMenu.IsOpen)
            {
                if (!mainMenu.CloseSubOverlay() && mainMenu.IsPause) mainMenu.Hide();
            }
            else if (!locked && !(typewriterBriefing != null && typewriterBriefing.IsOpen)) OnRightClick();
        }
        prevRightButton = right;

        bool blockingTyping = typewriterBriefing != null && typewriterBriefing.IsOpen;

        if (Input.GetKeyDown(KeyCode.Escape) && !ScreenFader.Busy && !(stamp != null && stamp.Playing))
        {
            if (settingsPanel != null && settingsPanel.IsOpen) settingsPanel.Hide(true);
            else if (transcriptPanel != null && transcriptPanel.IsOpen) transcriptPanel.Hide();
            else if (mainMenu.IsOpen)
            {
                if (!mainMenu.CloseSubOverlay() && mainMenu.IsPause) mainMenu.Hide();
            }
            else if (!locked && !blockingTyping)
            {
                if (dialogue != null && dialogue.IsOpen) dialogue.Back();
                else if (stack.Count > 0) Back();
                else if (interrogation != null && interrogation.CloseTabFromBack()) { }
                else if (ScreenManager.Instance != null && ScreenManager.Instance.Current == GameScreen.Board)
                    ScreenManager.Instance.GoTo(GameScreen.Desk);
                else if (mainMenu != null)
                    mainMenu.ShowPause();
            }
        }

        UpdateHoverFade();

        if (toastRoot.activeSelf && Time.unscaledTime > toastUntil) toastRoot.SetActive(false);

        if (karmaPopupText != null && karmaPopupText.gameObject.activeSelf)
        {
            float left = karmaPopupUntil - Time.unscaledTime;
            if (left <= 0f)
            {
                karmaPopupText.gameObject.SetActive(false);
            }
            else
            {
                float p = Mathf.Clamp01(1f - left / 2.6f);
                var c = karmaPopupText.color;
                c.a = left < 0.7f ? Mathf.Clamp01(left / 0.7f) : 1f;
                karmaPopupText.color = c;
                float shift = Ease.OutCubic(Mathf.Clamp01(p * 1.4f)) * 0.018f;
                karmaPopupText.rectTransform.anchorMin = new Vector2(karmaPopupBaseAnchorMin.x, karmaPopupBaseAnchorMin.y + shift);
                karmaPopupText.rectTransform.anchorMax = new Vector2(karmaPopupBaseAnchorMax.x, karmaPopupBaseAnchorMax.y + shift);
            }
        }
    }

    public void OpenSettings(System.Action onClosed = null)
    {
        if (settingsPanel == null)
        {
            var canvas = FindMainCanvasTransform();
            if (canvas != null) settingsPanel = SettingsPanel.EnsureOn(canvas);
        }
        if (settingsPanel != null) settingsPanel.Show(onClosed);
    }

    void UpdateHoverFade()
    {
        if (hoverPillBg == null || hoverPillGroup == null) return;
        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        bool blocked = dialogue.IsOpen || mainMenu.IsOpen || ScreenFader.Busy ||
                       (settingsPanel != null && settingsPanel.IsOpen) ||
                       (typewriterBriefing != null && typewriterBriefing.IsOpen) ||
                       (transcriptPanel != null && transcriptPanel.IsOpen) ||
                       (newspaper != null && newspaper.IsOpen) ||
                       (stamp != null && stamp.Playing) ||
                       stack.Count > 0;
        float target = (hoverVisible && !blocked) ? 1f : 0f;
        hoverAlpha = Mathf.MoveTowards(hoverAlpha, target, dt / HoverFadeDuration);
        hoverPillGroup.alpha = Ease.OutCubic(hoverAlpha);
        bool shouldShow = hoverAlpha > 0.001f;
        if (hoverPillBg.gameObject.activeSelf != shouldShow)
            hoverPillBg.gameObject.SetActive(shouldShow);
    }

    void OnKarmaChanged(int delta, string reason)
    {
        if (delta == 0) return;
        EnsureKarmaPopup();
        if (karmaPopupText == null) return;

        string sign = delta > 0 ? "+" + delta : "-" + Mathf.Abs(delta);
        string suffix = string.IsNullOrEmpty(reason) ? "" : " (" + reason + ")";
        karmaPopupText.text = sign + " Карма" + suffix;
        karmaPopupText.color = delta > 0
            ? new Color(0.62f, 0.88f, 0.56f, 1f)
            : new Color(0.95f, 0.44f, 0.40f, 1f);
        karmaPopupText.rectTransform.anchorMin = karmaPopupBaseAnchorMin;
        karmaPopupText.rectTransform.anchorMax = karmaPopupBaseAnchorMax;
        karmaPopupText.gameObject.SetActive(true);
        karmaPopupUntil = Time.unscaledTime + 2.6f;
    }

    void EnsureKarmaPopup()
    {
        if (karmaPopupText != null) return;
        var canvas = FindMainCanvasTransform();
        if (canvas == null) return;
        karmaPopupText = UIFactory.MakeText("KarmaDelta", canvas, "", 20, TextAlignmentOptions.TopLeft, UIFactory.Accent);
        karmaPopupText.fontStyle = FontStyles.Bold;
        karmaPopupBaseAnchorMin = new Vector2(0.012f, 0.805f);
        karmaPopupBaseAnchorMax = new Vector2(0.25f, 0.855f);
        UIFactory.Place(karmaPopupText.rectTransform, karmaPopupBaseAnchorMin.x, karmaPopupBaseAnchorMin.y, karmaPopupBaseAnchorMax.x, karmaPopupBaseAnchorMax.y);
        karmaPopupText.gameObject.SetActive(false);
    }

    public void ToggleTranscript()
    {
        if (transcriptPanel == null) return;
        transcriptPanel.ToggleForCurrentContext();
    }

    void OnRightClick()
    {
        if (dialogue.IsOpen) { dialogue.Back(); return; }
        if (stack.Count > 0) { Back(); return; }
        if (interrogation.CloseTabFromBack()) return;
        if (interrogation.SessionActive) return;
        ScreenManager.Instance.GoTo(GameScreen.Desk);
    }

    void OnScreenChanged(GameScreen screen)
    {
        SetHoverLabel("");
        if (screen != GameScreen.Archive)
        {
            if (archiveOpenRoutine != null)
            {
                StopCoroutine(archiveOpenRoutine);
                archiveOpenRoutine = null;
            }
            ArchiveCabinetAnimator.NotifyArchiveClosed();
        }
        if (screen == GameScreen.Interrogation) interrogation.Show(); else interrogation.Hide();
        board.SetVisible(screen == GameScreen.Board);
        RefreshNavColors();
    }

    public void SetNavVisible(bool visible)
    {
        navRoot.SetActive(visible);
    }

    public void RefreshStatus()
    {
        var gm = GameManager.Instance;
        if (gm == null || statusText == null) return;
        int foundClues, totalClues, inspectedItems, totalItems;
        gm.GetEvidenceProgress(out foundClues, out totalClues, out inspectedItems, out totalItems);
        statusText.text = "Дело " + gm.CaseNumber + " из " + gm.CaseCount +
                          "\nКарма: " + Progress.Karma +
                          "\nУлики: " + foundClues + " / " + totalClues;
    }

    public void Open(PanelBase panel)
    {
        if (locked) return;
        if (stack.Count > 0) stack.Peek().Hide();
        stack.Push(panel);
        SoundManager.Play(Sfx.Paper);
        panel.Show();
    }

    public void SetGameplayHudVisible(bool visible)
    {
        if (navRoot != null) navRoot.SetActive(visible);
        if (statusText != null) statusText.gameObject.SetActive(visible);
        var canvas = FindMainCanvasTransform();
        if (canvas != null)
        {
            var hintTr = canvas.Find("Hint");
            if (hintTr != null) hintTr.gameObject.SetActive(visible);
        }
        if (!visible)
        {
            hoverVisible = false;
            if (hoverPillBg != null) hoverPillBg.gameObject.SetActive(false);
            if (toastRoot != null) toastRoot.SetActive(false);
        }
    }

    public void Back()
    {
        if (stack.Count == 0) return;
        stack.Pop().Hide();
        if (stack.Count > 0) stack.Peek().Show();
        if (!stack.Contains(verdictPanel) && !stack.Contains(casePanel) && ScreenManager.Instance != null)
            ScreenManager.Instance.FocusCaseFolder(false);
        PlayIntroIfCaseClosed();
    }

    public void CloseAll()
    {
        if (archiveOpenRoutine != null)
        {
            StopCoroutine(archiveOpenRoutine);
            archiveOpenRoutine = null;
        }
        while (stack.Count > 0) stack.Pop().Hide();
        if (ScreenManager.Instance != null)
            ScreenManager.Instance.FocusCaseFolder(false);
        PlayIntroIfCaseClosed();
    }

    public void OpenFor(DeskInteractable item)
    {
        item.PlayPickupImpulse();
        switch (item.kind)
        {
            case DeskKind.CaseFolder:
                if (interrogation != null && interrogation.SessionActive)
                {
                    Toast("Сначала завершите текущий допрос.");
                    return;
                }
                if (ScreenManager.Instance != null) ScreenManager.Instance.FocusCaseFolder(true);
                Open(verdictPanel);
                break;
            case DeskKind.Evidence:
                evidencePanel.SetEvidence(item.evidenceId);
                Open(evidencePanel);
                break;
            case DeskKind.Phone:
                phonePanel.Begin();
                break;
            case DeskKind.Notebook:
                Open(notebookPanel);
                break;
            case DeskKind.Archive:
                if (archiveOpenRoutine != null) return;
                ArchiveCabinetAnimator.NotifyEntryOpened(0);
                archiveOpenRoutine = StartCoroutine(OpenArchiveAfterDrawerRoutine());
                break;
            case DeskKind.OldNewspapers:
                OpenOldNewspapers();
                break;
            case DeskKind.InterrogationChair:
                if (ScreenManager.Instance != null) ScreenManager.Instance.GoTo(GameScreen.Interrogation);
                break;
        }
    }

    System.Collections.IEnumerator OpenArchiveAfterDrawerRoutine()
    {
        yield return new WaitForSecondsRealtime(0.36f);
        archiveOpenRoutine = null;
        if (!locked && archivePanel != null) Open(archivePanel);
    }

    void OpenOldNewspapers()
    {
        if (newspaper == null) return;
        var gm = GameManager.Instance;
        newspaper.ShowPastIssues(gm.Cases, Progress.PastOutcomes, Progress.NoInnocentsFramed, () =>
        {
            bool unlocked = gm.InspectOldNewspapers();
            if (!unlocked && !Progress.NoInnocentsFramed)
            {
                dialogue.Say(DialogueBox.Detective,
                    "В колонке «Коротко» старых газет строки о диспетчере автобазы вычеркнуты ГлавЛитом. " +
                    "Видимо, после прошлых ошибок следствия архивы почистили.");
            }
            else if (unlocked)
            {
                dialogue.Say(DialogueBox.Detective,
                    "В обоих старых выпусках в колонке «Коротко» мелькает одна и та же фамилия - диспетчер Автобазы №2 В. Ковалёв. " +
                    "Если соединить это на доске с новым путевым листом...");
            }
        });
    }

    public void ShowResult(string title, string body, bool win, int karmaDelta, NewspaperIssue news = null)
    {
        CloseAll();
        if (transcriptPanel != null && transcriptPanel.IsOpen) transcriptPanel.Hide();
        dialogue.CloseImmediately();
        locked = true;
        toastRoot.SetActive(false);
        SoundManager.Play(win ? Sfx.Win : Sfx.Lose);
        resultPanel.SetResult(title, body, win, karmaDelta);
        if (newspaper != null && news != null && !string.IsNullOrEmpty(news.headline))
            newspaper.Show(news, GameManager.Instance.Case.newsDate, () => resultPanel.Show());
        else
            resultPanel.Show();
    }

    public void SetHoverLabel(string text)
    {
        SetHoverHint(text, null);
    }

    public void SetHoverHint(string title, string subtitle = null)
    {
        EnsureHoverPill();
        bool hasTitle = !string.IsNullOrEmpty(title);
        hoverVisible = hasTitle;
        if (!hasTitle) return;

        bool hasSub = !string.IsNullOrEmpty(subtitle);
        if (hoverLabel != null)
        {
            hoverLabel.text = hasSub ? subtitle : title;
            hoverLabel.color = UIFactory.Accent;
            hoverLabel.fontSize = 23;
            UIFactory.ApplyUnifiedFont(hoverLabel);
        }
        if (hoverSubLabel != null)
        {
            hoverSubLabel.text = hasSub ? title : "";
            hoverSubLabel.fontSize = 15;
            UIFactory.ApplyUnifiedFont(hoverSubLabel);
            hoverSubLabel.gameObject.SetActive(hasSub);
        }
        if (hoverPillBg != null && !hoverPillBg.gameObject.activeSelf && hoverAlpha > 0.001f)
            hoverPillBg.gameObject.SetActive(true);
    }

    void EnsureHoverPill()
    {
        if (hoverPillBg != null || hoverLabel == null) return;
        var parent = hoverLabel.transform.parent;
        if (parent == null) return;

        var existing = parent.Find("HoverPill");
        if (existing != null)
        {
            hoverPillBg = existing.GetComponent<Image>();
            hoverPillGroup = existing.GetComponent<CanvasGroup>();
            if (hoverPillGroup == null) hoverPillGroup = existing.gameObject.AddComponent<CanvasGroup>();
            var subTr = existing.Find("Sub");
            if (subTr != null) hoverSubLabel = subTr.GetComponent<TMP_Text>();
        }
        else
        {
            hoverPillBg = UIFactory.MakeStyledPanel("HoverPill", parent, true);
            hoverPillBg.raycastTarget = false;
            hoverPillGroup = hoverPillBg.gameObject.AddComponent<CanvasGroup>();
            hoverPillBg.transform.SetSiblingIndex(Mathf.Min(hoverLabel.transform.GetSiblingIndex(), parent.childCount - 1));

            hoverLabel.transform.SetParent(hoverPillBg.transform, false);
            hoverLabel.raycastTarget = false;
            hoverLabel.alignment = TextAlignmentOptions.Center;
            hoverLabel.fontStyle = FontStyles.Bold;

            hoverSubLabel = UIFactory.MakeText("Sub", hoverPillBg.transform, "", 15, TextAlignmentOptions.Center, UIFactory.MutedColor);
            hoverSubLabel.raycastTarget = false;
        }

        UIFactory.Place(hoverPillBg.rectTransform, 0.30f, 0.022f, 0.70f, 0.096f);
        hoverPillGroup.alpha = 0f;
        hoverPillGroup.blocksRaycasts = false;
        hoverPillGroup.interactable = false;
        if (hoverLabel.transform.parent == hoverPillBg.transform)
            UIFactory.Place(hoverLabel.rectTransform, 0.03f, 0.36f, 0.97f, 0.94f);
        if (hoverSubLabel != null)
        {
            UIFactory.Place(hoverSubLabel.rectTransform, 0.03f, 0.06f, 0.97f, 0.40f);
            UIFactory.ApplyUnifiedFont(hoverSubLabel);
        }
        hoverPillBg.gameObject.SetActive(false);
    }

    public void RemoveQuickVerdictButton()
    {
        if (navRoot == null) return;
        var existing = navRoot.transform.Find("VerdictNav");
        if (existing != null)
        {
            existing.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }
        UIFactory.Place((RectTransform)navRoot.transform, 0.225f, 0.922f, 0.680f, 0.988f);

        var parent = navRoot.transform.parent;
        if (parent != null)
        {
            var hintTr = parent.Find("Hint") as RectTransform;
            if (hintTr != null)
            {
                UIFactory.Place(hintTr, 0.720f, 0.930f, 0.985f, 0.988f);
                var hintTxt = hintTr.GetComponent<TMP_Text>();
                if (hintTxt != null)
                {
                    hintTxt.text = "ЛКМ - выбор  ·  ПКМ - назад";
                    hintTxt.textWrappingMode = TextWrappingModes.NoWrap;
                    hintTxt.enableAutoSizing = true;
                    hintTxt.fontSizeMin = 12;
                    hintTxt.fontSizeMax = 16;
                    hintTxt.raycastTarget = false;
                }
            }
        }
    }

    public void EnsureCornerControls()
    {
        var canvas = FindMainCanvasTransform();
        if (canvas == null) return;

        Transform oldCornerBar = canvas.Find("CornerControls");
        if (oldCornerBar != null)
        {
            oldCornerBar.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(oldCornerBar.gameObject);
            else DestroyImmediate(oldCornerBar.gameObject);
        }

        if (menuNormalSprite == null)
        {
            foreach (var sp in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sp != null && sp.name == "Nav_Menu_Normal") { menuNormalSprite = sp; break; }
            }
        }
        if (menuSelectedSprite == null)
        {
            foreach (var sp in Resources.FindObjectsOfTypeAll<Sprite>())
            {
                if (sp != null && sp.name == "Nav_Menu_Selected") { menuSelectedSprite = sp; break; }
            }
        }

        Transform navParent = navRoot != null ? navRoot.transform : canvas;

        if (menuButton == null)
        {
            Transform foundMenu = navParent.Find("Menu");
            if (foundMenu == null) foundMenu = canvas.Find("Menu");
            if (foundMenu != null)
            {
                menuButton = foundMenu.GetComponent<Button>();
            }
            else
            {
                menuButton = UIFactory.MakeSpriteButton("Menu", navParent, menuNormalSprite, menuSelectedSprite, "Меню", 24);
            }
        }

        if (menuButton != null)
        {
            menuButton.gameObject.SetActive(true);
            if (menuButton.transform.parent != navParent)
                menuButton.transform.SetParent(navParent, false);
            if (navParent != canvas)
                menuButton.transform.SetSiblingIndex(0);
            menuButton.transform.localScale = Vector3.one;

            var le = menuButton.GetComponent<LayoutElement>();
            if (le == null) le = menuButton.gameObject.AddComponent<LayoutElement>();
            le.minHeight = 56f;

            var oldBorder = menuButton.transform.Find("HoverBorder");
            if (oldBorder != null)
            {
                oldBorder.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(oldBorder.gameObject);
                else DestroyImmediate(oldBorder.gameObject);
            }

            menuButton.interactable = true;
            var nav = menuButton.navigation;
            nav.mode = Navigation.Mode.None;
            menuButton.navigation = nav;

            var img = menuButton.GetComponent<Image>();
            if (img == null) img = menuButton.gameObject.AddComponent<Image>();
            menuButton.targetGraphic = img;
            img.raycastTarget = true;
            img.maskable = true;

            if (menuNormalSprite != null)
            {
                img.sprite = menuNormalSprite;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                if (menuSelectedSprite != null)
                {
                    menuButton.transition = Selectable.Transition.SpriteSwap;
                    var state = menuButton.spriteState;
                    state.highlightedSprite = menuSelectedSprite;
                    state.pressedSprite = menuSelectedSprite;
                    state.selectedSprite = menuNormalSprite;
                    menuButton.spriteState = state;
                }
                else
                {
                    menuButton.transition = Selectable.Transition.None;
                }
            }
            else
            {
                img.sprite = UIFactory.BtnNormal;
                img.type = Image.Type.Sliced;
                img.preserveAspect = false;
                img.color = Color.white;
                menuButton.transition = Selectable.Transition.None;
            }

            if (menuButton.GetComponent<UIHoverCursor>() == null)
                menuButton.gameObject.AddComponent<UIHoverCursor>();

            var polish = menuButton.GetComponent<UIButtonPolish>();
            if (polish == null) polish = menuButton.gameObject.AddComponent<UIButtonPolish>();
            polish.stickyNoteMode = false;
            polish.customHoverBorderOnly = false;
            polish.hoverBorder = null;

            var lbl = menuButton.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.text = "Меню";
                lbl.color = UIFactory.TextColor;
                lbl.raycastTarget = false;
                UIFactory.ApplyUnifiedFont(lbl);
                lbl.gameObject.SetActive(menuNormalSprite == null);
            }

            menuButton.onClick.RemoveAllListeners();
            menuButton.onClick.AddListener(() =>
            {
                SoundManager.Play(Sfx.Click);
                if (mainMenu != null) mainMenu.ShowPause();
            });
            AttachButtonTooltip(menuButton, "Меню и пауза", "Пауза, настройки звука, экрана, камеры и выход");
            RefreshNavColors();
        }
    }

    void AttachNavTooltips()
    {
        AttachButtonTooltip(menuButton, "Меню и пауза", "Пауза, настройки звука, экрана, камеры и выход");
        if (navButtons != null)
        {
            string[] titles = { "Рабочий стол", "Стул допроса", "Пробковая доска", "Архив картотеки" };
            string[] descs =
            {
                "Общий план кабинета: папка дела, вещдоки, телефон и блокнот",
                "Вызвать фигуранта и провести допрос",
                "Связать два факта красной нитью для поиска несостыковки",
                "Поднять старое аналогичное дело (за счёт Кармы)"
            };
            for (int i = 0; i < navButtons.Length && i < titles.Length; i++)
                AttachButtonTooltip(navButtons[i], titles[i], descs[i]);
        }
    }

    static void AttachButtonTooltip(Button b, string title, string desc)
    {
        if (b == null) return;
        var p = b.GetComponent<UIButtonPolish>();
        if (p == null) p = b.gameObject.AddComponent<UIButtonPolish>();
        p.hoverTooltipTitle = title;
        p.hoverTooltipDesc = desc;
    }

    static void EnsureInterrogationChairInteractable()
    {
        Transform chair = null;
        var newChairGo = GameObject.Find("chair");
        if (newChairGo != null)
        {
            chair = newChairGo.transform;
        }
        else
        {
            var seat = GameObject.Find("SuspectSeat");
            if (seat != null) chair = seat.transform.Find("Chair");
        }
        if (chair == null) return;
        if (chair.GetComponent<Collider>() == null)
        {
            var rends = chair.GetComponentsInChildren<Renderer>(true);
            if (rends != null && rends.Length > 0)
            {
                Bounds wb = rends[0].bounds;
                for (int i = 1; i < rends.Length; i++) wb.Encapsulate(rends[i].bounds);
                Vector3 c0 = wb.min;
                Vector3 c1 = wb.max;
                Bounds lb = new Bounds(chair.InverseTransformPoint(wb.center), Vector3.zero);
                for (int ix = 0; ix < 2; ix++)
                for (int iy = 0; iy < 2; iy++)
                for (int iz = 0; iz < 2; iz++)
                {
                    Vector3 wp = new Vector3(ix == 0 ? c0.x : c1.x, iy == 0 ? c0.y : c1.y, iz == 0 ? c0.z : c1.z);
                    lb.Encapsulate(chair.InverseTransformPoint(wp));
                }
                var box = chair.gameObject.AddComponent<BoxCollider>();
                box.center = lb.center;
                box.size = new Vector3(Mathf.Max(0.1f, lb.size.x), Mathf.Max(0.1f, lb.size.y), Mathf.Max(0.1f, lb.size.z));
            }
            else
            {
                var box = chair.gameObject.AddComponent<BoxCollider>();
                box.center = new Vector3(0f, 0.52f, 0.02f);
                box.size = new Vector3(0.56f, 0.98f, 0.56f);
            }
        }
        var di = chair.GetComponent<DeskInteractable>();
        if (di == null) di = chair.gameObject.AddComponent<DeskInteractable>();
        di.kind = DeskKind.InterrogationChair;
        di.displayName = "Стул для допроса";
        di.screen = GameScreen.Desk;
    }

    public void Toast(string message)
    {
        toastText.text = message;
        toastRoot.SetActive(true);
        toastUntil = Time.unscaledTime + GameManager.Instance.Config.toastSeconds;
    }
}
