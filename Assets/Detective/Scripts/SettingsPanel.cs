using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Окно настроек графики, камеры и звука.
/// </summary>
public class SettingsPanel : MonoBehaviour
{
    public const string LayoutStampName = "ArchivalMenuStyle_v8";
    const string DefaultFooter = "Наведите курсор на параметр  ·  ЛКМ - изменить  ·  ПКМ - сохранить и выйти";

    static readonly Color OverlayDimColor = new Color(11f / 255f, 13f / 255f, 17f / 255f, 0.88f);
    static readonly Color WindowSlateBg = new Color(24f / 255f, 28f / 255f, 34f / 255f, 0.96f);
    static readonly Color FooterSlateBg = new Color(18f / 255f, 21f / 255f, 26f / 255f, 0.96f);
    static readonly Color WindowBorderColor = new Color(82f / 255f, 94f / 255f, 112f / 255f, 0.45f);
    static readonly Color RuleColor = new Color(156f / 255f, 128f / 255f, 82f / 255f, 0.62f);
    static readonly Color HairlineColor = new Color(108f / 255f, 120f / 255f, 138f / 255f, 0.22f);
    static readonly Color GrooveColor = new Color(13f / 255f, 16f / 255f, 20f / 255f, 0.98f);
    static readonly Color SliderFillColor = new Color(192f / 255f, 156f / 255f, 96f / 255f, 0.95f);
    static readonly Color TextBeige = new Color(230f / 255f, 226f / 255f, 216f / 255f, 1f);
    static readonly Color TitleBeige = new Color(242f / 255f, 237f / 255f, 224f / 255f, 1f);
    static readonly Color MutedSlate = new Color(164f / 255f, 174f / 255f, 188f / 255f, 1f);
    static readonly Color RunnerColor = new Color(230f / 255f, 226f / 255f, 216f / 255f, 1f);

    public GameObject root;
    public CanvasGroup group;

    [SerializeField] Slider masterSlider;
    [SerializeField] TMP_Text masterValueText;
    [SerializeField] Slider effectsSlider;
    [SerializeField] TMP_Text effectsValueText;
    [SerializeField] Slider uiSlider;
    [SerializeField] TMP_Text uiValueText;
    [SerializeField] Slider cameraSlider;
    [SerializeField] TMP_Text cameraValueText;

    [SerializeField] Button resPrevButton;
    [SerializeField] Button resNextButton;
    [SerializeField] TMP_Text resValueText;
    [SerializeField] Button fullscreenToggleButton;
    [SerializeField] TMP_Text fullscreenValueText;
    [SerializeField] Button doneButton;
    [SerializeField] TMP_Text footerHintText;

    List<GameSettings.DisplayPreset> presets = new List<GameSettings.DisplayPreset>();
    int presetIndex;
    bool pendingFullscreen = true;
    bool syncing;
    bool initialized;
    Action onClosed;
    Coroutine fadeRoutine;

    public bool IsOpen { get { return root != null && root.activeSelf; } }

    public static SettingsPanel EnsureOn(Transform canvas)
    {
        var existing = FindFirstObjectByType<SettingsPanel>(FindObjectsInactive.Include);
        if (existing != null)
        {
            if (existing.root != null && existing.root.transform.Find(LayoutStampName) != null)
                return existing;
            if (canvas == null) canvas = existing.transform.parent;
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }
        return canvas != null ? Build(canvas) : null;
    }

