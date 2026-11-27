using System;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Главное меню на основе пробковой доски и меню паузы.
/// </summary>
public class MainMenu : MonoBehaviour
{
    public GameObject root;
    public Image backgroundImage;
    public Sprite menuBoardSprite;
    public GameObject pauseHeaderBadge;
    public Button continueButton;
    public TMP_Text continueLabel;
    public Button newGameButton;
    public TMP_Text newGameLabel;
    [Tooltip("Ползунок 0-10, шаг 1 = 10%")]
    public Slider volumeSlider;
    public TMP_Text volumeLabel;
    public Button quitButton;
    public TMP_Text hoverHintText;

    [Tooltip("Прятать стикер «Продолжить» без сохранения")]
    public bool hideContinueWithoutSave = false;

    Button settingsButton;

    bool startMode;
    Action onStart;
    bool initialized;
    bool syncing;

    const string DefaultHint = "Наведите курсор на стикер для пояснения  ·  ЛКМ - выбрать  ·  ПКМ - назад";

    public bool IsOpen { get { return root != null && root.activeSelf; } }
    public bool IsPause { get { return IsOpen && !startMode; } }

    public void ShowStart(Action startGame)
    {
        Init();
        startMode = true;
        onStart = startGame;
        if (pauseHeaderBadge != null) pauseHeaderBadge.SetActive(false);

        var save = SaveSystem.Load();
        if (continueButton != null)
        {
            if (save != null)
            {
                continueButton.gameObject.SetActive(true);
                continueButton.interactable = true;
                if (continueLabel != null)
                    continueLabel.text = "ПРОДОЛЖИТЬ\n<size=16>Дело №" + (save.caseIndex + 1) + " · карма " + save.karma + "</size>";
                SetButtonHoverInfo(continueButton, "Продолжить смену",
                    "Загрузит сохранённое расследование (Дело №" + (save.caseIndex + 1) + ", карма " + save.karma + ").");
            }
            else
            {
                continueButton.gameObject.SetActive(false);
            }
        }
        if (newGameButton != null)
        {
            newGameButton.gameObject.SetActive(true);
            newGameButton.interactable = true;
            if (newGameLabel != null) newGameLabel.text = "НАЧАТЬ СМЕНУ";
            SetButtonHoverInfo(newGameButton, "Начать смену",
                "Начать новую ночную смену с Дела №1 («Кража в галерее: Золотой журавль»).");
        }
        if (quitButton != null)
        {
            quitButton.gameObject.SetActive(true);
            quitButton.interactable = true;
            SetButtonHoverInfo(quitButton, "Выход", "Закрыть игру и вернуться на рабочий стол.");
        }
        if (settingsButton != null)
        {
            settingsButton.gameObject.SetActive(true);
            settingsButton.interactable = true;
        }
        Open();
    }

    public void ShowPause()
    {
        Init();
        startMode = false;
        onStart = null;
        if (pauseHeaderBadge != null) pauseHeaderBadge.SetActive(true);
        if (continueButton != null)
        {
            continueButton.gameObject.SetActive(true);
            continueButton.interactable = true;
            if (continueLabel != null) continueLabel.text = "ПРОДОЛЖИТЬ";
            SetButtonHoverInfo(continueButton, "Продолжить", "Скрыть паузу и вернуться за рабочий стол кабинета.");
        }
        if (newGameButton != null)
        {
            newGameButton.gameObject.SetActive(true);
            newGameButton.interactable = true;
            if (newGameLabel != null) newGameLabel.text = "НАЧАТЬ ЗАНОВО";
            SetButtonHoverInfo(newGameButton, "Начать заново", "Сбросить текущий прогресс и начать расследование с Дела №1.");
        }
        if (quitButton != null)
        {
            quitButton.gameObject.SetActive(true);
            quitButton.interactable = true;
            SetButtonHoverInfo(quitButton, "Выход", "Выйти из игры.");
        }
        if (settingsButton != null)
        {
            settingsButton.gameObject.SetActive(true);
            settingsButton.interactable = true;
        }
        Open();
    }

    public void Hide()
    {
        if (root != null) root.SetActive(false);
    }

    public bool CloseSubOverlay()
    {
        return false;
    }

    void Open()
    {
        SyncVolume();
        UpdateHoverHint("", "");
        root.SetActive(true);
        root.transform.SetAsLastSibling();
        UIFactory.ApplyUnifiedFontToAll();
        UIFactory.PolishAllButtonsInScene();
        UIFactory.SanitizeAllCanvasRaycastsAndButtons();
    }

