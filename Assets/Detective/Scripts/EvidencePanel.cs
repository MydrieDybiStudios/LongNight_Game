using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Осмотр улики: 3D-модель рендерится отдельной камерой в RawImage, плавно поднимается при открытии,
/// вращается и имеет хотспоты под два инструмента: Лупу и УФ-фонарь (плюс свободный осмотр).
/// </summary>
public class EvidencePanel : PanelBase
{
    public RawImage view;
    public TMP_Text descriptionText;
    public TMP_Text hotspotText;
    public Button transcriptButton;
    public Button putBackButton;

    [Header("Инструменты (Без прибора, Лупа, УФ-фонарь)")]
    [Tooltip("Порядок: без инструмента [0], лупа [1], УФ-фонарь [2]")]
    public Button[] toolButtons;
    [Tooltip("Спрайты выключенного состояния (по индексу InspectTool)")]
    public Sprite[] toolOffSprites;
    [Tooltip("Спрайты включённого состояния (по индексу InspectTool)")]
    public Sprite[] toolOnSprites;
    [Tooltip("3D-лупа в сцене осмотра; линза смотрит вдоль локальной оси Z")]
    public Transform magnifierTool;
    [Tooltip("3D-УФ-фонарь в сцене осмотра; светит вдоль локальной оси Z")]
    public Transform uvTool;
    public Light uvLight;
    [Tooltip("Обычный свет сцены осмотра; пока горит УФ-фонарь, он приглушается")]
    public Light stageLight;
    [Range(0, 1)] public float uvDimFactor = 0.15f;
    [Tooltip("Радиус линзы лупы в мировых единицах")]
    public float lensWorldRadius = 0.19f;
    [Tooltip("На сколько линза висит перед поверхностью улики, в сторону камеры")]
    public float lensHover = 0.45f;
    [Tooltip("Увеличение лупы")]
    public float zoom = 2f;

    [Header("Сцена осмотра")]
    public Camera inspectCamera;
    public Transform pivot;
    public Material hotspotMaterial;
    public Material hotspotFoundMaterial;
    public float rotateSpeed = 0.4f;

    EvidenceData data;
    GameObject modelInstance;
    readonly List<Hotspot> hotspots = new List<Hotspot>();
    Hotspot hovered;
    Hotspot scanningHotspot;
    float scanProgress;

    RenderTexture texture;
    InspectTool tool;

    RectTransform lens;
    RawImage lensZoom;
    Image lensRing;
    float magnifierScreenRadius;
    float stageLightIntensity = -1f;

    Image uvViewportGlow;
    GameObject scanBadgeRoot;
    TMP_Text scanBadgeText;
    RectTransform scanBadgeFill;
    TMP_Text toolHintText;

    Vector3 pivotBasePos;
    bool pivotBaseCached;
    float modelEnterTime;
    Coroutine modelAnim;

    const float ScanDuration = 0.42f;

    public InspectTool CurrentTool { get { return tool; } }
    public EvidenceData CurrentEvidence { get { return data; } }

    int InspectMask
    {
        get { return pivot != null ? (1 << pivot.gameObject.layer) : ~0; }
    }

    public void SetEvidence(string evidenceId)
    {
        data = GameManager.Instance.Case.GetEvidence(evidenceId);
    }

    public void SyncEditorSetup()
    {
        EnsureMagnifierAndMaterialsReady();
        EnsureInspectionHud();
        lensWorldRadius = 0.19f;
    }

    protected override void OnInit()
    {
        for (int i = 0; i < toolButtons.Length && i < 3; i++)
        {
            if (toolButtons[i] == null) continue;
            var t = (InspectTool)i;
            toolButtons[i].onClick.RemoveAllListeners();
            toolButtons[i].onClick.AddListener(() => SetTool(t));
        }
        if (transcriptButton != null)
        {
            transcriptButton.onClick.RemoveAllListeners();
            transcriptButton.onClick.AddListener(() => UIManager.Instance.ToggleTranscript());
        }
        EnsureMagnifierAndMaterialsReady();
        BuildLens();
        BuildUvGlow();
        BuildScanBadge();
        EnsureInspectionHud();
    }