    public static SettingsPanel Build(Transform canvas)
    {
        var dim = UIFactory.MakePanel("SettingsOverlay", canvas, OverlayDimColor);
        dim.sprite = null;
        dim.raycastTarget = true;

        var panel = dim.gameObject.AddComponent<SettingsPanel>();
        panel.root = dim.gameObject;
        panel.group = dim.gameObject.AddComponent<CanvasGroup>();

        var stamp = UIFactory.MakeRect(LayoutStampName, dim.transform);
        stamp.gameObject.SetActive(true);

        var frame = UIFactory.MakePanel("BoardFrame", dim.transform, WindowSlateBg);
        frame.sprite = null;
        frame.raycastTarget = false;
        UIFactory.Place(frame.rectTransform, 0.20f, 0.12f, 0.80f, 0.90f);
        UIFactory.AddBorder(frame.rectTransform, WindowBorderColor, 1.5f);

        var inner = UIFactory.MakeRect("LedgerSheet", frame.transform);
        UIFactory.Place(inner, 0.015f, 0.018f, 0.985f, 0.982f);

        var body = UIFactory.MakeRect("Body", inner);
        UIFactory.Pad(body, 38, 24, 38, 24);

        var header = UIFactory.MakeText("Title", body, "КАБИНЕТ БЕЗ НОМЕРА · НАСТРОЙКИ", 24, TextAlignmentOptions.Center, TitleBeige);
        header.fontStyle = FontStyles.Bold;
        header.characterSpacing = 1.0f;
        header.textWrappingMode = TextWrappingModes.NoWrap;
        header.enableAutoSizing = true;
        header.fontSizeMin = 16f;
        header.fontSizeMax = 24f;
        header.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(header.rectTransform, 0f, 0.915f, 1f, 0.995f);

        var sub = UIFactory.MakeText("Subtitle", body, "Зареченск, 1988 · Звук, экран и управление", 16, TextAlignmentOptions.Center, MutedSlate);
        sub.textWrappingMode = TextWrappingModes.NoWrap;
        sub.enableAutoSizing = true;
        sub.fontSizeMin = 12f;
        sub.fontSizeMax = 16f;
        sub.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(sub.rectTransform, 0f, 0.865f, 1f, 0.915f);

        var topRule = UIFactory.MakePanel("TopRule", body, RuleColor);
        topRule.raycastTarget = false;
        UIFactory.Place(topRule.rectTransform, 0.04f, 0.854f, 0.96f, 0.860f);

        panel.masterSlider = panel.CreateSliderRow(body, "Общая громкость", "Общий уровень громкости всей игры.", 0.735f, 0.835f, 0, 20, out panel.masterValueText);
        panel.effectsSlider = panel.CreateSliderRow(body, "Шум кабинета и эффекты", "Дождь за окном, часы, стук двери и звук допроса.", 0.615f, 0.715f, 0, 20, out panel.effectsValueText);
        panel.uiSlider = panel.CreateSliderRow(body, "Печать и бланки", "Клики интерфейса, пишущая машинка и шорох бумаг.", 0.495f, 0.595f, 0, 20, out panel.uiValueText);
        panel.cameraSlider = panel.CreateSliderRow(body, "Чувствительность камеры", "Плавность наезда камеры между столом, доской и допросом.", 0.375f, 0.475f, 5, 15, out panel.cameraValueText);

        panel.CreateResolutionRow(body, 0.255f, 0.355f, out panel.resPrevButton, out panel.resNextButton, out panel.resValueText);
        panel.CreateModeRow(body, 0.135f, 0.235f, out panel.fullscreenToggleButton, out panel.fullscreenValueText);

        panel.doneButton = panel.MakeArchivalButton("Done", body, "СОХРАНИТЬ И ВЕРНУТЬСЯ", 0.26f, 0.01f, 0.74f, 0.11f, 21,
            "Сохранить параметры", "Сохранит все настройки в профиль и вернёт в меню.", true);

        var footer = UIFactory.MakePanel("FooterStrip", dim.transform, FooterSlateBg);
        footer.sprite = null;
        footer.raycastTarget = false;
        UIFactory.Place(footer.rectTransform, 0.20f, 0.03f, 0.80f, 0.095f);
        UIFactory.AddBorder(footer.rectTransform, WindowBorderColor, 1.0f);
        panel.footerHintText = UIFactory.MakeText("Footer", footer.transform, DefaultFooter, 16, TextAlignmentOptions.Center, TextBeige);
        panel.footerHintText.raycastTarget = false;
        panel.footerHintText.textWrappingMode = TextWrappingModes.NoWrap;
        panel.footerHintText.enableAutoSizing = true;
        panel.footerHintText.fontSizeMin = 12f;
        panel.footerHintText.fontSizeMax = 16f;
        panel.footerHintText.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Pad(panel.footerHintText.rectTransform, 14, 4, 14, 4);

        panel.ApplyCleanSlateStyle();
        dim.gameObject.SetActive(false);
        return panel;
    }

