using System.Collections.Generic;
using System.IO;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.UI;

/// <summary>
/// Собирает сцену кабинета следователя Виктора Белова:
/// • 4 ракурса + крупные планы телефона и стула допроса + направленный конус света лампы + конвоиры «под руки»;
/// • 4 слота улик + стопка старых газет на столе + 2 инструмента осмотра (Лупа и УФ-фонарь);
/// • Единый тёмно-бумажный стиль 1988 года (9-sliced спрайты без белых рамок) и единый шрифт с кнопок;
/// • Живая лампа кабинета (OfficeAtmosphere) + лёгкая 35-мм виньетка + SoundManager со слотами.
/// Меню: Detective → Build Scene.
/// </summary>
public static class DetectiveSceneBuilder
{
    const string RootDir = "Assets/Detective";
    const string MatDir = "Assets/Detective/Materials";
    const string SpriteDir = "Assets/Detective/UI/Sprites";
    const string GenSpriteDir = "Assets/Detective/UI/Sprites/Generated";
    const float DeskTop = 0.8f;

    static readonly Dictionary<string, Material> cache = new Dictionary<string, Material>();

    static readonly List<DeskInteractable> evidenceSlots = new List<DeskInteractable>();
    static DeskInteractable oldNewspapersProp;
    static GameObject figureRoot;
    static Transform escortLeftRef;
    static Transform escortRightRef;
    static Light ceilingLightRef;
    static Light interrogationSpotLightRef;
    static Light deskLampLightRef;
    static Renderer lampShadeRef;
    static Renderer lampBulbRef;
    static GameObject boardHudRoot;
    static TMP_Text boardHudTitle;
    static TMP_Text boardLinksCount;
    static TMP_Text boardConfidenceLabel;
    static RectTransform boardConfidenceFill;
    static TMP_Text boardHintText;
    static Transform magnifierTool;
    static Transform uvTool;
    static Light uvLight;
    static readonly List<Renderer> clothRenderers = new List<Renderer>();
    static Renderer headRenderer;

    [MenuItem("Detective/Build Scene")]
    public static void Build()
    {
        cache.Clear();
        evidenceSlots.Clear();
        clothRenderers.Clear();
        oldNewspapersProp = null;
        escortLeftRef = null;
        escortRightRef = null;
        ceilingLightRef = null;
        interrogationSpotLightRef = null;
        deskLampLightRef = null;
        lampShadeRef = null;
        lampBulbRef = null;

        DetectiveUISpriteGenerator.GenerateAll();
        EnsureSpritesImported();
        ConfigureSkinOnFactory();

        foreach (var n in new[] { "DeskScene", "InspectionStage", "ScreenAnchors", "BoardCanvas", "Board3D", "Managers", "SoundManager", "UI", "EventSystem" })
        {
            var old = GameObject.Find(n);
            if (old != null) Object.DestroyImmediate(old);
        }

        DetectiveCaseAssetMenu.SyncAssets();

        var smGo = new GameObject("SoundManager");
        smGo.AddComponent<SoundManager>();

        var cam = BuildCamera();
        var room = BuildRoom();
        var atmo = ConfigureOfficeAtmosphere(room);

        Transform pivot;
        Camera inspectCamera;
        BuildStage(out pivot, out inspectCamera);

        var setup = room.gameObject.AddComponent<DeskSetup>();
        setup.evidenceSlots = evidenceSlots.ToArray();
        setup.oldNewspapersProp = oldNewspapersProp;

        var managers = new GameObject("Managers");
        var gm = managers.AddComponent<GameManager>();
        AssignGameConfig(gm);
        AssignCaseAssets(gm);
        LinkEvidencePrefabs(gm.Cases, BuildEvidencePrefabs());
        UIFactory.InitUnifiedFont(gm.Config != null ? gm.Config.uiFont : null);

        var screens = managers.AddComponent<ScreenManager>();
        BuildAnchors(screens, cam);
        var ui = managers.AddComponent<UIManager>();
        AssignSkinToUIManager(ui);
        BuildUI(ui, pivot, inspectCamera);
        ui.board = BuildBoard3D(cam);

        // Единый шрифт и чистые кнопки без постоянных рамок
        UIFactory.ApplyUnifiedFontToAll();
        UIFactory.PolishAllButtonsInScene();

        AssetDatabase.SaveAssets();
        var scene = EditorSceneManager.GetActiveScene();
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("[Detective] Сцена собрана: " + scene.path);
        CaseValidatorMenu.ValidateAndLog(gm.Cases);
    }

    [MenuItem("Detective/Revert Models, Lighting & Menu (Preserve Custom Models)")]
    [MenuItem("Detective/Upgrade Scene Atmosphere & Props (Preserve Custom Models)")]
    public static void UpgradeSceneAtmosphereAndProps()
    {
        cache.Clear();
        clothRenderers.Clear();

        DetectiveUISpriteGenerator.GenerateAll();
        EnsureSpritesImported();
        ConfigureSkinOnFactory();
        DetectiveCaseAssetMenu.SyncAssets();

        var gm = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
        var prefabs = BuildEvidencePrefabs();
        if (gm != null)
        {
            AssignCaseAssets(gm);
            LinkEvidencePrefabs(gm.Cases, prefabs);
        }
        else
        {
            var caseList = new List<CaseData>();
            foreach (var guid in AssetDatabase.FindAssets("t:CaseData", new[] { "Assets/Detective/Cases" }))
                caseList.Add(AssetDatabase.LoadAssetAtPath<CaseData>(AssetDatabase.GUIDToAssetPath(guid)));
            LinkEvidencePrefabs(caseList, prefabs);
        }

        // Обновляем стилизованные объекты в существующем DeskScene без перезаписи новых FBX-моделей напарника
        var deskScene = GameObject.Find("DeskScene");
        if (deskScene != null)
        {
            var ds = deskScene.transform;

            var folder = ds.Find("CaseFolder");
            if (folder != null && GameObject.Find("folder") == null)
            {
                StylizedPropsBuilder.BuildCaseFolder(folder, M);
                RefreshBoxCollider(folder);
            }

            var papers = ds.Find("OldNewspapers");
            if (papers != null) { StylizedPropsBuilder.BuildOldNewspapers(papers, M); RefreshBoxCollider(papers); }

            var phone = ds.Find("Phone");
            if (phone != null && GameObject.Find("phone") == null)
            {
                StylizedPropsBuilder.BuildPhone(phone, M);
                RefreshBoxCollider(phone);
                var dial = phone.GetComponent<RotaryDialAnimator>();
                if (dial == null) dial = phone.gameObject.AddComponent<RotaryDialAnimator>();
                dial.EnsureSetup();
            }

            var notebook = ds.Find("Notebook");
            if (notebook != null && GameObject.Find("blocknote") == null)
            {
                StylizedPropsBuilder.BuildNotebook(notebook, M);
                RefreshBoxCollider(notebook);
            }

            var archive = ds.Find("ArchiveCabinets");
            if (archive != null && GameObject.Find("archive") == null)
            {
                StylizedPropsBuilder.BuildArchiveCabinets(archive, M);
                RefreshBoxCollider(archive);
                var cabAnim = archive.GetComponent<ArchiveCabinetAnimator>();
                if (cabAnim == null) cabAnim = archive.gameObject.AddComponent<ArchiveCabinetAnimator>();
                cabAnim.drawers = null;
                cabAnim.EnsureSetup();
            }

            var lamp = ds.Find("Lamp");
            if (lamp != null && GameObject.Find("lamp") == null)
            {
                StylizedPropsBuilder.BuildDeskLamp(lamp, out lampShadeRef, out lampBulbRef, M);
                var lightTr = lamp.Find("LampLight");
                if (lightTr != null) deskLampLightRef = lightTr.GetComponent<Light>();
                var spotTr = lamp.Find("InterrogationSpotLight");
                if (spotTr != null) interrogationSpotLightRef = spotTr.GetComponent<Light>();
            }

            var seat = ds.Find("SuspectSeat");
            if (seat != null)
            {
                if (GameObject.Find("chair") == null)
                {
                    var chair = seat.Find("Chair");
                    if (chair == null)
                    {
                        var chairGo = new GameObject("Chair");
                        chairGo.transform.SetParent(seat, false);
                        chair = chairGo.transform;
                    }
                    else
                    {
                        var oldRend = chair.GetComponent<Renderer>();
                        if (oldRend != null) Object.DestroyImmediate(oldRend);
                        var mf = chair.GetComponent<MeshFilter>();
                        if (mf != null) Object.DestroyImmediate(mf);
                        var col = chair.GetComponent<Collider>();
                        if (col != null) Object.DestroyImmediate(col);
                        chair.localPosition = Vector3.zero;
                        chair.localScale = Vector3.one;
                    }
                    StylizedPropsBuilder.BuildInterrogationChair(chair, Wood, DarkWood, M);
                    RefreshBoxCollider(chair);
                    var chairInteract = chair.GetComponent<DeskInteractable>();
                    if (chairInteract == null) chairInteract = chair.gameObject.AddComponent<DeskInteractable>();
                    chairInteract.kind = DeskKind.InterrogationChair;
                    chairInteract.displayName = "Стул для допроса";
                    chairInteract.screen = GameScreen.Desk;
                    chairInteract.RefreshBaseTransform();
                }

                var fig = seat.Find("SuspectFigure");
                if (fig != null)
                {
                    List<Renderer> cList;
                    Renderer hr;
                    StylizedPropsBuilder.BuildSeatedSuspect(fig, M("SuspectCloth", new Color(0.4f, 0.4f, 0.45f)), M("Skin", new Color(0.85f, 0.67f, 0.55f)), out cList, out hr, M);
                    clothRenderers.Clear();
                    clothRenderers.AddRange(cList);
                    headRenderer = hr;
                    figureRoot = fig.gameObject;
                }
            }

            // Удаляем временные пропсы и лишний свет от предыдущего патча (сохраняя пользовательские FBX)
            string[] tempObjectsToRemove =
            {
                "TeaMug", "DeskStampSet", "WallClock",
                "DeskWarmBounce", "BoardFillLight", "ArchiveFillLight",
                "CabinetReflectionProbe", "CoolRimLight", "LampDustMotes"
            };
            foreach (var extraName in tempObjectsToRemove)
            {
                var found = GameObject.Find(extraName);
                if (found != null) Object.DestroyImmediate(found);
            }

            var clObj = ds.Find("CeilingLight");
            if (clObj != null) ceilingLightRef = clObj.GetComponent<Light>();

            EnsureNightStartAndFanControllers(ds);
            ConfigureOfficeAtmosphere(ds);
        }

        var screens = Object.FindFirstObjectByType<ScreenManager>(FindObjectsInactive.Include);
        if (screens != null)
        {
            ScreenManager.ApplyRecommendedAnchors(screens);
            if (screens.cam != null)
            {
                screens.cam.fieldOfView = screens.defaultFov;
                EditorUtility.SetDirty(screens.cam.gameObject);
            }
            if (screens.deskAnchor != null) EditorUtility.SetDirty(screens.deskAnchor);
            if (screens.interrogationAnchor != null) EditorUtility.SetDirty(screens.interrogationAnchor);
            if (screens.interrogationCloseAnchor != null) EditorUtility.SetDirty(screens.interrogationCloseAnchor);
            if (screens.phoneAnchor != null) EditorUtility.SetDirty(screens.phoneAnchor);
            if (screens.boardAnchor != null) EditorUtility.SetDirty(screens.boardAnchor);
            if (screens.archiveAnchor != null) EditorUtility.SetDirty(screens.archiveAnchor);
            EditorUtility.SetDirty(screens);
        }

        var magTool = GameObject.Find("MagnifierTool");
        if (magTool != null) StylizedPropsBuilder.BuildMagnifierTool(magTool.transform, M);
        var uvToolObj = GameObject.Find("UVLampTool");
        if (uvToolObj != null) StylizedPropsBuilder.BuildUVLampTool(uvToolObj.transform, M);

        var ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
        if (ui != null)
        {
            AssignSkinToUIManager(ui);
            ConfigureSkinOnFactory();
            if (ui.interrogation != null)
            {
                if (clothRenderers.Count > 0) ui.interrogation.clothRenderers = clothRenderers.ToArray();
                if (headRenderer != null) ui.interrogation.headRenderer = headRenderer;
                if (interrogationSpotLightRef != null) ui.interrogation.interrogationSpotLight = interrogationSpotLightRef;
                if (ceilingLightRef != null) ui.interrogation.ceilingLight = ceilingLightRef;
                if (ui.interrogation.sessionRoot != null && ui.interrogation.refusalStampRoot == null)
                    ui.interrogation.refusalStampRoot = InterrogationScreen.CreateRefusalStamp(ui.interrogation.sessionRoot.transform, out ui.interrogation.refusalStampGroup);
                EditorUtility.SetDirty(ui.interrogation);
            }
            if (ui.mainMenu != null)
            {
                ui.mainMenu.menuBoardSprite = LoadSprite("MainMenu_Board.png");
                ui.mainMenu.SyncEditorSetup();
                EditorUtility.SetDirty(ui.mainMenu);
            }
            if (ui.casePanel != null && ui.casePanel.verdictButton != null)
            {
                ui.casePanel.verdictButton.gameObject.SetActive(false);
                EditorUtility.SetDirty(ui.casePanel.verdictButton.gameObject);
            }
            if (ui.verdictPanel != null && ui.verdictPanel.confirmButton != null && ui.verdictPanel.acquitButton == null)
            {
                var p = ui.verdictPanel.confirmButton.transform.parent;
                if (ui.verdictPanel.summaryText != null)
                    UIFactory.Place(ui.verdictPanel.summaryText.rectTransform, 0f, 0f, 0.50f, 0.115f);
                var ct = ui.verdictPanel.confirmButton.GetComponentInChildren<TMP_Text>(true);
                if (ct != null) ct.text = "Штамп: «ВИНОВЕН»";
                UIFactory.Place((RectTransform)ui.verdictPanel.confirmButton.transform, 0.76f, 0f, 1f, 0.115f);
                ui.verdictPanel.acquitButton = UIFactory.MakeButton("AcquitButton", p, "Штамп: «ОПРАВДАТЬ»", 0.515f, 0f, 0.745f, 0.115f, 22);
                EditorUtility.SetDirty(ui.verdictPanel);
            }
            ui.RemoveQuickVerdictButton();
            ui.EnsureCornerControls();
            UIFactory.InitUnifiedFont(gm != null && gm.Config != null ? gm.Config.uiFont : null);
            UIFactory.ApplyUnifiedFontToAll();
            UIFactory.PolishAllButtonsInScene();
            UIFactory.SanitizeAllCanvasRaycastsAndButtons();
            EditorUtility.SetDirty(ui);
        }

        AssetDatabase.SaveAssets();
        if (AssetDatabase.IsValidFolder("Assets/Detective/Generated"))
            AssetDatabase.DeleteAsset("Assets/Detective/Generated");
        DetectiveProjectSynchronizer.ApplyAllFixesAndSave();
        Debug.Log("[Detective] Модели, свет и меню возвращены к прежней версии; дождь, часы и анимации пропсов настроены.");
    }

