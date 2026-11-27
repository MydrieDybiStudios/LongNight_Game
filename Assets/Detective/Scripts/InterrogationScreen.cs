using System;
using System.Collections;
using System.Collections.Generic;
using System.Text;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

[Serializable]
public class SuspectModelSlot
{
    public string suspectId;
    public string displayName;
    public GameObject modelPrefab;
    public Sprite idleSprite;
    public Sprite blinkSprite;
    public Sprite worrySprite;
    public Vector3 localPositionOffset;
    public Vector3 localEulerOffset;
    public Vector3 localScale = Vector3.one;
}

/// <summary>
/// Экран допроса: ввод подозреваемого, шкала стресса, удар по столу и предъявление улик.
/// </summary>
public class InterrogationScreen : MonoBehaviour
{
    enum SuspectPosture
    {
        Normal,
        RefusedSilence,
        PanicHeadDown,
        KnockoutBroken
    }

    [Header("Шапка допроса")]
    public GameObject sessionRoot;
    public CanvasGroup sessionGroup;
    public TMP_Text nameText;
    public TMP_Text stressText;
    public RectTransform stressFill;
    public Image stressFillImage;
    public Image stressVignette;

    [Header("Штамп отказа от показаний")]
    public GameObject refusalStampRoot;
    public CanvasGroup refusalStampGroup;

    [Header("Вкладка «Предъявить»")]
    public GameObject presentTab;
    public TMP_Text questionsText;
    public RectTransform factList;
    public Button presentBack;

    [Header("Вкладка «Протокол»")]
    public GameObject protocolTab;
    public TMP_Text protocolText;
    public Button protocolBack;

    [Header("Точка спавна и слоты 3D-моделей подозреваемых (Дела №1-3)")]
    public GameObject figureRoot;
    public Transform suspectSpawnPoint;
    public List<SuspectModelSlot> suspectModelSlots = new List<SuspectModelSlot>();
    public Transform escortLeft;
    public Transform escortRight;
    public Renderer[] clothRenderers;
    public Renderer headRenderer;
    public Light interrogationSpotLight;
    public Light ceilingLight;

    [Header("Удар по столу (1 раз за допрос, только мышкой)")]
    public Button slamDeskButton;
    public Image slamCooldownFill;
    public TMP_Text slamButtonLabel;
    [Tooltip("Опциональный звук удара кулаком по деревянному столу (если не задан - используется SoundManager.DeskSlam)")]
    public AudioClip slamAudioClip;
    [Tooltip("Опциональный звук звона кружки и предметов (если не задан - используется SoundManager.DeskRattle)")]
    public AudioClip rattleAudioClip;

    static readonly Color SilhouetteHeadNormal = new Color(0.24f, 0.23f, 0.24f);
    static readonly Color SilhouetteHeadTense = new Color(0.32f, 0.22f, 0.21f);

    static readonly Color StressCalm = new Color(0.36f, 0.56f, 0.38f, 1f);
    static readonly Color StressTense = new Color(0.84f, 0.58f, 0.20f, 1f);
    static readonly Color StressRed = new Color(0.82f, 0.16f, 0.15f, 1f);

    bool initialized;
    bool entering;
    float displayedStress;
    float targetStress;
    float nextHeartbeatAt;
    float defaultCeilingIntensity = -1f;
    float defaultSpotIntensity = 20f;

    Vector3 figureBaseLocalPos;
    Quaternion figureBaseLocalRot;
    bool figureBaseCached;

    Transform headTransform;
    Quaternion headBaseLocalRot;
    bool headBaseCached;

    GameObject neutralSilhouetteRoot;
    GameObject activeSuspectModelInstance;
    SuspectSpriteAnimator activeSuspectAnimator;
    static Material cachedUnlitSpriteMaterial;

    static readonly Vector3 SuspectSpriteBaseLocalPos = new Vector3(0.022f, 0.28f, -0.27f);
    const float SuspectSpriteTargetWorldHeight = 1.48f;

    Coroutine entranceRoutine;
    Coroutine refusalStampRoutine;

    float slamFlinchTimer;
    PresentOutcome pendingPresentOutcome;
    bool slamWired;

    SuspectPosture posture = SuspectPosture.Normal;
    Vector3 currentBodyOffset;
    Vector3 currentBodyEuler;
    Vector3 currentHeadEuler;

    InterrogationSession Session { get { return GameManager.Instance.ActiveInterrogation; } }

    public bool SessionActive { get { return Session != null || entering; } }
    public bool TabOpen { get { return presentTab != null && protocolTab != null && (presentTab.activeSelf || protocolTab.activeSelf); } }

    DialogueBox Dialogue { get { return UIManager.Instance != null ? UIManager.Instance.dialogue : null; } }

    public void Show()
    {
        gameObject.SetActive(true);
        if (!initialized)
        {
            initialized = true;
            if (presentBack != null) presentBack.onClick.AddListener(() => { CloseTabs(); ShowSessionMenu(); });
            if (protocolBack != null) protocolBack.onClick.AddListener(() => { CloseTabs(); ShowSessionMenu(); });
            EnsureAtmosphereRefs();
        }
        UIFactory.ApplyObjectTheme(transform, UIFactory.ObjectTheme.Interrogation);
        if (Dialogue != null) Dialogue.SetTheme(UIFactory.ObjectTheme.Interrogation);
        if (!SessionActive) ShowSuspectMenu();
    }

    public void Hide()
    {
        if (SessionActive) return;
        SoundManager.SetInterrogationDuck(false);
        CloseTabs();
        RestoreLighting();
        SetSlamButtonVisible(false);
        ClearActiveSuspectModel();
        ResetVisualState();
        gameObject.SetActive(false);
        if (figureRoot != null) figureRoot.SetActive(false);
        if (escortLeft != null) escortLeft.gameObject.SetActive(false);
        if (escortRight != null) escortRight.gameObject.SetActive(false);
        if (stressVignette != null) stressVignette.color = new Color(0.6f, 0.05f, 0.05f, 0f);
        if (Dialogue != null) Dialogue.SetTheme(UIFactory.ObjectTheme.Neutral);
    }

    public void EnsureDefaultSuspectSlots()
    {
        if (suspectModelSlots == null) suspectModelSlots = new List<SuspectModelSlot>();
        var defaults = new[]
        {
            new[] { "s_guard", "Дело 1: Пётр Громов" },
            new[] { "s_curator", "Дело 1: Анна Вельская" },
            new[] { "s_cleaner", "Дело 1: Зинаида Павловна" },
            new[] { "s_rogov", "Дело 2: Семён Рогов" },
            new[] { "s_zbrueva", "Дело 2: Лидия Збруева" },
            new[] { "s_kosykh", "Дело 2: Виктор Косых" },
            new[] { "s_taxi", "Дело 3: Арам Гаспарян" },
            new[] { "s_somov", "Дело 3: Павел Сомов" },
            new[] { "s_igor", "Дело 3: Игорь Самойлов" }
        };
        foreach (var d in defaults)
        {
            bool exists = false;
            foreach (var s in suspectModelSlots)
            {
                if (s != null && s.suspectId == d[0])
                {
                    if (string.IsNullOrEmpty(s.displayName)) s.displayName = d[1];
                    if (s.localScale == Vector3.zero) s.localScale = Vector3.one;
                    exists = true;
                    break;
                }
            }
            if (!exists)
            {
                suspectModelSlots.Add(new SuspectModelSlot
                {
                    suspectId = d[0],
                    displayName = d[1],
                    localScale = Vector3.one
                });
            }
        }
    }

    void OnValidate()
    {
        EnsureDefaultSuspectSlots();
    }

    void ClearActiveSuspectModel()
    {
        activeSuspectAnimator = null;
        if (activeSuspectModelInstance != null)
        {
            activeSuspectModelInstance.SetActive(false);
            Destroy(activeSuspectModelInstance);
            activeSuspectModelInstance = null;
        }
        if (suspectSpawnPoint != null)
        {
            for (int i = 0; i < suspectSpawnPoint.childCount; i++)
            {
                var ch = suspectSpawnPoint.GetChild(i);
                if (ch.name.StartsWith("Slot_"))
                    ch.gameObject.SetActive(false);
            }
        }
        if (neutralSilhouetteRoot != null)
            neutralSilhouetteRoot.SetActive(false);
    }