    static RectTransform MakeRowShell(Transform parent, string rowName, string caption, float y0, float y1)
    {
        var row = UIFactory.MakeRect(rowName, parent);
        UIFactory.Place(row, 0f, y0, 1f, y1);

        var line = UIFactory.MakePanel("Hairline", row, HairlineColor);
        line.raycastTarget = false;
        UIFactory.Place(line.rectTransform, 0f, 0f, 1f, 0.022f);

        var label = UIFactory.MakeText("Label", row, caption, 19, TextAlignmentOptions.Left, TextBeige);
        label.textWrappingMode = TextWrappingModes.NoWrap;
        label.enableAutoSizing = true;
        label.fontSizeMin = 13f;
        label.fontSizeMax = 19f;
        label.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(label.rectTransform, 0f, 0.08f, 0.42f, 0.94f);

        return row;
    }

    Slider CreateSliderRow(Transform parent, string caption, string tooltipDesc, float y0, float y1, int minSteps, int maxSteps, out TMP_Text valueText)
    {
        var row = MakeRowShell(parent, "Row_" + caption, caption, y0, y1);

        var sliderRt = UIFactory.MakeRect("Slider", row);
        UIFactory.Place(sliderRt, 0.44f, 0.16f, 0.86f, 0.86f);
        var slider = sliderRt.gameObject.AddComponent<Slider>();

        var groove = UIFactory.MakePanel("Groove", sliderRt, GrooveColor);
        UIFactory.Place(groove.rectTransform, 0f, 0.34f, 1f, 0.66f);

        for (int i = 0; i <= 4; i++)
        {
            float tx = i * 0.25f;
            var tick = UIFactory.MakePanel("Tick_" + i, sliderRt, new Color(0.48f, 0.54f, 0.64f, 0.28f));
            tick.raycastTarget = false;
            tick.rectTransform.anchorMin = new Vector2(tx, 0.22f);
            tick.rectTransform.anchorMax = new Vector2(tx, 0.78f);
            tick.rectTransform.offsetMin = new Vector2(-1f, 0f);
            tick.rectTransform.offsetMax = new Vector2(1f, 0f);
        }

        var fillArea = UIFactory.MakeRect("FillArea", sliderRt);
        UIFactory.Place(fillArea, 0f, 0.37f, 1f, 0.63f);
        var fill = UIFactory.MakePanel("Fill", fillArea, SliderFillColor);
        fill.raycastTarget = false;

        var handleArea = UIFactory.MakeRect("HandleArea", sliderRt);
        UIFactory.Pad(handleArea, 8, 0, 8, 0);

        var handle = UIFactory.MakePanel("Runner", handleArea, RunnerColor);
        handle.rectTransform.anchorMin = new Vector2(0f, 0.16f);
        handle.rectTransform.anchorMax = new Vector2(0f, 0.84f);
        handle.rectTransform.sizeDelta = new Vector2(12f, 0f);
        handle.gameObject.AddComponent<UIHoverCursor>();

        slider.fillRect = fill.rectTransform;
        slider.handleRect = handle.rectTransform;
        slider.targetGraphic = handle;
        slider.direction = Slider.Direction.LeftToRight;
        slider.minValue = minSteps;
        slider.maxValue = maxSteps;
        slider.wholeNumbers = true;
        var nav = slider.navigation;
        nav.mode = Navigation.Mode.None;
        slider.navigation = nav;

        var polish = sliderRt.gameObject.AddComponent<UIButtonPolish>();
        polish.customHoverBorderOnly = true;
        polish.hoverTooltipTitle = caption;
        polish.hoverTooltipDesc = tooltipDesc;
        polish.customHoverHandler = SetFooterHint;

        valueText = UIFactory.MakeText("Value", row, "100%", 18, TextAlignmentOptions.Right, TextBeige);
        valueText.textWrappingMode = TextWrappingModes.NoWrap;
        valueText.enableAutoSizing = true;
        valueText.fontSizeMin = 13f;
        valueText.fontSizeMax = 18f;
        valueText.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(valueText.rectTransform, 0.88f, 0.08f, 1f, 0.94f);

        return slider;
    }

