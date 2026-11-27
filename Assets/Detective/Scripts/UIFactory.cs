using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Создание UI-элементов в едином стиле 1988 года и назначение единого шрифта.
/// </summary>
public static class UIFactory
{
    public static readonly Color WindowColor = new Color(0.133f, 0.106f, 0.086f, 0.98f);
    public static readonly Color BoxColor = new Color(0.094f, 0.075f, 0.063f, 0.97f);
    public static readonly Color ButtonColor = new Color(0.176f, 0.141f, 0.114f, 0.92f);
    public static readonly Color SelectedColor = new Color(0.298f, 0.220f, 0.149f, 0.96f);
    public static readonly Color Accent = new Color(0.92f, 0.85f, 0.70f, 1f);
    public static readonly Color TextColor = new Color(0.90f, 0.86f, 0.78f, 1f);
    public static readonly Color MutedColor = new Color(0.66f, 0.60f, 0.52f, 1f);

    public static readonly Color PaperColor = new Color(0.886f, 0.847f, 0.761f, 1f);
    public static readonly Color InkColor = new Color(0.14f, 0.12f, 0.105f, 1f);
    public static readonly Color BrassColor = new Color(0.70f, 0.54f, 0.34f, 1f);
    public static readonly Color DangerColor = new Color(0.56f, 0.20f, 0.16f, 1f);

    static TMP_FontAsset unifiedFont;
    static Sprite btnNormalSprite;
    static Sprite btnFramedSprite;
    static Sprite btnDangerSprite;
    static Sprite panelDarkSprite;
    static Sprite boxDarkSprite;
    static Sprite paperVintageSprite;
    static Sprite panelMatteSprite;
    static Sprite boxMatteSprite;

    static readonly Dictionary<Transform, ObjectTheme> ActivePanelThemes = new Dictionary<Transform, ObjectTheme>();
    static readonly Dictionary<int, int> ThemedButtonStates = new Dictionary<int, int>();

    public enum ObjectTheme
    {
        Neutral,
        CaseFolder,
        Phone,
        Archive,
        Notebook,
        Interrogation,
        Board,
        Evidence,
        Paper
    }

    public struct ThemePalette
    {
        public bool IsLight;
        public Color WindowBg;
        public Color BoxBg;
        public Color NamePlateBg;
        public Color RuleColor;
        public Color TitleColor;
        public Color SectionColor;
        public Color AccentColor;
        public Color TextColor;
        public Color MutedColor;
        public Color ButtonBg;
        public Color ButtonSelectedBg;
        public Color DangerBg;
        public Color ButtonText;
    }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetStatics()
    {
        unifiedFont = null;
        btnNormalSprite = null;
        btnFramedSprite = null;
        btnDangerSprite = null;
        panelDarkSprite = null;
        boxDarkSprite = null;
        paperVintageSprite = null;
        panelMatteSprite = null;
        boxMatteSprite = null;
        ActivePanelThemes.Clear();
        ThemedButtonStates.Clear();
    }

    public static TMP_FontAsset UnifiedFont { get { return unifiedFont; } }
    public static Sprite BtnNormal { get { EnsureRuntimeSprites(); return btnNormalSprite; } }
    public static Sprite BtnFramed { get { EnsureRuntimeSprites(); return btnFramedSprite; } }
    public static Sprite BtnDanger { get { EnsureRuntimeSprites(); return btnDangerSprite; } }
    public static Sprite PanelDark { get { EnsureRuntimeSprites(); return panelDarkSprite; } }
    public static Sprite BoxDark { get { EnsureRuntimeSprites(); return boxDarkSprite; } }
    public static Sprite PaperVintage { get { EnsureRuntimeSprites(); return paperVintageSprite; } }
    public static Sprite PanelMatte { get { EnsureRuntimeSprites(); return panelMatteSprite; } }
    public static Sprite BoxMatte { get { EnsureRuntimeSprites(); return boxMatteSprite; } }

    public static void ConfigureSkin(Sprite normal, Sprite framed, Sprite danger, Sprite panel, Sprite box, Sprite paper,
        Sprite panelMatte = null, Sprite boxMatte = null)
    {
        if (normal != null) btnNormalSprite = normal;
        if (framed != null) btnFramedSprite = framed;
        if (danger != null) btnDangerSprite = danger;
        if (panel != null) panelDarkSprite = panel;
        if (box != null) boxDarkSprite = box;
        if (paper != null) paperVintageSprite = paper;
        if (panelMatte != null) panelMatteSprite = panelMatte;
        if (boxMatte != null) boxMatteSprite = boxMatte;
        EnsureRuntimeSprites();
    }

    /// <summary>Выбирает единый шрифт игры (из GameConfig, с кнопок сцены или Courier New SDF с поддержкой кириллицы и символов).</summary>
    public static void InitUnifiedFont(TMP_FontAsset explicitFont = null, TMP_Text buttonSample = null)
    {
        if (explicitFont != null)
        {
            unifiedFont = explicitFont;
            return;
        }
        if (buttonSample != null && buttonSample.font != null && !buttonSample.font.name.StartsWith("LiberationSans"))
        {
            unifiedFont = buttonSample.font;
            return;
        }
        if (unifiedFont != null) return;

        // Создаём динамический Courier New SDF (классическая советская машинопись с полным набором кириллицы)
        TMP_FontAsset created = null;
        try
        {
            created = TMP_FontAsset.CreateFontAsset("Courier New", "Bold", 48);
            if (created == null) created = TMP_FontAsset.CreateFontAsset("Courier New", "Regular", 48);
        }
        catch { /* fallback ниже */ }

        if (created != null)
        {
            created.name = "Typewriter_CourierNew_SDF";
            if (TMP_Settings.defaultFontAsset != null)
            {
                if (created.fallbackFontAssetTable == null)
                    created.fallbackFontAssetTable = new List<TMP_FontAsset>();
                if (!created.fallbackFontAssetTable.Contains(TMP_Settings.defaultFontAsset))
                    created.fallbackFontAssetTable.Add(TMP_Settings.defaultFontAsset);
            }
            unifiedFont = created;
        }
        else if (buttonSample != null && buttonSample.font != null)
        {
            unifiedFont = buttonSample.font;
        }
        else
        {
            unifiedFont = TMP_Settings.defaultFontAsset;
        }
    }

    public static void ApplyUnifiedFont(TMP_Text t)
    {
        if (t == null) return;
        if (unifiedFont == null) InitUnifiedFont();
        if (unifiedFont != null && t.font != unifiedFont)
            t.font = unifiedFont;
    }