    static Material GetSafeSpriteMaterial()
    {
        if (cachedUnlitSpriteMaterial != null) return cachedUnlitSpriteMaterial;
        Shader sh = Shader.Find("Sprites/Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
        if (sh == null) sh = Shader.Find("Universal Render Pipeline/Unlit");
        if (sh != null)
        {
            cachedUnlitSpriteMaterial = new Material(sh);
            cachedUnlitSpriteMaterial.name = "SuspectSpriteSafeMat";
        }
        return cachedUnlitSpriteMaterial;
    }

    SuspectModelSlot FindSuspectSlot(string suspectId)
    {
        if (suspectModelSlots == null || string.IsNullOrEmpty(suspectId)) return null;
        foreach (var s in suspectModelSlots)
        {
            if (s != null && s.suspectId == suspectId) return s;
        }
        return null;
    }

    void PrepareSuspectVisualFor(SuspectData data)
    {
        if (figureRoot == null) return;
        EnsureSuspectSpawnHierarchy();
        ClearActiveSuspectModel();

        SuspectModelSlot slot = data != null ? FindSuspectSlot(data.id) : null;
        Sprite idle = data != null && data.idleSprite != null
            ? data.idleSprite
            : (slot != null ? slot.idleSprite : null);
        Sprite blink = data != null && data.blinkSprite != null
            ? data.blinkSprite
            : (slot != null ? slot.blinkSprite : null);
        Sprite worry = data != null && data.worrySprite != null
            ? data.worrySprite
            : (slot != null ? slot.worrySprite : null);
        if (idle == null) idle = worry != null ? worry : blink;

        if (idle != null && suspectSpawnPoint != null)
        {
            figureRoot.layer = 0;
            suspectSpawnPoint.gameObject.layer = 0;
            suspectSpawnPoint.gameObject.SetActive(true);
            if (neutralSilhouetteRoot != null) neutralSilhouetteRoot.SetActive(false);

            var spriteGo = new GameObject("SuspectSprite_" + (data != null && !string.IsNullOrEmpty(data.id) ? data.id : "Suspect"));
            spriteGo.layer = 0;
            spriteGo.transform.SetParent(suspectSpawnPoint, false);
            spriteGo.transform.localRotation = Quaternion.identity;

            float spriteHeight = Mathf.Max(0.01f, idle.bounds.size.y);
            float uniformScale = SuspectSpriteTargetWorldHeight / spriteHeight;
            Vector3 finalScale = Vector3.one * uniformScale;
            Vector3 finalPos = SuspectSpriteBaseLocalPos;
            if (slot != null)
            {
                if (slot.localScale != Vector3.zero)
                    finalScale = Vector3.Scale(finalScale, slot.localScale);
                finalPos += slot.localPositionOffset;
            }
            finalPos.y += -idle.bounds.min.y * finalScale.y;

            spriteGo.transform.localPosition = finalPos;
            spriteGo.transform.localScale = finalScale;

            var sr = spriteGo.AddComponent<SpriteRenderer>();
            sr.sprite = idle;
            sr.enabled = true;
            sr.flipX = false;
            sr.flipY = false;
            sr.sortingOrder = 0;
            sr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            sr.receiveShadows = false;

            bool needsSafeMat = sr.sharedMaterial == null ||
                                sr.sharedMaterial.shader == null ||
                                sr.sharedMaterial.shader.name.Contains("Lit") ||
                                sr.sharedMaterial.shader.name.Contains("Diffuse");
            if (needsSafeMat)
            {
                Material safeMat = GetSafeSpriteMaterial();
                if (safeMat != null) sr.sharedMaterial = safeMat;
            }

            var animator = spriteGo.AddComponent<SuspectSpriteAnimator>();
            animator.Configure(sr, idle, blink, worry, finalPos, finalScale);

            activeSuspectModelInstance = spriteGo;
            activeSuspectAnimator = animator;
            spriteGo.SetActive(true);
            return;
        }

        Transform sceneSlot = (suspectSpawnPoint != null && data != null && !string.IsNullOrEmpty(data.id))
            ? suspectSpawnPoint.Find("Slot_" + data.id)
            : null;

        if (sceneSlot != null && sceneSlot.childCount > 0)
        {
            if (neutralSilhouetteRoot != null) neutralSilhouetteRoot.SetActive(false);
            sceneSlot.gameObject.SetActive(true);
            int layer = figureRoot.layer;
            foreach (var tr in sceneSlot.GetComponentsInChildren<Transform>(true))
                tr.gameObject.layer = layer;
            return;
        }

        GameObject prefab = (slot != null && slot.modelPrefab != null)
            ? slot.modelPrefab
            : (data != null ? data.modelPrefab : null);

        if (prefab != null && suspectSpawnPoint != null)
        {
            if (neutralSilhouetteRoot != null) neutralSilhouetteRoot.SetActive(false);
            Transform targetParent = sceneSlot != null ? sceneSlot : suspectSpawnPoint;
            if (sceneSlot != null) sceneSlot.gameObject.SetActive(true);
            activeSuspectModelInstance = Instantiate(prefab, targetParent, false);
            activeSuspectModelInstance.name = "Model_" + data.id;
            if (slot != null)
            {
                activeSuspectModelInstance.transform.localPosition = slot.localPositionOffset;
                activeSuspectModelInstance.transform.localRotation = Quaternion.Euler(slot.localEulerOffset);
                activeSuspectModelInstance.transform.localScale = slot.localScale == Vector3.zero ? Vector3.one : slot.localScale;
            }
            else
            {
                activeSuspectModelInstance.transform.localPosition = Vector3.zero;
                activeSuspectModelInstance.transform.localRotation = Quaternion.identity;
                activeSuspectModelInstance.transform.localScale = Vector3.one;
            }
            int layer = figureRoot.layer;
            foreach (var tr in activeSuspectModelInstance.GetComponentsInChildren<Transform>(true))
                tr.gameObject.layer = layer;
        }
        else
        {
            if (neutralSilhouetteRoot != null) neutralSilhouetteRoot.SetActive(false);
        }
    }

    void OnDisable()
    {
        SoundManager.SetInterrogationDuck(false);
        SetSlamButtonVisible(false);
    }

    void ResetVisualState()
    {
        slamFlinchTimer = 0f;
        pendingPresentOutcome = null;
        posture = SuspectPosture.Normal;
        currentBodyOffset = Vector3.zero;
        currentBodyEuler = Vector3.zero;
        currentHeadEuler = Vector3.zero;
        ShowRefusalStampImmediate(false);

        if (figureRoot != null && figureBaseCached)
        {
            figureRoot.transform.localPosition = figureBaseLocalPos;
            figureRoot.transform.localRotation = figureBaseLocalRot;
            figureRoot.transform.localScale = Vector3.one;
        }
        if (headTransform != null && headBaseCached)
            headTransform.localRotation = headBaseLocalRot;
    }

    void EnsureAtmosphereRefs()
    {
        if (sessionGroup == null && sessionRoot != null)
        {
            sessionGroup = sessionRoot.GetComponent<CanvasGroup>();
            if (sessionGroup == null) sessionGroup = sessionRoot.AddComponent<CanvasGroup>();
        }
        if (stressFillImage == null && stressFill != null)
            stressFillImage = stressFill.GetComponent<Image>();

        if (ceilingLight == null)
        {
            var cl = GameObject.Find("CeilingLight");
            if (cl != null) ceilingLight = cl.GetComponent<Light>();
        }
        if (ceilingLight != null && defaultCeilingIntensity < 0f)
            defaultCeilingIntensity = ceilingLight.intensity;

        if (interrogationSpotLight == null)
        {
            var existing = GameObject.Find("InterrogationSpotLight");
            if (existing != null) interrogationSpotLight = existing.GetComponent<Light>();
            else if (figureRoot != null)
            {
                var go = new GameObject("InterrogationSpotLight");
                go.transform.position = new Vector3(-1.35f, 1.95f, 0.65f);
                go.transform.LookAt(figureRoot.transform.position + Vector3.up * 1.25f);
                var sp = go.AddComponent<Light>();
                sp.type = LightType.Spot;
                sp.color = new Color(1f, 0.85f, 0.60f);
                sp.spotAngle = 38f;
                sp.innerSpotAngle = 20f;
                sp.range = 6.5f;
                sp.intensity = 0f;
                interrogationSpotLight = sp;
            }
        }
        if (interrogationSpotLight != null)
        {
            interrogationSpotLight.type = LightType.Spot;
            interrogationSpotLight.color = new Color(1f, 0.87f, 0.68f);
            interrogationSpotLight.spotAngle = 48f;
            interrogationSpotLight.innerSpotAngle = 24f;
            interrogationSpotLight.range = 8.0f;
            interrogationSpotLight.shadows = LightShadows.Soft;
            interrogationSpotLight.shadowStrength = 0.55f;
            interrogationSpotLight.shadowBias = 0.03f;
            interrogationSpotLight.shadowNormalBias = 0.35f;
            if (interrogationSpotLight.intensity > 1f) defaultSpotIntensity = Mathf.Clamp(interrogationSpotLight.intensity, 12f, 20f);
            interrogationSpotLight.intensity = 0f;
        }
        if (stressVignette == null)
        {
            var vig = UIFactory.MakePanel("StressVignette", transform, new Color(0.65f, 0.05f, 0.05f, 0f));
            vig.raycastTarget = false;
            vig.transform.SetAsFirstSibling();
            stressVignette = vig;
        }
        if (figureRoot != null)
        {
            EnsureSuspectSpawnHierarchy();
            if (!figureBaseCached)
            {
                figureBaseCached = true;
                figureBaseLocalPos = figureRoot.transform.localPosition;
                figureBaseLocalRot = figureRoot.transform.localRotation;
            }
        }
        if (headRenderer != null && !headBaseCached)
        {
            headBaseCached = true;
            headTransform = headRenderer.transform;
            headBaseLocalRot = headTransform.localRotation;
        }

        EnsureDefaultSuspectSlots();
        RemoveLegacyBlackoutOverlay();
        EnsureEscorts();
        EnsureRefusalStamp();
        EnsureSlamButton();
    }

    void RemoveLegacyBlackoutOverlay()
    {
        var canvas = GetComponentInParent<Canvas>();
        Transform canvasTr = canvas != null ? canvas.transform : transform;
        var existing = canvasTr.Find("InterrogationBlackout");
        if (existing != null)
        {
            existing.gameObject.SetActive(false);
            if (Application.isPlaying) Destroy(existing.gameObject);
            else DestroyImmediate(existing.gameObject);
        }
    }

    public void EnsureSuspectSpawnHierarchy()
    {
        if (figureRoot == null) return;
        figureRoot.layer = 0;

        var sp = figureRoot.transform.Find("SuspectSpawnPoint");
        if (sp == null)
        {
            var spGo = new GameObject("SuspectSpawnPoint");
            spGo.layer = 0;
            spGo.transform.SetParent(figureRoot.transform, false);
            sp = spGo.transform;
        }
        sp.gameObject.layer = 0;
        sp.localPosition = Vector3.zero;
        sp.localRotation = Quaternion.identity;
        sp.localScale = Vector3.one;

        DestroyChildIfPresent(figureRoot.transform, "Pelvis");
        DestroyChildIfPresent(figureRoot.transform, "NeutralSilhouette");
        DestroyChildIfPresent(figureRoot.transform, "TorsoSilhouette");
        DestroyChildIfPresent(figureRoot.transform, "ShouldersSilhouette");
        DestroyChildIfPresent(figureRoot.transform, "HeadSilhouette");
        DestroyChildIfPresent(sp, "NeutralSilhouette");
        DestroyChildIfPresent(sp, "TorsoSilhouette");
        DestroyChildIfPresent(sp, "ShouldersSilhouette");
        DestroyChildIfPresent(sp, "HeadSilhouette");

        suspectSpawnPoint = sp;
        neutralSilhouetteRoot = null;
        clothRenderers = null;
        headRenderer = null;
        headTransform = null;
        headBaseCached = false;

        if (suspectSpawnPoint != null)
        {
            EnsureDefaultSuspectSlots();
            foreach (var s in suspectModelSlots)
            {
                if (s == null || string.IsNullOrEmpty(s.suspectId)) continue;
                string slotName = "Slot_" + s.suspectId;
                var slotTr = suspectSpawnPoint.Find(slotName);
                if (slotTr == null)
                {
                    var go = new GameObject(slotName);
                    go.layer = 0;
                    go.transform.SetParent(suspectSpawnPoint, false);
                    go.SetActive(false);
                }
            }
        }
    }

    static void DestroyChildIfPresent(Transform parent, string childName)
    {
        if (parent == null) return;
        var child = parent.Find(childName);
        if (child == null) return;
        if (Application.isPlaying) Destroy(child.gameObject);
        else DestroyImmediate(child.gameObject);
    }

    /// <summary>Создаёт штамп «ОТКАЗ ОТ ДАЧИ ПОКАЗАНИЙ» на карточке допроса (единым шрифтом с кнопок).</summary>
    public static GameObject CreateRefusalStamp(Transform sessionParent, out CanvasGroup group)
    {
        var stamp = UIFactory.MakePanel("RefusalStamp", sessionParent, new Color(0.24f, 0.05f, 0.05f, 0.90f));
        stamp.raycastTarget = false;
        stamp.maskable = true;
        UIFactory.Place(stamp.rectTransform, 0.22f, 0.735f, 0.55f, 0.798f);
        stamp.rectTransform.localRotation = Quaternion.Euler(0f, 0f, -2.2f);
        UIFactory.AddBorder(stamp.rectTransform, new Color(0.84f, 0.25f, 0.20f, 0.92f), 3f);

        var txt = UIFactory.MakeText("Label", stamp.transform, "ОТКАЗ ОТ ДАЧИ ПОКАЗАНИЙ", 20, TextAlignmentOptions.Center, new Color(0.98f, 0.85f, 0.78f, 1f));
        UIFactory.ApplyUnifiedFont(txt);
        txt.fontStyle = FontStyles.Bold;
        txt.characterSpacing = 3f;
        txt.textWrappingMode = TextWrappingModes.NoWrap;
        txt.enableAutoSizing = true;
        txt.fontSizeMin = 14;
        txt.fontSizeMax = 21;
        UIFactory.Pad(txt.rectTransform, 14, 4, 14, 4);

        group = stamp.gameObject.AddComponent<CanvasGroup>();
        group.blocksRaycasts = false;
        group.interactable = false;
        stamp.gameObject.SetActive(false);
        return stamp.gameObject;
    }

    void EnsureRefusalStamp()
    {
        if (sessionRoot == null) return;
        if (refusalStampRoot == null)
        {
            var existing = sessionRoot.transform.Find("RefusalStamp");
            if (existing != null)
            {
                refusalStampRoot = existing.gameObject;
                refusalStampGroup = existing.GetComponent<CanvasGroup>();
            }
        }
        if (refusalStampRoot == null)
        {
            refusalStampRoot = CreateRefusalStamp(sessionRoot.transform, out refusalStampGroup);
        }
        else
        {
            if (refusalStampGroup == null)
            {
                refusalStampGroup = refusalStampRoot.GetComponent<CanvasGroup>();
                if (refusalStampGroup == null) refusalStampGroup = refusalStampRoot.AddComponent<CanvasGroup>();
            }
            var txt = refusalStampRoot.GetComponentInChildren<TMP_Text>(true);
            if (txt != null) UIFactory.ApplyUnifiedFont(txt);
            refusalStampRoot.SetActive(false);
        }
    }

    /// <summary>Создаёт стилизованную кнопку «УДАРИТЬ ПО СТОЛУ» (лимит 1 раз за допрос, только мышкой).</summary>
    public static Button CreateSlamDeskButton(Transform canvas, out Image cooldownFill, out TMP_Text label)
    {
        var btn = UIFactory.MakeButton("SlamDeskButton", canvas, "УДАРИТЬ ПО СТОЛУ (1)", 20);
        UIFactory.Place((RectTransform)btn.transform, 0.565f, 0.803f, 0.790f, 0.861f);
        UIFactory.SetButtonSelected(btn, true, true);
        var st = btn.spriteState;
        st.disabledSprite = UIFactory.BtnNormal;
        btn.spriteState = st;

        var nav = btn.navigation;
        nav.mode = Navigation.Mode.None;
        btn.navigation = nav;

        var fill = UIFactory.MakePanel("CooldownFill", btn.transform, new Color(0.58f, 0.24f, 0.14f, 0.50f));
        fill.raycastTarget = false;
        fill.maskable = true;
        var le = fill.gameObject.AddComponent<LayoutElement>();
        le.ignoreLayout = true;
        fill.transform.SetAsFirstSibling();
        fill.rectTransform.anchorMin = new Vector2(0.02f, 0.12f);
        fill.rectTransform.anchorMax = new Vector2(0.02f, 0.88f);
        fill.rectTransform.offsetMin = Vector2.zero;
        fill.rectTransform.offsetMax = Vector2.zero;
        fill.gameObject.SetActive(false);
        cooldownFill = fill;

        label = btn.GetComponentInChildren<TMP_Text>(true);
        if (label != null)
        {
            UIFactory.ApplyUnifiedFont(label);
            label.fontStyle = FontStyles.Bold;
            label.color = UIFactory.Accent;
            label.textWrappingMode = TextWrappingModes.NoWrap;
            label.enableAutoSizing = true;
            label.fontSizeMin = 15;
            label.fontSizeMax = 21;
        }

        PlaceSlamButtonInCanvasOrder(btn.transform, canvas);
        btn.gameObject.SetActive(false);
        return btn;
    }

    static void PlaceSlamButtonInCanvasOrder(Transform btn, Transform canvas)
    {
        if (btn == null || canvas == null) return;
        var dlg = canvas.Find("Dialogue");
        var menu = canvas.Find("MainMenu");
        if (dlg != null)
        {
            int idx = dlg.GetSiblingIndex() + 1;
            if (menu != null) idx = Mathf.Min(idx, menu.GetSiblingIndex());
            btn.SetSiblingIndex(idx);
        }
        else if (menu != null)
        {
            btn.SetSiblingIndex(menu.GetSiblingIndex());
        }
    }

    void EnsureSlamButton()
    {
        var canvas = GetComponentInParent<Canvas>();
        Transform canvasTr = canvas != null ? canvas.transform : transform;

        if (slamDeskButton == null)
        {
            var existing = canvasTr.Find("SlamDeskButton");
            if (existing != null) slamDeskButton = existing.GetComponent<Button>();
        }
        if (slamDeskButton == null)
        {
            slamDeskButton = CreateSlamDeskButton(canvasTr, out slamCooldownFill, out slamButtonLabel);
        }
        else
        {
            if (slamCooldownFill == null)
            {
                var cf = slamDeskButton.transform.Find("CooldownFill");
                if (cf != null) slamCooldownFill = cf.GetComponent<Image>();
            }
            if (slamButtonLabel == null)
                slamButtonLabel = slamDeskButton.GetComponentInChildren<TMP_Text>(true);
            if (slamButtonLabel != null)
                UIFactory.ApplyUnifiedFont(slamButtonLabel);

            var nav = slamDeskButton.navigation;
            nav.mode = Navigation.Mode.None;
            slamDeskButton.navigation = nav;
            PlaceSlamButtonInCanvasOrder(slamDeskButton.transform, canvasTr);
        }

        if (slamDeskButton != null && !slamWired)
        {
            slamWired = true;
            slamDeskButton.onClick.AddListener(OnSlamDeskClicked);
        }
    }

    void EnsureEscorts()
    {
        if (figureRoot == null) return;
        Transform seatParent = figureRoot.transform.parent;
        if (seatParent == null) return;
        if (escortLeft == null)
        {
            var existing = seatParent.Find("EscortLeft");
            escortLeft = existing != null ? existing : CreateEscortFigure("EscortLeft", seatParent);
        }
        if (escortRight == null)
        {
            var existing = seatParent.Find("EscortRight");
            escortRight = existing != null ? existing : CreateEscortFigure("EscortRight", seatParent);
        }
        if (escortLeft != null) escortLeft.gameObject.SetActive(false);
        if (escortRight != null) escortRight.gameObject.SetActive(false);
    }

    static Transform CreateEscortFigure(string name, Transform parent)
    {
        var root = new GameObject(name).transform;
        root.SetParent(parent, false);

        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var coatMat = new Material(shader) { color = new Color(0.11f, 0.14f, 0.19f) };
        var headMat = new Material(shader) { color = new Color(0.58f, 0.48f, 0.42f) };
        var capMat = new Material(shader) { color = new Color(0.08f, 0.11f, 0.16f) };

        var torso = GameObject.CreatePrimitive(PrimitiveType.Cube);
        torso.name = "Greatcoat";
        UnityEngine.Object.Destroy(torso.GetComponent<Collider>());
        torso.transform.SetParent(root, false);
        torso.transform.localPosition = new Vector3(0f, 0.98f, 0f);
        torso.transform.localScale = new Vector3(0.56f, 0.96f, 0.30f);
        torso.GetComponent<Renderer>().sharedMaterial = coatMat;

        var head = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        head.name = "Head";
        UnityEngine.Object.Destroy(head.GetComponent<Collider>());
        head.transform.SetParent(root, false);
        head.transform.localPosition = new Vector3(0f, 1.66f, 0f);
        head.transform.localScale = new Vector3(0.32f, 0.34f, 0.32f);
        head.GetComponent<Renderer>().sharedMaterial = headMat;

        var cap = GameObject.CreatePrimitive(PrimitiveType.Cube);
        cap.name = "Cap";
        UnityEngine.Object.Destroy(cap.GetComponent<Collider>());
        cap.transform.SetParent(root, false);
        cap.transform.localPosition = new Vector3(0f, 1.84f, -0.02f);
        cap.transform.localScale = new Vector3(0.35f, 0.10f, 0.36f);
        cap.GetComponent<Renderer>().sharedMaterial = capMat;

        return root;
    }

    public bool CloseTabFromBack()
    {
        if (!SessionActive || entering || !TabOpen) return false;
        CloseTabs();
        ShowSessionMenu();
        return true;
    }

    void CloseTabs()
    {
        if (presentTab != null) presentTab.SetActive(false);
        if (protocolTab != null) protocolTab.SetActive(false);
    }

    void ShowSuspectMenu()
    {
        if (sessionRoot != null) sessionRoot.SetActive(false);
        ClearActiveSuspectModel();
        if (figureRoot != null) figureRoot.SetActive(false);
        if (escortLeft != null) escortLeft.gameObject.SetActive(false);
        if (escortRight != null) escortRight.gameObject.SetActive(false);
        ShowRefusalStampImmediate(false);
        CloseTabs();
        RestoreLighting();

        var gm = GameManager.Instance;
        var remaining = new List<SuspectData>();
        foreach (var s in gm.Case.Suspects)
            if (gm.GetInterrogation(s.id) == null) remaining.Add(s);

        var options = new List<string>();
        foreach (var s in remaining) options.Add("<b>" + s.displayName + "</b>, " + s.role);
        options.Add("Вернуться к столу");
        int leave = options.Count - 1;

        string prompt = remaining.Count == 0
            ? "Все подозреваемые допрошены. Вызывать больше некого."
            : "Кого вызвать на допрос? Помните: каждого подозреваемого можно допросить ровно один раз.";
        Dialogue.Choose("", prompt, options, index =>
        {
            if (index == leave)
            {
                ScreenManager.Instance.GoTo(GameScreen.Desk);
                return;
            }
            ConfirmAndBegin(remaining[index]);
        }, leave);
    }

    void ConfirmAndBegin(SuspectData data)
    {
        var gm = GameManager.Instance;
        if (gm != null && !gm.HasKeyClueForInterrogation())
        {
            var warnOptions = new[] { "Вызвать всё равно", "Вернуться к уликам" };
            Dialogue.Choose(DialogueBox.Detective,
                "Рано вызывать - у меня на руках почти пусто, он просто уйдёт в отказ.",
                warnOptions, index =>
                {
                    if (index == 1)
                    {
                        ScreenManager.Instance.GoTo(GameScreen.Desk);
                        return;
                    }
                    StartSuspectEntrance(data);
                }, 1);
            return;
        }

        var options = new[] { "Вызвать в кабинет (" + data.displayName + ")", "Отложить вызов" };
        Dialogue.Choose("",
            "Вы уверены, что хотите вызвать на допрос: <b>" + data.displayName + "</b>?\nПовторно вызвать этого человека уже не получится.",
            options, index =>
            {
                if (index == 1)
                {
                    ShowSuspectMenu();
                    return;
                }
                StartSuspectEntrance(data);
            }, 1);
    }

    void StartSuspectEntrance(SuspectData data)
    {
        if (entranceRoutine != null) StopCoroutine(entranceRoutine);
        entranceRoutine = StartCoroutine(CallSuspectRoutine(data));
    }

    IEnumerator CallSuspectRoutine(SuspectData data)
    {
        entering = true;
        SoundManager.SetInterrogationDuck(true);
        EnsureAtmosphereRefs();
        ResetVisualState();
        SetSlamButtonVisible(false);
        if (escortLeft != null) escortLeft.gameObject.SetActive(false);
        if (escortRight != null) escortRight.gameObject.SetActive(false);
        if (figureRoot != null) figureRoot.SetActive(false);
        if (UIManager.Instance != null) UIManager.Instance.SetNavVisible(false);

        SoundManager.Play(Sfx.DoorKnock, 0.95f);
        yield return new WaitForSecondsRealtime(0.52f);
        SoundManager.Play(Sfx.ToolSwitch, 0.80f);
        yield return new WaitForSecondsRealtime(0.15f);
        SoundManager.Play(Sfx.DoorCreak, 0.92f);
        yield return new WaitForSecondsRealtime(0.32f);

        var session = GameManager.Instance.BeginInterrogation(data.id);
        if (session == null)
        {
            entering = false;
            SoundManager.SetInterrogationDuck(false);
            if (UIManager.Instance != null) UIManager.Instance.SetNavVisible(true);
            ShowSuspectMenu();
            yield break;
        }

        SoundManager.Play(Sfx.Footsteps, 0.90f);

        if (ScreenManager.Instance != null) ScreenManager.Instance.GlanceDoorForEntrance(true);

        float startCeil = ceilingLight != null && ceilingLight.intensity > 0.5f ? ceilingLight.intensity : (defaultCeilingIntensity > 0f ? defaultCeilingIntensity : 14f);
        defaultCeilingIntensity = startCeil;
        OfficeAtmosphere.SetLampBlackout(false);
        if (interrogationSpotLight != null)
        {
            interrogationSpotLight.enabled = true;
            interrogationSpotLight.intensity = 0f;
        }

        float dimDur = 0.40f;
        float dtSum = 0f;
        while (dtSum < dimDur)
        {
            dtSum += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float u = Mathf.Clamp01(dtSum / dimDur);
            float baseLevel = Mathf.Lerp(1.0f, 0.18f, Ease.InOutCubic(u));
            float draftFlicker = (Mathf.PerlinNoise(dtSum * 24f, 3.7f) - 0.5f) * 0.14f;
            float f = Mathf.Clamp(baseLevel + draftFlicker, 0.14f, 1.0f);
            OfficeAtmosphere.SetLampFlickerFactor(f);
            if (ceilingLight != null) ceilingLight.intensity = startCeil * f;
            yield return null;
        }

        if (figureRoot != null)
        {
            PrepareSuspectVisualFor(data);
            figureRoot.transform.localPosition = figureBaseLocalPos;
            figureRoot.transform.localRotation = figureBaseLocalRot;
            figureRoot.transform.localScale = Vector3.one;
            figureRoot.SetActive(true);
            if (activeSuspectAnimator != null)
            {
                activeSuspectAnimator.SetLightingFactor(0.35f);
                activeSuspectAnimator.SetStress(session.Stress);
            }
        }
        if (headTransform != null && headBaseCached)
            headTransform.localRotation = headBaseLocalRot;
        SoundManager.Play(Sfx.PaperHover, 0.40f);
        yield return new WaitForSecondsRealtime(0.24f);

        SoundManager.Play(Sfx.EvidenceDrop, 0.42f);

        if (ScreenManager.Instance != null) ScreenManager.Instance.GlanceDoorForEntrance(false);

        float activeCeil = Mathf.Max(3.5f, startCeil * 0.34f);
        float riseDur = 0.58f;
        float riseSum = 0f;
        while (riseSum < riseDur)
        {
            riseSum += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = Ease.OutCubic(Mathf.Clamp01(riseSum / riseDur));
            float lampF = Mathf.Lerp(0.18f, 1.0f, k);
            OfficeAtmosphere.SetLampFlickerFactor(lampF);
            if (interrogationSpotLight != null) interrogationSpotLight.intensity = defaultSpotIntensity * k;
            if (ceilingLight != null) ceilingLight.intensity = Mathf.Lerp(startCeil * 0.18f, activeCeil, k);
            if (activeSuspectAnimator != null) activeSuspectAnimator.SetLightingFactor(Mathf.Lerp(0.35f, 1.0f, k));
            yield return null;
        }
        OfficeAtmosphere.SetLampFlickerFactor(1f);
        if (interrogationSpotLight != null) interrogationSpotLight.intensity = defaultSpotIntensity;
        if (ceilingLight != null) ceilingLight.intensity = activeCeil;
        if (activeSuspectAnimator != null) activeSuspectAnimator.SetLightingFactor(1f);

        displayedStress = session.Stress;
        targetStress = session.Stress;
        nextHeartbeatAt = Time.unscaledTime + 0.5f;
        if (sessionRoot != null) sessionRoot.SetActive(true);
        if (nameText != null) nameText.text = data.displayName + " - " + data.role;
        ApplyStressVisuals(displayedStress);
        if (questionsText != null) questionsText.text = "Предъявить - осталось вопросов: " + session.QuestionsLeft;

        if (sessionGroup != null)
        {
            sessionGroup.alpha = 0f;
            float st = 0f;
            while (st < 1f)
            {
                st += Mathf.Min(Time.unscaledDeltaTime, 0.05f) / 0.3f;
                sessionGroup.alpha = Ease.OutCubic(st);
                yield return null;
            }
            sessionGroup.alpha = 1f;
        }

        entering = false;
        entranceRoutine = null;
        UpdateSlamButtonVisual();
        SetSlamButtonVisible(CanShowSlamButton());

        Dialogue.Say(data.displayName, data.statement, () =>
        {
            GameManager.Instance.AddFact(data.statementFactId);
            ShowSessionMenu();
        });
    }

    void Update()
    {
        var session = Session;
        if (session == null || entering)
        {
            SetSlamButtonVisible(false);
            return;
        }

        float dt = Mathf.Min(Time.unscaledDeltaTime, 0.05f);
        if (slamFlinchTimer > 0f) slamFlinchTimer = Mathf.Max(0f, slamFlinchTimer - dt);

        bool canShowSlam = CanShowSlamButton();
        SetSlamButtonVisible(canShowSlam);
        if (canShowSlam) UpdateSlamButtonVisual();

        displayedStress = Mathf.MoveTowards(displayedStress, targetStress, dt * 65f);
        ApplyStressVisuals(displayedStress);

        bool highStress = displayedStress > 70f && !session.Finished;
        bool redZone = displayedStress > 75f && !session.Finished;

        if (redZone)
        {
            float rate = Mathf.Lerp(1.05f, 0.58f, Mathf.Clamp01((displayedStress - 75f) / 25f));
            if (Time.unscaledTime >= nextHeartbeatAt)
            {
                SoundManager.Play(Sfx.Heartbeat, 0.72f);
                nextHeartbeatAt = Time.unscaledTime + rate;
            }
            float beat = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 8.5f);
            if (stressFill != null && stressFill.parent != null)
                stressFill.parent.localScale = Vector3.one * (1f + 0.035f * beat);
            if (stressVignette != null)
                stressVignette.color = new Color(0.68f, 0.05f, 0.05f, 0.08f + 0.14f * beat);
        }
        else
        {
            if (stressFill != null && stressFill.parent != null) stressFill.parent.localScale = Vector3.one;
            if (stressVignette != null) stressVignette.color = new Color(0.68f, 0.05f, 0.05f, 0f);
        }

        UpdateSuspectPoseAndMotion(dt, highStress);
    }