    void CreateResolutionRow(Transform parent, float y0, float y1, out Button prevBtn, out Button nextBtn, out TMP_Text valueText)
    {
        var row = MakeRowShell(parent, "Row_Resolution", "Разрешение экрана", y0, y1);

        prevBtn = MakeArchivalButton("PrevRes", row, "<", 0.44f, 0.14f, 0.52f, 0.86f, 22,
            "Предыдущее разрешение", "Переключить на меньшее поддерживаемое разрешение экрана.", true);
        valueText = UIFactory.MakeText("ResValue", row, "1920 x 1080", 18, TextAlignmentOptions.Center, TextBeige);
        valueText.textWrappingMode = TextWrappingModes.NoWrap;
        valueText.enableAutoSizing = true;
        valueText.fontSizeMin = 13f;
        valueText.fontSizeMax = 18f;
        valueText.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(valueText.rectTransform, 0.53f, 0.08f, 0.91f, 0.94f);
        nextBtn = MakeArchivalButton("NextRes", row, ">", 0.92f, 0.14f, 1f, 0.86f, 22,
            "Следующее разрешение", "Переключить на большее поддерживаемое разрешение экрана.", true);
    }

    void CreateModeRow(Transform parent, float y0, float y1, out Button toggleBtn, out TMP_Text valueText)
    {
        var row = MakeRowShell(parent, "Row_Mode", "Режим экрана", y0, y1);

        toggleBtn = MakeArchivalButton("ToggleMode", row, "Во весь экран", 0.44f, 0.14f, 1f, 0.86f, 19,
            "Режим окна", "Переключение между полноэкранным и оконным режимом.", true);
        valueText = toggleBtn.GetComponentInChildren<TMP_Text>(true);
    }

    Button MakeArchivalButton(string name, Transform parent, string caption, float x0, float y0, float x1, float y1, int fontSize, string tipTitle, string tipDesc, bool transparentBg = false)
    {
        var bg = UIFactory.MakePanel(name, parent, transparentBg ? new Color(0f, 0f, 0f, 0f) : WindowSlateBg);
        bg.sprite = null;
        UIFactory.Place(bg.rectTransform, x0, y0, x1, y1);

        var btn = bg.gameObject.AddComponent<Button>();
        btn.targetGraphic = bg;
        btn.transition = Selectable.Transition.None;
        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;
        bg.gameObject.AddComponent<UIHoverCursor>();

        var txt = UIFactory.MakeText("Label", bg.transform, caption, fontSize, TextAlignmentOptions.Center, TextBeige);
        txt.fontStyle = FontStyles.Bold;
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = 13;
        txt.fontSizeMax = fontSize;
        UIFactory.Pad(txt.rectTransform, 8, 4, 8, 4);

        var polish = bg.gameObject.AddComponent<UIButtonPolish>();
        polish.customHoverBorderOnly = false;
        polish.hoverBorder = null;
        polish.hoverTooltipTitle = tipTitle;
        polish.hoverTooltipDesc = tipDesc;
        polish.customHoverHandler = SetFooterHint;
        return btn;
    }