    static void EnsureNightStartAndFanControllers(Transform deskScene)
    {
        var rainHost = GameObject.Find("window");
        if (rainHost == null && deskScene != null) rainHost = deskScene.gameObject;
        if (rainHost != null)
        {
            var existingRain = Object.FindFirstObjectByType<WindowRainEffect>(FindObjectsInactive.Include);
            if (existingRain == null)
            {
                var rGo = new GameObject("WindowRainEffect");
                rGo.transform.SetParent(rainHost.transform, false);
                existingRain = rGo.AddComponent<WindowRainEffect>();
            }
            existingRain.EnsureSetup();
            EditorUtility.SetDirty(existingRain);
        }

        var clockHost = GameObject.Find("clock");
        if (clockHost == null && deskScene != null) clockHost = deskScene.gameObject;
        if (clockHost != null)
        {
            var wc = Object.FindFirstObjectByType<WallClockController>(FindObjectsInactive.Include);
            if (wc == null) wc = clockHost.AddComponent<WallClockController>();
            wc.AutoBindHands();
            EditorUtility.SetDirty(wc);
        }

        if (deskScene != null && GameObject.Find("fan") == null && deskScene.Find("DeskFan") == null)
        {
            var fan = new GameObject("DeskFan");
            fan.transform.SetParent(deskScene, false);
            fan.transform.localPosition = V(-1.62f, DeskTop, 0.34f);
            fan.AddComponent<DeskFanAnimator>();
        }
    }

    static OfficeAtmosphere ConfigureOfficeAtmosphere(Transform deskScene)
    {
        var atmo = deskScene.GetComponent<OfficeAtmosphere>();
        if (atmo == null) atmo = deskScene.gameObject.AddComponent<OfficeAtmosphere>();

        atmo.deskLampLight = deskLampLightRef;
        atmo.lampShadeRenderer = lampShadeRef;
        atmo.lampBulbRenderer = lampBulbRef;
        atmo.ceilingLight = ceilingLightRef;

        var dir = GameObject.Find("Directional Light");
        if (dir != null) atmo.directionalLight = dir.GetComponent<Light>();

        // Подключаем/обновляем существующий Global Volume и его профиль
        var vol = Object.FindFirstObjectByType<Volume>(FindObjectsInactive.Include);
        if (vol == null)
        {
            var volGo = new GameObject("Global Volume");
            vol = volGo.AddComponent<Volume>();
        }
        var profile = AssetDatabase.LoadAssetAtPath<VolumeProfile>("Assets/Settings/SampleSceneProfile.asset");
        if (profile != null)
        {
            vol.sharedProfile = profile;
            EditorUtility.SetDirty(profile);
        }
        atmo.globalVolume = vol;
        atmo.ApplyAtmosphericSetup();
        if (vol.sharedProfile != null) EditorUtility.SetDirty(vol.sharedProfile);
        EditorUtility.SetDirty(atmo);
        return atmo;
    }

    static void RefreshBoxCollider(Transform root)
    {
        var box = root.GetComponent<BoxCollider>();
        if (box == null) box = root.gameObject.AddComponent<BoxCollider>();
        var renderers = root.GetComponentsInChildren<Renderer>(true);
        Bounds bounds = default(Bounds);
        bool any = false;
        foreach (var r in renderers)
        {
            if (r == null || r is ParticleSystemRenderer) continue;
            if (!any) { bounds = r.bounds; any = true; }
            else bounds.Encapsulate(r.bounds);
        }
        if (!any) return;
        var s = root.lossyScale;
        box.center = root.InverseTransformPoint(bounds.center);
        box.size = new Vector3(
            bounds.size.x / Mathf.Max(0.001f, Mathf.Abs(s.x)),
            bounds.size.y / Mathf.Max(0.001f, Mathf.Abs(s.y)),
            bounds.size.z / Mathf.Max(0.001f, Mathf.Abs(s.z)));
    }

    static void ConfigureSkinOnFactory()
    {
        UIFactory.ConfigureSkin(
            LoadGenSprite("UI_Btn_Normal.png"),
            LoadGenSprite("UI_Btn_Framed.png"),
            LoadGenSprite("UI_Btn_Danger.png"),
            LoadGenSprite("UI_Panel_Dark.png"),
            LoadGenSprite("UI_Box_Dark.png"),
            LoadGenSprite("UI_Paper_Vintage.png"));
    }

    static void AssignSkinToUIManager(UIManager ui)
    {
        ui.skinBtnNormal = LoadGenSprite("UI_Btn_Normal.png");
        ui.skinBtnFramed = LoadGenSprite("UI_Btn_Framed.png");
        ui.skinBtnDanger = LoadGenSprite("UI_Btn_Danger.png");
        ui.skinPanelDark = LoadGenSprite("UI_Panel_Dark.png");
        ui.skinBoxDark = LoadGenSprite("UI_Box_Dark.png");
        ui.skinPaperVintage = LoadGenSprite("UI_Paper_Vintage.png");
    }