    void UpdateSuspectPoseAndMotion(float dt, bool highStress)
    {
        if (figureRoot == null || !figureBaseCached || !figureRoot.activeSelf) return;

        if (activeSuspectAnimator != null)
        {
            figureRoot.transform.localPosition = figureBaseLocalPos;
            figureRoot.transform.localRotation = figureBaseLocalRot;
            figureRoot.transform.localScale = Vector3.one;
            activeSuspectAnimator.SetForceStressed(
                posture == SuspectPosture.PanicHeadDown ||
                posture == SuspectPosture.KnockoutBroken);
            return;
        }

        Vector3 targetBodyPos = Vector3.zero;
        Vector3 targetBodyEuler = Vector3.zero;
        Vector3 targetHeadEuler = Vector3.zero;

        switch (posture)
        {
            case SuspectPosture.RefusedSilence:
                targetBodyPos = new Vector3(0.03f, -0.015f, 0.14f);
                targetBodyEuler = new Vector3(-11f, 22f, 0f);
                targetHeadEuler = new Vector3(-6f, 38f, 4f);
                break;
            case SuspectPosture.PanicHeadDown:
                targetBodyPos = new Vector3(0f, -0.055f, -0.04f);
                targetBodyEuler = new Vector3(13f, 0f, 0f);
                targetHeadEuler = new Vector3(28f, -5f, 0f);
                break;
            case SuspectPosture.KnockoutBroken:
                targetBodyPos = new Vector3(0f, -0.045f, -0.02f);
                targetBodyEuler = new Vector3(10f, 0f, 0f);
                targetHeadEuler = new Vector3(20f, 4f, 0f);
                break;
        }

        float blend = Mathf.Clamp01(dt * 7.5f);
        currentBodyOffset = Vector3.Lerp(currentBodyOffset, targetBodyPos, blend);
        currentBodyEuler = Vector3.Lerp(currentBodyEuler, targetBodyEuler, blend);
        currentHeadEuler = Vector3.Lerp(currentHeadEuler, targetHeadEuler, blend);

        float t = Time.unscaledTime;
        Vector3 motionOffset;
        Vector3 motionEuler = Vector3.zero;
        Vector3 scale = Vector3.one;

        if (posture == SuspectPosture.PanicHeadDown || posture == SuspectPosture.KnockoutBroken)
        {
            float panicShake = 0.013f;
            float jx = (Mathf.Sin(t * 43f) * 0.65f + Mathf.Cos(t * 61f) * 0.35f) * panicShake;
            float jy = Mathf.Sin(t * 6.2f) * 0.018f;
            float jz = Mathf.Sin(t * 49f) * (panicShake * 0.55f);
            motionOffset = new Vector3(jx, jy, jz);
            motionEuler = new Vector3(0f, 0f, Mathf.Sin(t * 34f) * 1.6f);
            scale = new Vector3(1f, 1f + jy * 0.5f, 1f);
        }
        else if (highStress && posture != SuspectPosture.RefusedSilence)
        {
            float k70 = Mathf.Clamp01((displayedStress - 70f) / 30f);
            float breathFreq = Mathf.Lerp(4.0f, 6.6f, k70);
            float breathAmp = Mathf.Lerp(0.015f, 0.028f, k70);
            float breathY = Mathf.Sin(t * breathFreq) * breathAmp;

            float tremorAmp = Mathf.Lerp(0.0042f, 0.011f, k70);
            float jx = (Mathf.Sin(t * 36f) * 0.65f + Mathf.Cos(t * 53f) * 0.35f) * tremorAmp;
            float jz = Mathf.Sin(t * 47f) * (tremorAmp * 0.45f);
            motionOffset = new Vector3(jx, breathY, jz);
            motionEuler = new Vector3(0f, 0f, Mathf.Sin(t * 31f) * Mathf.Lerp(0.45f, 1.35f, k70));
            scale = new Vector3(1f, 1f + breathY * 0.65f, 1f);
        }
        else
        {
            motionOffset = new Vector3(0f, Mathf.Sin(t * 1.6f) * 0.008f, 0f);
        }

        if (slamFlinchTimer > 0f)
        {
            float fu = 1f - slamFlinchTimer / 0.42f;
            float env = (1f - fu) * (1f - fu);
            float recoil = Mathf.Sin(Mathf.Min(fu * 2.2f, 1f) * Mathf.PI) * env;
            motionOffset += new Vector3(Mathf.Sin(fu * 42f) * 0.018f * env, recoil * 0.032f, recoil * 0.065f);
            motionEuler += new Vector3(-recoil * 7.5f, 0f, Mathf.Sin(fu * 38f) * 2.4f * env);
        }

        figureRoot.transform.localPosition = figureBaseLocalPos + currentBodyOffset + motionOffset;
        figureRoot.transform.localRotation = figureBaseLocalRot * Quaternion.Euler(currentBodyEuler + motionEuler);
        figureRoot.transform.localScale = scale;

        if (headTransform != null && headBaseCached)
            headTransform.localRotation = headBaseLocalRot * Quaternion.Euler(currentHeadEuler);
    }