    protected override void OnOpen()
    {
        if (data == null) return;
        EnsureMagnifierAndMaterialsReady();
        EnsureInspectionHud();

        titleText.text = "Улика: " + data.displayName;
        descriptionText.text = data.description;

        EnsureTexture();
        if (!pivotBaseCached && pivot != null)
        {
            pivotBaseCached = true;
            pivotBasePos = pivot.localPosition;
        }
        if (pivot != null)
        {
            pivot.localPosition = pivotBasePos;
            pivot.localRotation = Quaternion.identity;
            pivot.localScale = Vector3.one;
        }

        ClearHotspots();
        ResetScanProgress();
        Transform model = SpawnModel();

        if (model != null)
        {
            foreach (var h in data.hotspots)
            {
                var go = GameObject.CreatePrimitive(PrimitiveType.Sphere);
                go.name = "Hotspot";
                go.layer = model.gameObject.layer;
                go.transform.SetParent(model, false);
                go.transform.localPosition = h.localPosition;
                go.transform.localScale = Vector3.one * Hotspot.BaseSize;

                var spot = go.AddComponent<Hotspot>();
                spot.data = h;
                spot.found = GameManager.Instance.HasFact(h.factId);
                var rend = go.GetComponent<Renderer>();
                if (rend != null)
                {
                    rend.sharedMaterial = spot.found ? hotspotFoundMaterial : hotspotMaterial;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }
                spot.SetRevealed(spot.found || h.tool == InspectTool.None);
                hotspots.Add(spot);
            }
            if (modelAnim != null) StopCoroutine(modelAnim);
            modelAnim = StartCoroutine(AnimateModelEntrance());
        }

        inspectCamera.enabled = true;
        SetTool(InspectTool.None, true);
        RefreshHotspotText();
        SoundManager.Play(Sfx.EvidenceDrop, 0.72f);
        UIFactory.ApplyUnifiedFontToAll();
        UIFactory.PolishAllButtonsInScene();
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.Evidence);
    }

    void EnsureMagnifierAndMaterialsReady()
    {
        int layer = pivot != null ? pivot.gameObject.layer : (magnifierTool != null ? magnifierTool.gameObject.layer : 0);

        if (magnifierTool != null)
        {
            var loopModel = magnifierTool.Find("LoopModel");
            if (loopModel == null)
            {
                var rim = magnifierTool.Find("Rim");
                if (rim == null || rim.GetComponent<Renderer>() != null)
                    StylizedPropsBuilder.BuildMagnifierTool(magnifierTool);
            }

            foreach (var tr in magnifierTool.GetComponentsInChildren<Transform>(true))
                tr.gameObject.layer = layer;
            foreach (var col in magnifierTool.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            foreach (var rend in magnifierTool.GetComponentsInChildren<Renderer>(true))
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
                var mats = rend.sharedMaterials;
                if (mats == null) continue;
                for (int i = 0; i < mats.Length; i++)
                {
                    var m = mats[i];
                    if (m != null && (m.name.Contains("Transparent") || m.name.Contains("LensGlass") || rend.name.Contains("009")))
                        ConfigureTransparentLensMaterial(m);
                }
            }

            var lensTr = magnifierTool.Find("Lens");
            if (lensTr != null)
            {
                var lensRend = lensTr.GetComponent<Renderer>();
                if (lensRend != null && lensRend.sharedMaterial != null)
                    ConfigureTransparentLensMaterial(lensRend.sharedMaterial);
            }
        }

        if (uvTool != null)
        {
            foreach (var tr in uvTool.GetComponentsInChildren<Transform>(true))
                tr.gameObject.layer = layer;
            foreach (var col in uvTool.GetComponentsInChildren<Collider>(true))
            {
                if (Application.isPlaying) Destroy(col);
                else DestroyImmediate(col);
            }
            foreach (var rend in uvTool.GetComponentsInChildren<Renderer>(true))
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }

        if (uvLight != null)
        {
            uvLight.spotAngle = Mathf.Max(uvLight.spotAngle, 42f);
            uvLight.innerSpotAngle = Mathf.Max(uvLight.innerSpotAngle, 26f);
            uvLight.range = Mathf.Max(uvLight.range, 4.0f);
            uvLight.cullingMask = 1 << layer;
        }

        if (inspectCamera != null)
            inspectCamera.cullingMask = 1 << layer;

        if (hotspotMaterial != null) hotspotMaterial.renderQueue = 3010;
        if (hotspotFoundMaterial != null) hotspotFoundMaterial.renderQueue = 3010;
    }

    static void ConfigureTransparentLensMaterial(Material mat)
    {
        if (mat == null) return;
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", 0.85f);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", 0.85f);
        if (mat.HasProperty("_ReceiveShadows")) mat.SetFloat("_ReceiveShadows", 0f);

        var col = new Color(0.90f, 0.95f, 1.0f, 0.12f);
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        mat.renderQueue = (int)RenderQueue.Transparent;
    }

    void EnsureInspectionHud()
    {
        if (view == null) return;
        var body = view.transform.parent;
        if (body == null) return;

        if (closeButton != null)
        {
            var clbl = closeButton.GetComponentInChildren<TMP_Text>(true);
            if (clbl != null) clbl.text = "Назад";
        }

        UIFactory.Place(view.rectTransform, 0f, 0.185f, 0.62f, 1f);

        var toolsTr = body.Find("Tools") as RectTransform;
        if (toolsTr != null)
        {
            UIFactory.Place(toolsTr, 0f, 0.012f, 0.62f, 0.112f);
            var hlg = toolsTr.GetComponent<HorizontalLayoutGroup>();
            if (hlg == null) hlg = toolsTr.gameObject.AddComponent<HorizontalLayoutGroup>();
            hlg.padding = new RectOffset(12, 12, 4, 4);
            hlg.spacing = 20f;
            hlg.childAlignment = TextAnchor.MiddleCenter;
            hlg.childControlWidth = true;
            hlg.childControlHeight = true;
            hlg.childForceExpandWidth = false;
            hlg.childForceExpandHeight = false;
            hlg.childScaleWidth = false;
            hlg.childScaleHeight = false;
        }

        var legacyHint = body.Find("ViewHint");
        if (legacyHint != null) legacyHint.gameObject.SetActive(false);

        var existingStrip = body.Find("ToolHintStrip") as RectTransform;
        if (existingStrip != null)
        {
            UIFactory.Place(existingStrip, 0f, 0.125f, 0.62f, 0.172f);
            if (toolHintText == null)
                toolHintText = existingStrip.GetComponentInChildren<TMP_Text>(true);
        }
        else if (toolHintText == null)
        {
            var strip = UIFactory.MakeStyledPanel("ToolHintStrip", body, true);
            strip.raycastTarget = false;
            UIFactory.Place(strip.rectTransform, 0f, 0.125f, 0.62f, 0.172f);
            toolHintText = UIFactory.MakeText("Hint", strip.transform, "", 17, TextAlignmentOptions.Center, UIFactory.Accent);
            toolHintText.raycastTarget = false;
            toolHintText.textWrappingMode = TextWrappingModes.NoWrap;
            toolHintText.enableAutoSizing = true;
            toolHintText.fontSizeMin = 13;
            toolHintText.fontSizeMax = 18;
            UIFactory.Pad(toolHintText.rectTransform, 12, 2, 12, 2);
        }

        if (descriptionText != null && descriptionText.transform.parent != null && descriptionText.transform.parent.parent == body)
            UIFactory.Place((RectTransform)descriptionText.transform.parent, 0.65f, 0.54f, 1f, 1f);
        if (hotspotText != null && hotspotText.transform.parent != null && hotspotText.transform.parent.parent == body)
            UIFactory.Place((RectTransform)hotspotText.transform.parent, 0.65f, 0.155f, 1f, 0.515f);

        if (transcriptButton != null)
        {
            UIFactory.Place((RectTransform)transcriptButton.transform, 0.65f, 0.015f, 1f, 0.125f);
            var tlbl = transcriptButton.GetComponentInChildren<TMP_Text>(true);
            if (tlbl != null)
            {
                tlbl.text = "РАСШИФРОВКА ТЕКСТА";
                tlbl.color = UIFactory.Accent;
                tlbl.fontStyle = FontStyles.Bold;
                tlbl.textWrappingMode = TextWrappingModes.NoWrap;
                tlbl.enableAutoSizing = true;
                tlbl.fontSizeMin = 15;
                tlbl.fontSizeMax = 21;
            }
            AttachHint(transcriptButton, "Расшифровка текста", "Открыть крупный машинописный текст документа и найденные детали");
        }

        if (putBackButton == null)
        {
            var existingBack = body.Find("PutBackButton");
            if (existingBack != null) putBackButton = existingBack.GetComponent<Button>();
        }
        if (putBackButton != null)
        {
            putBackButton.onClick.RemoveAllListeners();
            putBackButton.gameObject.SetActive(false);
        }

        string[] cleanToolNames = { "Осмотр", "Лупа", "УФ-фонарь" };
        string[] toolDescs =
        {
            "Свободное вращение зажатой ЛКМ и фиксация видимых деталей кликом",
            "Наведите линзу на мелкую деталь и задержите для проявки и записи в дело",
            "Осветите бумагу ультрафиолетом для выявления скрытых штампов и подчисток"
        };
        for (int i = 0; i < toolButtons.Length && i < cleanToolNames.Length; i++)
        {
            var btn = toolButtons[i];
            if (btn == null) continue;
            bool hasSprite = GetToolSprite(i, false) != null || GetToolSprite(i, true) != null;

            var le = btn.GetComponent<LayoutElement>();
            if (le == null) le = btn.gameObject.AddComponent<LayoutElement>();
            if (hasSprite)
            {
                le.minWidth = 68f;
                le.preferredWidth = 68f;
                le.flexibleWidth = 0f;
            }
            else
            {
                le.minWidth = 180f;
                le.preferredWidth = 186f;
                le.flexibleWidth = 0f;

                var btnHlg = btn.GetComponent<HorizontalLayoutGroup>();
                if (btnHlg != null)
                {
                    btnHlg.padding = new RectOffset(14, 14, 6, 6);
                    btnHlg.childAlignment = TextAnchor.MiddleCenter;
                    btnHlg.childControlWidth = true;
                    btnHlg.childControlHeight = true;
                    btnHlg.childForceExpandWidth = true;
                    btnHlg.childForceExpandHeight = true;
                }
            }
            le.minHeight = 68f;
            le.preferredHeight = 68f;
            le.flexibleHeight = 0f;

            var lbl = btn.GetComponentInChildren<TMP_Text>(true);
            if (lbl != null)
            {
                lbl.text = cleanToolNames[i];
                lbl.textWrappingMode = TextWrappingModes.NoWrap;
                lbl.overflowMode = TextOverflowModes.Overflow;
                lbl.enableAutoSizing = true;
                lbl.fontSizeMin = 15f;
                lbl.fontSizeMax = 21f;
                lbl.alignment = TextAlignmentOptions.Center;
                lbl.margin = Vector4.zero;
                UIFactory.Place(lbl.rectTransform, 0f, 0f, 1f, 1f);
            }
            AttachHint(btn, cleanToolNames[i], toolDescs[i]);
        }

        if (toolsTr != null)
            LayoutRebuilder.ForceRebuildLayoutImmediate(toolsTr);

        UpdateToolHintBanner();
    }

    static void AttachHint(Button b, string title, string desc)
    {
        if (b == null) return;
        var p = b.GetComponent<UIButtonPolish>();
        if (p == null) p = b.gameObject.AddComponent<UIButtonPolish>();
        p.hoverTooltipTitle = title;
        p.hoverTooltipDesc = desc;
    }

    void UpdateToolHintBanner()
    {
        if (toolHintText == null) return;
        switch (tool)
        {
            case InspectTool.Magnifier:
                toolHintText.text = "Лупа: вращайте объект ЛКМ, наведите линзу на клеймо или печать и задержите курсор";
                break;
            case InspectTool.UV:
                toolHintText.text = "УФ-фонарь: осветите поверхность и оборот (зажатой ЛКМ), задержите луч на скрытом штампе";
                break;
            default:
                toolHintText.text = "Осмотр: вращайте объект зажатой ЛКМ · выберите Лупу или УФ-фонарь внизу";
                break;
        }
    }

    IEnumerator AnimateModelEntrance()
    {
        if (pivot == null) yield break;
        modelEnterTime = Time.unscaledTime;
        pivot.localScale = Vector3.one * 0.55f;
        float t = 0f;
        while (t < 1f)
        {
            t += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.28f;
            float k = Ease.OutBack(t);
            pivot.localScale = Vector3.one * Mathf.Lerp(0.55f, 1f, k);
            yield return null;
        }
        pivot.localScale = Vector3.one;
        modelAnim = null;
    }

    void Update()
    {
        if (pivot != null && modelInstance != null && modelAnim == null)
        {
            float dt = Time.unscaledTime - modelEnterTime;
            pivot.localPosition = pivotBasePos + new Vector3(0f, Mathf.Sin(dt * 1.9f) * 0.015f, 0f);
        }
    }

    Transform SpawnModel()
    {
        DestroyModel();
        if (data.modelPrefab == null) return null;
        modelInstance = Instantiate(data.modelPrefab, pivot, false);
        modelInstance.name = data.modelId;
        int layer = pivot.gameObject.layer;
        foreach (var tr in modelInstance.GetComponentsInChildren<Transform>(true))
            tr.gameObject.layer = layer;
        return modelInstance.transform;
    }

    void DestroyModel()
    {
        if (modelInstance == null) return;
        modelInstance.SetActive(false);
        Destroy(modelInstance);
        modelInstance = null;
    }

    protected override void OnClose()
    {
        SoundManager.SetUvLoopActive(false);
        ResetScanProgress();
        if (modelAnim != null) { StopCoroutine(modelAnim); modelAnim = null; }
        if (pivot != null && pivotBaseCached) pivot.localPosition = pivotBasePos;
        if (inspectCamera != null) inspectCamera.enabled = false;
        ClearHotspots();
        DestroyModel();
        ShowTools(false);
        CursorManager.SetHover(false);
    }

    void OnDestroy()
    {
        if (texture != null)
        {
            if (inspectCamera != null) inspectCamera.targetTexture = null;
            texture.Release();
        }
    }

    void EnsureTexture()
    {
        Canvas.ForceUpdateCanvases();
        var r = view.rectTransform.rect;
        int targetW = Mathf.Max(960, Mathf.RoundToInt(Mathf.Abs(r.width)));
        int targetH = Mathf.Max(640, Mathf.RoundToInt(Mathf.Abs(r.height)));

        if (texture != null)
        {
            if (texture.width >= 512 && texture.height >= 512) return;
            if (inspectCamera != null) inspectCamera.targetTexture = null;
            texture.Release();
            Destroy(texture);
            texture = null;
        }

        texture = new RenderTexture(targetW, targetH, 24);
        texture.antiAliasing = 4;
        inspectCamera.targetTexture = texture;
        view.texture = texture;
        view.color = Color.white;
        if (lensZoom != null) lensZoom.texture = texture;
    }

    void ClearHotspots()
    {
        foreach (var h in hotspots)
            if (h != null) Destroy(h.gameObject);
        hotspots.Clear();
        hovered = null;
    }

    void RefreshHotspotText()
    {
        int found = 0;
        string lines = "";
        foreach (var h in hotspots)
        {
            if (!h.found) continue;
            found++;
            lines += "\n• " + h.data.label;
        }
        hotspotText.text = "<color=#F0D8A6>Найдено деталей: " + found + " из " + hotspots.Count + "</color>" + lines;
    }

    public void SetTool(InspectTool next)
    {
        SetTool(next, false);
    }

    void SetTool(InspectTool next, bool silent)
    {
        if (!silent && next != tool)
            SoundManager.Play(next == InspectTool.UV ? Sfx.UvHum : Sfx.ToolSwitch, 0.85f);
        tool = next;
        ResetScanProgress();

        for (int i = 0; i < toolButtons.Length && i < 3; i++)
        {
            if (toolButtons[i] == null) continue;
            bool selected = i == (int)tool;
            Sprite custom = GetToolSprite(i, selected);
            var img = toolButtons[i].image;
            if (custom != null)
            {
                img.sprite = custom;
                img.type = Image.Type.Simple;
                img.preserveAspect = true;
                img.color = Color.white;
                var lbl = toolButtons[i].GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) lbl.gameObject.SetActive(false);
            }
            else
            {
                UIFactory.SetButtonSelected(toolButtons[i], selected);
            }
        }
        UpdateToolHintBanner();
        ShowTools(false);
        UpdateReveal(Vector2.zero, false);
    }

    Sprite GetToolSprite(int index, bool selected)
    {
        if (selected && toolOnSprites != null && index < toolOnSprites.Length && toolOnSprites[index] != null)
            return toolOnSprites[index];
        if (!selected && toolOffSprites != null && index < toolOffSprites.Length && toolOffSprites[index] != null)
            return toolOffSprites[index];
        return null;
    }

    void ShowTools(bool over)
    {
        bool uvOn = over && tool == InspectTool.UV;
        SoundManager.SetUvLoopActive(uvOn);
        if (magnifierTool != null) magnifierTool.gameObject.SetActive(over && tool == InspectTool.Magnifier);
        if (uvTool != null) uvTool.gameObject.SetActive(uvOn);
        if (lens != null) lens.gameObject.SetActive(over && tool == InspectTool.Magnifier);
        if (uvViewportGlow != null) uvViewportGlow.gameObject.SetActive(uvOn);
        if (stageLight != null)
        {
            if (stageLightIntensity < 0f) stageLightIntensity = stageLight.intensity;
            stageLight.intensity = uvOn ? stageLightIntensity * uvDimFactor : stageLightIntensity;
        }
    }

    public void UpdateTool(Vector2 screenPosition, bool inside)
    {
        Vector2 local = Vector2.zero;
        bool over = inside && tool != InspectTool.None &&
                    RectTransformUtility.ScreenPointToLocalPointInRectangle(view.rectTransform, screenPosition, null, out local);
        ShowTools(over);
        if (over)
        {
            Rect r = view.rectTransform.rect;
            Vector2 uv = Rect.PointToNormalized(r, local);
            Ray ray = inspectCamera.ViewportPointToRay(new Vector3(uv.x, uv.y, 0));
            Vector3 target = SurfacePoint(ray);
            Transform camT = inspectCamera.transform;

            if (tool == InspectTool.Magnifier)
            {
                Vector3 lensPos = target - ray.direction * lensHover;
                magnifierTool.SetPositionAndRotation(lensPos, Quaternion.LookRotation(ray.direction, camT.up));

                Vector3 c0 = inspectCamera.WorldToViewportPoint(lensPos);
                Vector3 c1 = inspectCamera.WorldToViewportPoint(lensPos + camT.right * lensWorldRadius);
                float radiusLocal = Mathf.Abs(c1.x - c0.x) * r.width;
                float scale = view.canvas != null ? view.canvas.scaleFactor : 1f;
                magnifierScreenRadius = radiusLocal * scale;
                lens.localPosition = local;
                lens.sizeDelta = Vector2.one * radiusLocal * 2f;
                float w = 2f * radiusLocal / zoom / Mathf.Max(1f, r.width);
                float h = 2f * radiusLocal / zoom / Mathf.Max(1f, r.height);
                lensZoom.uvRect = new Rect(uv.x - w / 2f, uv.y - h / 2f, w, h);
            }
            else if (tool == InspectTool.UV)
            {
                Vector3 lampPos = target - ray.direction * 1.0f + camT.up * 0.35f + camT.right * 0.3f;
                uvTool.SetPositionAndRotation(lampPos, Quaternion.LookRotation(target - lampPos, camT.up));
            }
        }
        UpdateReveal(screenPosition, over);
        UpdateHoverScan(screenPosition, over);
    }

    Vector3 SurfacePoint(Ray ray)
    {
        RaycastHit[] hits = Physics.RaycastAll(ray, 20f, InspectMask, QueryTriggerInteraction.Ignore);
        float bestDist = float.MaxValue;
        Vector3 bestPoint = Vector3.zero;
        bool foundSurface = false;

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            if (hit.collider.GetComponent<Hotspot>() != null) continue;
            if (magnifierTool != null && hit.transform.IsChildOf(magnifierTool)) continue;
            if (uvTool != null && hit.transform.IsChildOf(uvTool)) continue;
            if (hit.distance < bestDist)
            {
                bestDist = hit.distance;
                bestPoint = hit.point;
                foundSurface = true;
            }
        }
        if (foundSurface) return bestPoint;

        var plane = new Plane(-inspectCamera.transform.forward, pivot.position);
        float d;
        return plane.Raycast(ray, out d) ? ray.GetPoint(d) : ray.GetPoint(2.5f);
    }

    void UpdateReveal(Vector2 screenPosition, bool over)
    {
        float scale = view.canvas != null ? view.canvas.scaleFactor : 1f;
        float magRadius = Mathf.Max(magnifierScreenRadius / zoom, 34f * scale);
        foreach (var h in hotspots)
        {
            bool visible = h.found || h.data.tool == InspectTool.None;
            if (!visible && over && h.data.tool == tool)
            {
                if (tool == InspectTool.Magnifier)
                    visible = Vector2.Distance(ScreenOf(h), screenPosition) <= magRadius && !IsOccludedByModel(h);
                else if (tool == InspectTool.UV)
                    visible = LitByLamp(h);
            }
            if (visible == h.revealed) continue;
            h.SetRevealed(visible);
            if (!visible && hovered == h) ClearHover();
        }
    }

    bool IsOccludedByModel(Hotspot h)
    {
        if (h == null || inspectCamera == null) return false;
        Vector3 from = inspectCamera.transform.position;
        Vector3 to = h.transform.position - from;
        float dist = to.magnitude;
        if (dist <= 0.05f) return false;

        RaycastHit[] hits = Physics.RaycastAll(from, to / dist, dist - 0.12f, InspectMask, QueryTriggerInteraction.Ignore);
        foreach (var hit in hits)
        {
            if (hit.collider == null || hit.collider.GetComponent<Hotspot>() != null) continue;
            if (magnifierTool != null && hit.transform.IsChildOf(magnifierTool)) continue;
            if (uvTool != null && hit.transform.IsChildOf(uvTool)) continue;
            return true;
        }
        return false;
    }

    void UpdateHoverScan(Vector2 screenPosition, bool over)
    {
        if (!over || tool == InspectTool.None || Input.GetMouseButton(0))
        {
            ResetScanProgress();
            return;
        }

        float scale = view.canvas != null ? view.canvas.scaleFactor : 1f;
        float rangePx = tool == InspectTool.Magnifier
            ? Mathf.Max(magnifierScreenRadius / zoom, 36f * scale)
            : 58f * scale;

        Hotspot target = null;
        float bestDist = float.MaxValue;
        foreach (var h in hotspots)
        {
            if (h == null || h.found || !h.revealed || h.data.tool != tool) continue;
            float d = Vector2.Distance(ScreenOf(h), screenPosition);
            if (d <= rangePx && d < bestDist)
            {
                bestDist = d;
                target = h;
            }
        }

        if (target == null)
        {
            ResetScanProgress();
            return;
        }

        if (scanningHotspot != target)
        {
            scanningHotspot = target;
            scanProgress = 0f;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        scanProgress = Mathf.Clamp01(scanProgress + dt / ScanDuration);
        ShowScanBadge(scanProgress);

        if (scanProgress >= 1f)
        {
            DiscoverHotspot(scanningHotspot);
            ResetScanProgress();
        }
    }

    void ResetScanProgress()
    {
        scanningHotspot = null;
        scanProgress = 0f;
        if (scanBadgeRoot != null && scanBadgeRoot.activeSelf)
            scanBadgeRoot.SetActive(false);
    }

    void ShowScanBadge(float progress)
    {
        if (scanBadgeRoot == null) return;
        if (!scanBadgeRoot.activeSelf) scanBadgeRoot.SetActive(true);
        if (scanBadgeText != null)
            scanBadgeText.text = "Фиксация детали: " + Mathf.RoundToInt(progress * 100f) + "%";
        if (scanBadgeFill != null)
            scanBadgeFill.anchorMax = new Vector2(Mathf.Clamp01(progress), 1f);
    }

    bool LitByLamp(Hotspot h)
    {
        Vector3 from = uvLight.transform.position;
        Vector3 to = h.transform.position - from;
        float dist = to.magnitude;
        if (dist > uvLight.range) return false;
        if (Vector3.Angle(uvLight.transform.forward, to) > uvLight.spotAngle * 0.5f) return false;
        return !IsOccludedByModel(h);
    }

    Vector2 ScreenOf(Hotspot h)
    {
        Vector3 vp = inspectCamera.WorldToViewportPoint(h.transform.position);
        if (vp.z <= 0) return new Vector2(-99999, -99999);
        var c = new Vector3[4];
        view.rectTransform.GetWorldCorners(c);
        return new Vector2(Mathf.Lerp(c[0].x, c[2].x, vp.x), Mathf.Lerp(c[0].y, c[2].y, vp.y));
    }

    void BuildLens()
    {
        if (view.GetComponent<RectMask2D>() == null) view.gameObject.AddComponent<RectMask2D>();
        var circle = MakeCircleTexture(256, 0f, 1f, Color.white);
        var circleSprite = Sprite.Create(circle, new Rect(0, 0, circle.width, circle.height), new Vector2(0.5f, 0.5f));

        lens = UIFactory.MakeRect("Lens", view.transform);
        lens.anchorMin = lens.anchorMax = new Vector2(0.5f, 0.5f);
        lens.sizeDelta = Vector2.one * 200f;
        var maskImage = lens.gameObject.AddComponent<Image>();
        maskImage.sprite = circleSprite;
        maskImage.raycastTarget = false;
        lens.gameObject.AddComponent<Mask>().showMaskGraphic = false;

        lensZoom = MakeLensLayer("Zoom", null, Color.white);

        var ringTex = MakeCircleTexture(256, 0.92f, 1f, new Color(0.84f, 0.68f, 0.36f, 0.92f));
        var ringRt = UIFactory.MakeRect("LensRing", lens);
        lensRing = ringRt.gameObject.AddComponent<Image>();
        lensRing.sprite = Sprite.Create(ringTex, new Rect(0, 0, ringTex.width, ringTex.height), new Vector2(0.5f, 0.5f));
        lensRing.raycastTarget = false;

        lens.gameObject.SetActive(false);
    }

    void BuildUvGlow()
    {
        const int sz = 64;
        var tex = new Texture2D(sz, sz, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[sz * sz];
        float half = sz * 0.5f;
        for (int y = 0; y < sz; y++)
        {
            for (int x = 0; x < sz; x++)
            {
                float dx = (x + 0.5f - half) / half;
                float dy = (y + 0.5f - half) / half;
                float r = Mathf.Sqrt(dx * dx + dy * dy);
                float a = Mathf.Clamp01((r - 0.55f) / 0.7f) * 0.34f;
                px[y * sz + x] = new Color32(108, 45, 220, (byte)Mathf.RoundToInt(a * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();

        uvViewportGlow = UIFactory.MakePanel("UVEdgeGlow", view.transform, Color.white);
        uvViewportGlow.sprite = Sprite.Create(tex, new Rect(0, 0, sz, sz), new Vector2(0.5f, 0.5f));
        uvViewportGlow.raycastTarget = false;
        uvViewportGlow.gameObject.SetActive(false);
    }

    void BuildScanBadge()
    {
        if (view == null || scanBadgeRoot != null) return;
        var panel = UIFactory.MakeStyledPanel("ScanBadge", view.transform, true);
        panel.raycastTarget = false;
        UIFactory.Place(panel.rectTransform, 0.27f, 0.895f, 0.73f, 0.965f);

        scanBadgeText = UIFactory.MakeText("Label", panel.transform, "Фиксация детали: 0%", 17, TextAlignmentOptions.Center, UIFactory.Accent);
        scanBadgeText.raycastTarget = false;
        scanBadgeText.fontStyle = FontStyles.Bold;
        UIFactory.Place(scanBadgeText.rectTransform, 0.04f, 0.30f, 0.96f, 0.96f);

        var track = UIFactory.MakePanel("Track", panel.transform, new Color(0.05f, 0.06f, 0.08f, 0.95f));
        track.raycastTarget = false;
        UIFactory.Place(track.rectTransform, 0.06f, 0.12f, 0.94f, 0.28f);
        var fill = UIFactory.MakePanel("Fill", track.transform, UIFactory.BrassColor);
        fill.raycastTarget = false;
        UIFactory.Place(fill.rectTransform, 0f, 0f, 0f, 1f);
        scanBadgeFill = fill.rectTransform;

        scanBadgeRoot = panel.gameObject;
        scanBadgeRoot.SetActive(false);
    }

    RawImage MakeLensLayer(string name, Texture tex, Color color)
    {
        var rt = UIFactory.MakeRect(name, lens);
        var img = rt.gameObject.AddComponent<RawImage>();
        img.texture = tex;
        img.color = color;
        img.raycastTarget = false;
        return img;
    }

    static Texture2D MakeCircleTexture(int size, float innerFrac, float outerFrac, Color color)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var pixels = new Color[size * size];
        float half = size / 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(half, half)) / half;
                float a = Mathf.Clamp01((outerFrac - d) * half) * (innerFrac <= 0f ? 1f : Mathf.Clamp01((d - innerFrac) * half));
                pixels[y * size + x] = new Color(color.r, color.g, color.b, color.a * a);
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();
        return tex;
    }

    public void RotateModel(Vector2 delta)
    {
        pivot.Rotate(Vector3.up, -delta.x * rotateSpeed, Space.World);
        pivot.Rotate(inspectCamera.transform.right, delta.y * rotateSpeed, Space.World);
    }

    public void HoverAt(Vector2 screenPosition)
    {
        var hit = Pick(screenPosition);
        if (hit == hovered) return;
        if (hovered != null) hovered.hovered = false;
        hovered = hit;
        if (hovered != null) hovered.hovered = true;
        CursorManager.SetHover(hovered != null);
    }

    public void ClearHover()
    {
        if (hovered != null) hovered.hovered = false;
        hovered = null;
        CursorManager.SetHover(false);
    }

    public void ClickAt(Vector2 screenPosition)
    {
        var hit = Pick(screenPosition);
        if (hit == null) return;
        DiscoverHotspot(hit);
    }

    void DiscoverHotspot(Hotspot hit)
    {
        if (hit == null) return;
        if (!hit.found)
        {
            hit.found = true;
            hit.SetRevealed(true);
            var rend = hit.GetComponent<Renderer>();
            if (rend != null) rend.sharedMaterial = hotspotFoundMaterial;
            hit.PlayFoundPulse();
            GameManager.Instance.AddFact(hit.data.factId);
        }
        RefreshHotspotText();
    }

    Hotspot Pick(Vector2 screenPosition)
    {
        var rect = view.rectTransform;
        Vector2 local;
        if (!RectTransformUtility.ScreenPointToLocalPointInRectangle(rect, screenPosition, null, out local)) return null;
        Vector2 uv = Rect.PointToNormalized(rect.rect, local);
        Ray ray = inspectCamera.ViewportPointToRay(new Vector3(uv.x, uv.y, 0));

        RaycastHit[] hits = Physics.RaycastAll(ray, 20f, InspectMask, QueryTriggerInteraction.Collide);
        Hotspot bestSpot = null;
        float bestSpotDist = float.MaxValue;
        float closestWallDist = float.MaxValue;

        foreach (var hit in hits)
        {
            if (hit.collider == null) continue;
            var sp = hit.collider.GetComponent<Hotspot>();
            if (sp != null)
            {
                if (sp.revealed && hit.distance < bestSpotDist)
                {
                    bestSpotDist = hit.distance;
                    bestSpot = sp;
                }
            }
            else if ((magnifierTool == null || !hit.transform.IsChildOf(magnifierTool)) &&
                     (uvTool == null || !hit.transform.IsChildOf(uvTool)))
            {
                if (hit.distance < closestWallDist) closestWallDist = hit.distance;
            }
        }

        if (bestSpot != null && bestSpotDist <= closestWallDist + 0.14f)
            return bestSpot;

        float scale = view.canvas != null ? view.canvas.scaleFactor : 1f;
        float fallbackPx = 28f * scale;
        Hotspot near = null;
        float minPx = fallbackPx;
        foreach (var h in hotspots)
        {
            if (h == null || !h.revealed) continue;
            if (IsOccludedByModel(h)) continue;
            float d = Vector2.Distance(ScreenOf(h), screenPosition);
            if (d <= minPx)
            {
                minPx = d;
                near = h;
            }
        }
        return near;
    }
}