    public static void ApplyUnifiedFontToAll()
    {
        if (unifiedFont == null) InitUnifiedFont();
        if (unifiedFont == null) return;
        foreach (var t in UnityEngine.Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t != null) t.font = unifiedFont;
        }
    }

    /// <summary>Убирает прямоугольные рамки наведения со всех обычных UI-кнопок, не затрагивая спрайтовые игровые кнопки дела.</summary>
    public static void PolishAllButtonsInScene()
    {
        EnsureRuntimeSprites();
        foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b == null) continue;
            var polish = b.GetComponent<UIButtonPolish>();
            if (polish == null) polish = b.gameObject.AddComponent<UIButtonPolish>();
            if (polish.hoverBorder != null)
            {
                polish.hoverBorder.SetActive(false);
                polish.hoverBorder = null;
            }
            if (polish.stickyNoteMode)
            {
                var hb = b.transform.Find("HoverBorder");
                if (hb != null) hb.gameObject.SetActive(false);
                continue;
            }

            if (b.image == null) continue;
            string spName = b.image.sprite != null ? b.image.sprite.name : "";
            bool isUiBtn = b.image.sprite == null ||
                           spName.StartsWith("UI_Btn_") ||
                           spName.StartsWith("RT_Btn") ||
                           spName == "UISprite" ||
                           spName == "Background";
            if (!isUiBtn) continue;

            var hbChild = b.transform.Find("HoverBorder");
            if (hbChild != null) hbChild.gameObject.SetActive(false);

            bool transparentTextButton = b.image.color.a <= 0.05f;
            ObjectTheme parentTheme;
            bool hasParentTheme = TryGetParentTheme(b.transform, out parentTheme);
            if (!transparentTextButton && !hasParentTheme && !spName.Contains("Matte"))
            {
                bool danger = spName.Contains("Danger");
                bool isSelected = b.image.sprite != null && (spName.Contains("Framed") || b.image.sprite == BtnFramed);
                Sprite rest = danger ? BtnDanger : (isSelected ? BtnFramed : BtnNormal);
                b.image.sprite = rest;
                b.image.type = UnityEngine.UI.Image.Type.Sliced;
                b.image.color = Color.white;
            }
            else if (!transparentTextButton && hasParentTheme)
            {
                int state = GetTrackedButtonState(b, spName);
                ApplyThemeToButton(b, GetPalette(parentTheme), state == 1, state == 2);
            }
            b.transition = Selectable.Transition.None;

            var nav = b.navigation;
            nav.mode = Navigation.Mode.None;
            b.navigation = nav;
        }
        SanitizeAllCanvasRaycastsAndButtons();
    }

    static readonly HashSet<string> DecorativeImageNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
    {
        "HoverBorder", "BorderTop", "BorderBottom", "BorderLeft", "BorderRight",
        "TopRule", "Rule", "Hairline", "ColumnRule", "Fill", "Notch",
        "NoirVignette", "StressVignette", "Toast", "TutorialHint", "HoverPill",
        "BriefHighlight", "Photo", "FooterStrip", "PauseBadge", "GlavlitStamp",
        "RefusalStamp", "ToolHintStrip", "ScanBadge", "UVEdgeGlow", "Lens",
        "LensRing", "Zoom", "CooldownFill", "ConfidenceBar", "StressBar",
        "BoardFrame", "LedgerSheet", "HandleArea", "FillArea", "GrooveEdge", "Track"
    };

    /// <summary>Отключает raycastTarget у всех декоративных Image/текстов и восстанавливает targetGraphic на всех кнопках.</summary>
    public static void SanitizeAllCanvasRaycastsAndButtons()
    {
        foreach (var t in UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t != null && t.raycastTarget) t.raycastTarget = false;
        }

        foreach (var img in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Image>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (img == null) continue;
            bool hasInteractive = img.GetComponent<Selectable>() != null ||
                                   img.GetComponent<UIButtonPolish>() != null ||
                                   img.GetComponent<EvidenceViewport>() != null ||
                                   img.GetComponent<DialogueBox>() != null ||
                                   img.GetComponent<SettingsPanel>() != null ||
                                   img.GetComponent<DocumentTranscriptPanel>() != null ||
                                   img.GetComponent<NewspaperPanel>() != null ||
                                   img.GetComponent<StampEffect>() != null ||
                                   img.GetComponent<TypewriterBriefing>() != null ||
                                   img.GetComponent<PanelBase>() != null ||
                                   img.GetComponent<MainMenu>() != null;

            if (!hasInteractive && (DecorativeImageNames.Contains(img.name) || img.name.StartsWith("Tick_", StringComparison.Ordinal)))
            {
                if (img.raycastTarget) img.raycastTarget = false;
            }
        }

        foreach (var b in UnityEngine.Object.FindObjectsByType<UnityEngine.UI.Button>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (b == null) continue;
            var img = b.targetGraphic as UnityEngine.UI.Image;
            if (img == null) img = b.GetComponent<UnityEngine.UI.Image>();
            if (img != null)
            {
                b.targetGraphic = img;
                img.raycastTarget = true;
            }
            if (!b.interactable && b.name != "Continue")
                b.interactable = true;
        }
    }

    static void EnsureRuntimeSprites()
    {
        if (btnNormalSprite == null)
            btnNormalSprite = MakeRuntime9Slice("RT_BtnNormal", 64, 3f, 0f,
                new Color32(45, 36, 29, 230), new Color32(45, 36, 29, 230));
        if (btnFramedSprite == null)
            btnFramedSprite = MakeRuntime9Slice("RT_BtnFramed", 64, 3f, 0f,
                new Color32(76, 56, 38, 242), new Color32(76, 56, 38, 242));
        if (btnDangerSprite == null)
            btnDangerSprite = MakeRuntime9Slice("RT_BtnDanger", 64, 3f, 0f,
                new Color32(108, 36, 30, 244), new Color32(108, 36, 30, 244));
        if (panelDarkSprite == null)
            panelDarkSprite = MakeRuntime9Slice("RT_PanelDark", 64, 3f, 1.2f,
                new Color32(34, 27, 22, 248), new Color32(98, 76, 55, 160));
        if (boxDarkSprite == null)
            boxDarkSprite = MakeRuntime9Slice("RT_BoxDark", 64, 3f, 1.0f,
                new Color32(24, 19, 16, 246), new Color32(72, 57, 42, 125));
        if (paperVintageSprite == null)
            paperVintageSprite = MakeRuntime9Slice("RT_PaperVintage", 64, 3f, 1.2f,
                new Color32(236, 229, 212, 255), new Color32(150, 136, 114, 180));
        if (panelMatteSprite == null)
            panelMatteSprite = MakeRuntime9Slice("RT_PanelMatte", 64, 3f, 1.2f,
                new Color32(255, 255, 255, 255), new Color32(222, 222, 222, 255));
        if (boxMatteSprite == null)
            boxMatteSprite = MakeRuntime9Slice("RT_BoxMatte", 64, 3f, 1.0f,
                new Color32(255, 255, 255, 255), new Color32(228, 228, 228, 255));
    }

    static Sprite MakeRuntime9Slice(string name, int size, float radius, float border, Color32 fill, Color32 edge)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.name = name;
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        float box = half - radius - 1f;
        for (int y = 0; y < size; y++)
        {
            float py = y + 0.5f - half;
            for (int x = 0; x < size; x++)
            {
                float pxCoord = x + 0.5f - half;
                float qx = Mathf.Abs(pxCoord) - box;
                float qy = Mathf.Abs(py) - box;
                float d = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                        + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float a = Mathf.Clamp01(0.5f - d);
                if (a <= 0.001f) { px[y * size + x] = new Color32(0, 0, 0, 0); continue; }
                float bm = border > 0.01f ? Mathf.Clamp01(d + border + 0.5f) : 0f;
                Color32 c = Color32.Lerp(fill, edge, bm);
                c.a = (byte)Mathf.RoundToInt(c.a * a);
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f, 0, SpriteMeshType.FullRect, new Vector4(16, 16, 16, 16));
    }

    public static RectTransform MakeRect(string name, Transform parent)
    {
        var go = new GameObject(name, typeof(RectTransform));
        go.layer = 5;
        var rt = (RectTransform)go.transform;
        rt.SetParent(parent, false);
        Place(rt, 0, 0, 1, 1);
        return rt;
    }

    public static void Place(RectTransform rt, float x0, float y0, float x1, float y1)
    {
        rt.anchorMin = new Vector2(x0, y0);
        rt.anchorMax = new Vector2(x1, y1);
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    public static void Pad(RectTransform rt, float left, float bottom, float right, float top)
    {
        rt.offsetMin = new Vector2(left, bottom);
        rt.offsetMax = new Vector2(-right, -top);
    }

    public static UnityEngine.UI.Image MakePanel(string name, Transform parent, Color color)
    {
        var rt = MakeRect(name, parent);
        var img = rt.gameObject.AddComponent<UnityEngine.UI.Image>();
        img.color = color;
        return img;
    }

    /// <summary>Создаёт 9-sliced панель оформления 1988 года.</summary>
    public static UnityEngine.UI.Image MakeStyledPanel(string name, Transform parent, bool darkBox = false)
    {
        var img = MakePanel(name, parent, Color.white);
        img.sprite = darkBox ? BoxDark : PanelDark;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.maskable = true;
        return img;
    }

    /// <summary>Декоративная рамка (всегда ignoreLayout = true и без raycast, чтобы не ломать LayoutGroup).</summary>
    public static void AddBorder(RectTransform parent, Color color, float thickness = 2f)
    {
        var edges = new[]
        {
            new { n = "BorderTop", a0 = new Vector2(0, 1), a1 = new Vector2(1, 1), o0 = new Vector2(0, -thickness), o1 = Vector2.zero },
            new { n = "BorderBottom", a0 = new Vector2(0, 0), a1 = new Vector2(1, 0), o0 = Vector2.zero, o1 = new Vector2(0, thickness) },
            new { n = "BorderLeft", a0 = new Vector2(0, 0), a1 = new Vector2(0, 1), o0 = Vector2.zero, o1 = new Vector2(thickness, 0) },
            new { n = "BorderRight", a0 = new Vector2(1, 0), a1 = new Vector2(1, 1), o0 = new Vector2(-thickness, 0), o1 = Vector2.zero },
        };
        foreach (var e in edges)
        {
            var img = MakePanel(e.n, parent, color);
            img.raycastTarget = false;
            img.maskable = true;
            var le = img.gameObject.AddComponent<LayoutElement>();
            le.ignoreLayout = true;
            var rt = img.rectTransform;
            rt.anchorMin = e.a0;
            rt.anchorMax = e.a1;
            rt.offsetMin = e.o0;
            rt.offsetMax = e.o1;
        }
    }

    public static TextMeshProUGUI MakeText(string name, Transform parent, string text, float size, TextAlignmentOptions align, Color color)
    {
        var rt = MakeRect(name, parent);
        var t = rt.gameObject.AddComponent<TextMeshProUGUI>();
        ApplyUnifiedFont(t);
        t.text = text;
        t.fontSize = size;
        t.alignment = align;
        t.color = color;
        t.raycastTarget = false;
        t.textWrappingMode = TextWrappingModes.Normal;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    public static TextMeshProUGUI MakeLabel(string name, Transform parent, string text, float x0, float y0, float x1, float y1, float size)
    {
        var t = MakeText(name, parent, text, size, TextAlignmentOptions.Left, Accent);
        Place(t.rectTransform, x0, y0, x1, y1);
        return t;
    }

    public static TextMeshProUGUI MakeTextBox(string name, Transform parent, float x0, float y0, float x1, float y1, float size)
    {
        var box = MakeStyledPanel(name, parent, true);
        box.raycastTarget = false;
        Place(box.rectTransform, x0, y0, x1, y1);
        var t = MakeText("Text", box.transform, "", size, TextAlignmentOptions.TopLeft, TextColor);
        Pad(t.rectTransform, 20, 16, 20, 16);
        return t;
    }

    public static UnityEngine.UI.Button MakeButton(string name, Transform parent, string label, float size, TextAlignmentOptions align = TextAlignmentOptions.Center)
    {
        var img = MakePanel(name, parent, Color.white);
        img.sprite = BtnNormal;
        img.type = UnityEngine.UI.Image.Type.Sliced;
        img.maskable = true;

        var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        b.transition = Selectable.Transition.None;

        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;

        var h = img.gameObject.AddComponent<HorizontalLayoutGroup>();
        h.padding = new RectOffset(16, 16, 8, 8);
        h.childAlignment = TextAnchor.MiddleCenter;
        h.childControlWidth = true;
        h.childControlHeight = true;
        h.childForceExpandWidth = true;
        h.childForceExpandHeight = true;
        img.gameObject.AddComponent<LayoutElement>().minHeight = 54;
        img.gameObject.AddComponent<UIHoverCursor>();
        img.gameObject.AddComponent<UIButtonPolish>();

        MakeText("Label", img.transform, label, size, align, TextColor);
        return b;
    }

    public static UnityEngine.UI.Button MakeButton(string name, Transform parent, string label, float x0, float y0, float x1, float y1, float size)
    {
        var b = MakeButton(name, parent, label, size);
        Place((RectTransform)b.transform, x0, y0, x1, y1);
        var lbl = b.GetComponentInChildren<TMP_Text>(true);
        if (lbl != null)
        {
            float maxSz = Mathf.Clamp(size, 14f, 24f);
            lbl.textWrappingMode = TextWrappingModes.NoWrap;
            lbl.enableAutoSizing = true;
            lbl.fontSizeMin = Mathf.Min(13f, maxSz - 2f);
            lbl.fontSizeMax = maxSz;
            lbl.overflowMode = TextOverflowModes.Ellipsis;
        }
        return b;
    }

    /// <summary>Переключает визуальное состояние кнопки (обычное, выделенное, тревожное).</summary>
    public static void SetButtonSelected(UnityEngine.UI.Button b, bool selected, bool danger = false)
    {
        if (b == null || b.image == null) return;
        ThemedButtonStates[b.GetInstanceID()] = danger ? 2 : (selected ? 1 : 0);
        ObjectTheme theme;
        if (TryGetParentTheme(b.transform, out theme))
        {
            ApplyThemeToButton(b, GetPalette(theme), selected, danger);
            return;
        }
        b.image.color = Color.white;
        b.image.type = UnityEngine.UI.Image.Type.Sliced;
        Sprite rest = danger ? BtnDanger : (selected ? BtnFramed : BtnNormal);
        b.image.sprite = rest;
        b.transition = Selectable.Transition.None;
    }

    public static ThemePalette GetPalette(ObjectTheme theme)
    {
        switch (theme)
        {
            case ObjectTheme.CaseFolder:
                return new ThemePalette
                {
                    IsLight = true,
                    WindowBg = new Color(214f / 255f, 196f / 255f, 158f / 255f, 0.99f),
                    BoxBg = new Color(224f / 255f, 212f / 255f, 186f / 255f, 0.99f),
                    NamePlateBg = new Color(198f / 255f, 180f / 255f, 144f / 255f, 0.99f),
                    RuleColor = new Color(82f / 255f, 64f / 255f, 42f / 255f, 0.90f),
                    TitleColor = new Color(32f / 255f, 28f / 255f, 24f / 255f, 1f),
                    SectionColor = new Color(62f / 255f, 46f / 255f, 30f / 255f, 1f),
                    AccentColor = new Color(112f / 255f, 44f / 255f, 30f / 255f, 1f),
                    TextColor = new Color(32f / 255f, 28f / 255f, 24f / 255f, 1f),
                    MutedColor = new Color(82f / 255f, 68f / 255f, 52f / 255f, 1f),
                    ButtonBg = new Color(64f / 255f, 51f / 255f, 38f / 255f, 0.96f),
                    ButtonSelectedBg = new Color(108f / 255f, 76f / 255f, 42f / 255f, 0.98f),
                    DangerBg = new Color(138f / 255f, 48f / 255f, 38f / 255f, 0.98f),
                    ButtonText = new Color(245f / 255f, 239f / 255f, 224f / 255f, 1f)
                };
            case ObjectTheme.Phone:
                return new ThemePalette
                {
                    IsLight = false,
                    WindowBg = new Color(0.118f, 0.125f, 0.141f, 0.975f),
                    BoxBg = new Color(0.082f, 0.088f, 0.102f, 0.975f),
                    NamePlateBg = new Color(0.176f, 0.188f, 0.216f, 0.985f),
                    RuleColor = new Color(0.56f, 0.22f, 0.18f, 0.82f),
                    TitleColor = new Color(0.92f, 0.85f, 0.70f, 1f),
                    SectionColor = new Color(0.84f, 0.79f, 0.68f, 1f),
                    AccentColor = new Color(0.92f, 0.84f, 0.66f, 1f),
                    TextColor = new Color(0.93f, 0.91f, 0.86f, 1f),
                    MutedColor = new Color(0.67f, 0.66f, 0.62f, 1f),
                    ButtonBg = new Color(0.185f, 0.198f, 0.228f, 0.96f),
                    ButtonSelectedBg = new Color(0.295f, 0.255f, 0.200f, 0.98f),
                    DangerBg = new Color(0.52f, 0.18f, 0.15f, 0.98f),
                    ButtonText = new Color(0.94f, 0.91f, 0.84f, 1f)
                };
            case ObjectTheme.Archive:
                return new ThemePalette
                {
                    IsLight = false,
                    WindowBg = new Color(0.196f, 0.220f, 0.243f, 0.985f),
                    BoxBg = new Color(0.145f, 0.165f, 0.186f, 0.985f),
                    NamePlateBg = new Color(0.245f, 0.275f, 0.305f, 0.99f),
                    RuleColor = new Color(0.62f, 0.68f, 0.72f, 0.65f),
                    TitleColor = new Color(0.92f, 0.94f, 0.91f, 1f),
                    SectionColor = new Color(0.84f, 0.88f, 0.84f, 1f),
                    AccentColor = new Color(0.88f, 0.92f, 0.84f, 1f),
                    TextColor = new Color(0.92f, 0.93f, 0.90f, 1f),
                    MutedColor = new Color(0.68f, 0.72f, 0.74f, 1f),
                    ButtonBg = new Color(0.255f, 0.286f, 0.320f, 0.96f),
                    ButtonSelectedBg = new Color(0.355f, 0.398f, 0.440f, 0.98f),
                    DangerBg = new Color(0.52f, 0.21f, 0.18f, 0.98f),
                    ButtonText = new Color(0.94f, 0.95f, 0.92f, 1f)
                };
            case ObjectTheme.Notebook:
                return new ThemePalette
                {
                    IsLight = true,
                    WindowBg = new Color(0.902f, 0.867f, 0.776f, 0.988f),
                    BoxBg = new Color(0.847f, 0.808f, 0.706f, 0.985f),
                    NamePlateBg = new Color(0.800f, 0.755f, 0.645f, 0.99f),
                    RuleColor = new Color(0.52f, 0.22f, 0.16f, 0.85f),
                    TitleColor = new Color(0.24f, 0.13f, 0.10f, 1f),
                    SectionColor = new Color(0.26f, 0.18f, 0.12f, 1f),
                    AccentColor = new Color(0.46f, 0.16f, 0.12f, 1f),
                    TextColor = new Color(0.11f, 0.09f, 0.075f, 1f),
                    MutedColor = new Color(0.33f, 0.28f, 0.22f, 1f),
                    ButtonBg = new Color(0.245f, 0.205f, 0.165f, 0.96f),
                    ButtonSelectedBg = new Color(0.395f, 0.305f, 0.205f, 0.98f),
                    DangerBg = new Color(0.54f, 0.19f, 0.15f, 0.98f),
                    ButtonText = new Color(0.96f, 0.93f, 0.86f, 1f)
                };
            case ObjectTheme.Board:
                return new ThemePalette
                {
                    IsLight = false,
                    WindowBg = new Color(0.275f, 0.224f, 0.157f, 0.975f),
                    BoxBg = new Color(0.212f, 0.169f, 0.118f, 0.975f),
                    NamePlateBg = new Color(0.325f, 0.263f, 0.184f, 0.985f),
                    RuleColor = new Color(0.68f, 0.24f, 0.18f, 0.85f),
                    TitleColor = new Color(0.95f, 0.88f, 0.71f, 1f),
                    SectionColor = new Color(0.92f, 0.85f, 0.70f, 1f),
                    AccentColor = new Color(0.95f, 0.86f, 0.65f, 1f),
                    TextColor = new Color(0.95f, 0.92f, 0.84f, 1f),
                    MutedColor = new Color(0.75f, 0.69f, 0.58f, 1f),
                    ButtonBg = new Color(0.345f, 0.278f, 0.196f, 0.96f),
                    ButtonSelectedBg = new Color(0.470f, 0.365f, 0.220f, 0.98f),
                    DangerBg = new Color(0.56f, 0.20f, 0.16f, 0.98f),
                    ButtonText = new Color(0.96f, 0.93f, 0.85f, 1f)
                };
            case ObjectTheme.Interrogation:
                return new ThemePalette
                {
                    IsLight = false,
                    WindowBg = new Color(0.137f, 0.122f, 0.114f, 0.975f),
                    BoxBg = new Color(0.098f, 0.086f, 0.082f, 0.975f),
                    NamePlateBg = new Color(0.188f, 0.165f, 0.149f, 0.985f),
                    RuleColor = new Color(0.56f, 0.20f, 0.16f, 0.85f),
                    TitleColor = new Color(0.94f, 0.86f, 0.70f, 1f),
                    SectionColor = new Color(0.89f, 0.82f, 0.68f, 1f),
                    AccentColor = new Color(0.94f, 0.84f, 0.64f, 1f),
                    TextColor = new Color(0.93f, 0.90f, 0.83f, 1f),
                    MutedColor = new Color(0.68f, 0.64f, 0.58f, 1f),
                    ButtonBg = new Color(0.208f, 0.180f, 0.162f, 0.96f),
                    ButtonSelectedBg = new Color(0.340f, 0.255f, 0.175f, 0.98f),
                    DangerBg = new Color(0.54f, 0.18f, 0.15f, 0.98f),
                    ButtonText = new Color(0.95f, 0.91f, 0.84f, 1f)
                };
            case ObjectTheme.Evidence:
                return new ThemePalette
                {
                    IsLight = false,
                    WindowBg = new Color(0.133f, 0.141f, 0.153f, 0.98f),
                    BoxBg = new Color(0.096f, 0.102f, 0.114f, 0.98f),
                    NamePlateBg = new Color(0.176f, 0.184f, 0.200f, 0.99f),
                    RuleColor = new Color(0.56f, 0.22f, 0.17f, 0.82f),
                    TitleColor = new Color(0.93f, 0.87f, 0.72f, 1f),
                    SectionColor = new Color(0.88f, 0.84f, 0.74f, 1f),
                    AccentColor = new Color(0.93f, 0.85f, 0.66f, 1f),
                    TextColor = new Color(0.93f, 0.91f, 0.86f, 1f),
                    MutedColor = new Color(0.68f, 0.68f, 0.66f, 1f),
                    ButtonBg = new Color(0.196f, 0.212f, 0.235f, 0.96f),
                    ButtonSelectedBg = new Color(0.315f, 0.265f, 0.195f, 0.98f),
                    DangerBg = new Color(0.54f, 0.19f, 0.15f, 0.98f),
                    ButtonText = new Color(0.95f, 0.92f, 0.86f, 1f)
                };
            case ObjectTheme.Paper:
                return new ThemePalette
                {
                    IsLight = true,
                    WindowBg = new Color(0.925f, 0.898f, 0.827f, 0.995f),
                    BoxBg = new Color(0.894f, 0.863f, 0.788f, 0.995f),
                    NamePlateBg = new Color(0.845f, 0.812f, 0.735f, 0.995f),
                    RuleColor = new Color(0.54f, 0.20f, 0.16f, 0.90f),
                    TitleColor = new Color(0.16f, 0.12f, 0.09f, 1f),
                    SectionColor = new Color(0.42f, 0.16f, 0.12f, 1f),
                    AccentColor = new Color(0.50f, 0.18f, 0.14f, 1f),
                    TextColor = new Color(0.12f, 0.10f, 0.085f, 1f),
                    MutedColor = new Color(0.32f, 0.28f, 0.23f, 1f),
                    ButtonBg = new Color(0.24f, 0.195f, 0.155f, 0.96f),
                    ButtonSelectedBg = new Color(0.38f, 0.295f, 0.195f, 0.98f),
                    DangerBg = new Color(0.54f, 0.19f, 0.15f, 0.98f),
                    ButtonText = new Color(0.96f, 0.93f, 0.87f, 1f)
                };
            default:
                return new ThemePalette
                {
                    IsLight = false,
                    WindowBg = WindowColor,
                    BoxBg = BoxColor,
                    NamePlateBg = ButtonColor,
                    RuleColor = new Color(0.56f, 0.20f, 0.16f, 0.82f),
                    TitleColor = Accent,
                    SectionColor = Accent,
                    AccentColor = Accent,
                    TextColor = TextColor,
                    MutedColor = MutedColor,
                    ButtonBg = ButtonColor,
                    ButtonSelectedBg = SelectedColor,
                    DangerBg = DangerColor,
                    ButtonText = TextColor
                };
        }
    }

    static bool TryGetParentTheme(Transform child, out ObjectTheme theme)
    {
        Transform cur = child;
        while (cur != null)
        {
            if (ActivePanelThemes.TryGetValue(cur, out theme))
                return true;
            cur = cur.parent;
        }
        theme = ObjectTheme.Neutral;
        return false;
    }

    static int GetTrackedButtonState(UnityEngine.UI.Button b, string spriteName)
    {
        int s;
        if (b != null && ThemedButtonStates.TryGetValue(b.GetInstanceID(), out s))
            return s;
        if (!string.IsNullOrEmpty(spriteName))
        {
            if (spriteName.Contains("Danger")) return 2;
            if (spriteName.Contains("Framed") || (b != null && b.image != null && b.image.sprite == BtnFramed)) return 1;
        }
        return 0;
    }

    static void ApplyThemeToButton(UnityEngine.UI.Button b, ThemePalette pal, bool selected, bool danger)
    {
        if (b == null || b.image == null) return;
        if (b.image.color.a <= 0.05f) return;
        string spName = b.image.sprite != null ? b.image.sprite.name : "";
        bool isUiBtn = b.image.sprite == null ||
                       spName.StartsWith("UI_Btn_", StringComparison.Ordinal) ||
                       spName.StartsWith("RT_Btn", StringComparison.Ordinal) ||
                       spName.Contains("Matte") ||
                       spName == "UISprite" ||
                       spName == "Background";
        if (!isUiBtn) return;

        b.image.sprite = PanelMatte;
        b.image.type = UnityEngine.UI.Image.Type.Sliced;
        b.image.color = danger ? pal.DangerBg : (selected ? pal.ButtonSelectedBg : pal.ButtonBg);
        b.transition = Selectable.Transition.None;

        var lbl = b.GetComponentInChildren<TMP_Text>(true);
        if (lbl != null)
            lbl.color = pal.ButtonText;
    }

    static bool IsWindowSurfaceName(string name)
    {
        return name == "Window" || name == "ProtocolTab" || name == "PresentTab" ||
               name == "BoardHUD" || name == "Box" || name == "PaperSheet" ||
               name == "SummaryForm" || name == "NamePlate";
    }

    static bool ShouldSkipThemeImage(Image img)
    {
        if (img == null) return true;
        if (img.GetComponent<Button>() != null || img.GetComponent<Scrollbar>() != null) return true;
        string n = img.name;
        if (DecorativeImageNames.Contains(n) || n.StartsWith("Tick_", StringComparison.Ordinal))
        {
            if (n == "ToolHintStrip" || n == "ScanBadge") return false;
            return true;
        }
        if (n == "Sliding Area" || n == "Handle" || n == "StressFill" || n == "ConfidenceFill" ||
            n == "SlamCooldownFill" || n == "Viewport")
            return true;
        return false;
    }

    static void SetCaseFolderOutline(GameObject target, Color color, float thickness)
    {
        var ol = target.GetComponent<UnityEngine.UI.Outline>();
        if (ol == null) ol = target.AddComponent<UnityEngine.UI.Outline>();
        ol.effectColor = color;
        ol.effectDistance = new Vector2(thickness, -thickness);
        ol.useGraphicAlpha = false;
    }

    /// <summary>Красит матовую UI-панель в приглушённый цвет активного 3D-предмета с автоподбором контрастного текста.</summary>
    public static void ApplyObjectTheme(Transform root, ObjectTheme theme)
    {
        if (root == null) return;
        EnsureRuntimeSprites();
        ActivePanelThemes[root] = theme;
        var pal = GetPalette(theme);

        foreach (var img in root.GetComponentsInChildren<Image>(true))
        {
            if (ShouldSkipThemeImage(img)) continue;

            if (img.transform == root)
            {
                if (img.name == "BoardHUD" || img.name == "ProtocolTab" || img.name == "PresentTab" || img.name == "NamePlate")
                {
                    img.sprite = PanelMatte;
                    img.type = Image.Type.Sliced;
                    img.color = pal.WindowBg;
                }
                continue;
            }

            if (img.name == "HeaderRule" || img.name == "TopRule" || img.name == "MidRule" || img.name == "Rule")
            {
                img.color = pal.RuleColor;
                continue;
            }

            if (IsWindowSurfaceName(img.name))
            {
                img.sprite = PanelMatte;
                img.type = Image.Type.Sliced;
                img.color = img.name == "NamePlate" ? pal.NamePlateBg : pal.WindowBg;
                if (theme == ObjectTheme.CaseFolder && img.name == "Window")
                    SetCaseFolderOutline(img.gameObject, new Color(82f / 255f, 64f / 255f, 42f / 255f, 0.95f), 2f);
                continue;
            }

            string spName = img.sprite != null ? img.sprite.name : "";
            bool isBox = spName.Contains("Box") || spName.Contains("Panel") || spName.Contains("Paper") ||
                         img.GetComponent<ScrollRect>() != null ||
                         img.name == "Briefing" || img.name == "Description" || img.name == "Findings" ||
                         img.name == "ToolHintStrip" || img.name == "ResultText" || img.name == "Summary" ||
                         img.name == "Body" || img.name == "ScrollBody" || img.name == "Log" ||
                         img.name == "Facts" || img.name == "Proofs" || img.name == "Entries" ||
                         img.name == "Suspects" || img.name == "Candidates" || img.name == "Choices" ||
                         img.name == "ConfidenceBar" || img.name == "StressBar" || img.name == "ScanBadge";
            if (isBox)
            {
                img.sprite = BoxMatte;
                img.type = Image.Type.Sliced;
                img.color = pal.BoxBg;
                if (theme == ObjectTheme.CaseFolder && img.name != "Body" && img.name != "ScrollBody")
                    SetCaseFolderOutline(img.gameObject, new Color(82f / 255f, 64f / 255f, 42f / 255f, 0.35f), 1f);
            }
        }

        foreach (var b in root.GetComponentsInChildren<Button>(true))
        {
            if (b == null || b.image == null) continue;
            var polish = b.GetComponent<UIButtonPolish>();
            if (polish != null && polish.stickyNoteMode) continue;
            string spName = b.image.sprite != null ? b.image.sprite.name : "";
            int st = GetTrackedButtonState(b, spName);
            ApplyThemeToButton(b, pal, st == 1, st == 2);
        }

        foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
        {
            if (t == null) continue;
            if (t.GetComponentInParent<Button>() != null) continue;
            string parentName = t.transform.parent != null ? t.transform.parent.name : "";
            if (parentName == "RefusalStamp" || parentName == "GlavlitStamp") continue;
            string nm = t.name;
            if (nm == "StressText") continue;

            if (nm == "Title" || nm == "Header" || nm == "BoardHudTitle" || nm == "DocTitle" ||
                nm == "CaseTitle" || nm == "Name" || nm == "PencilProgressNote")
                t.color = pal.TitleColor;
            else if (nm == "SuspectsLabel" || nm == "WhoLabel" || nm == "FactsLabel" || nm == "ProofsLabel" ||
                     nm == "Questions" || nm == "Karma" || nm == "ConfidenceLabel" || nm == "LinksCountLabel")
                t.color = pal.SectionColor;
            else if (nm == "Hint" && parentName == "ToolHintStrip")
                t.color = pal.AccentColor;
            else if (nm == "BoardHint" || nm == "Subtitle" || nm == "SkipHint" || nm == "Meta" || nm == "Continue")
                t.color = pal.MutedColor;
            else
                t.color = pal.TextColor;
        }
    }

    /// <summary>Кнопка с художественным спрайтом из архива (навигация, лупа, УФ-фонарь).</summary>
    public static UnityEngine.UI.Button MakeSpriteButton(string name, Transform parent, Sprite normalSprite, Sprite highlightedSprite, string fallbackLabel, float fontSize)
    {
        if (normalSprite == null) return MakeButton(name, parent, fallbackLabel, fontSize);

        var img = MakePanel(name, parent, Color.white);
        img.sprite = normalSprite;
        img.preserveAspect = true;
        img.maskable = true;

        var b = img.gameObject.AddComponent<UnityEngine.UI.Button>();
        b.targetGraphic = img;
        var nav = b.navigation;
        nav.mode = Navigation.Mode.None;
        b.navigation = nav;

        if (highlightedSprite != null)
        {
            b.transition = Selectable.Transition.SpriteSwap;
            var state = b.spriteState;
            state.highlightedSprite = highlightedSprite;
            state.pressedSprite = highlightedSprite;
            state.selectedSprite = normalSprite;
            b.spriteState = state;
        }
        else
        {
            b.transition = Selectable.Transition.None;
        }

        img.gameObject.AddComponent<LayoutElement>().minHeight = 56;
        img.gameObject.AddComponent<UIHoverCursor>();
        img.gameObject.AddComponent<UIButtonPolish>();

        var lbl = MakeText("Label", img.transform, fallbackLabel, fontSize, TextAlignmentOptions.Center, TextColor);
        lbl.gameObject.SetActive(false);
        return b;
    }

    /// <summary>Вертикальный прокручиваемый список. Возвращает Content, в который добавляются элементы.</summary>
    public static RectTransform MakeScrollList(string name, Transform parent, float x0, float y0, float x1, float y1)
    {
        var root = MakeStyledPanel(name, parent, true);
        Place(root.rectTransform, x0, y0, x1, y1);
        var scroll = root.gameObject.AddComponent<ScrollRect>();

        var viewport = MakeRect("Viewport", root.transform);
        viewport.gameObject.AddComponent<RectMask2D>();

        var content = MakeRect("Content", viewport);
        content.anchorMin = new Vector2(0, 1);
        content.anchorMax = new Vector2(1, 1);
        content.pivot = new Vector2(0.5f, 1);
        content.sizeDelta = Vector2.zero;
        var v = content.gameObject.AddComponent<VerticalLayoutGroup>();
        v.padding = new RectOffset(12, 12, 12, 12);
        v.spacing = 8;
        v.childControlWidth = true;
        v.childControlHeight = true;
        v.childForceExpandWidth = true;
        v.childForceExpandHeight = false;
        content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

        scroll.viewport = viewport;
        scroll.content = content;
        scroll.horizontal = false;
        scroll.vertical = true;
        scroll.movementType = ScrollRect.MovementType.Clamped;
        scroll.scrollSensitivity = 40;
        return content;
    }

    public static UnityEngine.UI.Button AddListButton(Transform list, string label, Action onClick)
    {
        var b = MakeButton("Item", list, label, 22, TextAlignmentOptions.Left);
        var lbl = b.GetComponentInChildren<TMP_Text>(true);
        if (lbl != null)
        {
            lbl.textWrappingMode = TextWrappingModes.Normal;
            lbl.enableAutoSizing = false;
            lbl.overflowMode = TextOverflowModes.Overflow;
        }
        b.onClick.AddListener(() => onClick());
        return b;
    }

    public static TextMeshProUGUI AddListText(Transform list, string text, Color color)
    {
        var t = MakeText("Line", list, text, 22, TextAlignmentOptions.TopLeft, color);
        t.textWrappingMode = TextWrappingModes.Normal;
        t.enableAutoSizing = false;
        t.overflowMode = TextOverflowModes.Overflow;
        return t;
    }

    /// <summary>Выверяет CanvasScaler, перенос строк, AutoSize и переполнение на всех TextMeshProUGUI и ScrollRect в сцене.</summary>
    public static void FixAllTextLayoutsInScene()
    {
        foreach (var scaler in UnityEngine.Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (scaler == null) continue;
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(1920f, 1080f);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;
        }

        foreach (var sr in UnityEngine.Object.FindObjectsByType<ScrollRect>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (sr == null || sr.content == null) continue;
            var vlg = sr.content.GetComponent<VerticalLayoutGroup>();
            if (vlg != null)
            {
                vlg.childControlWidth = true;
                vlg.childControlHeight = true;
                vlg.childForceExpandWidth = true;
                vlg.childForceExpandHeight = false;
            }
            var csf = sr.content.GetComponent<ContentSizeFitter>();
            if (csf != null) csf.verticalFit = ContentSizeFitter.FitMode.PreferredSize;
        }

        foreach (var t in UnityEngine.Object.FindObjectsByType<TextMeshProUGUI>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (t == null) continue;
            if (t.GetComponentInParent<Canvas>() == null) continue;

            string nm = t.name;
            string parentName = t.transform.parent != null ? t.transform.parent.name : "";
            bool inScroll = t.GetComponentInParent<ScrollRect>() != null;
            var parentBtn = t.GetComponentInParent<Button>();
            bool isMainMenuSubtitle = parentName == "MainMenu" && nm == "Subtitle";
            bool isSticky = parentBtn != null && parentBtn.transform.parent != null && parentBtn.transform.parent.name == "MainMenu" &&
                            (parentBtn.name == "NewGame" || parentBtn.name == "Continue" || parentBtn.name == "Quit");
            bool isVolSticky = parentName == "VolumeRow" && nm == "Label";

            if (isMainMenuSubtitle)
                Place(t.rectTransform, 0.24f, 0.76f, 0.76f, 0.805f);

            if (t.overflowMode == TextOverflowModes.Linked)
            {
                t.textWrappingMode = TextWrappingModes.Normal;
                continue;
            }

            if (inScroll && (nm == "Line" || parentBtn != null))
            {
                t.textWrappingMode = TextWrappingModes.Normal;
                t.enableAutoSizing = false;
                t.overflowMode = TextOverflowModes.Overflow;
                continue;
            }

            if (isSticky || isVolSticky)
            {
                t.textWrappingMode = TextWrappingModes.Normal;
                t.enableAutoSizing = true;
                t.fontSizeMin = 12f;
                t.fontSizeMax = 20f;
                t.overflowMode = TextOverflowModes.Truncate;
                if (isSticky) Pad(t.rectTransform, 12, 14, 12, 18);
                continue;
            }

            if (parentBtn != null && parentBtn.name != "DirectiveBanner")
            {
                bool isInspectToolBtn = parentBtn.name == "Tool0" || parentBtn.name == "Tool1" || parentBtn.name == "Tool2";
                if (isInspectToolBtn)
                {
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.overflowMode = TextOverflowModes.Overflow;
                    t.enableAutoSizing = true;
                    t.fontSizeMin = 15f;
                    t.fontSizeMax = 21f;
                    t.alignment = TextAlignmentOptions.Center;
                }
                else
                {
                    float maxSz = Mathf.Clamp(t.fontSize > 1f ? t.fontSize : 20f, 14f, 24f);
                    t.textWrappingMode = TextWrappingModes.NoWrap;
                    t.enableAutoSizing = true;
                    t.fontSizeMax = maxSz;
                    t.fontSizeMin = Mathf.Min(12f, maxSz - 2f);
                    t.overflowMode = TextOverflowModes.Ellipsis;
                }
                continue;
            }

            bool isMultiBox = (nm == "Text" && (parentName == "Description" || parentName == "Findings" || parentName == "Body" ||
                               parentName == "Summary" || parentName == "ResultText" || parentName == "Box" ||
                               parentName == "Toast" || parentName == "TutorialHint" || parentName == "DirectiveBanner")) ||
                              (nm == "Body" && parentName == "Inner") ||
                              nm == "BoardHint" || nm == "Status" ||
                              nm == "Article1" || nm == "Article2" || nm == "Brief" || nm == "Headline";
            if (isMultiBox)
            {
                t.textWrappingMode = TextWrappingModes.Normal;
                t.enableAutoSizing = true;
                t.overflowMode = TextOverflowModes.Truncate;
                if (nm == "Headline")
                {
                    t.fontSizeMin = 22f;
                    t.fontSizeMax = 38f;
                }
                else if (nm == "Article1" || nm == "Article2" || nm == "Brief")
                {
                    t.fontSizeMin = 11f;
                    t.fontSizeMax = 17f;
                }
                else if (parentName == "DirectiveBanner")
                {
                    t.fontSizeMin = 13f;
                    t.fontSizeMax = 20f;
                }
                else
                {
                    float maxSz = Mathf.Clamp(t.fontSize > 1f ? t.fontSize : 20f, 16f, 23f);
                    t.fontSizeMin = 12f;
                    t.fontSizeMax = maxSz;
                }
                continue;
            }

            bool isSingleLine = nm == "Title" || nm == "Subtitle" || nm == "Footer" || nm == "Header" ||
                                nm == "DocTitle" || nm == "CaseTitle" || nm == "Meta" || nm == "SkipHint" ||
                                nm == "BoardHudTitle" || nm == "LinksCountLabel" || nm == "ConfidenceLabel" ||
                                nm == "SuspectsLabel" || nm == "WhoLabel" || nm == "Karma" || nm == "FactsLabel" ||
                                nm == "ProofsLabel" || nm == "Questions" || nm == "Name" || nm == "StressText" ||
                                nm == "Continue" || nm == "Hint" || nm == "Value" || nm == "ResValue" ||
                                nm == "Masthead" || nm == "BriefTitle" || nm == "Caption" || nm == "Date" ||
                                nm == "Organ" || nm == "Slogan" || nm == "HoverLabel" || nm == "Sub" ||
                                nm == "Guilty" || nm == "Org" ||
                                (nm == "Text" && parentName == "PauseBadge") ||
                                (nm == "Label" && (parentName == "GlavlitStamp" || parentName == "RefusalStamp"));
            if (isSingleLine)
            {
                if (t.characterSpacing > 1.5f) t.characterSpacing = 1.2f;
                t.textWrappingMode = TextWrappingModes.NoWrap;
                t.enableAutoSizing = true;
                t.overflowMode = TextOverflowModes.Ellipsis;
                if (nm == "Title" && parentName == "Window")
                {
                    t.fontSizeMin = 16f;
                    t.fontSizeMax = 30f;
                }
                else if (nm == "DocTitle" || nm == "CaseTitle")
                {
                    t.fontSizeMin = 16f;
                    t.fontSizeMax = 28f;
                }
                else if (isMainMenuSubtitle)
                {
                    t.fontSizeMin = 12f;
                    t.fontSizeMax = 19f;
                }
                else if (nm == "Footer")
                {
                    t.fontSizeMin = 12f;
                    t.fontSizeMax = 17f;
                }
                else if (nm == "Masthead")
                {
                    t.fontSizeMin = 24f;
                    t.fontSizeMax = 58f;
                }
                else if (nm == "Guilty")
                {
                    t.fontSizeMin = 42f;
                    t.fontSizeMax = 104f;
                }
                else
                {
                    float maxSz = t.fontSize > 1f ? t.fontSize : 20f;
                    t.fontSizeMin = Mathf.Min(12f, maxSz - 2f);
                    t.fontSizeMax = maxSz;
                }
            }
        }
    }

    public static void Clear(Transform list)
    {
        for (int i = list.childCount - 1; i >= 0; i--)
        {
            var child = list.GetChild(i).gameObject;
            child.SetActive(false);
            UnityEngine.Object.Destroy(child);
        }
    }
}