    void ShowRefusalStamp(bool show)
    {
        if (refusalStampRoot == null) EnsureRefusalStamp();
        if (refusalStampRoot == null) return;
        if (!show)
        {
            ShowRefusalStampImmediate(false);
            return;
        }
        if (refusalStampRoutine != null) StopCoroutine(refusalStampRoutine);
        refusalStampRoutine = StartCoroutine(AnimateRefusalStamp());
    }

    void ShowRefusalStampImmediate(bool show)
    {
        if (refusalStampRoutine != null)
        {
            StopCoroutine(refusalStampRoutine);
            refusalStampRoutine = null;
        }
        if (refusalStampRoot == null) return;
        refusalStampRoot.SetActive(show);
        if (refusalStampGroup != null) refusalStampGroup.alpha = show ? 1f : 0f;
        refusalStampRoot.transform.localScale = Vector3.one;
    }

    IEnumerator AnimateRefusalStamp()
    {
        SoundManager.Play(Sfx.Stamp, 0.8f);
        refusalStampRoot.SetActive(true);
        if (refusalStampGroup != null) refusalStampGroup.alpha = 0f;

        float elapsed = 0f;
        const float duration = 0.24f;
        while (elapsed < duration)
        {
            elapsed += Mathf.Min(Time.unscaledDeltaTime, 0.05f);
            float k = Mathf.Clamp01(elapsed / duration);
            float sc = Mathf.Lerp(1.55f, 1f, Ease.OutCubic(k));
            refusalStampRoot.transform.localScale = Vector3.one * sc;
            if (refusalStampGroup != null) refusalStampGroup.alpha = Ease.OutCubic(k);
            yield return null;
        }
        refusalStampRoot.transform.localScale = Vector3.one;
        if (refusalStampGroup != null) refusalStampGroup.alpha = 1f;
        refusalStampRoutine = null;
    }