    public void ApplyCleanSlateStyle()
    {
        Transform r = root != null ? root.transform : transform;
        if (r == null) return;

        var dimImg = r.GetComponent<Image>();
        if (dimImg != null)
        {
            dimImg.sprite = null;
            dimImg.color = OverlayDimColor;
            dimImg.raycastTarget = true;
        }

        var frameTr = r.Find("BoardFrame");
        if (frameTr != null)
        {
            var frameImg = frameTr.GetComponent<Image>();
            if (frameImg != null)
            {
                frameImg.sprite = null;
                frameImg.type = Image.Type.Simple;
                frameImg.color = WindowSlateBg;
                frameImg.raycastTarget = false;
            }
            if (frameTr.Find("BorderTop") == null && frameTr is RectTransform frt)
                UIFactory.AddBorder(frt, WindowBorderColor, 1.5f);
        }

        var footerTr = r.Find("FooterStrip");
        if (footerTr != null)
        {
            var footerImg = footerTr.GetComponent<Image>();
            if (footerImg != null)
            {
                footerImg.sprite = null;
                footerImg.type = Image.Type.Simple;
                footerImg.color = FooterSlateBg;
                footerImg.raycastTarget = false;
            }
            if (footerTr.Find("BorderTop") == null && footerTr is RectTransform ftr)
                UIFactory.AddBorder(ftr, WindowBorderColor, 1.0f);
        }

        foreach (var img in r.GetComponentsInChildren<Image>(true))
        {
            if (img == null || img.transform == r) continue;
            string n = img.name;
            if (n == "TopRule") img.color = RuleColor;
            else if (n == "Hairline") img.color = HairlineColor;
            else if (n == "Groove") { img.sprite = null; img.color = GrooveColor; }
            else if (n == "Fill") { img.sprite = null; img.color = SliderFillColor; }
            else if (n == "Runner") { img.sprite = null; img.color = RunnerColor; }
            else if (n.StartsWith("Tick_", StringComparison.Ordinal)) img.color = new Color(0.48f, 0.54f, 0.64f, 0.28f);
            else if (n == "BorderTop" || n == "BorderBottom" || n == "BorderLeft" || n == "BorderRight")
                img.color = WindowBorderColor;
        }

        foreach (var btn in r.GetComponentsInChildren<Button>(true))
        {
            if (btn == null) continue;
            var hb = btn.transform.Find("HoverBorder");
            if (hb != null)
            {
                hb.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(hb.gameObject);
                else DestroyImmediate(hb.gameObject);
            }
            var bImg = btn.GetComponent<Image>();
            if (bImg != null)
            {
                bImg.sprite = null;
                bImg.color = new Color(0f, 0f, 0f, 0f);
                bImg.raycastTarget = true;
                btn.targetGraphic = bImg;
            }
            btn.transition = Selectable.Transition.None;
            var polish = btn.GetComponent<UIButtonPolish>();
            if (polish != null)
            {
                polish.hoverBorder = null;
                polish.customHoverBorderOnly = false;
            }
            var lbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.color = TextBeige;
                UIFactory.ApplyUnifiedFont(lbl);
            }
        }