    void Init()
    {
        if (initialized) return;
        EnsureOriginalBoardLayout();
        EnsureExtraMenuControls();

        if (continueButton != null)
        {
            EnsureButtonHitGraphic(continueButton);
            continueButton.onClick.RemoveAllListeners();
            continueButton.onClick.AddListener(Continue);
        }
        if (newGameButton != null)
        {
            EnsureButtonHitGraphic(newGameButton);
            newGameButton.onClick.RemoveAllListeners();
            newGameButton.onClick.AddListener(NewGame);
        }
        if (volumeSlider != null)
        {
            volumeSlider.interactable = true;
            volumeSlider.minValue = 0;
            volumeSlider.maxValue = 10;
            volumeSlider.wholeNumbers = true;
            volumeSlider.onValueChanged.RemoveAllListeners();
            volumeSlider.onValueChanged.AddListener(OnVolumeChanged);
        }
        if (quitButton != null)
        {
            EnsureButtonHitGraphic(quitButton);
            quitButton.onClick.RemoveAllListeners();
            quitButton.onClick.AddListener(Quit);
        }
        initialized = true;
    }

    static void EnsureButtonHitGraphic(Button b)
    {
        if (b == null) return;
        var img = b.targetGraphic as Image;
        if (img == null) img = b.GetComponent<Image>();
        if (img != null)
        {
            b.targetGraphic = img;
            img.raycastTarget = true;
        }
        foreach (var t in b.GetComponentsInChildren<TMP_Text>(true))
            if (t != null) t.raycastTarget = false;
    }

    public void SyncEditorSetup()
    {
        EnsureOriginalBoardLayout();
        EnsureExtraMenuControls();
    }