    bool CanShowSlamButton()
    {
        var session = Session;
        if (!gameObject.activeInHierarchy || session == null || entering || session.Finished) return false;
        var um = UIManager.Instance;
        if (um != null)
        {
            if (um.IsLocked || ScreenFader.Busy) return false;
            if (um.mainMenu != null && um.mainMenu.IsOpen) return false;
            if (um.stamp != null && um.stamp.Playing) return false;
            if (um.transcriptPanel != null && um.transcriptPanel.IsOpen) return false;
            if (um.newspaper != null && um.newspaper.IsOpen) return false;
            if (um.typewriterBriefing != null && um.typewriterBriefing.IsOpen) return false;
        }
        return ScreenManager.Instance == null || ScreenManager.Instance.Current == GameScreen.Interrogation;
    }

    void SetSlamButtonVisible(bool visible)
    {
        if (slamDeskButton != null && slamDeskButton.gameObject.activeSelf != visible)
            slamDeskButton.gameObject.SetActive(visible);
    }

    void UpdateSlamButtonVisual()
    {
        var session = Session;
        if (slamDeskButton == null || session == null) return;
        bool ready = !session.SlamUsed;
        if (slamDeskButton.interactable != ready)
            slamDeskButton.interactable = ready;

        if (slamCooldownFill != null && slamCooldownFill.gameObject.activeSelf)
            slamCooldownFill.gameObject.SetActive(false);

        if (slamButtonLabel != null)
        {
            slamButtonLabel.text = ready ? "УДАРИТЬ ПО СТОЛУ (1)" : "УДАР ИСПОЛЬЗОВАН";
            slamButtonLabel.color = ready ? UIFactory.Accent : UIFactory.MutedColor;
        }
    }