        foreach (var txt in r.GetComponentsInChildren<TMP_Text>(true))
        {
            if (txt == null) continue;
            UIFactory.ApplyUnifiedFont(txt);
            if (txt.GetComponentInParent<Button>() != null) continue;
            if (txt.name == "Title") txt.color = TitleBeige;
            else if (txt.name == "Subtitle") txt.color = MutedSlate;
            else txt.color = TextBeige;
        }
    }

    void SetFooterHint(string title, string desc)
    {
        if (footerHintText == null) return;
        footerHintText.text = string.IsNullOrEmpty(title)
            ? DefaultFooter
            : "<b>" + title + ":</b> " + desc;
        UIFactory.ApplyUnifiedFont(footerHintText);
    }

    public void Show(Action closedCallback)
    {
        Init();
        onClosed = closedCallback;
        SyncFromSettings();
        SetFooterHint("", "");

        root.SetActive(true);
        root.transform.SetAsLastSibling();
        UIFactory.ApplyUnifiedFontToAll();
        UIFactory.PolishAllButtonsInScene();
        ApplyCleanSlateStyle();
        UIFactory.SanitizeAllCanvasRaycastsAndButtons();

        if (fadeRoutine != null) StopCoroutine(fadeRoutine);
        if (group != null)
        {
            group.blocksRaycasts = true;
            group.interactable = true;
            fadeRoutine = StartCoroutine(Ease.Tween(0.14f, k =>
            {
                if (group != null) group.alpha = k;
            }, Ease.OutCubic));
        }
    }

    public void Hide(bool applyAndSave = true)
    {
        if (!IsOpen) return;
        if (applyAndSave)
        {
            ApplyDisplayChoice();
            GameSettings.Save();
            SoundManager.ApplyVolumes();
        }
        if (fadeRoutine != null)
        {
            StopCoroutine(fadeRoutine);
            fadeRoutine = null;
        }
        root.SetActive(false);

        var cb = onClosed;
        onClosed = null;
        if (cb != null) cb();
    }

    void BindReferencesFromHierarchy()
    {
        Transform r = root != null ? root.transform : transform;
        Transform body = r.Find("BoardFrame/LedgerSheet/Body");
        if (body == null) return;

        if (masterSlider == null) masterSlider = body.Find("Row_Общая громкость/Slider")?.GetComponent<Slider>();
        if (masterValueText == null) masterValueText = body.Find("Row_Общая громкость/Value")?.GetComponent<TMP_Text>();
        if (effectsSlider == null) effectsSlider = body.Find("Row_Шум кабинета и эффекты/Slider")?.GetComponent<Slider>();
        if (effectsValueText == null) effectsValueText = body.Find("Row_Шум кабинета и эффекты/Value")?.GetComponent<TMP_Text>();
        if (uiSlider == null) uiSlider = body.Find("Row_Печать и бланки/Slider")?.GetComponent<Slider>();
        if (uiValueText == null) uiValueText = body.Find("Row_Печать и бланки/Value")?.GetComponent<TMP_Text>();
        if (cameraSlider == null) cameraSlider = body.Find("Row_Чувствительность камеры/Slider")?.GetComponent<Slider>();
        if (cameraValueText == null) cameraValueText = body.Find("Row_Чувствительность камеры/Value")?.GetComponent<TMP_Text>();

        if (resPrevButton == null) resPrevButton = body.Find("Row_Resolution/PrevRes")?.GetComponent<Button>();
        if (resNextButton == null) resNextButton = body.Find("Row_Resolution/NextRes")?.GetComponent<Button>();
        if (resValueText == null) resValueText = body.Find("Row_Resolution/ResValue")?.GetComponent<TMP_Text>();
        if (fullscreenToggleButton == null) fullscreenToggleButton = body.Find("Row_Mode/ToggleMode")?.GetComponent<Button>();
        if (fullscreenValueText == null && fullscreenToggleButton != null)
            fullscreenValueText = fullscreenToggleButton.GetComponentInChildren<TMP_Text>(true);
        if (doneButton == null) doneButton = body.Find("Done")?.GetComponent<Button>();
        if (footerHintText == null) footerHintText = r.Find("FooterStrip/Footer")?.GetComponent<TMP_Text>();
    }

    void Init()
    {
        BindReferencesFromHierarchy();
        if (initialized) return;

        WireSlider(masterSlider, OnMasterChanged, "Общая громкость", "Общий уровень громкости всей игры.");
        WireSlider(effectsSlider, OnEffectsChanged, "Шум кабинета и эффекты", "Дождь за окном, часы, стук двери и звук допроса.");
        WireSlider(uiSlider, OnUiChanged, "Печать и бланки", "Клики интерфейса, пишущая машинка и шорох бумаг.");
        WireSlider(cameraSlider, OnCameraChanged, "Чувствительность камеры", "Плавность наезда камеры между столом, доской и допросом.");

        WireButton(resPrevButton, () => StepResolution(-1), "Предыдущее разрешение", "Переключить на меньшее поддерживаемое разрешение экрана.");
        WireButton(resNextButton, () => StepResolution(1), "Следующее разрешение", "Переключить на большее поддерживаемое разрешение экрана.");
        WireButton(fullscreenToggleButton, ToggleFullscreen, "Режим окна", "Переключение между полноэкранным и оконным режимом.");
        WireButton(doneButton, () =>
        {
            SoundManager.Play(Sfx.Click);
            Hide(true);
        }, "Сохранить параметры", "Сохранит все настройки в профиль и вернёт в меню.");

        initialized = true;
    }

    void WireSlider(Slider s, UnityEngine.Events.UnityAction<float> cb, string title, string desc)
    {
        if (s == null) return;
        s.interactable = true;
        s.onValueChanged.RemoveAllListeners();
        s.onValueChanged.AddListener(cb);
        var p = s.GetComponent<UIButtonPolish>();
        if (p == null) p = s.gameObject.AddComponent<UIButtonPolish>();
        p.customHoverBorderOnly = true;
        p.hoverTooltipTitle = title;
        p.hoverTooltipDesc = desc;
        p.customHoverHandler = SetFooterHint;
    }

    void WireButton(Button b, Action cb, string title, string desc)
    {
        if (b == null) return;
        b.interactable = true;
        var img = b.targetGraphic as Image;
        if (img == null) img = b.GetComponent<Image>();
        if (img != null)
        {
            b.targetGraphic = img;
            img.raycastTarget = true;
        }
        var hb = b.transform.Find("HoverBorder");
        if (hb != null)
        {
            hb.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(hb.gameObject);
            else DestroyImmediate(hb.gameObject);
        }
        b.onClick.RemoveAllListeners();
        b.onClick.AddListener(() => cb());
        var p = b.GetComponent<UIButtonPolish>();
        if (p == null) p = b.gameObject.AddComponent<UIButtonPolish>();
        p.customHoverBorderOnly = false;
        p.hoverBorder = null;
        p.hoverTooltipTitle = title;
        p.hoverTooltipDesc = desc;
        p.customHoverHandler = SetFooterHint;
    }

    void SyncFromSettings()
    {
        GameSettings.EnsureLoaded();
        syncing = true;

        if (masterSlider != null) masterSlider.value = Mathf.Round(GameSettings.MasterVolume * 20f);
        if (effectsSlider != null) effectsSlider.value = Mathf.Round(GameSettings.EffectsVolume * 20f);
        if (uiSlider != null) uiSlider.value = Mathf.Round(GameSettings.UiVolume * 20f);
        if (cameraSlider != null) cameraSlider.value = Mathf.Round(GameSettings.CameraSmoothness * 10f);

        presets = GameSettings.GetAvailableResolutions();
        int curW = GameSettings.ResolutionWidth;
        int curH = GameSettings.ResolutionHeight;
        presetIndex = 0;
        for (int i = 0; i < presets.Count; i++)
        {
            if (presets[i].width == curW && presets[i].height == curH)
            {
                presetIndex = i;
                break;
            }
        }
        pendingFullscreen = GameSettings.IsFullscreen;

        syncing = false;
        RefreshLabels();
    }

    void RefreshLabels()
    {
        if (masterValueText != null)
            masterValueText.text = Mathf.RoundToInt(GameSettings.MasterVolume * 100f) + "%";
        if (effectsValueText != null)
            effectsValueText.text = Mathf.RoundToInt(GameSettings.EffectsVolume * 100f) + "%";
        if (uiValueText != null)
            uiValueText.text = Mathf.RoundToInt(GameSettings.UiVolume * 100f) + "%";
        if (cameraValueText != null)
            cameraValueText.text = Mathf.RoundToInt(GameSettings.CameraSmoothness * 100f) + "%";

        if (resValueText != null && presets.Count > 0)
            resValueText.text = presets[Mathf.Clamp(presetIndex, 0, presets.Count - 1)].Label;

        if (fullscreenValueText != null)
            fullscreenValueText.text = pendingFullscreen ? "Во весь экран" : "В окне";
    }

    void OnMasterChanged(float steps)
    {
        if (syncing) return;
        GameSettings.MasterVolume = steps / 20f;
        GameSettings.Save();
        SoundManager.ApplyVolumes();
        RefreshLabels();
    }

    void OnEffectsChanged(float steps)
    {
        if (syncing) return;
        GameSettings.EffectsVolume = steps / 20f;
        GameSettings.Save();
        SoundManager.ApplyVolumes();
        RefreshLabels();
    }

    void OnUiChanged(float steps)
    {
        if (syncing) return;
        GameSettings.UiVolume = steps / 20f;
        GameSettings.Save();
        SoundManager.ApplyVolumes();
        RefreshLabels();
    }

    void OnCameraChanged(float steps)
    {
        if (syncing) return;
        GameSettings.CameraSmoothness = steps / 10f;
        GameSettings.Save();
        RefreshLabels();
    }

    void StepResolution(int delta)
    {
        if (presets.Count == 0) return;
        SoundManager.Play(Sfx.Click);
        presetIndex = (presetIndex + delta + presets.Count) % presets.Count;
        ApplyDisplayChoice();
        RefreshLabels();
    }

    void ToggleFullscreen()
    {
        SoundManager.Play(Sfx.Click);
        pendingFullscreen = !pendingFullscreen;
        ApplyDisplayChoice();
        RefreshLabels();
    }

    void ApplyDisplayChoice()
    {
        if (presets.Count == 0) return;
        var p = presets[Mathf.Clamp(presetIndex, 0, presets.Count - 1)];
        GameSettings.ApplyDisplay(p.width, p.height, pendingFullscreen);
        GameSettings.Save();
    }
}