    static void EnsureSpritesImported()
    {
        if (!AssetDatabase.IsValidFolder(SpriteDir)) return;
        foreach (var guid in AssetDatabase.FindAssets("t:Texture2D", new[] { SpriteDir }))
        {
            string path = AssetDatabase.GUIDToAssetPath(guid);
            var importer = AssetImporter.GetAtPath(path) as TextureImporter;
            if (importer == null) continue;
            bool isGen = path.StartsWith(GenSpriteDir + "/");
            bool needsReimport = importer.textureType != TextureImporterType.Sprite ||
                                 importer.spriteImportMode != SpriteImportMode.Single ||
                                 (isGen && importer.spriteBorder != new Vector4(24, 24, 24, 24));
            if (needsReimport)
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                if (isGen) importer.spriteBorder = new Vector4(24, 24, 24, 24);
                importer.SaveAndReimport();
            }
        }
    }

    static Sprite LoadSprite(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(SpriteDir + "/" + fileName);
    }

    static Sprite LoadGenSprite(string fileName)
    {
        return AssetDatabase.LoadAssetAtPath<Sprite>(GenSpriteDir + "/" + fileName);
    }

    static void AssignCaseAssets(GameManager gm)
    {
        const string dir = "Assets/Detective/Cases";
        if (!AssetDatabase.IsValidFolder(dir))
        {
            gm.SetCases(null);
            return;
        }
        var paths = new List<string>();
        foreach (var guid in AssetDatabase.FindAssets("t:CaseData", new[] { dir }))
            paths.Add(AssetDatabase.GUIDToAssetPath(guid));
        paths.Sort(System.StringComparer.Ordinal);
        var loaded = new List<CaseData>();
        foreach (var path in paths)
        {
            var data = AssetDatabase.LoadAssetAtPath<CaseData>(path);
            if (data != null) loaded.Add(data);
        }
        gm.SetCases(loaded);
        Debug.Log("[Detective] Подключено ассетов дел: " + gm.Cases.Count);
    }

    // ------------------------------------------------------------------ materials

    static Material M(string name, Color color, float smoothness = 0.15f, bool transparent = false, bool emissive = false)
    {
        Material m;
        if (cache.TryGetValue(name, out m) && m != null) return m;
        if (!AssetDatabase.IsValidFolder(RootDir)) AssetDatabase.CreateFolder("Assets", "Detective");
        if (!AssetDatabase.IsValidFolder(MatDir)) AssetDatabase.CreateFolder(RootDir, "Materials");
        string path = MatDir + "/" + name + ".mat";
        m = AssetDatabase.LoadAssetAtPath<Material>(path);
        if (m == null)
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit");
            if (shader == null) shader = Shader.Find("Standard");
            m = new Material(shader);
            AssetDatabase.CreateAsset(m, path);
        }
        m.color = color;
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (transparent && m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1);
            m.SetFloat("_Blend", 0);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 1.6f);
            m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.RealtimeEmissive;
        }
        EditorUtility.SetDirty(m);
        cache[name] = m;
        return m;
    }

    static Material Wood { get { return M("Wood", new Color(0.36f, 0.22f, 0.12f), 0.3f); } }
    static Material DarkWood { get { return M("DarkWood", new Color(0.2f, 0.12f, 0.07f), 0.3f); } }
    static Material White { get { return M("Paper", new Color(0.93f, 0.91f, 0.85f)); } }
    static Material Black { get { return M("Black", new Color(0.06f, 0.06f, 0.07f), 0.5f); } }
    static Material Steel { get { return M("Steel", new Color(0.58f, 0.6f, 0.63f), 0.75f); } }

    // ------------------------------------------------------------------ primitives

    static GameObject P(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Vector3 euler = default(Vector3))
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = euler;
        go.GetComponent<Renderer>().sharedMaterial = mat;
        if (!collider) Object.DestroyImmediate(go.GetComponent<Collider>());
        return go;
    }

    static GameObject Cube(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false, Vector3 euler = default(Vector3))
    {
        return P(PrimitiveType.Cube, name, parent, pos, scale, mat, collider, euler);
    }

    static GameObject Sphere(string name, Transform parent, Vector3 pos, Vector3 scale, Material mat, bool collider = false)
    {
        var go = P(PrimitiveType.Sphere, name, parent, pos, scale, mat, collider);
        bool uniform = Mathf.Approximately(scale.x, scale.y) && Mathf.Approximately(scale.y, scale.z);
        if (collider && !uniform)
        {
            Object.DestroyImmediate(go.GetComponent<Collider>());
            go.AddComponent<BoxCollider>();
        }
        return go;
    }

    static Vector3 V(float x, float y, float z) { return new Vector3(x, y, z); }

    static Transform Group(string name, Transform parent, Vector3 pos)
    {
        var t = new GameObject(name).transform;
        t.SetParent(parent, false);
        t.localPosition = pos;
        return t;
    }

    static DeskInteractable MakeInteractable(Transform root, DeskKind kind, string displayName, GameScreen screen = GameScreen.Desk, float yaw = 0)
    {
        RefreshBoxCollider(root);
        var item = root.gameObject.AddComponent<DeskInteractable>();
        item.kind = kind;
        item.displayName = displayName;
        item.screen = screen;
        root.localEulerAngles = new Vector3(0, yaw, 0);
        return item;
    }

    static void Sign(string name, Transform parent, string text, Vector3 pos, Vector3 euler, float fontSize, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var t = go.AddComponent<TextMeshPro>();
        UIFactory.ApplyUnifiedFont(t);
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = TextAlignmentOptions.Center;
        t.color = color;
        t.rectTransform.sizeDelta = new Vector2(4, 1);
        go.transform.localPosition = pos;
        go.transform.localEulerAngles = euler;
    }

    // ------------------------------------------------------------------ camera and screens

    static Camera BuildCamera()
    {
        var cam = Camera.main;
        if (cam == null)
        {
            var go = new GameObject("Main Camera");
            go.tag = "MainCamera";
            cam = go.AddComponent<Camera>();
            go.AddComponent<AudioListener>();
        }
        cam.transform.position = new Vector3(0, 2.22f, -2.45f);
        cam.transform.eulerAngles = new Vector3(24, 0, 0);
        cam.fieldOfView = 58f;
        cam.nearClipPlane = 0.1f;
        cam.clearFlags = CameraClearFlags.SolidColor;
        cam.backgroundColor = new Color(0.05f, 0.05f, 0.06f);
        var ray = cam.GetComponent<DeskRaycaster>();
        if (ray == null) ray = cam.gameObject.AddComponent<DeskRaycaster>();
        ray.cam = cam;
        if (cam.GetComponent<CameraShaker>() == null) cam.gameObject.AddComponent<CameraShaker>();
        EditorUtility.SetDirty(cam.gameObject);
        return cam;
    }

    static void BuildAnchors(ScreenManager screens, Camera cam)
    {
        var root = new GameObject("ScreenAnchors").transform;
        screens.cam = cam;
        screens.deskAnchor = Anchor(root, "DeskAnchor", V(0f, 2.22f, -2.45f), V(24f, 0f, 0f));
        screens.interrogationAnchor = Anchor(root, "InterrogationAnchor", V(0f, 1.72f, -1.05f), V(10f, 0f, 0f));
        screens.interrogationCloseAnchor = Anchor(root, "InterrogationCloseAnchor", V(0f, 1.62f, -0.35f), V(7f, 0f, 0f));
        screens.phoneAnchor = Anchor(root, "PhoneAnchor", V(1.18f, 1.68f, -0.82f), V(40f, 22f, 0f));
        screens.boardAnchor = Anchor(root, "BoardAnchor", V(1.25f, 1.68f, -0.20f), V(0f, 90f, 0f));
        screens.archiveAnchor = Anchor(root, "ArchiveAnchor", V(-1.15f, 1.52f, -0.20f), V(4f, -90f, 0f));
        ScreenManager.ApplyRecommendedAnchors(screens);
    }

    static Transform Anchor(Transform parent, string name, Vector3 pos, Vector3 euler)
    {
        var t = Group(name, parent, pos);
        t.localEulerAngles = euler;
        return t;
    }

    // ------------------------------------------------------------------ room

    static Transform BuildRoom()
    {
        var root = new GameObject("DeskScene").transform;
        var wall = M("Wall", new Color(0.24f, 0.3f, 0.27f));

        Cube("Floor", root, V(0, -0.05f, -0.5f), V(9.4f, 0.1f, 8), M("Floor", new Color(0.16f, 0.13f, 0.11f)));
        Cube("WallBack", root, V(0, 2, 3.2f), V(9.4f, 6, 0.2f), wall);
        Cube("WallLeft", root, V(-4.6f, 2, -0.5f), V(0.2f, 6, 8), wall);
        Cube("WallRight", root, V(4.6f, 2, -0.5f), V(0.2f, 6, 8), wall);

        var ceiling = new GameObject("CeilingLight");
        ceiling.transform.SetParent(root, false);
        ceiling.transform.localPosition = V(0f, 3.6f, 0.2f);
        var cl = ceiling.AddComponent<Light>();
        cl.type = LightType.Point;
        cl.color = new Color(1f, 0.94f, 0.84f);
        cl.range = 12f;
        cl.intensity = 14f;
        cl.shadows = LightShadows.None;
        ceilingLightRef = cl;

        Cube("Desk", root, V(0, DeskTop / 2, 0), V(4.4f, DeskTop, 2.3f), Wood, true);

        var lamp = Group("Lamp", root, V(-1.85f, DeskTop, 0.8f));
        StylizedPropsBuilder.BuildDeskLamp(lamp, out lampShadeRef, out lampBulbRef, M);
        var lightGo = new GameObject("LampLight");
        lightGo.transform.SetParent(lamp, false);
        lightGo.transform.localPosition = V(0.5f, 0.75f, -0.4f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.82f, 0.52f);
        light.range = 5.5f;
        light.intensity = 8.0f;
        light.shadows = LightShadows.None;
        deskLampLightRef = light;

        var spotGo = new GameObject("InterrogationSpotLight");
        spotGo.transform.SetParent(lamp, false);
        spotGo.transform.localPosition = V(0.45f, 1.05f, -0.15f);
        spotGo.transform.LookAt(V(0f, 1.25f, 1.85f));
        var spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(1f, 0.85f, 0.60f);
        spot.spotAngle = 42f;
        spot.innerSpotAngle = 22f;
        spot.range = 7.0f;
        spot.intensity = 0f;
        interrogationSpotLightRef = spot;

        var folder = Group("CaseFolder", root, V(-1.3f, DeskTop, 0.0f));
        StylizedPropsBuilder.BuildCaseFolder(folder, M);
        MakeInteractable(folder, DeskKind.CaseFolder, "Папка с делом", GameScreen.Desk, 14);

        var slotPositions = new[]
        {
            V(-0.62f, DeskTop, 0.52f),
            V(-0.02f, DeskTop, 0.54f),
            V(0.58f, DeskTop, 0.50f),
            V(1.14f, DeskTop, 0.42f)
        };
        for (int i = 0; i < slotPositions.Length; i++)
        {
            var slot = Group("EvidenceSlot" + (i + 1), root, slotPositions[i]);
            var item = slot.gameObject.AddComponent<DeskInteractable>();
            item.kind = DeskKind.Evidence;
            item.displayName = "Улика";
            item.screen = GameScreen.Desk;
            evidenceSlots.Add(item);
        }

        var papers = Group("OldNewspapers", root, V(-1.35f, DeskTop, -0.58f));
        StylizedPropsBuilder.BuildOldNewspapers(papers, M);
        oldNewspapersProp = MakeInteractable(papers, DeskKind.OldNewspapers, "Подшивка «Зареченской правды»", GameScreen.Desk, -8);
        papers.gameObject.SetActive(false);

        var phone = Group("Phone", root, V(1.55f, DeskTop, -0.08f));
        StylizedPropsBuilder.BuildPhone(phone, M);
        MakeInteractable(phone, DeskKind.Phone, "Телефон", GameScreen.Desk, -12);
        phone.gameObject.AddComponent<RotaryDialAnimator>().EnsureSetup();

        var notebook = Group("Notebook", root, V(-0.25f, DeskTop, -0.62f));
        StylizedPropsBuilder.BuildNotebook(notebook, M);
        MakeInteractable(notebook, DeskKind.Notebook, "Блокнот", GameScreen.Desk, 6);

        EnsureNightStartAndFanControllers(root);

        var seat = Group("SuspectSeat", root, V(0, 0, 1.85f));
        var chair = Group("Chair", seat, Vector3.zero);
        StylizedPropsBuilder.BuildInterrogationChair(chair, Wood, DarkWood, M);
        RefreshBoxCollider(chair);
        var chairInteract = chair.gameObject.AddComponent<DeskInteractable>();
        chairInteract.kind = DeskKind.InterrogationChair;
        chairInteract.displayName = "Стул для допроса";
        chairInteract.screen = GameScreen.Desk;
        chairInteract.RefreshBaseTransform();

        var figure = Group("SuspectFigure", seat, Vector3.zero);
        StylizedPropsBuilder.BuildSeatedSuspect(figure, M("SuspectCloth", new Color(0.4f, 0.4f, 0.45f)), M("Skin", new Color(0.85f, 0.67f, 0.55f)), out var suspectClothList, out headRenderer, M);
        clothRenderers.Clear();
        clothRenderers.AddRange(suspectClothList);
        figure.gameObject.SetActive(false);
        figureRoot = figure.gameObject;

        escortLeftRef = BuildEscort("EscortLeft", seat);
        escortRightRef = BuildEscort("EscortRight", seat);

        var archive = Group("ArchiveCabinets", root, V(-4.15f, 0, -0.2f));
        StylizedPropsBuilder.BuildArchiveCabinets(archive, M);
        MakeInteractable(archive, DeskKind.Archive, "Архив: поднять похожее дело", GameScreen.Archive);
        archive.gameObject.AddComponent<ArchiveCabinetAnimator>().EnsureSetup();
        Sign("ArchiveSign", root, "АРХИВ", V(-4.48f, 2.2f, -0.2f), V(0, -90, 0), 2.4f, new Color(0.9f, 0.9f, 0.9f));

        var frameRoot = Group("BoardFrame", root, V(4.47f, 1.7f, -0.2f));
        Cube("Top", frameRoot, V(-0.02f, 0.98f, 0), V(0.08f, 0.08f, 3.44f), Wood);
        Cube("Bottom", frameRoot, V(-0.02f, -0.98f, 0), V(0.08f, 0.08f, 3.44f), Wood);
        Cube("Left", frameRoot, V(-0.02f, 0, -1.68f), V(0.08f, 2.0f, 0.08f), Wood);
        Cube("Right", frameRoot, V(-0.02f, 0, 1.68f), V(0.08f, 2.0f, 0.08f), Wood);
        return root;
    }

    static Transform BuildEscort(string name, Transform seat)
    {
        var esc = Group(name, seat, Vector3.zero);
        var coat = M("EscortCoat", new Color(0.11f, 0.14f, 0.19f), 0.25f);
        var cap = M("EscortCap", new Color(0.08f, 0.10f, 0.14f), 0.35f);
        var skin = M("EscortSkin", new Color(0.62f, 0.50f, 0.43f), 0.15f);
        Cube("Greatcoat", esc, V(0, 0.98f, 0), V(0.56f, 0.96f, 0.30f), coat);
        Sphere("Head", esc, V(0, 1.66f, 0), V(0.32f, 0.34f, 0.32f), skin);
        Cube("Cap", esc, V(0, 1.84f, -0.02f), V(0.35f, 0.10f, 0.36f), cap);
        esc.gameObject.SetActive(false);
        return esc;
    }

    // ------------------------------------------------------------------ evidence models

    static Transform BuildModel(string id, Transform parent, bool stage)
    {
        return StylizedPropsBuilder.BuildEvidenceModel(id, parent, stage, M);
    }

    const string PrefabDir = "Assets/Detective/Prefabs/Evidence";
    static readonly string[] ModelIds = { "showcase", "footprint", "card", "canister", "invoice", "padlock", "headlight", "waybill", "watch" };

    static Dictionary<string, GameObject> BuildEvidencePrefabs()
    {
        EnsureFolder(PrefabDir);
        var map = new Dictionary<string, GameObject>();
        foreach (var id in ModelIds)
        {
            var temp = BuildModel(id, null, true);
            map[id] = PrefabUtility.SaveAsPrefabAsset(temp.gameObject, PrefabDir + "/" + id + ".prefab");
            Object.DestroyImmediate(temp.gameObject);
        }
        return map;
    }

    static void LinkEvidencePrefabs(IReadOnlyList<CaseData> cases, Dictionary<string, GameObject> prefabs)
    {
        foreach (var c in cases)
        {
            if (!EditorUtility.IsPersistent(c)) continue;
            bool changed = false;
            foreach (var ev in c.Evidence)
            {
                GameObject generated;
                if (string.IsNullOrEmpty(ev.modelId) || !prefabs.TryGetValue(ev.modelId, out generated)) continue;
                bool custom = ev.modelPrefab != null && !AssetDatabase.GetAssetPath(ev.modelPrefab).StartsWith(PrefabDir);
                if (custom || ev.modelPrefab == generated) continue;
                ev.modelPrefab = generated;
                changed = true;
            }
            if (changed) EditorUtility.SetDirty(c);
        }
    }

    const string ConfigPath = "Assets/Detective/Config/GameConfig.asset";

    static void AssignGameConfig(GameManager gm)
    {
        var config = AssetDatabase.LoadAssetAtPath<GameConfig>(ConfigPath);
        if (config == null)
        {
            EnsureFolder("Assets/Detective/Config");
            config = GameConfig.CreateDefault();
            config.name = "GameConfig";
            AssetDatabase.CreateAsset(config, ConfigPath);
        }
        var so = new SerializedObject(gm);
        so.FindProperty("config").objectReferenceValue = config;
        so.ApplyModifiedPropertiesWithoutUndo();
    }

    static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;
        int slash = path.LastIndexOf('/');
        EnsureFolder(path.Substring(0, slash));
        AssetDatabase.CreateFolder(path.Substring(0, slash), path.Substring(slash + 1));
    }

    static void BuildStage(out Transform pivot, out Camera inspectCamera)
    {
        var stage = new GameObject("InspectionStage").transform;
        stage.position = new Vector3(0, -50, 0);
        pivot = Group("Pivot", stage, Vector3.zero);

        var camGo = new GameObject("InspectCamera");
        camGo.transform.SetParent(stage, false);
        camGo.transform.localPosition = new Vector3(0, 1.2f, -2.3f);
        camGo.transform.LookAt(stage.position);
        inspectCamera = camGo.AddComponent<Camera>();
        inspectCamera.clearFlags = CameraClearFlags.SolidColor;
        inspectCamera.backgroundColor = new Color(0.09f, 0.09f, 0.11f);
        inspectCamera.fieldOfView = 48;
        inspectCamera.nearClipPlane = 0.1f;
        inspectCamera.farClipPlane = 20;
        inspectCamera.enabled = false;

        var lightGo = new GameObject("StageLight");
        lightGo.transform.SetParent(stage, false);
        lightGo.transform.localPosition = new Vector3(-1.2f, 1.6f, -1.6f);
        var light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.range = 8;
        light.intensity = 10;
        light.color = new Color(1f, 0.95f, 0.85f);

        BuildTools(stage);
        IsolateStageLighting(stage, inspectCamera, light);
    }

    const string InspectionLayer = "Inspection";

    static void IsolateStageLighting(Transform stage, Camera inspectCamera, Light stageLight)
    {
        int layer = EnsureLayer(InspectionLayer);
        if (layer < 0) return;
        int mask = 1 << layer;
        foreach (var t in stage.GetComponentsInChildren<Transform>(true)) t.gameObject.layer = layer;
        inspectCamera.cullingMask = mask;
        stageLight.cullingMask = mask;
        uvLight.cullingMask = mask;

        var main = Camera.main;
        if (main != null) main.cullingMask &= ~mask;
        foreach (var l in Object.FindObjectsByType<Light>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (l.transform.IsChildOf(stage)) continue;
            l.cullingMask &= ~mask;
            EditorUtility.SetDirty(l);
        }
    }

    static int EnsureLayer(string name)
    {
        int existing = LayerMask.NameToLayer(name);
        if (existing >= 0) return existing;
        var tagManager = new SerializedObject(AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TagManager.asset")[0]);
        var layers = tagManager.FindProperty("layers");
        for (int i = 8; i < layers.arraySize; i++)
        {
            var p = layers.GetArrayElementAtIndex(i);
            if (!string.IsNullOrEmpty(p.stringValue)) continue;
            p.stringValue = name;
            tagManager.ApplyModifiedPropertiesWithoutUndo();
            return i;
        }
        return -1;
    }

    static void BuildTools(Transform stage)
    {
        var magnifier = Group("MagnifierTool", stage, Vector3.zero);
        StylizedPropsBuilder.BuildMagnifierTool(magnifier, M);
        magnifier.gameObject.SetActive(false);
        magnifierTool = magnifier;

        var uv = Group("UVLampTool", stage, Vector3.zero);
        StylizedPropsBuilder.BuildUVLampTool(uv, M);
        var spotGo = new GameObject("UVLight");
        spotGo.transform.SetParent(uv, false);
        spotGo.transform.localPosition = V(0, 0, 0.1f);
        var spot = spotGo.AddComponent<Light>();
        spot.type = LightType.Spot;
        spot.color = new Color(0.55f, 0.3f, 1f);
        spot.spotAngle = 34f;
        spot.innerSpotAngle = 22f;
        spot.range = 3.5f;
        spot.intensity = 9f;
        uv.gameObject.SetActive(false);
        uvTool = uv;
        uvLight = spot;
    }

    // ------------------------------------------------------------------ UI

    static T Window<T>(Transform canvas, string name, string title, out RectTransform body) where T : PanelBase
    {
        var dim = UIFactory.MakePanel(name, canvas, new Color(0, 0, 0, 0.45f));
        var win = UIFactory.MakeStyledPanel("Window", dim.transform, false);
        UIFactory.Place(win.rectTransform, 0.08f, 0.315f, 0.92f, 0.92f);

        var t = UIFactory.MakeText("Title", win.transform, title, 36, TextAlignmentOptions.Left, UIFactory.Accent);
        t.fontStyle = FontStyles.Bold;
        UIFactory.Place(t.rectTransform, 0, 1, 1, 1);
        t.rectTransform.offsetMin = new Vector2(32, -84);
        t.rectTransform.offsetMax = new Vector2(-280, -12);

        var close = UIFactory.MakeButton("CloseButton", win.transform, "Назад", 22);
        var crt = (RectTransform)close.transform;
        UIFactory.Place(crt, 1, 1, 1, 1);
        crt.offsetMin = new Vector2(-260, -78);
        crt.offsetMax = new Vector2(-24, -18);

        body = UIFactory.MakeRect("Body", win.transform);
        UIFactory.Pad(body, 32, 32, 32, 100);

        var panel = dim.gameObject.AddComponent<T>();
        panel.titleText = t;
        panel.closeButton = close;
        dim.gameObject.SetActive(false);
        return panel;
    }

    static void BuildUI(UIManager ui, Transform pivot, Camera inspectCamera)
    {
        var canvasGo = new GameObject("UI", typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
        canvasGo.layer = 5;
        canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        var scaler = canvasGo.GetComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920, 1080);
        scaler.matchWidthOrHeight = 0.5f;
        var canvas = canvasGo.transform;

        new GameObject("EventSystem", typeof(EventSystem), typeof(StandaloneInputModule));

        OfficeAtmosphere.CreateVignette(canvas);

        // ---- HUD
        var hint = UIFactory.MakeText("Hint", canvas, "ЛКМ - выбор  ·  ПКМ - назад", 15, TextAlignmentOptions.TopRight, UIFactory.MutedColor);
        UIFactory.Place(hint.rectTransform, 0.745f, 0.930f, 0.902f, 0.988f);

        ui.statusText = UIFactory.MakeText("Status", canvas, "", 24, TextAlignmentOptions.TopLeft, UIFactory.Accent);
        UIFactory.Place(ui.statusText.rectTransform, 0.012f, 0.855f, 0.22f, 0.985f);

        // ---- Навигация со спрайтами из архива
        var nav = UIFactory.MakeRect("Nav", canvas);
        UIFactory.Place(nav, 0.225f, 0.922f, 0.680f, 0.988f);
        var navLayout = nav.gameObject.AddComponent<HorizontalLayoutGroup>();
        navLayout.spacing = 10;
        navLayout.childControlWidth = true;
        navLayout.childControlHeight = true;
        navLayout.childForceExpandWidth = true;
        navLayout.childForceExpandHeight = true;

        var menuNormal = LoadSprite("Nav_Menu_Normal.png");
        var menuSelected = LoadSprite("Nav_Menu_Selected.png");
        ui.menuNormalSprite = menuNormal;
        ui.menuSelectedSprite = menuSelected;
        ui.menuButton = UIFactory.MakeSpriteButton("Menu", nav, menuNormal, menuSelected, "Меню", 24);

        var navLabels = new[] { "Стол", "Допрос", "Доска", "Архив" };
        var navNormFiles = new[] { "Nav_Desk_Normal.png", "Nav_Interrogation_Normal.png", "Nav_Board_Normal.png", "Nav_Archive_Normal.png" };
        var navSelFiles = new[] { "Nav_Desk_Selected.png", "Nav_Interrogation_Selected.png", "Nav_Board_Selected.png", "Nav_Archive_Selected.png" };

        ui.navButtons = new Button[navLabels.Length];
        ui.navNormalSprites = new Sprite[navLabels.Length];
        ui.navSelectedSprites = new Sprite[navLabels.Length];
        for (int i = 0; i < navLabels.Length; i++)
        {
            var nSp = LoadSprite(navNormFiles[i]);
            var sSp = LoadSprite(navSelFiles[i]);
            ui.navNormalSprites[i] = nSp;
            ui.navSelectedSprites[i] = sSp;
            ui.navButtons[i] = UIFactory.MakeSpriteButton("Nav" + i, nav, nSp, sSp, navLabels[i], 24);
        }
        ui.navRoot = nav.gameObject;

        ui.hoverLabel = UIFactory.MakeText("HoverLabel", canvas, "", 23, TextAlignmentOptions.Center, UIFactory.Accent);
        UIFactory.Place(ui.hoverLabel.rectTransform, 0.30f, 0.022f, 0.70f, 0.096f);

        ui.interrogation = BuildInterrogationHud(canvas);
        BuildBoardHud(canvas);

        RectTransform b;

        // ---- Папка с делом
        var casePanel = Window<CasePanel>(canvas, "CasePanel", "Дело", out b);
        UIFactory.Place((RectTransform)b.parent, 0.04f, 0.035f, 0.96f, 0.915f);
        var briefingList = UIFactory.MakeScrollList("Briefing", b, 0, 0, 0.58f, 1);
        briefingList.GetComponent<VerticalLayoutGroup>().padding = new RectOffset(20, 20, 16, 16);
        casePanel.briefingText = UIFactory.AddListText(briefingList, "", UIFactory.TextColor);
        casePanel.briefingText.fontSize = 23;
        UIFactory.MakeLabel("SuspectsLabel", b, "Подозреваемые", 0.61f, 0.93f, 1, 1, 26);
        casePanel.suspectList = UIFactory.MakeScrollList("Suspects", b, 0.61f, 0.25f, 1, 0.92f);
        casePanel.interrogateButton = UIFactory.MakeButton("InterrogateButton", b, "Перейти к допросам", 0.61f, 0.125f, 1, 0.225f, 25);
        casePanel.verdictButton = UIFactory.MakeButton("VerdictButton", b, "Вынести вердикт", 0.61f, 0, 1, 0.1f, 25);
        casePanel.verdictButton.gameObject.SetActive(false);

        // ---- Улика (РОВНО 2 прибора: Лупа и УФ-фонарь, плюс Осмотр)
        var evidence = Window<EvidencePanel>(canvas, "EvidencePanel", "Улика", out b);
        UIFactory.Place((RectTransform)b.parent, 0.04f, 0.035f, 0.96f, 0.915f);
        var viewRt = UIFactory.MakeRect("View", b);
        UIFactory.Place(viewRt, 0, 0.178f, 0.62f, 1);
        evidence.view = viewRt.gameObject.AddComponent<RawImage>();
        evidence.view.color = new Color(0.08f, 0.085f, 0.105f);
        viewRt.gameObject.AddComponent<EvidenceViewport>().panel = evidence;

        var tools = UIFactory.MakeRect("Tools", b);
        UIFactory.Place(tools, 0, 0.01f, 0.62f, 0.115f);
        var toolsLayout = tools.gameObject.AddComponent<HorizontalLayoutGroup>();
        toolsLayout.spacing = 12;
        toolsLayout.childControlWidth = true;
        toolsLayout.childControlHeight = true;
        toolsLayout.childForceExpandWidth = true;
        toolsLayout.childForceExpandHeight = true;

        var magOff = LoadSprite("Tool_Magnifier_Off.png");
        var magOn = LoadSprite("Tool_Magnifier_On.png");
        var uvOff = LoadSprite("Tool_UV_Off.png");
        var uvOn = LoadSprite("Tool_UV_On.png");

        evidence.toolOffSprites = new Sprite[] { null, magOff, uvOff };
        evidence.toolOnSprites = new Sprite[] { null, magOn, uvOn };
        evidence.toolButtons = new Button[3];
        evidence.toolButtons[0] = UIFactory.MakeButton("Tool0", tools, "Осмотр", 21);
        evidence.toolButtons[1] = UIFactory.MakeSpriteButton("Tool1", tools, magOff, magOn, "Лупа", 21);
        evidence.toolButtons[2] = UIFactory.MakeSpriteButton("Tool2", tools, uvOff, uvOn, "УФ-фонарь", 21);

        evidence.descriptionText = UIFactory.MakeTextBox("Description", b, 0.65f, 0.57f, 1, 1, 23);
        evidence.hotspotText = UIFactory.MakeTextBox("Findings", b, 0.65f, 0.27f, 1, 0.54f, 23);
        evidence.transcriptButton = UIFactory.MakeButton("TranscriptBtn", b, "РАСШИФРОВКА ТЕКСТА", 0.65f, 0.145f, 1, 0.245f, 20);
        evidence.putBackButton = UIFactory.MakeButton("PutBackButton", b, "ПОЛОЖИТЬ НА СТОЛ / НАЗАД", 0.65f, 0.015f, 1, 0.12f, 20);

        evidence.inspectCamera = inspectCamera;
        evidence.magnifierTool = magnifierTool;
        evidence.uvTool = uvTool;
        evidence.uvLight = uvLight;
        evidence.stageLight = inspectCamera.transform.parent.Find("StageLight").GetComponent<Light>();
        evidence.pivot = pivot;
        evidence.hotspotMaterial = M("Hotspot", new Color(1f, 0.8f, 0.1f), 0.5f, false, true);
        evidence.hotspotFoundMaterial = M("HotspotFound", new Color(0.25f, 0.9f, 0.35f), 0.5f, false, true);

        var phone = canvasGo.AddComponent<PhonePanel>();

        // ---- Блокнот
        var notebook = Window<NotebookPanel>(canvas, "NotebookPanel", "Блокнот", out b);
        UIFactory.Place((RectTransform)b.parent, 0.04f, 0.035f, 0.96f, 0.915f);
        UIFactory.MakeLabel("FactsLabel", b, "Факты", 0, 0.91f, 0.56f, 1, 26);
        notebook.factList = UIFactory.MakeScrollList("Facts", b, 0, 0, 0.56f, 0.9f);
        UIFactory.MakeLabel("ProofsLabel", b, "Несостыковки и признания", 0.59f, 0.91f, 1, 1, 26);
        notebook.proofList = UIFactory.MakeScrollList("Proofs", b, 0.59f, 0.16f, 1, 0.9f);
        var nbHint = UIFactory.MakeText("BoardHint", b, "Связывать факты красной нитью можно на экране «Доска».", 21, TextAlignmentOptions.TopLeft, UIFactory.MutedColor);
        UIFactory.Place(nbHint.rectTransform, 0.59f, 0, 1, 0.13f);

        // ---- Архив
        var archive = Window<ArchivePanel>(canvas, "ArchivePanel", "Архив", out b);
        archive.infoText = UIFactory.MakeLabel("Karma", b, "", 0, 0.91f, 1, 1, 26);
        archive.entryList = UIFactory.MakeScrollList("Entries", b, 0, 0, 0.42f, 0.9f);
        archive.bodyText = UIFactory.MakeTextBox("Body", b, 0.45f, 0, 1, 0.9f, 25);

        // ---- Вердикт
        var verdict = Window<VerdictPanel>(canvas, "VerdictPanel", "Вердикт", out b);
        UIFactory.Place((RectTransform)b.parent, 0.04f, 0.035f, 0.96f, 0.915f);
        UIFactory.MakeLabel("WhoLabel", b, "Кто виновен?", 0, 0.93f, 0.32f, 1, 26);
        verdict.suspectList = UIFactory.MakeScrollList("Suspects", b, 0, 0.14f, 0.32f, 0.92f);
        var slots = UIFactory.MakeRect("Slots", b);
        UIFactory.Place(slots, 0.35f, 0.93f, 1, 1);
        var slotsLayout = slots.gameObject.AddComponent<HorizontalLayoutGroup>();
        slotsLayout.spacing = 10;
        slotsLayout.childControlWidth = true;
        slotsLayout.childControlHeight = true;
        slotsLayout.childForceExpandWidth = true;
        slotsLayout.childForceExpandHeight = true;
        var slotNames = new[] { "Мотив", "Доказательство" };
        verdict.slotButtons = new Button[slotNames.Length];
        for (int i = 0; i < slotNames.Length; i++)
            verdict.slotButtons[i] = UIFactory.MakeButton("Slot" + i, slots, slotNames[i], 23);
        verdict.candidateList = UIFactory.MakeScrollList("Candidates", b, 0.35f, 0.14f, 1, 0.915f);
        verdict.summaryText = UIFactory.MakeTextBox("Summary", b, 0, 0, 0.50f, 0.115f, 22);
        verdict.acquitButton = UIFactory.MakeButton("AcquitButton", b, "Штамп: «ОПРАВДАТЬ»", 0.515f, 0, 0.745f, 0.115f, 22);
        verdict.confirmButton = UIFactory.MakeButton("ConfirmButton", b, "Штамп: «ВИНОВЕН»", 0.76f, 0, 1, 0.115f, 22);

        // ---- Результат и концовка
        var result = Window<ResultPanel>(canvas, "ResultPanel", "Итог", out b);
        Object.DestroyImmediate(result.closeButton.gameObject);
        result.closeButton = null;
        UIFactory.Place((RectTransform)b.parent, 0.2f, 0.31f, 0.8f, 0.9f);
        result.titleText.fontSize = 40;
        result.titleText.rectTransform.offsetMax = new Vector2(-32, -12);
        result.resultText = UIFactory.MakeTextBox("ResultText", b, 0, 0.2f, 1, 1, 25);
        result.nextButton = UIFactory.MakeButton("NextButton", b, "Следующее дело", 0.28f, 0, 0.72f, 0.15f, 26);
        result.nextButtonLabel = result.nextButton.GetComponentInChildren<TMP_Text>();

        // ---- Обучение
        var tutorial = UIFactory.MakeStyledPanel("TutorialHint", canvas, true);
        tutorial.raycastTarget = false;
        UIFactory.Place(tutorial.rectTransform, 0.015f, 0.02f, 0.5f, 0.21f);
        var guide = canvasGo.AddComponent<TutorialGuide>();
        guide.root = tutorial.gameObject;
        guide.titleText = UIFactory.MakeText("Title", tutorial.transform, "Подсказка", 19, TextAlignmentOptions.TopLeft, UIFactory.BrassColor);
        UIFactory.Pad(guide.titleText.rectTransform, 20, 12, 20, 12);
        guide.bodyText = UIFactory.MakeText("Text", tutorial.transform, "", 23, TextAlignmentOptions.TopLeft, UIFactory.TextColor);
        UIFactory.Pad(guide.bodyText.rectTransform, 20, 12, 20, 42);

        nav.SetAsLastSibling();

        // ---- Дополнительные системы
        ui.newspaper = BuildNewspaper(canvasGo);
        ui.stamp = BuildStamp(canvasGo);
        ui.typewriterBriefing = TypewriterBriefing.Build(canvas);
        ui.transcriptPanel = DocumentTranscriptPanel.Build(canvas);
        ui.directiveManager = DirectiveCallManager.Build(canvas);

        // ---- Окно диалога
        var dlgRoot = UIFactory.MakeRect("Dialogue", canvas);
        var blocker = dlgRoot.gameObject.AddComponent<Image>();
        blocker.color = new Color(0, 0, 0, 0);
        var dialogue = dlgRoot.gameObject.AddComponent<DialogueBox>();
        dialogue.root = dlgRoot.gameObject;

        var box = UIFactory.MakeStyledPanel("Box", dlgRoot, false);
        UIFactory.Place(box.rectTransform, 0.015f, 0.02f, 0.7f, 0.25f);
        dialogue.bodyText = UIFactory.MakeText("Text", box.transform, "", 25, TextAlignmentOptions.TopLeft, UIFactory.TextColor);
        UIFactory.Pad(dialogue.bodyText.rectTransform, 28, 44, 28, 20);
        dialogue.continueHint = UIFactory.MakeText("Continue", box.transform, "ЛКМ - дальше", 19, TextAlignmentOptions.BottomRight, UIFactory.MutedColor);
        UIFactory.Pad(dialogue.continueHint.rectTransform, 28, 10, 28, 10);
        dialogue.choiceList = UIFactory.MakeScrollList("Choices", box.transform, 0.55f, 0.05f, 0.985f, 0.95f);
        dialogue.choiceRoot = dialogue.choiceList.parent.parent.gameObject;
        dialogue.choiceRoot.SetActive(false);

        var plate = UIFactory.MakeStyledPanel("NamePlate", dlgRoot, false);
        UIFactory.Place(plate.rectTransform, 0.015f, 0.25f, 0.34f, 0.305f);
        dialogue.namePlate = plate.gameObject;
        dialogue.nameText = UIFactory.MakeText("Name", plate.transform, "", 25, TextAlignmentOptions.Left, UIFactory.Accent);
        dialogue.nameText.fontStyle = FontStyles.Bold;
        dialogue.nameText.textWrappingMode = TextWrappingModes.NoWrap;
        dialogue.nameText.enableAutoSizing = true;
        dialogue.nameText.fontSizeMin = 17;
        dialogue.nameText.fontSizeMax = 25;
        UIFactory.Pad(dialogue.nameText.rectTransform, 20, 4, 20, 4);
        dlgRoot.gameObject.SetActive(false);
        ui.dialogue = dialogue;

        // ---- Кнопка «УДАРИТЬ ПО СТОЛУ» (поверх диалогового блока, но под меню паузы/тостами; управление только ЛКМ)
        Image slamFill;
        TMP_Text slamLabel;
        ui.interrogation.slamDeskButton = InterrogationScreen.CreateSlamDeskButton(canvas, out slamFill, out slamLabel);
        ui.interrogation.slamCooldownFill = slamFill;
        ui.interrogation.slamButtonLabel = slamLabel;

        // ---- Toast
        var toast = UIFactory.MakeStyledPanel("Toast", canvas, false);
        toast.raycastTarget = false;
        UIFactory.Place(toast.rectTransform, 0.715f, 0.02f, 0.985f, 0.25f);
        ui.toastText = UIFactory.MakeText("Text", toast.transform, "", 21, TextAlignmentOptions.TopLeft, UIFactory.Accent);
        UIFactory.Pad(ui.toastText.rectTransform, 20, 16, 20, 16);
        ui.toastRoot = toast.gameObject;
        toast.gameObject.SetActive(false);

        ui.casePanel = casePanel;
        ui.evidencePanel = evidence;
        ui.phonePanel = phone;
        ui.notebookPanel = notebook;
        ui.archivePanel = archive;
        ui.verdictPanel = verdict;
        ui.resultPanel = result;

        // ---- Главное меню, Настройки и угловая кнопка «Пауза»
        ui.mainMenu = BuildMainMenu(canvas);
        ui.settingsPanel = SettingsPanel.EnsureOn(canvas);
        ui.RemoveQuickVerdictButton();
        ui.EnsureCornerControls();
        UIFactory.SanitizeAllCanvasRaycastsAndButtons();
    }

    static NewspaperPanel BuildNewspaper(GameObject canvasGo)
    {
        var ink = new Color(0.11f, 0.10f, 0.09f);
        var faded = new Color(0.32f, 0.30f, 0.27f);
        var np = canvasGo.AddComponent<NewspaperPanel>();

        var root = UIFactory.MakeRect("Newspaper", canvasGo.transform);
        root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.65f);
        np.root = root.gameObject;

        var paperImg = UIFactory.MakePanel("Paper", root, Color.white);
        paperImg.sprite = UIFactory.PaperVintage;
        paperImg.type = Image.Type.Sliced;
        var paper = paperImg.rectTransform;
        UIFactory.Place(paper, 0.19f, 0.04f, 0.81f, 0.96f);
        np.paper = paper;
        np.paperGroup = paper.gameObject.AddComponent<CanvasGroup>();

        var page = UIFactory.MakeRect("Page", paper);
        UIFactory.Pad(page, 44, 30, 44, 26);

        var slogan = UIFactory.MakeText("Slogan", page, "Граждане Республик, крепите порядок и дисциплину!", 17, TextAlignmentOptions.Center, faded);
        slogan.fontStyle = FontStyles.Italic;
        UIFactory.Place(slogan.rectTransform, 0, 0.965f, 1, 1);

        var mast = UIFactory.MakeText("Masthead", page, "ЗАРЕЧЕНСКАЯ ПРАВДА", 62, TextAlignmentOptions.Center, ink);
        mast.fontStyle = FontStyles.Bold;
        mast.characterSpacing = 4;
        mast.textWrappingMode = TextWrappingModes.NoWrap;
        mast.enableAutoSizing = true;
        mast.fontSizeMin = 38;
        mast.fontSizeMax = 62;
        UIFactory.Place(mast.rectTransform, 0, 0.87f, 1, 0.965f);

        var org = UIFactory.MakeText("Organ", page, "Орган Зареченского горкома Партии Единства и городского Совета", 15, TextAlignmentOptions.Center, faded);
        UIFactory.Place(org.rectTransform, 0, 0.84f, 1, 0.87f);

        Rule(page, ink, 0.835f, 4);
        np.dateText = UIFactory.MakeText("Date", page, "", 16, TextAlignmentOptions.Center, ink);
        UIFactory.Place(np.dateText.rectTransform, 0, 0.8f, 1, 0.832f);
        Rule(page, ink, 0.797f, 2);

        np.headlineText = UIFactory.MakeText("Headline", page, "", 40, TextAlignmentOptions.Center, ink);
        np.headlineText.fontStyle = FontStyles.Bold;
        np.headlineText.enableAutoSizing = true;
        np.headlineText.fontSizeMin = 24;
        np.headlineText.fontSizeMax = 40;
        UIFactory.Place(np.headlineText.rectTransform, 0, 0.69f, 1, 0.79f);

        var photo = UIFactory.MakePanel("Photo", page, new Color(0.50f, 0.49f, 0.45f));
        photo.raycastTarget = false;
        UIFactory.Place(photo.rectTransform, 0, 0.45f, 0.64f, 0.675f);
        var caption = UIFactory.MakeText("Caption", page, "Фото редакции", 14, TextAlignmentOptions.TopLeft, faded);
        caption.fontStyle = FontStyles.Italic;
        UIFactory.Place(caption.rectTransform, 0, 0.42f, 0.64f, 0.445f);

        var col1 = UIFactory.MakeText("Article1", page, "", 18, TextAlignmentOptions.TopJustified, ink);
        UIFactory.Place(col1.rectTransform, 0, 0.1f, 0.305f, 0.41f);
        var col2 = UIFactory.MakeText("Article2", page, "", 18, TextAlignmentOptions.TopJustified, ink);
        UIFactory.Place(col2.rectTransform, 0.335f, 0.1f, 0.64f, 0.41f);
        col1.overflowMode = TextOverflowModes.Linked;
        col1.linkedTextComponent = col2;
        col2.overflowMode = TextOverflowModes.Ellipsis;
        np.articleText = col1;

        var vrule = UIFactory.MakePanel("ColumnRule", page, ink);
        vrule.raycastTarget = false;
        UIFactory.Place(vrule.rectTransform, 0.665f, 0.1f, 0.665f, 0.675f);
        vrule.rectTransform.offsetMin = new Vector2(-1, 0);
        vrule.rectTransform.offsetMax = new Vector2(1, 0);

        var briefHl = UIFactory.MakePanel("BriefHighlight", page, new Color(0.85f, 0.70f, 0.25f, 0f));
        briefHl.raycastTarget = false;
        UIFactory.Place(briefHl.rectTransform, 0.68f, 0.1f, 1f, 0.675f);
        np.briefHighlight = briefHl;

        var briefTitle = UIFactory.MakeText("BriefTitle", page, "КОРОТКО", 21, TextAlignmentOptions.TopLeft, ink);
        briefTitle.fontStyle = FontStyles.Bold;
        briefTitle.characterSpacing = 5;
        UIFactory.Place(briefTitle.rectTransform, 0.69f, 0.63f, 1, 0.675f);
        np.briefText = UIFactory.MakeText("Brief", page, "", 17, TextAlignmentOptions.TopJustified, ink);
        np.briefText.overflowMode = TextOverflowModes.Ellipsis;
        UIFactory.Place(np.briefText.rectTransform, 0.69f, 0.1f, 1, 0.62f);

        Rule(page, ink, 0.085f, 2);
        np.closeButton = UIFactory.MakeButton("PutAside", page, "Отложить газету", 0.34f, 0, 0.66f, 0.068f, 22);

        var censorList = new List<RectTransform>();
        var specs = new[]
        {
            new { n = "CensorHeadline", y0 = 0.72f, y1 = 0.755f, x1 = 0.98f, rot = -1.5f },
            new { n = "CensorArt1", y0 = 0.34f, y1 = 0.365f, x1 = 0.62f, rot = 1.2f },
            new { n = "CensorArt2", y0 = 0.25f, y1 = 0.275f, x1 = 0.63f, rot = -1.1f },
            new { n = "CensorArt3", y0 = 0.16f, y1 = 0.185f, x1 = 0.60f, rot = 0.8f }
        };
        foreach (var sp in specs)
        {
            var bar = UIFactory.MakePanel(sp.n, page, new Color(0.75f, 0.11f, 0.10f, 0.92f));
            bar.raycastTarget = false;
            UIFactory.Place(bar.rectTransform, 0.02f, sp.y0, sp.x1, sp.y1);
            bar.rectTransform.localRotation = Quaternion.Euler(0f, 0f, sp.rot);
            bar.gameObject.SetActive(false);
            censorList.Add(bar.rectTransform);
        }
        np.censorBars = censorList.ToArray();

        var st = UIFactory.MakePanel("GlavlitStamp", page, new Color(0f, 0f, 0f, 0f));
        st.raycastTarget = false;
        UIFactory.Place(st.rectTransform, 0.38f, 0.56f, 0.66f, 0.66f);
        st.rectTransform.localRotation = Quaternion.Euler(0f, 0f, 9f);
        UIFactory.AddBorder(st.rectTransform, new Color(0.74f, 0.12f, 0.10f, 0.85f), 3f);
        var stTxt = UIFactory.MakeText("Label", st.transform, "ГЛАВЛИТ · ИСПРАВЛЕНО", 18, TextAlignmentOptions.Center, new Color(0.74f, 0.12f, 0.10f, 0.9f));
        stTxt.fontStyle = FontStyles.Bold;
        np.glavlitStampGroup = st.gameObject.AddComponent<CanvasGroup>();
        np.glavlitStampGroup.blocksRaycasts = false;
        st.gameObject.SetActive(false);

        root.gameObject.SetActive(false);
        return np;
    }

    static void Rule(RectTransform parent, Color color, float y, float thickness)
    {
        var img = UIFactory.MakePanel("Rule", parent, color);
        img.raycastTarget = false;
        var rt = img.rectTransform;
        rt.anchorMin = new Vector2(0, y);
        rt.anchorMax = new Vector2(1, y);
        rt.offsetMin = new Vector2(0, -thickness * 0.5f);
        rt.offsetMax = new Vector2(0, thickness * 0.5f);
    }

    static StampEffect BuildStamp(GameObject canvasGo)
    {
        var ink = new Color(0.68f, 0.1f, 0.08f, 0.92f);
        var fx = canvasGo.AddComponent<StampEffect>();

        var root = UIFactory.MakeRect("Stamp", canvasGo.transform);
        root.gameObject.AddComponent<Image>().color = new Color(0, 0, 0, 0.35f);
        fx.root = root.gameObject;

        var stamp = UIFactory.MakeRect("Seal", root);
        stamp.anchorMin = stamp.anchorMax = new Vector2(0.5f, 0.5f);
        stamp.sizeDelta = new Vector2(760, 300);
        stamp.anchoredPosition = Vector2.zero;
        fx.stamp = stamp;
        fx.stampGroup = stamp.gameObject.AddComponent<CanvasGroup>();
        fx.stampGroup.blocksRaycasts = false;

        Frame(stamp, ink, 0, 8);
        Frame(stamp, ink, 18, 3);

        var org = UIFactory.MakeText("Org", stamp, "ПРОКУРАТУРА Г. ЗАРЕЧЕНСКА", 25, TextAlignmentOptions.Center, ink);
        org.fontStyle = FontStyles.Bold;
        org.characterSpacing = 8;
        UIFactory.Place(org.rectTransform, 0, 0.74f, 1, 0.9f);

        var word = UIFactory.MakeText("Guilty", stamp, "ВИНОВЕН", 104, TextAlignmentOptions.Center, ink);
        word.fontStyle = FontStyles.Bold;
        word.characterSpacing = 16;
        word.textWrappingMode = TextWrappingModes.NoWrap;
        UIFactory.Place(word.rectTransform, 0, 0.27f, 1, 0.76f);
        fx.stampWordText = word;

        fx.nameText = UIFactory.MakeText("Name", stamp, "", 28, TextAlignmentOptions.Center, ink);
        fx.nameText.fontStyle = FontStyles.Bold;
        fx.nameText.characterSpacing = 4;
        fx.nameText.textWrappingMode = TextWrappingModes.NoWrap;
        fx.nameText.enableAutoSizing = true;
        fx.nameText.fontSizeMin = 18;
        fx.nameText.fontSizeMax = 28;
        UIFactory.Place(fx.nameText.rectTransform, 0.06f, 0.1f, 0.94f, 0.27f);
        fx.inkGraphics = stamp.GetComponentsInChildren<Graphic>(true);

        root.gameObject.SetActive(false);
        return fx;
    }

    static void Frame(RectTransform parent, Color color, float inset, float thickness)
    {
        var sides = new[]
        {
            new { n = "Top", a0 = new Vector2(0, 1), a1 = new Vector2(1, 1), o0 = new Vector2(inset, -inset - thickness), o1 = new Vector2(-inset, -inset) },
            new { n = "Bottom", a0 = new Vector2(0, 0), a1 = new Vector2(1, 0), o0 = new Vector2(inset, inset), o1 = new Vector2(-inset, inset + thickness) },
            new { n = "Left", a0 = new Vector2(0, 0), a1 = new Vector2(0, 1), o0 = new Vector2(inset, inset), o1 = new Vector2(inset + thickness, -inset) },
            new { n = "Right", a0 = new Vector2(1, 0), a1 = new Vector2(1, 1), o0 = new Vector2(-inset - thickness, inset), o1 = new Vector2(-inset, -inset) },
        };
        foreach (var s in sides)
        {
            var img = UIFactory.MakePanel("Frame" + inset + s.n, parent, color);
            img.raycastTarget = false;
            var rt = img.rectTransform;
            rt.anchorMin = s.a0;
            rt.anchorMax = s.a1;
            rt.offsetMin = s.o0;
            rt.offsetMax = s.o1;
        }
    }

    static void BuildBoardHud(Transform canvas)
    {
        var panel = UIFactory.MakeStyledPanel("BoardHUD", canvas, false);
        UIFactory.Place(panel.rectTransform, 0.775f, 0.315f, 0.985f, 0.915f);
        var body = UIFactory.MakeRect("Body", panel.transform);
        UIFactory.Pad(body, 18, 18, 18, 16);

        boardHudTitle = UIFactory.MakeLabel("BoardHudTitle", body, "ДОСКА УЛИК · СВЯЗИ", 0f, 0.93f, 1f, 1f, 22);
        boardHudTitle.fontStyle = FontStyles.Bold;
        boardHudTitle.color = UIFactory.Accent;

        boardLinksCount = UIFactory.MakeText("LinksCountLabel", body, "Найдено связей: 0", 19, TextAlignmentOptions.Left, UIFactory.TextColor);
        UIFactory.Place(boardLinksCount.rectTransform, 0f, 0.865f, 1f, 0.925f);

        boardConfidenceLabel = UIFactory.MakeLabel("ConfidenceLabel", body, "Уверенность: 100%", 0, 0.80f, 1, 0.86f, 22);
        var bar = UIFactory.MakeStyledPanel("ConfidenceBar", body, true);
        bar.raycastTarget = false;
        UIFactory.Place(bar.rectTransform, 0, 0.755f, 1, 0.795f);
        var fill = UIFactory.MakePanel("Fill", bar.transform, UIFactory.BrassColor);
        fill.raycastTarget = false;
        boardConfidenceFill = fill.rectTransform;

        var hintList = UIFactory.MakeScrollList("Hint", body, 0, 0.015f, 1, 0.735f);
        boardHintText = UIFactory.AddListText(hintList, "", UIFactory.TextColor);
        boardHintText.fontSize = 20;

        boardHudRoot = panel.gameObject;
        panel.gameObject.SetActive(false);
    }

    /// <summary>Кнопка-стикер с полностью прозрачным хитбоксом (без светлых прямоугольников) и мягким чернильным откликом текста.</summary>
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

        var txt = UIFactory.MakeText("Label", img.transform, label, 23, TextAlignmentOptions.Center, UIFactory.InkColor);
        txt.fontStyle = FontStyles.Bold;
        UIFactory.Pad(txt.rectTransform, 10, 12, 10, 20);

        var polish = img.gameObject.AddComponent<UIButtonPolish>();
        polish.stickyNoteMode = true;
        polish.stickyLabel = txt;
        return b;
    }

    static MainMenu BuildMainMenu(Transform canvas)
    {
        var boardSprite = LoadSprite("MainMenu_Board.png");
        var bg = UIFactory.MakePanel("MainMenu", canvas, boardSprite != null ? Color.white : new Color(0.11f, 0.09f, 0.07f, 0.96f));
        var menu = bg.gameObject.AddComponent<MainMenu>();
        menu.root = bg.gameObject;
        menu.backgroundImage = bg;
        MainMenu.BuildOriginalBoardHierarchy(menu, bg.transform, boardSprite);
        menu.EnsureOriginalBoardLayout();
        bg.gameObject.SetActive(false);
        return menu;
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
        sliderRt.gameObject.AddComponent<UIHoverCursor>();
        return slider;
    }

    static InterrogationScreen BuildInterrogationHud(Transform canvas)
    {
        var root = UIFactory.MakeRect("InterrogationHUD", canvas);
        var screen = root.gameObject.AddComponent<InterrogationScreen>();

        var vig = UIFactory.MakePanel("StressVignette", root, new Color(0.68f, 0.05f, 0.05f, 0f));
        vig.raycastTarget = false;
        screen.stressVignette = vig;

        var session = UIFactory.MakeRect("Session", root);
        screen.sessionRoot = session.gameObject;
        screen.sessionGroup = session.gameObject.AddComponent<CanvasGroup>();

        screen.nameText = UIFactory.MakeText("Name", session, "", 30, TextAlignmentOptions.Center, UIFactory.Accent);
        screen.nameText.fontStyle = FontStyles.Bold;
        UIFactory.Place(screen.nameText.rectTransform, 0.15f, 0.86f, 0.62f, 0.925f);

        var bar = UIFactory.MakeStyledPanel("StressBar", session, true);
        UIFactory.Place(bar.rectTransform, 0.22f, 0.81f, 0.55f, 0.855f);
        var fill = UIFactory.MakePanel("Fill", bar.transform, new Color(0.36f, 0.56f, 0.38f, 1f));
        fill.raycastTarget = false;
        UIFactory.Place(fill.rectTransform, 0, 0, 0.3f, 1);
        screen.stressFill = fill.rectTransform;
        screen.stressFillImage = fill;
        screen.stressText = UIFactory.MakeText("StressText", bar.transform, "Стресс", 22, TextAlignmentOptions.Center, UIFactory.TextColor);
        screen.stressText.fontStyle = FontStyles.Bold;

        screen.refusalStampRoot = InterrogationScreen.CreateRefusalStamp(session, out screen.refusalStampGroup);

        session.gameObject.SetActive(false);

        var protocol = UIFactory.MakeStyledPanel("ProtocolTab", root, false);
        UIFactory.Place(protocol.rectTransform, 0.015f, 0.315f, 0.36f, 0.79f);
        var protocolBody = UIFactory.MakeRect("Body", protocol.transform);
        UIFactory.Pad(protocolBody, 20, 20, 20, 20);
        UIFactory.MakeLabel("Title", protocolBody, "Протокол допроса", 0, 0.9f, 1, 1, 25);
        var protocolList = UIFactory.MakeScrollList("Log", protocolBody, 0, 0.14f, 1, 0.89f);
        screen.protocolText = UIFactory.AddListText(protocolList, "", UIFactory.TextColor);
        screen.protocolText.fontSize = 21;
        screen.protocolBack = UIFactory.MakeButton("Back", protocolBody, "Назад (ПКМ)", 0, 0, 1, 0.11f, 23);
        screen.protocolTab = protocol.gameObject;
        protocol.gameObject.SetActive(false);

        var present = UIFactory.MakeStyledPanel("PresentTab", root, false);
        UIFactory.Place(present.rectTransform, 0.64f, 0.315f, 0.985f, 0.79f);
        var presentBody = UIFactory.MakeRect("Body", present.transform);
        UIFactory.Pad(presentBody, 20, 20, 20, 20);
        screen.questionsText = UIFactory.MakeLabel("Questions", presentBody, "Предъявить", 0, 0.9f, 1, 1, 23);
        screen.factList = UIFactory.MakeScrollList("Facts", presentBody, 0, 0.14f, 1, 0.89f);
        screen.presentBack = UIFactory.MakeButton("Back", presentBody, "Назад (ПКМ)", 0, 0, 1, 0.11f, 23);
        screen.presentTab = present.gameObject;
        present.gameObject.SetActive(false);

        screen.figureRoot = figureRoot;
        screen.suspectSpawnPoint = figureRoot != null ? figureRoot.transform.Find("SuspectSpawnPoint") : null;
        screen.EnsureSuspectSpawnHierarchy();
        screen.EnsureDefaultSuspectSlots();
        screen.escortLeft = escortLeftRef;
        screen.escortRight = escortRightRef;
        screen.clothRenderers = clothRenderers.ToArray();
        screen.headRenderer = headRenderer;
        screen.ceilingLight = ceilingLightRef;
        screen.interrogationSpotLight = interrogationSpotLightRef;
        root.gameObject.SetActive(false);
        return screen;
    }

    static BoardScreen BuildBoard3D(Camera cam)
    {
        var root = new GameObject("Board3D").transform;
        root.position = new Vector3(4.42f, 1.7f, -0.2f);
        root.eulerAngles = new Vector3(0, 90, 0);

        Cube("Backing", root, V(0, 0, 0.02f), V(3.2f, 1.8f, 0.02f), M("BoardBacking", new Color(0.45f, 0.33f, 0.20f)));
        Text3D("Title", root, "Доска: свяжите два противоречащих факта красной нитью", V(0, 0.81f, -0.012f), new Vector2(3.0f, 0.12f),
            0.55f, TextAlignmentOptions.Center, new Color(0.96f, 0.92f, 0.82f));

        var board = root.gameObject.AddComponent<BoardScreen>();
        board.cam = cam;
        board.cardRoot = Group("Cards", root, Vector3.zero);
        board.stringRoot = Group("Strings", root, Vector3.zero);

        board.hudRoot = boardHudRoot;
        board.hudTitleText = boardHudTitle;
        board.linksCountText = boardLinksCount;
        board.confidenceLabel = boardConfidenceLabel;
        board.confidenceFill = boardConfidenceFill;
        board.resultText = boardHintText;

        board.cardMaterial = M("BoardCard", new Color(0.92f, 0.88f, 0.78f));
        board.pinMaterial = M("PinRed", new Color(0.74f, 0.14f, 0.12f));
        board.stringMaterial = M("BoardString", new Color(0.76f, 0.11f, 0.10f));
        return board;
    }

    static TextMeshPro Text3D(string name, Transform parent, string text, Vector3 pos, Vector2 size, float fontSize, TextAlignmentOptions align, Color color)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        var t = go.AddComponent<TextMeshPro>();
        UIFactory.ApplyUnifiedFont(t);
        t.rectTransform.sizeDelta = size;
        t.text = text;
        t.fontSize = fontSize;
        t.alignment = align;
        t.color = color;
        t.textWrappingMode = TextWrappingModes.Normal;
        return t;
    }
}