    void OnSlamDeskClicked()
    {
        var session = Session;
        if (session == null || entering || session.Finished || session.SlamUsed) return;

        if (EventSystem.current != null && EventSystem.current.currentSelectedGameObject == slamDeskButton.gameObject)
            EventSystem.current.SetSelectedGameObject(null);

        if (slamAudioClip != null) SoundManager.PlayClip(slamAudioClip, 1f, 0.04f);
        else SoundManager.Play(Sfx.DeskSlam, 1f);

        if (rattleAudioClip != null) SoundManager.PlayClip(rattleAudioClip, 0.88f, 0.05f);
        else SoundManager.Play(Sfx.DeskRattle, 0.88f);

        CameraShaker.Shake(0.15f, 0.052f);
        DeskInteractable.JoltDeskObjects(1f);

        var gm = GameManager.Instance;
        if (gm == null) return;
        var outcome = gm.SlamDesk();
        if (outcome == null) return;

        UpdateSlamButtonVisual();
        slamFlinchTimer = 0.42f;
        if (activeSuspectAnimator != null) activeSuspectAnimator.TriggerTableSlam(3.0f);
        targetStress = session.Stress;
        ApplyStressVisuals(displayedStress);

        if (protocolTab != null && protocolTab.activeSelf && protocolText != null)
            protocolText.text = FormatProtocol(session);

        var suspect = session.Suspect;
        string who = suspect.displayName;
        if (!string.IsNullOrEmpty(suspect.statementFactId))
            gm.AddFact(suspect.statementFactId);
        if (pendingPresentOutcome != null)
        {
            gm.RevealFacts(pendingPresentOutcome);
            pendingPresentOutcome = null;
        }

        CloseTabs();
        if (Dialogue != null) Dialogue.CloseImmediately();

        switch (outcome.slamKind)
        {
            case SlamOutcomeKind.PanicFalseConfession:
                posture = SuspectPosture.PanicHeadDown;
                SetSlamButtonVisible(false);
                var panicLines = new List<string>
                {
                    who, outcome.answer,
                    "", who + " опускает взгляд и подписывает признательные показания."
                };
                Dialogue.Play(panicLines, () =>
                {
                    gm.RevealFacts(outcome);
                    UIManager.Instance.Toast("Получено признание: " + who + ".\nЕго можно предъявить в вердикте.");
                    ShowSessionMenu();
                });
                break;

            case SlamOutcomeKind.RefusedSilence:
                posture = SuspectPosture.RefusedSilence;
                ShowRefusalStamp(true);
                var silenceLines = new List<string>
                {
                    who, outcome.answer,
                    DialogueBox.Detective, "Бесполезно, он закрылся. Нужны прямые улики."
                };
                Dialogue.Play(silenceLines, ShowSessionMenu);
                break;

            case SlamOutcomeKind.PsychologicalKnockout:
                posture = SuspectPosture.KnockoutBroken;
                ShowRefusalStampImmediate(false);
                SetSlamButtonVisible(false);
                CameraShaker.Shake(0.24f, 0.065f);
                var knockoutLines = new List<string>
                {
                    "", "Удар по столу после предъявленной улики окончательно ломает защиту: " + who + " бледнеет и сдаётся.",
                    who, outcome.answer
                };
                Dialogue.Play(knockoutLines, () =>
                {
                    gm.RevealFacts(outcome);
                    if (outcome.patronExposed)
                        UIManager.Instance.Toast("Допрос завершён!\nПолучено признание и названо имя покровителя сверху.");
                    else if (outcome.confession)
                        UIManager.Instance.Toast("Получено признание: " + who + ".\nЕго можно предъявить в вердикте.");
                    ShowSessionMenu();
                });
                break;

            default:
                if (outcome.broke)
                {
                    posture = SuspectPosture.KnockoutBroken;
                    SetSlamButtonVisible(false);
                    var breakLines = new List<string>
                    {
                        "", who + " срывается.",
                        who, outcome.answer
                    };
                    Dialogue.Play(breakLines, () =>
                    {
                        gm.RevealFacts(outcome);
                        if (outcome.confession)
                            UIManager.Instance.Toast("Получено признание: " + who + ".\nЕго можно предъявить в вердикте.");
                        ShowSessionMenu();
                    });
                }
                else
                {
                    var joltLines = new List<string> { who, outcome.answer };
                    Dialogue.Play(joltLines, ShowSessionMenu);
                }
                break;
        }
    }