    void EnsureExtraMenuControls()
    {
        if (root == null) return;
        var rootTr = root.transform;

        DestroyChildIfExists(rootTr, "CaseSelectButton");
        DestroyChildIfExists(rootTr, "CaseSelectModal");

        var existingSettings = rootTr.Find("SettingsButton");
        Button sBtn;
        if (existingSettings != null)
        {
            sBtn = existingSettings.GetComponent<Button>();
            if (sBtn == null) sBtn = existingSettings.gameObject.AddComponent<Button>();
            var existingImg = existingSettings.GetComponent<Image>();
            if (existingImg == null) existingImg = existingSettings.gameObject.AddComponent<Image>();
            sBtn.targetGraphic = existingImg;
        }
        else
        {
            var bg = UIFactory.MakePanel("SettingsButton", rootTr, new Color(0f, 0f, 0f, 0f));
            sBtn = bg.gameObject.AddComponent<Button>();
            sBtn.targetGraphic = bg;
            var t = UIFactory.MakeText("Label", bg.transform, "НАСТРОЙКИ", 19, TextAlignmentOptions.Center, UIFactory.Accent);
            t.raycastTarget = false;
            t.fontStyle = FontStyles.Bold;
            t.textWrappingMode = TextWrappingModes.NoWrap;
            t.enableAutoSizing = true;
            t.fontSizeMin = 14;
            t.fontSizeMax = 20;
            UIFactory.Pad(t.rectTransform, 6, 4, 6, 4);
        }

        settingsButton = sBtn;
        if (settingsButton != null)
        {
            UIFactory.Place((RectTransform)settingsButton.transform, 0.018f, 0.015f, 0.132f, 0.072f);
            DestroyChildIfExists(settingsButton.transform, "HoverBorder");
            var btnImg = settingsButton.GetComponent<Image>();
            if (btnImg == null) btnImg = settingsButton.targetGraphic as Image;
            if (btnImg != null)
            {
                settingsButton.targetGraphic = btnImg;
                btnImg.sprite = null;
                btnImg.color = new Color(0f, 0f, 0f, 0f);
                btnImg.raycastTarget = true;
            }
            settingsButton.interactable = true;
            settingsButton.transition = Selectable.Transition.None;
            var nav = settingsButton.navigation;
            nav.mode = Navigation.Mode.None;
            settingsButton.navigation = nav;
            if (settingsButton.GetComponent<UIHoverCursor>() == null)
                settingsButton.gameObject.AddComponent<UIHoverCursor>();

            var polish = settingsButton.GetComponent<UIButtonPolish>();
            if (polish == null) polish = settingsButton.gameObject.AddComponent<UIButtonPolish>();
            polish.stickyNoteMode = false;
            polish.customHoverBorderOnly = false;
            polish.hoverBorder = null;

            var lbl = settingsButton.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.text = "НАСТРОЙКИ";
                lbl.color = UIFactory.Accent;
                lbl.fontStyle = FontStyles.Bold;
                lbl.raycastTarget = false;
            }
            settingsButton.onClick.RemoveAllListeners();
            settingsButton.onClick.AddListener(OpenSettings);
            SetButtonHoverInfo(settingsButton, "Настройки",
                "Громкость по каналам, разрешение экрана, оконный режим и чувствительность камеры.");
        }
    }

    static void DestroyChildIfExists(Transform parent, string childName)
    {
        var tr = parent != null ? parent.Find(childName) : null;
        if (tr == null) return;
        tr.gameObject.SetActive(false);
        if (Application.isPlaying) Destroy(tr.gameObject);
        else DestroyImmediate(tr.gameObject);
    }

    void OpenSettings()
    {
        SoundManager.Play(Sfx.Click);
        var ui = UIManager.Instance;
        if (ui != null)
        {
            ui.OpenSettings(() =>
            {
                SyncVolume();
                UpdateHoverHint("", "");
            });
            return;
        }
        var canvas = root != null ? root.transform.parent : null;
        if (canvas != null)
        {
            var sp = SettingsPanel.EnsureOn(canvas);
            sp.Show(() => SyncVolume());
        }
    }

    /// <summary>Приводит иерархию главного меню к макету пробковой доски.</summary>
    public void EnsureOriginalBoardLayout()
    {
        if (root == null) return;
        var hasDossierFrame = root.transform.Find("DossierMenuFrame") != null;
        var hasNewGame = root.transform.Find("NewGame") != null;
        var hasFooter = root.transform.Find("FooterStrip/Footer") != null;

        if (!hasDossierFrame && hasNewGame && hasFooter)
        {
            BindExistingOriginalLayout(root.transform);
            return;
        }

        for (int i = root.transform.childCount - 1; i >= 0; i--)
        {
            var child = root.transform.GetChild(i).gameObject;
            if (Application.isPlaying) Destroy(child);
            else DestroyImmediate(child);
        }

        Sprite sp = ResolveBoardSprite();
        BuildOriginalBoardHierarchy(this, root.transform, sp);
        BindExistingOriginalLayout(root.transform);
    }

    Sprite ResolveBoardSprite()
    {
        if (menuBoardSprite != null) return menuBoardSprite;
        if (backgroundImage != null && backgroundImage.sprite != null) return backgroundImage.sprite;
#if UNITY_EDITOR
        var ed = UnityEditor.AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Detective/UI/Sprites/MainMenu_Board.png");
        if (ed != null) return ed;
#endif
        foreach (var s in Resources.FindObjectsOfTypeAll<Sprite>())
        {
            if (s != null && s.name == "MainMenu_Board") return s;
        }
        return null;
    }

    /// <summary>Собирает иерархию главного меню на основе MainMenu_Board.png.</summary>
    public static void BuildOriginalBoardHierarchy(MainMenu menu, Transform rootTr, Sprite boardSprite)
    {
        menu.menuBoardSprite = boardSprite;
        var bg = menu.backgroundImage != null ? menu.backgroundImage : rootTr.GetComponent<Image>();
        if (bg != null)
        {
            if (boardSprite != null)
            {
                bg.sprite = boardSprite;
                bg.color = Color.white;
                bg.preserveAspect = false;
            }
            else
            {
                bg.sprite = null;
                bg.color = new Color(0.11f, 0.09f, 0.07f, 0.96f);
            }
        }

        var sub = UIFactory.MakeText("Subtitle", rootTr, "Кабинет без номера · Зареченск, 1988", 19, TextAlignmentOptions.Center, new Color(0.95f, 0.90f, 0.78f, 0.95f));
        sub.fontStyle = FontStyles.Bold;
        sub.textWrappingMode = TextWrappingModes.NoWrap;
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 12f;
        sub.fontSizeMax = 19f;
        sub.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(sub.rectTransform, 0.24f, 0.76f, 0.76f, 0.805f);

        var badge = UIFactory.MakePanel("PauseBadge", rootTr, Color.white);
        badge.sprite = UIFactory.BtnDanger;
        badge.type = Image.Type.Sliced;
        badge.raycastTarget = false;
        UIFactory.Place(badge.rectTransform, 0.43f, 0.875f, 0.57f, 0.93f);
        var badgeTxt = UIFactory.MakeText("Text", badge.transform, "ПАУЗА", 22, TextAlignmentOptions.Center, UIFactory.Accent);
        badgeTxt.fontStyle = FontStyles.Bold;
        badgeTxt.textWrappingMode = TextWrappingModes.NoWrap;
        badgeTxt.enableAutoSizing = true;
        badgeTxt.fontSizeMin = 14f;
        badgeTxt.fontSizeMax = 22f;
        badgeTxt.overflowMode = TextOverflowModes.Ellipsis;
        menu.pauseHeaderBadge = badge.gameObject;
        badge.gameObject.SetActive(false);

        menu.newGameButton = MakeStickyButton("NewGame", rootTr, "НОВАЯ ИГРА", 0.4474f, 0.5935f, 0.5589f, 0.7509f, 0f);
        menu.newGameLabel = menu.newGameButton.GetComponentInChildren<TMP_Text>();

        menu.continueButton = MakeStickyButton("Continue", rootTr, "ПРОДОЛЖИТЬ", 0.2417f, 0.3435f, 0.3557f, 0.5306f, 0f);
        menu.continueLabel = menu.continueButton.GetComponentInChildren<TMP_Text>();

        var volSticky = UIFactory.MakePanel("VolumeRow", rootTr, new Color(1f, 1f, 1f, 0f));
        UIFactory.Place(volSticky.rectTransform, 0.5745f, 0.2620f, 0.6844f, 0.4583f);
        volSticky.rectTransform.localEulerAngles = new Vector3(0, 0, 6.5f);
        var volPolish = volSticky.gameObject.AddComponent<UIButtonPolish>();
        volPolish.stickyNoteMode = true;
        volPolish.hoverBorder = null;

        menu.volumeLabel = UIFactory.MakeText("Label", volSticky.transform, "ГРОМКОСТЬ\n100%", 20, TextAlignmentOptions.Center, UIFactory.InkColor);
        menu.volumeLabel.fontStyle = FontStyles.Bold;
        menu.volumeLabel.raycastTarget = false;
        menu.volumeLabel.textWrappingMode = TextWrappingModes.Normal;
        menu.volumeLabel.enableAutoSizing = true;
        menu.volumeLabel.fontSizeMin = 12f;
        menu.volumeLabel.fontSizeMax = 20f;
        menu.volumeLabel.overflowMode = TextOverflowModes.Truncate;
        UIFactory.Place(menu.volumeLabel.rectTransform, 0.05f, 0.46f, 0.95f, 0.88f);
        volPolish.stickyLabel = menu.volumeLabel;
        menu.volumeSlider = BuildStickySlider(volSticky.transform);

        menu.quitButton = MakeStickyButton("Quit", rootTr, "ВЫХОД", 0.8203f, 0.0889f, 0.9354f, 0.2435f, 0f);

        var footer = UIFactory.MakeStyledPanel("FooterStrip", rootTr, true);
        footer.raycastTarget = false;
        UIFactory.Place(footer.rectTransform, 0.14f, 0.015f, 0.78f, 0.072f);
        menu.hoverHintText = UIFactory.MakeText("Footer", footer.transform, DefaultHint, 17, TextAlignmentOptions.Center, UIFactory.Accent);
        menu.hoverHintText.textWrappingMode = TextWrappingModes.NoWrap;
        menu.hoverHintText.enableAutoSizing = true;
        menu.hoverHintText.fontSizeMin = 12f;
        menu.hoverHintText.fontSizeMax = 17f;
        menu.hoverHintText.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Pad(menu.hoverHintText.rectTransform, 16, 4, 16, 4);
    }

    static Button MakeStickyButton(string name, Transform parent, string label, float x0, float y0, float x1, float y1, float rotZ)
    {
        var img = UIFactory.MakePanel(name, parent, new Color(1f, 1f, 1f, 0f));
        UIFactory.Place(img.rectTransform, x0, y0, x1, y1);
        img.rectTransform.localEulerAngles = new Vector3(0, 0, rotZ);

        var b = img.gameObject.AddComponent<Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;
        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;
        img.gameObject.AddComponent<UIHoverCursor>();

        var txt = UIFactory.MakeText("Label", img.transform, label, 20, TextAlignmentOptions.Center, UIFactory.InkColor);
        txt.fontStyle = FontStyles.Bold;
        txt.textWrappingMode = TextWrappingModes.Normal;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = 12f;
        txt.fontSizeMax = 20f;
        txt.overflowMode = TextOverflowModes.Truncate;
        UIFactory.Pad(txt.rectTransform, 12, 14, 12, 18);

        var polish = img.gameObject.AddComponent<UIButtonPolish>();
        polish.stickyNoteMode = true;
        polish.stickyLabel = txt;
        polish.hoverBorder = null;
        return b;
    }

    static Slider BuildStickySlider(Transform parent)
    {
        var sliderRt = UIFactory.MakeRect("Slider", parent);
        UIFactory.Place(sliderRt, 0.10f, 0.18f, 0.90f, 0.38f);
        var slider = sliderRt.gameObject.AddComponent<Slider>();

        var track = UIFactory.MakePanel("Track", sliderRt, new Color(0.18f, 0.16f, 0.13f, 0.85f));
        UIFactory.Place(track.rectTransform, 0, 0.32f, 1, 0.68f);

        var fillArea = UIFactory.MakeRect("FillArea", sliderRt);
        UIFactory.Place(fillArea, 0, 0.32f, 1, 0.68f);
        var fill = UIFactory.MakePanel("Fill", fillArea, new Color(0.68f, 0.16f, 0.13f, 1f));
        fill.raycastTarget = false;

        var handleArea = UIFactory.MakeRect("HandleArea", sliderRt);
        UIFactory.Pad(handleArea, 10, 0, 10, 0);
        var handle = UIFactory.MakePanel("Handle", handleArea, UIFactory.InkColor);
        handle.rectTransform.sizeDelta = new Vector2(18, 0);
        handle.gameObject.AddComponent<UIHoverCursor>();

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = 0;
        slider.maxValue = 10;
        slider.wholeNumbers = true;
        slider.value = 10;
        var nav = slider.navigation;
        nav.mode = Navigation.Mode.None;
        slider.navigation = nav;
        return slider;
    }

    void BindExistingOriginalLayout(Transform rootTr)
    {
        if (rootTr == null) return;
        if (backgroundImage == null) backgroundImage = rootTr.GetComponent<Image>();
        if (backgroundImage != null && backgroundImage.sprite == null)
        {
            var sp = ResolveBoardSprite();
            if (sp != null)
            {
                backgroundImage.sprite = sp;
                backgroundImage.color = Color.white;
            }
        }

        if (newGameButton == null) newGameButton = rootTr.Find("NewGame")?.GetComponent<Button>();
        if (newGameButton != null && newGameLabel == null) newGameLabel = newGameButton.GetComponentInChildren<TMP_Text>(true);
        if (continueButton == null) continueButton = rootTr.Find("Continue")?.GetComponent<Button>();
        if (continueButton != null && continueLabel == null) continueLabel = continueButton.GetComponentInChildren<TMP_Text>(true);
        if (quitButton == null) quitButton = rootTr.Find("Quit")?.GetComponent<Button>();
        if (pauseHeaderBadge == null) pauseHeaderBadge = rootTr.Find("PauseBadge")?.gameObject;
        if (pauseHeaderBadge != null)
        {
            var bt = pauseHeaderBadge.GetComponentInChildren<TMP_Text>(true);
            if (bt != null)
            {
                bt.textWrappingMode = TextWrappingModes.NoWrap;
                bt.enableAutoSizing = true;
                bt.fontSizeMin = 14f;
                bt.fontSizeMax = 22f;
                bt.overflowMode = TextOverflowModes.Ellipsis;
            }
        }
        var subTr = rootTr.Find("Subtitle")?.GetComponent<TMP_Text>();
        if (subTr != null)
        {
            subTr.textWrappingMode = TextWrappingModes.NoWrap;
            subTr.enableAutoSizing = true;
            subTr.fontSizeMin = 12f;
            subTr.fontSizeMax = 19f;
            subTr.overflowMode = TextOverflowModes.Ellipsis;
            UIFactory.Place(subTr.rectTransform, 0.24f, 0.76f, 0.76f, 0.805f);
        }
        if (hoverHintText == null) hoverHintText = rootTr.Find("FooterStrip/Footer")?.GetComponent<TMP_Text>();
        if (hoverHintText != null)
        {
            hoverHintText.textWrappingMode = TextWrappingModes.NoWrap;
            hoverHintText.enableAutoSizing = true;
            hoverHintText.fontSizeMin = 12f;
            hoverHintText.fontSizeMax = 17f;
            hoverHintText.overflowMode = TextOverflowModes.Ellipsis;
        }

        var volTr = rootTr.Find("VolumeRow");
        if (volTr != null)
        {
            if (volumeLabel == null) volumeLabel = volTr.Find("Label")?.GetComponent<TMP_Text>();
            if (volumeLabel != null)
            {
                volumeLabel.textWrappingMode = TextWrappingModes.Normal;
                volumeLabel.enableAutoSizing = true;
                volumeLabel.fontSizeMin = 12f;
                volumeLabel.fontSizeMax = 20f;
                volumeLabel.overflowMode = TextOverflowModes.Truncate;
            }
            if (volumeSlider == null) volumeSlider = volTr.Find("Slider")?.GetComponent<Slider>();
            DestroyChildIfExists(volTr, "HoverBorder");
            var vp = volTr.GetComponent<UIButtonPolish>();
            if (vp == null) vp = volTr.gameObject.AddComponent<UIButtonPolish>();
            vp.stickyNoteMode = true;
            vp.stickyLabel = volumeLabel;
            vp.hoverBorder = null;
            vp.hoverTooltipTitle = "Громкость";
            vp.hoverTooltipDesc = "Перетащите ползунок мышкой - регулировка общей громкости звука (0-100%).";
            vp.customHoverHandler = UpdateHoverHint;
        }

        EnsureStickyHoverFrame(newGameButton);
        EnsureStickyHoverFrame(continueButton);
        EnsureStickyHoverFrame(quitButton);
    }

    static void EnsureStickyHoverFrame(Button b)
    {
        if (b == null) return;
        DestroyChildIfExists(b.transform, "HoverBorder");
        var p = b.GetComponent<UIButtonPolish>();
        if (p == null) p = b.gameObject.AddComponent<UIButtonPolish>();
        p.stickyNoteMode = true;
        if (p.stickyLabel == null) p.stickyLabel = b.GetComponentInChildren<TMP_Text>(true);
        if (p.stickyLabel != null)
        {
            p.stickyLabel.textWrappingMode = TextWrappingModes.Normal;
            p.stickyLabel.enableAutoSizing = true;
            p.stickyLabel.fontSizeMin = 12f;
            p.stickyLabel.fontSizeMax = 20f;
            p.stickyLabel.overflowMode = TextOverflowModes.Truncate;
            UIFactory.Pad(p.stickyLabel.rectTransform, 12, 14, 12, 18);
        }
        p.hoverBorder = null;
    }

    void SetButtonHoverInfo(Button b, string title, string desc)
    {
        if (b == null) return;
        var p = b.GetComponent<UIButtonPolish>();
        if (p == null) p = b.gameObject.AddComponent<UIButtonPolish>();
        p.hoverTooltipTitle = title;
        p.hoverTooltipDesc = desc;
        p.customHoverHandler = UpdateHoverHint;
    }

    void UpdateHoverHint(string title, string desc)
    {
        if (hoverHintText == null) return;
        if (string.IsNullOrEmpty(title))
            hoverHintText.text = DefaultHint;
        else
            hoverHintText.text = "<b>" + title + ":</b> " + desc;
        UIFactory.ApplyUnifiedFont(hoverHintText);
    }

    void Continue()
    {
        if (!startMode)
        {
            Hide();
            return;
        }
        GameManager.Instance.ContinueFromSave();
    }

    void NewGame()
    {
        if (startMode)
        {
            SaveSystem.Delete();
            var start = onStart;
            onStart = null;
            ScreenFader.Transition(GameManager.Instance.Case.caseTitle, () =>
            {
                Hide();
                if (start != null) start();
            });
            return;
        }
        GameManager.Instance.RestartGame(false);
    }

    public void SyncVolume()
    {
        if (volumeSlider == null) return;
        syncing = true;
        volumeSlider.value = Mathf.Round(GameSettings.MasterVolume * 10f);
        syncing = false;
        RefreshLabel();
    }

    void OnVolumeChanged(float steps)
    {
        if (syncing) return;
        GameSettings.MasterVolume = steps / 10f;
        GameSettings.Save();
        SoundManager.ApplyVolumes();
        RefreshLabel();
        SoundManager.Play(Sfx.Click);
    }

    void RefreshLabel()
    {
        if (volumeLabel == null || volumeSlider == null) return;
        int percent = Mathf.RoundToInt(volumeSlider.value * 10f);
        volumeLabel.text = "ГРОМКОСТЬ\n" + percent + "%";
    }

    static void Quit()
    {
#if UNITY_EDITOR
        UnityEditor.EditorApplication.isPlaying = false;
#else
        Application.Quit();
#endif
    }
}