    void ApplyStressVisuals(float stressVal)
    {
        float k = Mathf.Clamp01(stressVal / InterrogationSession.MaxStress);
        if (stressFill != null)
        {
            stressFill.anchorMax = new Vector2(k, 1f);
            stressFill.offsetMin = Vector2.zero;
            stressFill.offsetMax = Vector2.zero;
        }
        if (stressFillImage != null)
        {
            stressFillImage.color = k < 0.5f
                ? Color.Lerp(StressCalm, StressTense, k * 2f)
                : Color.Lerp(StressTense, StressRed, (k - 0.5f) * 2f);
        }
        if (stressText != null)
        {
            int pct = Mathf.RoundToInt(stressVal);
            if (Session != null && Session.RefusedToTestify)
                stressText.text = "<color=#E69C82>Стресс: " + pct + "% (ЗАКРЫЛСЯ)</color>";
            else if (pct > 75)
                stressText.text = "<color=#FFD8D4>СТРЕСС: " + pct + "% (КРАСНАЯ ЗОНА)</color>";
            else
                stressText.text = "Стресс: " + pct + "%";
        }
        if (activeSuspectAnimator != null)
            activeSuspectAnimator.SetStress(stressVal);
        if (activeSuspectModelInstance == null && headRenderer != null)
            headRenderer.material.color = Color.Lerp(SilhouetteHeadNormal, SilhouetteHeadTense, k);
    }

    void RestoreLighting()
    {
        OfficeAtmosphere.SetLampBlackout(false);
        OfficeAtmosphere.SetLampFlickerFactor(1f);
        if (interrogationSpotLight != null)
        {
            interrogationSpotLight.enabled = true;
            interrogationSpotLight.intensity = 0f;
        }
        if (ceilingLight != null && defaultCeilingIntensity > 0f) ceilingLight.intensity = defaultCeilingIntensity;
    }

    void ShowSessionMenu()
    {
        var session = Session;
        if (session == null) return;
        var options = new List<string>();
        var actions = new List<System.Action>();
        if (!session.Finished)
        {
            options.Add("Предъявить…");
            actions.Add(OpenPresentTab);
        }
        options.Add("Запись разговора");
        actions.Add(OpenProtocolTab);
        options.Add("Закончить допрос");
        actions.Add(EndSession);

        string who = session.Suspect.displayName;
        string prompt;
        if (session.Finished)
            prompt = "Допрос окончен. " + who + " больше не будет отвечать.";
        else if (session.RefusedToTestify)
            prompt = who + " ушёл в глухую молчанку («Отказ от дачи показаний»). Нужны прямые улики. Осталось вопросов: " + session.QuestionsLeft + ".";
        else
            prompt = who + " ждёт. Осталось вопросов: " + session.QuestionsLeft + ".";
        Dialogue.Choose("", prompt, options, index => actions[index]());
    }

    void OpenPresentTab()
    {
        if (protocolTab != null) protocolTab.SetActive(false);
        if (presentTab != null)
        {
            UIFactory.ApplyObjectTheme(presentTab.transform, UIFactory.ObjectTheme.Interrogation);
            presentTab.SetActive(true);
        }
        RebuildFacts();
    }

    void OpenProtocolTab()
    {
        if (presentTab != null) presentTab.SetActive(false);
        if (protocolText != null) protocolText.text = FormatProtocol(Session);
        if (protocolTab != null)
        {
            var titleTr = protocolTab.transform.Find("Body/Title");
            if (titleTr != null)
            {
                var titleTxt = titleTr.GetComponent<TMP_Text>();
                if (titleTxt != null)
                {
                    titleTxt.text = "Запись разговора";
                    titleTxt.textWrappingMode = TextWrappingModes.NoWrap;
                    titleTxt.enableAutoSizing = true;
                    titleTxt.fontSizeMin = 16;
                    titleTxt.fontSizeMax = 25;
                }
            }
            UIFactory.ApplyObjectTheme(protocolTab.transform, UIFactory.ObjectTheme.Interrogation);
            protocolTab.SetActive(true);
        }
    }

    void RefreshSession()
    {
        var session = Session;
        if (session == null) return;
        targetStress = session.Stress;
        if (questionsText != null)
            questionsText.text = "Предъявить - осталось вопросов: " + session.QuestionsLeft;
    }

    static string FormatProtocol(InterrogationSession session)
    {
        if (session == null) return "";
        var gm = GameManager.Instance;
        string who = session.Suspect.displayName;
        var sb = new StringBuilder();
        foreach (var e in session.Protocol)
        {
            switch (e.kind)
            {
                case ProtocolEntry.Kind.Statement:
                    sb.Append("<color=#F0D8A6>Показания</color>\n").Append(e.answer);
                    break;
                case ProtocolEntry.Kind.Question:
                    string sign = e.stressDelta > 0 ? "+" + e.stressDelta : e.stressDelta.ToString();
                    sb.Append("\n\n<color=#F0D8A6>Вы предъявляете:</color> ").Append(gm.LabelFor(e.presentedId))
                      .Append("\n<b>").Append(who).Append(":</b> ").Append(e.answer)
                      .Append("\n<size=18><color=#A5A095>стресс ").Append(sign).Append("</color></size>");
                    break;
                case ProtocolEntry.Kind.Slam:
                    sb.Append("\n\n<color=#E08055>Удар по столу.</color> ").Append(e.answer)
                      .Append("\n<size=18><color=#A5A095>стресс +").Append(e.stressDelta).Append("</color></size>");
                    break;
                case ProtocolEntry.Kind.FalseConfession:
                    sb.Append("\n\n<color=#E06055>Признание.</color> <b>")
                      .Append(who).Append(":</b> ").Append(e.answer);
                    break;
                case ProtocolEntry.Kind.Refusal:
                    sb.Append("\n\n<color=#E69C82>ОТКАЗ ОТ ДАЧИ ПОКАЗАНИЙ.</color>\n<b>")
                      .Append(who).Append(":</b> ").Append(e.answer);
                    break;
                case ProtocolEntry.Kind.Knockout:
                    sb.Append("\n\n<color=#F0D8A6>ПРИЗНАНИЕ ПОД ДАВЛЕНИЕМ УЛИК.</color>\n<b>")
                      .Append(who).Append(":</b> ").Append(e.answer);
                    break;
                case ProtocolEntry.Kind.Break:
                    sb.Append("\n\n<color=#E06055>Срыв.</color> <b>").Append(who).Append(":</b> ").Append(e.answer);
                    break;
                case ProtocolEntry.Kind.Silence:
                    sb.Append("\n\n<i>Подозреваемый замолчал и больше не отвечает.</i>");
                    break;
            }
        }
        return sb.ToString();
    }

    void RebuildFacts()
    {
        var gm = GameManager.Instance;
        var session = Session;
        UIFactory.Clear(factList);
        var proofs = gm.Proofs();
        if (gm.KnownFacts.Count == 0 && proofs.Count == 0)
        {
            UIFactory.AddListText(factList, "Предъявить нечего. Лучше сначала собрать факты: улики, звонки, архив.", UIFactory.MutedColor);
            return;
        }

        bool silenced = session != null && session.RefusedToTestify;
        if (silenced)
        {
            UIFactory.AddListText(factList,
                "ОТКАЗ ОТ ДАЧИ ПОКАЗАНИЙ: слабые вопросы больше не поднимают стресс. Нужна прямая улика-ловушка.",
                new Color(0.95f, 0.65f, 0.52f, 1f));
        }

        string secretTrapId = gm.Case.secretTrapContradictionId;
        string directiveFactId = gm.Case.directive != null ? gm.Case.directive.refuseUnlockFactId : null;

        if (!string.IsNullOrEmpty(secretTrapId) && proofs.Contains(secretTrapId))
        {
            string label = "★ ЛОВУШКА (Автобаза №2): " + gm.LabelFor(secretTrapId);
            if (!AddPresented(secretTrapId, label))
            {
                var b = UIFactory.AddListButton(factList, label, () => Present(secretTrapId));
                UIFactory.SetButtonSelected(b, true, true);
            }
        }

        if (!string.IsNullOrEmpty(directiveFactId) && gm.HasFact(directiveFactId))
        {
            string label = "⚡ ЖЁСТКИЙ НАЖИМ: " + gm.LabelFor(directiveFactId);
            if (!AddPresented(directiveFactId, label))
            {
                var b = UIFactory.AddListButton(factList, label, () => Present(directiveFactId));
                UIFactory.SetButtonSelected(b, true, true);
            }
        }

        foreach (var id in proofs)
        {
            if (id == secretTrapId) continue;
            bool isIronclad = session != null && session.IsIroncladTrap(id, secretTrapId);
            string baseLabel = isIronclad && silenced ? "★ ПРЯМАЯ УЛИКА: " + gm.LabelFor(id) : "<b>!</b> " + gm.LabelFor(id);
            string displayLabel = silenced && !isIronclad ? baseLabel + "\n<size=17><color=#9A9284>- бесполезно при молчанке</color></size>" : baseLabel;
            if (AddPresented(id, baseLabel)) continue;
            string key = id;
            var b = UIFactory.AddListButton(factList, displayLabel, () => Present(key));
            UIFactory.SetButtonSelected(b, true, silenced && isIronclad);
        }

        foreach (var id in gm.KnownFacts)
        {
            if (id == directiveFactId) continue;
            bool isIronclad = session != null && session.IsIroncladTrap(id, secretTrapId);
            string baseLabel = isIronclad && silenced ? "★ ПРЯМАЯ УЛИКА: " + gm.LabelFor(id) : gm.LabelFor(id);
            string displayLabel = silenced && !isIronclad ? baseLabel + "\n<size=17><color=#9A9284>- бесполезно при молчанке</color></size>" : baseLabel;
            if (AddPresented(id, baseLabel)) continue;
            string key = id;
            var b = UIFactory.AddListButton(factList, displayLabel, () => Present(key));
            if (silenced && isIronclad) UIFactory.SetButtonSelected(b, true, true);
        }
    }

    bool AddPresented(string id, string label)
    {
        if (Session == null || !Session.WasPresented(id)) return false;
        UIFactory.AddListText(factList, label + "\n<size=18>- уже предъявлено</size>", UIFactory.MutedColor);
        return true;
    }

    void Present(string id)
    {
        var gm = GameManager.Instance;
        var outcome = gm.Present(id);
        if (outcome == null) return;

        if (outcome.blockedBySilence)
        {
            CloseTabs();
            SoundManager.Play(Sfx.Wrong, 0.7f);
            Dialogue.Say(DialogueBox.Detective, "Бесполезно, он закрылся. Нужны прямые улики.", ShowSessionMenu);
            return;
        }

        pendingPresentOutcome = outcome;
        CloseTabs();
        RefreshSession();

        var suspect = Session.Suspect;
        string who = suspect.displayName;
        if (activeSuspectAnimator != null)
        {
            bool hardEvidence = outcome.broke ||
                                outcome.brokeSilence ||
                                outcome.stressDelta >= 20 ||
                                (id == gm.Case.secretTrapContradictionId && suspect.id == gm.Case.guiltySuspectId);
            if (hardEvidence)
                activeSuspectAnimator.TriggerStressShock(2.8f);
        }
        if (id == gm.Case.secretTrapContradictionId && suspect.id == gm.Case.guiltySuspectId)
            CameraShaker.Shake(0.32f, 0.055f);
        else if (outcome.brokeSilence || outcome.stressDelta >= 35)
            CameraShaker.Shake(0.18f, 0.028f);

        var lines = new List<string>();
        if (outcome.brokeSilence)
        {
            posture = SuspectPosture.Normal;
            ShowRefusalStamp(false);
            lines.Add("");
            lines.Add("Прямая улика пробивает стену молчания: " + who + " медленно поворачивается к столу.");
        }
        lines.Add(DialogueBox.Detective);
        lines.Add("Как вы это объясните? " + gm.LabelFor(id));
        lines.Add(who);
        lines.Add(outcome.answer);

        if (outcome.broke)
        {
            posture = SuspectPosture.KnockoutBroken;
            SetSlamButtonVisible(false);
            lines.Add("");
            lines.Add(who + " срывается.");
            lines.Add(who);
            lines.Add(suspect.breakResponse);
        }

        Dialogue.Play(lines, () =>
        {
            pendingPresentOutcome = null;
            gm.RevealFacts(outcome);
            if (outcome.confession) UIManager.Instance.Toast("Получено признание: " + who + ".\nЕго можно предъявить в вердикте.");
            ShowSessionMenu();
        });
    }

    void EndSession()
    {
        if (!SessionActive || entering) return;
        SoundManager.SetInterrogationDuck(false);
        GameManager.Instance.EndInterrogation();
        CloseTabs();
        RestoreLighting();
        SetSlamButtonVisible(false);
        ClearActiveSuspectModel();
        ResetVisualState();
        if (escortLeft != null) escortLeft.gameObject.SetActive(false);
        if (escortRight != null) escortRight.gameObject.SetActive(false);
        if (ScreenManager.Instance != null) ScreenManager.Instance.FocusInterrogationSuspect(false);
        if (UIManager.Instance != null) UIManager.Instance.SetNavVisible(true);
        ShowSuspectMenu();
    }
}
