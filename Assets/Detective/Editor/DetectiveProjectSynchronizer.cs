using System.Collections.Generic;
using System.IO;
using System.Text.RegularExpressions;
using TMPro;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Автоматически синхронизирует все правки (перенос логики на новые 3D-модели и удаление затычек,
/// единая тема 1988 года без рамок наведения, Линза Лупы, настройки, спавн подозреваемого и единый шрифт)
/// в открытой сцене, материалах и префабах, после чего сохраняет сцену и ассеты.
/// </summary>
[InitializeOnLoad]
public static class DetectiveProjectSynchronizer
{
    const string SyncVersionKey = "Detective_AutoSync_v20_";

    static readonly Regex TempSuffixRegex = new Regex(@"(_Temp|_Generated|_New)$", RegexOptions.IgnoreCase | RegexOptions.Compiled);

    static DetectiveProjectSynchronizer()
    {
        EditorApplication.delayCall += TryRunAutoSync;
    }

    static string ScopedKey
    {
        get { return SyncVersionKey + Application.dataPath.GetHashCode(); }
    }

    static void TryRunAutoSync()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating)
        {
            EditorApplication.delayCall += TryRunAutoSync;
            return;
        }
        if (SessionState.GetBool(ScopedKey, false) && EditorPrefs.GetBool(ScopedKey, false))
            return;

        ApplyAllFixesAndSave();
    }

    [MenuItem("Detective/Apply All Fixes & Save Project")]
    public static void ApplyAllFixesAndSave()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode || Application.isPlaying) return;

        SessionState.SetBool(ScopedKey, true);
        EditorPrefs.SetBool(ScopedKey, true);

        DetectiveUISpriteGenerator.GenerateAll();
        SyncMaterials();
        RebuildEvidencePrefabsFromSceneAndModels();
        SyncPrefabs();
        SyncSuspectSprites();
        SyncCaseAssets();
        SyncOpenScene();

        EditorSceneManager.MarkAllScenesDirty();
        EditorSceneManager.SaveOpenScenes();
        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh();
    }

    static void ConfigureTransparentGlassMaterial(Material mat, float alpha, float smoothness)
    {
        if (mat == null) return;
        mat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
        mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
        mat.SetOverrideTag("RenderType", "Transparent");
        mat.SetShaderPassEnabled("MOTIONVECTORS", false);
        mat.SetShaderPassEnabled("DepthOnly", false);
        mat.SetShaderPassEnabled("SHADOWCASTER", false);
        if (mat.HasProperty("_Surface")) mat.SetFloat("_Surface", 1f);
        if (mat.HasProperty("_Blend")) mat.SetFloat("_Blend", 0f);
        if (mat.HasProperty("_SrcBlend")) mat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
        if (mat.HasProperty("_DstBlend")) mat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
        if (mat.HasProperty("_ZWrite")) mat.SetFloat("_ZWrite", 0f);
        if (mat.HasProperty("_Smoothness")) mat.SetFloat("_Smoothness", smoothness);
        if (mat.HasProperty("_Glossiness")) mat.SetFloat("_Glossiness", smoothness);
        if (mat.HasProperty("_ReceiveShadows")) mat.SetFloat("_ReceiveShadows", 0f);
        var col = new Color(0.90f, 0.95f, 1.0f, alpha);
        mat.color = col;
        if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", col);
        mat.renderQueue = (int)RenderQueue.Transparent;
        EditorUtility.SetDirty(mat);
    }

    static void SyncMaterials()
    {
        string[] lensPaths =
        {
            "Assets/Detective/Materials/LensGlass.mat",
            "Assets/Detective/Materials/New Folder/LensGlass.mat",
            "Assets/Models/Materials/loop/loopTransparent.mat"
        };
        foreach (var path in lensPaths)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat != null) ConfigureTransparentGlassMaterial(mat, 0.12f, 0.85f);
        }

        string[] otherGlassPaths =
        {
            "Assets/Models/Materials/showcase/showcaseTransparent.mat",
            "Assets/Models/Materials/headlight/headlightTransparent.mat",
            "Assets/Models/Materials/clock2/clock2Transparent.mat",
            "Assets/Models/Materials/flashlight/flashlightTransparent.mat"
        };
        foreach (var path in otherGlassPaths)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            mat.SetShaderPassEnabled("SHADOWCASTER", false);
            if (mat.HasProperty("_ReceiveShadows")) mat.SetFloat("_ReceiveShadows", 0f);
            mat.renderQueue = (int)RenderQueue.Transparent;
            EditorUtility.SetDirty(mat);
        }

        string[] hotspotPaths =
        {
            "Assets/Detective/Materials/Hotspot.mat",
            "Assets/Detective/Materials/HotspotFound.mat"
        };
        foreach (var path in hotspotPaths)
        {
            var mat = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (mat == null) continue;
            mat.renderQueue = 3010;
            EditorUtility.SetDirty(mat);
        }
    }

    struct EvidenceBuildSpec
    {
        public string modelId;
        public string fbxPath;
        public string sceneInstanceName;
        public string matFolder;
        public Vector3 euler;
        public float targetSize;
        public bool useMeshCollider;
    }

    static void RebuildEvidencePrefabsFromSceneAndModels()
    {
        const string prefabDir = "Assets/Detective/Prefabs/Evidence";
        if (!AssetDatabase.IsValidFolder(prefabDir)) return;

        var specs = new[]
        {
            new EvidenceBuildSpec { modelId = "showcase", fbxPath = "Assets/Models/Models/showcase.fbx", sceneInstanceName = "showcase_case1", matFolder = "showcase", euler = new Vector3(0f, 180f, 0f), targetSize = 0.98f, useMeshCollider = true },
            new EvidenceBuildSpec { modelId = "footprint", fbxPath = "Assets/Models/Models/boot.fbx", sceneInstanceName = "boot_case1", matFolder = "boot", euler = new Vector3(0f, 180f, 0f), targetSize = 0.96f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "card", fbxPath = "Assets/Models/Models/pass.fbx", sceneInstanceName = "pass_case1", matFolder = "pass", euler = new Vector3(0f, 180f, 0f), targetSize = 0.96f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "invoice", fbxPath = "Assets/Models/Models/list2.fbx", sceneInstanceName = "list2_case2", matFolder = "list2", euler = new Vector3(0f, 180f, 0f), targetSize = 0.96f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "waybill", fbxPath = "Assets/Models/Models/list.fbx", sceneInstanceName = "list_case2", matFolder = "list", euler = new Vector3(0f, 180f, 0f), targetSize = 0.96f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "canister", fbxPath = "Assets/Models/Models/fuel.fbx", sceneInstanceName = "fuel_case2", matFolder = "fuel", euler = new Vector3(0f, 90f, 0f), targetSize = 0.95f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "padlock", fbxPath = "Assets/Models/Models/lock.fbx", sceneInstanceName = "lock_case2", matFolder = "lock", euler = new Vector3(0f, 180f, 0f), targetSize = 0.90f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "headlight", fbxPath = "Assets/Models/Models/headlight.fbx", sceneInstanceName = "headlight_case3", matFolder = "headlight", euler = new Vector3(0f, 180f, 0f), targetSize = 0.94f, useMeshCollider = true },
            new EvidenceBuildSpec { modelId = "waybill_c3", fbxPath = "Assets/Models/Models/list3.fbx", sceneInstanceName = "list3_case3", matFolder = "list3", euler = new Vector3(0f, 180f, 180f), targetSize = 0.96f, useMeshCollider = false },
            new EvidenceBuildSpec { modelId = "watch", fbxPath = "Assets/Models/Models/clock2.fbx", sceneInstanceName = "clock2_case3", matFolder = "clock2", euler = new Vector3(0f, 180f, 0f), targetSize = 1.05f, useMeshCollider = false }
        };

        var scene = EditorSceneManager.GetActiveScene();
        GameObject[] sceneRoots = scene.IsValid() && scene.isLoaded ? scene.GetRootGameObjects() : null;

        foreach (var sp in specs)
        {
            var fbxAsset = AssetDatabase.LoadAssetAtPath<GameObject>(sp.fbxPath);
            if (fbxAsset == null) continue;

            string prefabPath = prefabDir + "/" + sp.modelId + ".prefab";
            GameObject sceneSrc = sceneRoots != null ? FindRootObject(sceneRoots, sp.sceneInstanceName) : null;
            GameObject existingPrefab = AssetDatabase.LoadAssetAtPath<GameObject>(prefabPath);

            var root = new GameObject(sp.modelId);
            root.layer = 8;
            var visual = PrefabUtility.InstantiatePrefab(fbxAsset) as GameObject;
            if (visual == null) visual = Object.Instantiate(fbxAsset);
            visual.name = "Visual";
            visual.transform.SetParent(root.transform, false);
            visual.transform.localPosition = Vector3.zero;
            visual.transform.localRotation = Quaternion.Euler(sp.euler);
            visual.transform.localScale = Vector3.one;

            ApplyMaterialsFromSourceOrFallback(visual, sceneSrc, existingPrefab, sp.matFolder);

            foreach (var col in visual.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);

            foreach (var r in visual.GetComponentsInChildren<Renderer>(true))
            {
                if (r == null) continue;
                bool hasTransparent = false;
                var sm = r.sharedMaterials;
                for (int i = 0; sm != null && i < sm.Length; i++)
                {
                    if (sm[i] != null && sm[i].name.Contains("Transparent")) { hasTransparent = true; break; }
                }
                if (hasTransparent)
                {
                    r.shadowCastingMode = ShadowCastingMode.Off;
                    r.receiveShadows = false;
                }
            }

            Bounds rawB;
            if (TryGetCombinedBounds(visual, out rawB))
            {
                float maxDim = Mathf.Max(0.001f, Mathf.Max(rawB.size.x, rawB.size.y, rawB.size.z));
                float scaleFactor = sp.targetSize / maxDim;
                visual.transform.localScale = Vector3.one * scaleFactor;
                if (TryGetCombinedBounds(visual, out rawB))
                    visual.transform.localPosition -= rawB.center;
            }

            if (sp.useMeshCollider)
            {
                foreach (var mf in visual.GetComponentsInChildren<MeshFilter>(true))
                {
                    if (mf != null && mf.sharedMesh != null)
                    {
                        var mc = GetOrAdd<MeshCollider>(mf.gameObject);
                        mc.sharedMesh = mf.sharedMesh;
                        mc.convex = false;
                    }
                }
            }
            else
            {
                FitBoxColliderToRenderers(root, 0.04f);
            }

            SetLayerRecursive(root, 8);
            PrefabUtility.SaveAsPrefabAsset(root, prefabPath);
            Object.DestroyImmediate(root);
        }
    }

    static void ApplyMaterialsFromSourceOrFallback(GameObject visual, GameObject sceneSrc, GameObject existingPrefab, string matFolder)
    {
        if (visual == null) return;
        GameObject materialDonor = sceneSrc;
        if (materialDonor == null && existingPrefab != null && existingPrefab.transform.Find("Visual") != null)
            materialDonor = existingPrefab.transform.Find("Visual").gameObject;

        if (materialDonor != null && CopyRendererMaterials(materialDonor, visual))
            return;

        string dir = "Assets/Models/Materials/" + matFolder + "/";
        Material opaqueMat = AssetDatabase.LoadAssetAtPath<Material>(dir + matFolder + ".mat");
        Material transMat = AssetDatabase.LoadAssetAtPath<Material>(dir + matFolder + "Transparent.mat");
        if (opaqueMat == null) return;

        foreach (var rend in visual.GetComponentsInChildren<Renderer>(true))
        {
            if (rend == null) continue;
            var cur = rend.sharedMaterials;
            if (cur == null || cur.Length == 0) continue;
            var next = new Material[cur.Length];
            for (int i = 0; i < cur.Length; i++)
            {
                bool isGlass = (cur[i] != null && cur[i].name.ToLowerInvariant().Contains("glass")) ||
                               (matFolder == "showcase" && i == 1) ||
                               (matFolder == "headlight" && i == 1) ||
                               (matFolder == "clock2" && i == 4) ||
                               (matFolder == "loop" && (rend.name.Contains("009") || i == 2)) ||
                               (matFolder == "flashlight" && i == 3);
                next[i] = isGlass && transMat != null ? transMat : opaqueMat;
            }
            rend.sharedMaterials = next;
        }
    }

    static bool CopyRendererMaterials(GameObject src, GameObject dst)
    {
        var srcRends = src.GetComponentsInChildren<Renderer>(true);
        var dstRends = dst.GetComponentsInChildren<Renderer>(true);
        if (srcRends.Length == 0 || dstRends.Length == 0) return false;

        var byName = new Dictionary<string, Material[]>();
        foreach (var sr in srcRends)
        {
            if (sr == null || sr.sharedMaterials == null || sr.sharedMaterials.Length == 0) continue;
            if (!byName.ContainsKey(sr.gameObject.name))
                byName[sr.gameObject.name] = sr.sharedMaterials;
        }

        bool copiedAny = false;
        for (int i = 0; i < dstRends.Length; i++)
        {
            var dr = dstRends[i];
            if (dr == null) continue;
            Material[] srcMats;
            if (!byName.TryGetValue(dr.gameObject.name, out srcMats))
            {
                if (i < srcRends.Length && srcRends[i] != null)
                    srcMats = srcRends[i].sharedMaterials;
            }
            if (srcMats == null || srcMats.Length == 0) continue;

            bool hasNonNull = false;
            var cloned = new Material[srcMats.Length];
            for (int j = 0; j < srcMats.Length; j++)
            {
                cloned[j] = srcMats[j];
                if (cloned[j] != null) hasNonNull = true;
            }
            if (hasNonNull)
            {
                dr.sharedMaterials = cloned;
                copiedAny = true;
            }
        }
        return copiedAny;
    }

    static void SyncPrefabs()
    {
        const string prefabDir = "Assets/Detective/Prefabs/Evidence";
        if (!AssetDatabase.IsValidFolder(prefabDir)) return;

        TMP_FontAsset mainMenuFont = ResolveMainMenuFontFromOpenScene();
        string[] guids = AssetDatabase.FindAssets("t:Prefab", new[] { prefabDir });
        foreach (var g in guids)
        {
            string path = AssetDatabase.GUIDToAssetPath(g);
            if (string.IsNullOrEmpty(path)) continue;

            var root = PrefabUtility.LoadPrefabContents(path);
            if (root == null) continue;

            bool dirty = StripTempSuffixRecursive(root.transform);

            var rootCol = root.GetComponent<Collider>();
            if (rootCol != null && !rootCol.enabled)
            {
                rootCol.enabled = true;
                dirty = true;
            }

            foreach (var rend in root.GetComponentsInChildren<Renderer>(true))
            {
                if (rend == null || rend.sharedMaterial == null) continue;
                string mname = rend.sharedMaterial.name.ToLowerInvariant();
                if (mname.Contains("glass") && rend.shadowCastingMode != ShadowCastingMode.Off)
                {
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    dirty = true;
                }
            }

            if (mainMenuFont != null)
            {
                foreach (var t in root.GetComponentsInChildren<TMP_Text>(true))
                {
                    if (t != null && t.font != mainMenuFont)
                    {
                        t.font = mainMenuFont;
                        dirty = true;
                    }
                }
            }

            if (dirty)
                PrefabUtility.SaveAsPrefabAsset(root, path);

            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    struct SuspectSpritePaths
    {
        public string suspectId;
        public string idlePath;
        public string blinkPath;
        public string worryPath;
    }

    static readonly SuspectSpritePaths[] SuspectSpriteTable =
    {
        new SuspectSpritePaths
        {
            suspectId = "s_guard",
            idlePath = "Assets/podozrevaemie vse/case1/gromov/gromov idle.png",
            blinkPath = "Assets/podozrevaemie vse/case1/gromov/gromov blink.png",
            worryPath = "Assets/podozrevaemie vse/case1/gromov/gromov worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_curator",
            idlePath = "Assets/podozrevaemie vse/case1/velskaya/velskaya idle.png",
            blinkPath = "Assets/podozrevaemie vse/case1/velskaya/velskaya blink.png",
            worryPath = "Assets/podozrevaemie vse/case1/velskaya/velskaya worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_cleaner",
            idlePath = "Assets/podozrevaemie vse/case1/pavlovna/pavlovna idle.png",
            blinkPath = "Assets/podozrevaemie vse/case1/pavlovna/pavlovna blink.png",
            worryPath = "Assets/podozrevaemie vse/case1/pavlovna/pavlovna worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_rogov",
            idlePath = "Assets/podozrevaemie vse/case2/rogov/rogov idle.png",
            blinkPath = "Assets/podozrevaemie vse/case2/rogov/rogov blink.png",
            worryPath = "Assets/podozrevaemie vse/case2/rogov/rogov worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_zbrueva",
            idlePath = "Assets/podozrevaemie vse/case2/zbrueva/zbrueva idle.png",
            blinkPath = "Assets/podozrevaemie vse/case2/zbrueva/zbrueva blink.png",
            worryPath = "Assets/podozrevaemie vse/case2/zbrueva/zbrueva worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_kosykh",
            idlePath = "Assets/podozrevaemie vse/case2/kosix/kosix idle.png",
            blinkPath = "Assets/podozrevaemie vse/case2/kosix/kosix blink.png",
            worryPath = "Assets/podozrevaemie vse/case2/kosix/kosix worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_taxi",
            idlePath = "Assets/podozrevaemie vse/case3/gasparyan/gasparyan idle.png",
            blinkPath = "Assets/podozrevaemie vse/case3/gasparyan/gasparyan blink.png",
            worryPath = "Assets/podozrevaemie vse/case3/gasparyan/gasparyan worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_somov",
            idlePath = "Assets/podozrevaemie vse/case3/somov/somov idle.png",
            blinkPath = "Assets/podozrevaemie vse/case3/somov/somov blink.png",
            worryPath = "Assets/podozrevaemie vse/case3/somov/somov worry.png"
        },
        new SuspectSpritePaths
        {
            suspectId = "s_igor",
            idlePath = "Assets/podozrevaemie vse/case3/samoylov/samoylov idle.png",
            blinkPath = "Assets/podozrevaemie vse/case3/samoylov/samoylov blink.png",
            worryPath = "Assets/podozrevaemie vse/case3/samoylov/samoylov worry.png"
        }
    };

    static void SyncSuspectSprites()
    {
        foreach (var entry in SuspectSpriteTable)
        {
            EnsureSuspectSpriteImported(entry.idlePath);
            EnsureSuspectSpriteImported(entry.blinkPath);
            EnsureSuspectSpriteImported(entry.worryPath);
        }
    }

    static void EnsureSuspectSpriteImported(string assetPath)
    {
        if (string.IsNullOrEmpty(assetPath)) return;
        var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
        if (importer == null) return;

        var tis = new TextureImporterSettings();
        importer.ReadTextureSettings(tis);

        bool dirty = importer.textureType != TextureImporterType.Sprite ||
                     importer.spriteImportMode != SpriteImportMode.Single ||
                     !importer.alphaIsTransparency ||
                     Mathf.Abs(importer.spritePixelsPerUnit - 100f) > 0.01f ||
                     Vector2.Distance(importer.spritePivot, new Vector2(0.5f, 0f)) > 0.001f ||
                     tis.spriteAlignment != (int)SpriteAlignment.BottomCenter ||
                     tis.spriteMeshType != SpriteMeshType.FullRect;

        if (!dirty)
        {
            if (AssetDatabase.LoadAssetAtPath<Sprite>(assetPath) == null)
                AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            return;
        }

        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.spritePixelsPerUnit = 100f;
        importer.spritePivot = new Vector2(0.5f, 0f);
        importer.maxTextureSize = Mathf.Max(importer.maxTextureSize, 2048);

        tis.spriteAlignment = (int)SpriteAlignment.BottomCenter;
        tis.spritePivot = new Vector2(0.5f, 0f);
        tis.spriteMeshType = SpriteMeshType.FullRect;
        importer.SetTextureSettings(tis);

        importer.SaveAndReimport();
    }

    static bool LoadSuspectSprites(string suspectId, out Sprite idle, out Sprite blink, out Sprite worry)
    {
        idle = null;
        blink = null;
        worry = null;
        if (string.IsNullOrEmpty(suspectId)) return false;

        foreach (var entry in SuspectSpriteTable)
        {
            if (!string.Equals(entry.suspectId, suspectId, System.StringComparison.Ordinal)) continue;
            idle = AssetDatabase.LoadAssetAtPath<Sprite>(entry.idlePath);
            blink = AssetDatabase.LoadAssetAtPath<Sprite>(entry.blinkPath);
            worry = AssetDatabase.LoadAssetAtPath<Sprite>(entry.worryPath);
            return idle != null || blink != null || worry != null;
        }
        return false;
    }

    static void SyncCaseAssets()
    {
        const string dir = "Assets/Detective/Cases";
        if (!AssetDatabase.IsValidFolder(dir)) return;

        var fresh = DemoCaseFactory.CreateAll();
        var syncedList = new List<CaseData>();

        foreach (var src in fresh)
        {
            string path = dir + "/" + src.name + ".asset";
            var dst = AssetDatabase.LoadAssetAtPath<CaseData>(path);
            if (dst == null)
            {
                if (src.Suspects != null)
                {
                    foreach (var sus in src.Suspects)
                    {
                        if (sus == null) continue;
                        Sprite idle, blink, worry;
                        if (LoadSuspectSprites(sus.id, out idle, out blink, out worry))
                        {
                            if (idle != null) sus.idleSprite = idle;
                            if (blink != null) sus.blinkSprite = blink;
                            if (worry != null) sus.worrySprite = worry;
                        }
                    }
                }
                AssetDatabase.CreateAsset(src, path);
                syncedList.Add(src);
                continue;
            }

            var savedByEvId = new Dictionary<string, GameObject>();
            var savedByModelId = new Dictionary<string, GameObject>();
            foreach (var ev in dst.Evidence)
            {
                if (ev.modelPrefab == null) continue;
                if (!string.IsNullOrEmpty(ev.id) && !savedByEvId.ContainsKey(ev.id)) savedByEvId[ev.id] = ev.modelPrefab;
                if (!string.IsNullOrEmpty(ev.modelId) && !savedByModelId.ContainsKey(ev.modelId)) savedByModelId[ev.modelId] = ev.modelPrefab;
            }
            var savedBySusId = new Dictionary<string, GameObject>();
            var savedSusSprites = new Dictionary<string, Sprite[]>();
            if (dst.Suspects != null)
            {
                foreach (var sus in dst.Suspects)
                {
                    if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
                    if (sus.modelPrefab != null && !savedBySusId.ContainsKey(sus.id))
                        savedBySusId[sus.id] = sus.modelPrefab;
                    if (!savedSusSprites.ContainsKey(sus.id))
                        savedSusSprites[sus.id] = new[] { sus.idleSprite, sus.blinkSprite, sus.worrySprite };
                }
            }

            EditorUtility.CopySerialized(src, dst);
            dst.name = src.name;
            foreach (var ev in dst.Evidence)
            {
                GameObject p = null;
                if (!string.IsNullOrEmpty(ev.modelId))
                    p = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Detective/Prefabs/Evidence/" + ev.modelId + ".prefab");
                if (p != null || savedByEvId.TryGetValue(ev.id, out p) || savedByModelId.TryGetValue(ev.modelId, out p))
                    ev.modelPrefab = p;
            }
            if (dst.Suspects != null)
            {
                foreach (var sus in dst.Suspects)
                {
                    if (sus == null || string.IsNullOrEmpty(sus.id)) continue;
                    GameObject sp;
                    if (savedBySusId.TryGetValue(sus.id, out sp))
                        sus.modelPrefab = sp;

                    Sprite idle, blink, worry;
                    LoadSuspectSprites(sus.id, out idle, out blink, out worry);
                    Sprite[] prevSprites;
                    if (savedSusSprites.TryGetValue(sus.id, out prevSprites) && prevSprites != null && prevSprites.Length == 3)
                    {
                        if (idle == null) idle = prevSprites[0];
                        if (blink == null) blink = prevSprites[1];
                        if (worry == null) worry = prevSprites[2];
                    }
                    sus.idleSprite = idle;
                    sus.blinkSprite = blink;
                    sus.worrySprite = worry;
                }
            }
            EditorUtility.SetDirty(dst);
            Object.DestroyImmediate(src);
            syncedList.Add(dst);
        }

        var gm = Object.FindFirstObjectByType<GameManager>(FindObjectsInactive.Include);
        if (gm != null && syncedList.Count > 0)
        {
            var merged = new List<CaseData>(syncedList);
            if (gm.Cases != null)
            {
                foreach (var existing in gm.Cases)
                {
                    if (existing != null && !merged.Contains(existing))
                        merged.Add(existing);
                }
            }
            gm.SetCases(merged);
            EditorUtility.SetDirty(gm);
        }
    }

    static void SyncOpenScene()
    {
        var scene = EditorSceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded) return;

        // 1. Удаляем запрещённые/устаревшие объекты (не трогая 9 пользовательских FBX PrefabInstance)
        var toDelete = new List<GameObject>();
        foreach (var root in scene.GetRootGameObjects())
            CollectForbiddenObjects(root.transform, toDelete);

        foreach (var go in toDelete)
        {
            if (go != null) Object.DestroyImmediate(go);
        }

        foreach (var root in scene.GetRootGameObjects())
            StripTempSuffixRecursive(root.transform);

        // 1.5. Перенос логики со старых 3D-затычек на новые FBX-модели и полное удаление затычек
        MigrateNewModelsAndRemoveOldPlaceholders(scene);

        // 2. Перестраиваем 3D-Лупу и УФ-фонарь на новые модели напарника (loop.fbx и flashlight.fbx) + чистим 12 сценных заготовок
        var evPanel = Object.FindFirstObjectByType<EvidencePanel>(FindObjectsInactive.Include);
        if (evPanel != null)
        {
            RebuildInspectToolsFromNewModels(scene, evPanel);
            Transform putBackTr = evPanel.putBackButton != null
                ? evPanel.putBackButton.transform
                : evPanel.transform.Find("Window/Body/PutBackButton");
            if (putBackTr != null)
                Object.DestroyImmediate(putBackTr.gameObject);
            evPanel.putBackButton = null;
            evPanel.SyncEditorSetup();
            MarkEvidenceToolbarDirty(evPanel);
            EditorUtility.SetDirty(evPanel);
        }
        RemoveStagingEvidenceAndToolInstances(scene);

        // 3. Главное меню и Настройки
        var menu = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu != null)
        {
            menu.SyncEditorSetup();
            EditorUtility.SetDirty(menu);
        }

        var ui = Object.FindFirstObjectByType<UIManager>(FindObjectsInactive.Include);
        Transform canvas = FindMainCanvasTransform(ui, menu);
        if (canvas != null)
        {
            var sp = SettingsPanel.EnsureOn(canvas);
            if (sp != null)
            {
                sp.ApplyCleanSlateStyle();
                if (ui != null) ui.settingsPanel = sp;
                EditorUtility.SetDirty(sp);
            }
        }

        // 4. Пробковая доска HUD
        var board = Object.FindFirstObjectByType<BoardScreen>(FindObjectsInactive.Include);
        if (board != null)
        {
            board.EnsureBoardHudComplete();
            EditorUtility.SetDirty(board);
        }

        // 5. Допрос: чистые 2D-слоты на стуле (удаление старых 3D-примитивов, привязка 2D-спрайтов)
        var interr = Object.FindFirstObjectByType<InterrogationScreen>(FindObjectsInactive.Include);
        if (interr != null)
        {
            interr.EnsureSuspectSpawnHierarchy();
            interr.EnsureDefaultSuspectSlots();
            if (interr.suspectModelSlots != null)
            {
                foreach (var slot in interr.suspectModelSlots)
                {
                    if (slot == null) continue;
                    Sprite idle, blink, worry;
                    if (LoadSuspectSprites(slot.suspectId, out idle, out blink, out worry))
                    {
                        if (idle != null) slot.idleSprite = idle;
                        if (blink != null) slot.blinkSprite = blink;
                        if (worry != null) slot.worrySprite = worry;
                    }
                }
            }
            if (interr.figureRoot != null) EditorUtility.SetDirty(interr.figureRoot);

            Transform protoTabTr = interr.protocolTab != null
                ? interr.protocolTab.transform
                : (canvas != null ? canvas.Find("InterrogationHUD/ProtocolTab") : null);
            if (protoTabTr != null)
            {
                var protoTitleTr = protoTabTr.Find("Body/Title");
                if (protoTitleTr != null)
                {
                    var protoTitle = protoTitleTr.GetComponent<TMP_Text>();
                    if (protoTitle != null)
                    {
                        protoTitle.text = "Запись разговора";
                        protoTitle.textWrappingMode = TextWrappingModes.NoWrap;
                        protoTitle.enableAutoSizing = true;
                        protoTitle.fontSizeMin = 16;
                        protoTitle.fontSizeMax = 25;
                        EditorUtility.SetDirty(protoTitle);
                    }
                }
            }
            EditorUtility.SetDirty(interr);
        }

        var verdict = Object.FindFirstObjectByType<VerdictPanel>(FindObjectsInactive.Include);
        if (verdict != null)
        {
            Transform verdictParent = verdict.confirmButton != null ? verdict.confirmButton.transform.parent : null;
            Transform acquitTr = verdict.acquitButton != null
                ? verdict.acquitButton.transform
                : (verdictParent != null ? verdictParent.Find("AcquitButton") : null);
            if (acquitTr != null)
                Object.DestroyImmediate(acquitTr.gameObject);
            verdict.acquitButton = null;

            if (verdict.summaryText != null)
            {
                UIFactory.Place(verdict.summaryText.rectTransform, 0f, 0f, 0.66f, 0.115f);
                EditorUtility.SetDirty(verdict.summaryText.rectTransform);
            }
            if (verdict.confirmButton != null)
            {
                UIFactory.Place((RectTransform)verdict.confirmButton.transform, 0.68f, 0f, 1f, 0.115f);
                var ct = verdict.confirmButton.GetComponentInChildren<TMP_Text>(true);
                if (ct != null)
                {
                    ct.text = "Штамп: «ВИНОВЕН»";
                    EditorUtility.SetDirty(ct);
                }
                EditorUtility.SetDirty(verdict.confirmButton.transform);
            }
            EditorUtility.SetDirty(verdict);
        }

        // 6. Оригинальная спрайтовая кнопка «Меню» в Nav (без дубля «Пауза»), удаление «Вердикт» в HUD, папка дела на столе и замена "Закрыть (ПКМ)" -> "Назад"
        if (ui != null)
        {
            var menuNorm = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Detective/UI/Sprites/Nav_Menu_Normal.png");
            var menuSel = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Detective/UI/Sprites/Nav_Menu_Selected.png");
            if (menuNorm != null) ui.menuNormalSprite = menuNorm;
            if (menuSel != null) ui.menuSelectedSprite = menuSel;
            ui.RemoveQuickVerdictButton();
            ui.EnsureCornerControls();
            if (ui.menuButton != null) EditorUtility.SetDirty(ui.menuButton.gameObject);
            if (ui.navRoot != null) EditorUtility.SetDirty(ui.navRoot);
            EditorUtility.SetDirty(ui);
        }

        var cp = Object.FindFirstObjectByType<CasePanel>(FindObjectsInactive.Include);
        if (cp != null && cp.verdictButton != null)
        {
            cp.verdictButton.gameObject.SetActive(false);
            EditorUtility.SetDirty(cp.verdictButton.gameObject);
        }

        foreach (var di in Object.FindObjectsByType<DeskInteractable>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (di != null && di.kind == DeskKind.CaseFolder)
            {
                di.actionHint = "Открыть папку для вынесения приговора";
                EditorUtility.SetDirty(di);
            }
        }

        foreach (var panel in Object.FindObjectsByType<PanelBase>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (panel != null && panel.closeButton != null)
            {
                var lbl = panel.closeButton.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null && lbl.text.Contains("ПКМ"))
                {
                    lbl.text = "Назад";
                    EditorUtility.SetDirty(lbl);
                }
            }
        }

        // 7. Единый шрифт с кнопок главного меню на ВСЕ TMP_Text (включая «Коротко» в газете) и GameConfig
        TMP_FontAsset font = ResolveMainMenuFontFromOpenScene();
        var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Detective/Config/GameConfig.asset");
        if (cfg != null)
        {
            if (font != null) cfg.uiFont = font;
            if (cfg.tutorialSteps != null)
            {
                foreach (var st in cfg.tutorialSteps)
                {
                    if (st != null && st.goal == TutorialGoal.Verdict && !string.IsNullOrEmpty(st.text) && st.text.Contains("Вынести вердикт"))
                        st.text = "Решите, кто виновен, нажмите на папку с делом на рабочем столе и выберите приговор. Обвинению нужны мотив (зачем) и доказательство (несостыковка или признание). Без мотива суд вернёт дело.";
                }
            }
            EditorUtility.SetDirty(cfg);
        }
        if (font != null)
        {
            UIFactory.InitUnifiedFont(font);
            foreach (var txt in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            {
                if (txt != null && txt.font != font)
                {
                    txt.font = font;
                    EditorUtility.SetDirty(txt);
                }
            }
        }

        if (ui != null)
        {
            AssignGeneratedSkinSprites(ui);
            UIFactory.ConfigureSkin(ui.skinBtnNormal, ui.skinBtnFramed, ui.skinBtnDanger, ui.skinPanelDark, ui.skinBoxDark, ui.skinPaperVintage, ui.skinPanelMatte, ui.skinBoxMatte);
            HarmonizeMenuAndPanelStyles(canvas);
            UIFactory.PolishAllButtonsInScene();
        }
        else if (canvas != null)
        {
            HarmonizeMenuAndPanelStyles(canvas);
        }
        UIFactory.FixAllTextLayoutsInScene();
        foreach (var scaler in Object.FindObjectsByType<CanvasScaler>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (scaler != null) EditorUtility.SetDirty(scaler);
        foreach (var txt in Object.FindObjectsByType<TMP_Text>(FindObjectsInactive.Include, FindObjectsSortMode.None))
            if (txt != null) EditorUtility.SetDirty(txt);
        UIFactory.SanitizeAllCanvasRaycastsAndButtons();
    }

    static void AssignGeneratedSkinSprites(UIManager ui)
    {
        if (ui == null) return;
        const string dir = "Assets/Detective/UI/Sprites/Generated/";
        var sNormal = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Btn_Normal.png");
        var sFramed = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Btn_Framed.png");
        var sDanger = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Btn_Danger.png");
        var sPanel = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Panel_Dark.png");
        var sBox = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Box_Dark.png");
        var sPaper = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Paper_Vintage.png");
        var sPanelMatte = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Panel_Matte.png");
        var sBoxMatte = AssetDatabase.LoadAssetAtPath<Sprite>(dir + "UI_Box_Matte.png");

        if (sNormal != null) ui.skinBtnNormal = sNormal;
        if (sFramed != null) ui.skinBtnFramed = sFramed;
        if (sDanger != null) ui.skinBtnDanger = sDanger;
        if (sPanel != null) ui.skinPanelDark = sPanel;
        if (sBox != null) ui.skinBoxDark = sBox;
        if (sPaper != null) ui.skinPaperVintage = sPaper;
        if (sPanelMatte != null) ui.skinPanelMatte = sPanelMatte;
        if (sBoxMatte != null) ui.skinBoxMatte = sBoxMatte;
        EditorUtility.SetDirty(ui);
    }

    static void HarmonizeMenuAndPanelStyles(Transform canvas)
    {
        if (canvas == null) return;

        // Убираем прямоугольные рамки HoverBorder (не затрагивая сами кнопки дела и их макет/спрайты)
        var hoverBordersToRemove = new List<GameObject>();
        foreach (var tr in canvas.GetComponentsInChildren<Transform>(true))
        {
            if (tr != null && string.Equals(tr.name, "HoverBorder", System.StringComparison.OrdinalIgnoreCase))
                hoverBordersToRemove.Add(tr.gameObject);
        }
        foreach (var go in hoverBordersToRemove)
        {
            if (go == null) continue;
            var polish = go.transform.parent != null ? go.transform.parent.GetComponent<UIButtonPolish>() : null;
            if (polish != null)
            {
                polish.hoverBorder = null;
                polish.customHoverBorderOnly = false;
                EditorUtility.SetDirty(polish);
            }
            Object.DestroyImmediate(go);
        }

        // Выравниваем цвет фоновых затемнений у всех панелей дела (не трогая SettingsOverlay — у него своя графитовая палитра)
        Color warmDim = new Color(0.06f, 0.048f, 0.038f, 0.84f);
        string[] dimPanelNames =
        {
            "CasePanel", "EvidencePanel", "NotebookPanel", "ArchivePanel",
            "VerdictPanel", "ResultPanel", "TranscriptOverlay", "TypewriterBriefing"
        };
        foreach (var pname in dimPanelNames)
        {
            var tr = canvas.Find(pname);
            if (tr == null) continue;
            var img = tr.GetComponent<Image>();
            if (img != null && img.sprite == null)
            {
                img.color = warmDim;
                EditorUtility.SetDirty(img);
            }
        }

        var settingsTr = canvas.Find("SettingsOverlay");
        if (settingsTr != null)
        {
            var sp = settingsTr.GetComponent<SettingsPanel>();
            if (sp != null) sp.ApplyCleanSlateStyle();
            foreach (var img in settingsTr.GetComponentsInChildren<Image>(true))
                if (img != null) EditorUtility.SetDirty(img);
            foreach (var txt in settingsTr.GetComponentsInChildren<TMP_Text>(true))
                if (txt != null) EditorUtility.SetDirty(txt);
            foreach (var btn in settingsTr.GetComponentsInChildren<Button>(true))
                if (btn != null) EditorUtility.SetDirty(btn);
        }

        // Обновляем устаревший процедурный спрайт ToolHintStrip в окне осмотра улик на сохранённый BoxDark
        var hintStrip = canvas.Find("EvidencePanel/Window/Body/ToolHintStrip");
        if (hintStrip != null)
        {
            var stripImg = hintStrip.GetComponent<Image>();
            if (stripImg != null && UIFactory.BoxDark != null)
            {
                stripImg.sprite = UIFactory.BoxDark;
                stripImg.type = Image.Type.Sliced;
                stripImg.color = Color.white;
                stripImg.raycastTarget = false;
                EditorUtility.SetDirty(stripImg);
            }
        }

        // Тонкая разделительная нить стиля Главного меню под заголовком всех внутриигровых окон дела
        string[] panelWindows =
        {
            "CasePanel/Window", "EvidencePanel/Window", "NotebookPanel/Window",
            "ArchivePanel/Window", "VerdictPanel/Window", "ResultPanel/Window"
        };
        Color threadColor = new Color(0.56f, 0.20f, 0.16f, 0.82f);
        foreach (var wpath in panelWindows)
        {
            var win = canvas.Find(wpath);
            if (win == null) continue;
            var existingRule = win.Find("HeaderRule");
            Image ruleImg;
            if (existingRule == null)
            {
                ruleImg = UIFactory.MakePanel("HeaderRule", win, threadColor);
            }
            else
            {
                ruleImg = existingRule.GetComponent<Image>();
                if (ruleImg == null) ruleImg = existingRule.gameObject.AddComponent<Image>();
                ruleImg.color = threadColor;
            }
            ruleImg.raycastTarget = false;
            var rrt = ruleImg.rectTransform;
            UIFactory.Place(rrt, 0f, 1f, 1f, 1f);
            rrt.offsetMin = new Vector2(32f, -90f);
            rrt.offsetMax = new Vector2(-32f, -88f);
            EditorUtility.SetDirty(ruleImg.gameObject);
        }

        // Чистые матовые темы под цвет активного 3D-предмета без грязной текстуры
        var themeMap = new[]
        {
            new { path = "CasePanel", theme = UIFactory.ObjectTheme.CaseFolder },
            new { path = "VerdictPanel", theme = UIFactory.ObjectTheme.CaseFolder },
            new { path = "ArchivePanel", theme = UIFactory.ObjectTheme.Archive },
            new { path = "NotebookPanel", theme = UIFactory.ObjectTheme.Notebook },
            new { path = "EvidencePanel", theme = UIFactory.ObjectTheme.Evidence },
            new { path = "ResultPanel", theme = UIFactory.ObjectTheme.Interrogation },
            new { path = "InterrogationHUD", theme = UIFactory.ObjectTheme.Interrogation },
            new { path = "BoardHUD", theme = UIFactory.ObjectTheme.Board },
            new { path = "Dialogue", theme = UIFactory.ObjectTheme.Interrogation },
            new { path = "TranscriptOverlay", theme = UIFactory.ObjectTheme.Paper },
            new { path = "TypewriterBriefing", theme = UIFactory.ObjectTheme.Paper }
        };
        foreach (var item in themeMap)
        {
            var tr = canvas.Find(item.path);
            if (tr == null) continue;
            UIFactory.ApplyObjectTheme(tr, item.theme);
            foreach (var img in tr.GetComponentsInChildren<Image>(true))
                if (img != null) EditorUtility.SetDirty(img);
            foreach (var txt in tr.GetComponentsInChildren<TMP_Text>(true))
                if (txt != null) EditorUtility.SetDirty(txt);
            foreach (var btn in tr.GetComponentsInChildren<Button>(true))
                if (btn != null) EditorUtility.SetDirty(btn);
            foreach (var ol in tr.GetComponentsInChildren<UnityEngine.UI.Outline>(true))
                if (ol != null) EditorUtility.SetDirty(ol);
        }
    }

    static void MarkEvidenceToolbarDirty(EvidencePanel evPanel)
    {
        if (evPanel == null) return;
        if (evPanel.view != null) EditorUtility.SetDirty(evPanel.view.rectTransform);
        var body = evPanel.transform.Find("Window/Body");
        if (body != null)
        {
            var hintStrip = body.Find("ToolHintStrip");
            if (hintStrip != null) EditorUtility.SetDirty(hintStrip.gameObject);
            var toolsTr = body.Find("Tools");
            if (toolsTr != null)
            {
                EditorUtility.SetDirty(toolsTr.gameObject);
                var hlg = toolsTr.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null) EditorUtility.SetDirty(hlg);
            }
        }
        if (evPanel.toolButtons != null)
        {
            foreach (var btn in evPanel.toolButtons)
            {
                if (btn == null) continue;
                EditorUtility.SetDirty(btn.gameObject);
                var rt = btn.transform as RectTransform;
                if (rt != null) EditorUtility.SetDirty(rt);
                var le = btn.GetComponent<LayoutElement>();
                if (le != null) EditorUtility.SetDirty(le);
                var hlg = btn.GetComponent<HorizontalLayoutGroup>();
                if (hlg != null) EditorUtility.SetDirty(hlg);
                var lbl = btn.GetComponentInChildren<TMP_Text>(true);
                if (lbl != null) EditorUtility.SetDirty(lbl);
            }
        }
    }

    static void RebuildInspectToolsFromNewModels(Scene scene, EvidencePanel evPanel)
    {
        if (evPanel == null) return;
        var roots = scene.GetRootGameObjects();
        int inspectLayer = evPanel.pivot != null
            ? evPanel.pivot.gameObject.layer
            : (evPanel.magnifierTool != null ? evPanel.magnifierTool.gameObject.layer : 8);

        if (evPanel.magnifierTool != null)
        {
            var loopFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Models/loop.fbx");
            if (loopFbx != null)
            {
                var sceneLoop = FindRootObject(roots, "loop");
                var existingLoop = evPanel.magnifierTool.Find("LoopModel");
                var prevChildren = new List<GameObject>();
                for (int i = 0; i < evPanel.magnifierTool.childCount; i++)
                {
                    var ch = evPanel.magnifierTool.GetChild(i).gameObject;
                    if (existingLoop != null && ch == existingLoop.gameObject) continue;
                    prevChildren.Add(ch);
                }

                var loopGo = PrefabUtility.InstantiatePrefab(loopFbx) as GameObject;
                if (loopGo == null) loopGo = Object.Instantiate(loopFbx);
                loopGo.name = "LoopModel";
                loopGo.transform.SetParent(evPanel.magnifierTool, false);
                loopGo.transform.localPosition = Vector3.zero;
                loopGo.transform.localRotation = Quaternion.Euler(0f, 0f, -28f);
                loopGo.transform.localScale = Vector3.one * 3.50f;

                ApplyMaterialsFromSourceOrFallback(loopGo, sceneLoop, existingLoop != null ? existingLoop.gameObject : null, "loop");

                if (existingLoop != null) Object.DestroyImmediate(existingLoop.gameObject);
                foreach (var oldCh in prevChildren)
                {
                    if (oldCh != null) Object.DestroyImmediate(oldCh);
                }

                foreach (var col in loopGo.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(col);

                Renderer lensRend = null;
                foreach (var rend in loopGo.GetComponentsInChildren<Renderer>(true))
                {
                    if (rend == null) continue;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                    if (rend.name.Contains("009") || rend.name.ToLowerInvariant().Contains("lens"))
                        lensRend = rend;
                    var sm = rend.sharedMaterials;
                    for (int i = 0; sm != null && i < sm.Length; i++)
                    {
                        if (sm[i] != null && sm[i].name.Contains("Transparent"))
                        {
                            ConfigureTransparentGlassMaterial(sm[i], 0.12f, 0.85f);
                            if (lensRend == null) lensRend = rend;
                        }
                    }
                }

                if (lensRend != null)
                    loopGo.transform.position += evPanel.magnifierTool.position - lensRend.bounds.center;

                SetLayerRecursive(evPanel.magnifierTool.gameObject, inspectLayer);
                EditorUtility.SetDirty(evPanel.magnifierTool.gameObject);
            }
        }

        if (evPanel.uvTool != null)
        {
            var uvFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Models/flashlight.fbx");
            if (uvFbx != null)
            {
                var sceneFlash = FindRootObject(roots, "flashlight");
                var existingFlash = evPanel.uvTool.Find("FlashlightModel");
                Transform uvLightTr = evPanel.uvLight != null ? evPanel.uvLight.transform : evPanel.uvTool.Find("UVLight");

                var prevChildren = new List<GameObject>();
                for (int i = 0; i < evPanel.uvTool.childCount; i++)
                {
                    var ch = evPanel.uvTool.GetChild(i).gameObject;
                    if (uvLightTr != null && ch == uvLightTr.gameObject) continue;
                    if (existingFlash != null && ch == existingFlash.gameObject) continue;
                    prevChildren.Add(ch);
                }

                var flashGo = PrefabUtility.InstantiatePrefab(uvFbx) as GameObject;
                if (flashGo == null) flashGo = Object.Instantiate(uvFbx);
                flashGo.name = "FlashlightModel";
                flashGo.transform.SetParent(evPanel.uvTool, false);
                flashGo.transform.localPosition = new Vector3(0f, 0f, -0.09f);
                flashGo.transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                flashGo.transform.localScale = Vector3.one * 2.30f;

                ApplyMaterialsFromSourceOrFallback(flashGo, sceneFlash, existingFlash != null ? existingFlash.gameObject : null, "flashlight");

                if (existingFlash != null) Object.DestroyImmediate(existingFlash.gameObject);
                foreach (var oldCh in prevChildren)
                {
                    if (oldCh != null) Object.DestroyImmediate(oldCh);
                }

                foreach (var col in flashGo.GetComponentsInChildren<Collider>(true))
                    Object.DestroyImmediate(col);

                foreach (var rend in flashGo.GetComponentsInChildren<Renderer>(true))
                {
                    if (rend == null) continue;
                    rend.shadowCastingMode = ShadowCastingMode.Off;
                    rend.receiveShadows = false;
                }

                if (uvLightTr != null)
                {
                    if (uvLightTr.parent != evPanel.uvTool) uvLightTr.SetParent(evPanel.uvTool, false);
                    uvLightTr.localPosition = new Vector3(0f, 0f, 0.04f);
                    uvLightTr.localRotation = Quaternion.identity;
                    uvLightTr.gameObject.layer = inspectLayer;
                    var lightComp = uvLightTr.GetComponent<Light>();
                    if (lightComp != null)
                    {
                        evPanel.uvLight = lightComp;
                        lightComp.cullingMask = 1 << inspectLayer;
                    }
                    EditorUtility.SetDirty(uvLightTr.gameObject);
                }

                SetLayerRecursive(evPanel.uvTool.gameObject, inspectLayer);
                EditorUtility.SetDirty(evPanel.uvTool.gameObject);
            }
        }
    }

    static void RemoveStagingEvidenceAndToolInstances(Scene scene)
    {
        if (!scene.IsValid() || !scene.isLoaded) return;
        var namesToRemove = new HashSet<string>(System.StringComparer.Ordinal)
        {
            "showcase_case1", "boot_case1", "pass_case1",
            "list_case2", "list2_case2", "fuel_case2", "lock_case2",
            "headlight_case3", "list3_case3", "clock2_case3",
            "loop", "flashlight"
        };
        foreach (var root in scene.GetRootGameObjects())
        {
            if (root != null && namesToRemove.Contains(root.name))
                Object.DestroyImmediate(root);
        }
    }

    static T GetOrAdd<T>(GameObject go) where T : Component
    {
        if (go == null) return null;
        var comp = go.GetComponent<T>();
        if (comp == null) comp = go.AddComponent<T>();
        return comp;
    }

    static void MigrateNewModelsAndRemoveOldPlaceholders(Scene scene)
    {
        var roots = scene.GetRootGameObjects();
        var deskScene = FindRootObject(roots, "DeskScene");
        var board3D = FindRootObject(roots, "Board3D");

        // 1. Телефон: DeskScene/Phone -> phone (phone.fbx)
        var newPhone = FindRootObject(roots, "phone");
        var oldPhone = FindChildTransform(deskScene != null ? deskScene.transform : null, "Phone");
        if (newPhone != null)
        {
            SetLayerRecursive(newPhone, 0);
            var oldDi = oldPhone != null ? oldPhone.GetComponent<DeskInteractable>() : null;
            var di = EnsureDeskInteractable(newPhone, DeskKind.Phone, "Телефон", GameScreen.Desk);
            if (oldDi != null && !string.IsNullOrEmpty(oldDi.actionHint)) di.actionHint = oldDi.actionHint;

            var oldDial = oldPhone != null ? oldPhone.GetComponent<RotaryDialAnimator>() : null;
            var src = GetOrAdd<AudioSource>(newPhone);
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0.35f;

            var dial = GetOrAdd<RotaryDialAnimator>(newPhone);
            if (oldDial != null)
            {
                dial.dialWindClip = oldDial.dialWindClip;
                dial.dialReturnTickClip = oldDial.dialReturnTickClip;
                dial.sfxVolume = oldDial.sfxVolume;
            }
            dial.dialWheel = null;
            dial.handsetTransform = null;
            dial.audioSource = src;
            dial.AutoBindParts();

            FitBoxColliderToRenderers(newPhone, 0.06f);
            EditorUtility.SetDirty(newPhone);
            if (oldPhone != null) Object.DestroyImmediate(oldPhone.gameObject);
        }

        // 2. Архивный шкаф: DeskScene/ArchiveCabinets -> archive (archive.fbx)
        var newArchive = FindRootObject(roots, "archive");
        var oldArchive = FindChildTransform(deskScene != null ? deskScene.transform : null, "ArchiveCabinets");
        if (newArchive != null)
        {
            SetLayerRecursive(newArchive, 0);
            var oldDi = oldArchive != null ? oldArchive.GetComponent<DeskInteractable>() : null;
            var di = EnsureDeskInteractable(newArchive, DeskKind.Archive, "Архив: поднять похожее дело", GameScreen.Archive);
            if (oldDi != null && !string.IsNullOrEmpty(oldDi.actionHint)) di.actionHint = oldDi.actionHint;

            var oldAnim = oldArchive != null ? oldArchive.GetComponent<ArchiveCabinetAnimator>() : null;
            var src = GetOrAdd<AudioSource>(newArchive);
            src.playOnAwake = false;
            src.loop = false;
            src.spatialBlend = 0.4f;

            var anim = GetOrAdd<ArchiveCabinetAnimator>(newArchive);
            if (oldAnim != null)
            {
                anim.openMetalClip = oldAnim.openMetalClip;
                anim.closeMetalClip = oldAnim.closeMetalClip;
                anim.sfxVolume = oldAnim.sfxVolume;
                anim.slideDuration = oldAnim.slideDuration;
            }
            anim.drawers = null;
            anim.openLocalOffset = new Vector3(-0.285f, 0f, 0f);
            anim.autoComputeOutwardOffset = true;
            anim.worldPullOutDistance = 0.54f;
            anim.slideDuration = 0.42f;
            anim.audioSource = src;
            anim.AutoBindDrawers();

            FitBoxColliderToRenderers(newArchive, 0.1f);
            EditorUtility.SetDirty(newArchive);
            if (oldArchive != null) Object.DestroyImmediate(oldArchive.gameObject);
        }

        // 3. Вентилятор: DeskScene/DeskFan -> fan (fan.fbx)
        var newFan = FindRootObject(roots, "fan");
        var oldFan = FindChildTransform(deskScene != null ? deskScene.transform : null, "DeskFan");
        if (newFan != null)
        {
            SetLayerRecursive(newFan, 0);
            var oldFanAnim = oldFan != null ? oldFan.GetComponent<DeskFanAnimator>() : null;
            var fanAnim = GetOrAdd<DeskFanAnimator>(newFan);
            if (oldFanAnim != null)
            {
                fanAnim.motorHumClip = oldFanAnim.motorHumClip;
                fanAnim.motorVolume = oldFanAnim.motorVolume;
                fanAnim.bladesRpm = oldFanAnim.bladesRpm;
                fanAnim.isRunning = oldFanAnim.isRunning;
                fanAnim.spinRampSeconds = oldFanAnim.spinRampSeconds;
            }
            fanAnim.bladesTransform = null;
            fanAnim.oscillateHeadTransform = null;
            fanAnim.AutoBindBlades();
            EditorUtility.SetDirty(newFan);
            if (oldFan != null) Object.DestroyImmediate(oldFan.gameObject);
        }

        // 4. Папка дела: DeskScene/CaseFolder -> folder (folder.fbx)
        var newFolder = FindRootObject(roots, "folder");
        var oldFolder = FindChildTransform(deskScene != null ? deskScene.transform : null, "CaseFolder");
        if (newFolder != null)
        {
            SetLayerRecursive(newFolder, 0);
            var di = EnsureDeskInteractable(newFolder, DeskKind.CaseFolder, "Папка с делом", GameScreen.Desk);
            di.actionHint = "Открыть папку для вынесения приговора";
            FitBoxColliderToRenderers(newFolder, 0.06f);
            EditorUtility.SetDirty(newFolder);
            if (oldFolder != null) Object.DestroyImmediate(oldFolder.gameObject);
        }

        // 5. Блокнот: DeskScene/Notebook -> blocknote (blocknote.fbx)
        var newNotebook = FindRootObject(roots, "blocknote");
        var oldNotebook = FindChildTransform(deskScene != null ? deskScene.transform : null, "Notebook");
        if (newNotebook != null)
        {
            SetLayerRecursive(newNotebook, 0);
            EnsureDeskInteractable(newNotebook, DeskKind.Notebook, "Блокнот", GameScreen.Desk);
            FitBoxColliderToRenderers(newNotebook, 0.06f);
            EditorUtility.SetDirty(newNotebook);
            if (oldNotebook != null) Object.DestroyImmediate(oldNotebook.gameObject);
        }

        // 6. Стул для допроса: DeskScene/SuspectSeat/Chair (и пустая затычка Chair в корне) -> chair (chair.fbx)
        // Сохраняем SuspectSeat (SuspectFigure, SuspectSpawnPoint, EscortLeft, EscortRight)!
        var newChair = FindRootObject(roots, "chair");
        var suspectSeat = FindChildTransform(deskScene != null ? deskScene.transform : null, "SuspectSeat");
        var oldSeatChair = FindChildTransform(suspectSeat, "Chair");
        var emptyRootChair = FindNonPrefabExactRoot(roots, "Chair");
        if (newChair != null)
        {
            SetLayerRecursive(newChair, 0);
            EnsureDeskInteractable(newChair, DeskKind.InterrogationChair, "Стул для допроса", GameScreen.Desk);
            FitBoxColliderToRenderers(newChair, 0.1f);
            EditorUtility.SetDirty(newChair);
            if (oldSeatChair != null) Object.DestroyImmediate(oldSeatChair.gameObject);
            if (emptyRootChair != null && emptyRootChair.transform.childCount == 0 && emptyRootChair.GetComponent<Renderer>() == null)
                Object.DestroyImmediate(emptyRootChair);
        }

        // 7. Настольная лампа: DeskScene/Lamp -> lamp (lamp.fbx), сохраняя источники света в DeskScene/LampLights
        var newLamp = FindRootObject(roots, "lamp");
        var oldLamp = FindChildTransform(deskScene != null ? deskScene.transform : null, "Lamp");
        if (newLamp != null)
        {
            SetLayerRecursive(newLamp, 0);
            if (deskScene != null && oldLamp != null)
            {
                Transform lampLights = deskScene.transform.Find("LampLights");
                if (lampLights == null)
                {
                    var holder = new GameObject("LampLights");
                    holder.transform.SetParent(deskScene.transform, false);
                    holder.transform.localPosition = new Vector3(-1.85f, 0.8f, 0.8f);
                    holder.transform.localRotation = Quaternion.identity;
                    holder.transform.localScale = Vector3.one;
                    lampLights = holder.transform;
                }
                var deskLampLight = FindChildTransform(oldLamp, "LampLight");
                if (deskLampLight != null) deskLampLight.SetParent(lampLights, true);
                var interrSpot = FindChildTransform(oldLamp, "InterrogationSpotLight");
                if (interrSpot != null) interrSpot.SetParent(lampLights, true);
                EditorUtility.SetDirty(lampLights.gameObject);

                var oa = Object.FindFirstObjectByType<OfficeAtmosphere>(FindObjectsInactive.Include);
                if (oa != null)
                {
                    oa.lampShadeRenderer = null;
                    oa.lampBulbRenderer = null;
                    EditorUtility.SetDirty(oa);
                }
                Object.DestroyImmediate(oldLamp.gameObject);
            }
            EditorUtility.SetDirty(newLamp);
        }

        // 8. Рабочий стол и пол: DeskScene/Desk (+ пустая затычка Desk в корне) -> table (table.fbx), DeskScene/Floor -> room (room.fbx)
        var newTable = FindRootObject(roots, "table");
        var oldDesk = FindChildTransform(deskScene != null ? deskScene.transform : null, "Desk");
        var emptyRootDesk = FindNonPrefabExactRoot(roots, "Desk");
        float topY = 0.831f;
        if (newTable != null)
        {
            SetLayerRecursive(newTable, 0);
            Bounds tb;
            if (TryGetCombinedBounds(newTable, out tb))
            {
                topY = tb.max.y + 0.004f;
                AlignDeskPropY(deskScene != null ? deskScene.transform : null, "EvidenceSlot1", topY);
                AlignDeskPropY(deskScene != null ? deskScene.transform : null, "EvidenceSlot2", topY);
                AlignDeskPropY(deskScene != null ? deskScene.transform : null, "EvidenceSlot3", topY);
                AlignDeskPropY(deskScene != null ? deskScene.transform : null, "EvidenceSlot4", topY);
                if (deskScene != null)
                {
                    var slot4 = deskScene.transform.Find("EvidenceSlot4");
                    if (slot4 != null)
                    {
                        slot4.position = new Vector3(-0.94f, topY, 0.96f);
                        var di4 = slot4.GetComponent<DeskInteractable>();
                        if (di4 != null) di4.RefreshBaseTransform();
                        EditorUtility.SetDirty(slot4.gameObject);
                    }
                }
            }
            if (oldDesk != null) Object.DestroyImmediate(oldDesk.gameObject);
            if (emptyRootDesk != null && emptyRootDesk.transform.childCount == 0 && emptyRootDesk.GetComponent<Renderer>() == null)
                Object.DestroyImmediate(emptyRootDesk);
        }

        // Полное удаление устаревшей кружки чая и её компонентов/частиц со сцены
        var teaMugTr = FindChildTransform(deskScene != null ? deskScene.transform : null, "TeaMug");
        if (teaMugTr != null) Object.DestroyImmediate(teaMugTr.gameObject);
        foreach (var staleMug in Object.FindObjectsByType<TeaMugSteam>(FindObjectsInactive.Include, FindObjectsSortMode.None))
        {
            if (staleMug != null) Object.DestroyImmediate(staleMug.gameObject);
        }

        var newRoom = FindRootObject(roots, "room");
        var oldFloor = FindChildTransform(deskScene != null ? deskScene.transform : null, "Floor");
        if (newRoom != null && oldFloor != null)
            Object.DestroyImmediate(oldFloor.gameObject);

        // 9. Пробковая доска: DeskScene/BoardFrame + Board3D/Backing -> board (board.fbx), сохраняя Board3D (Cards/Strings)
        var newBoard = FindRootObject(roots, "board");
        var oldBoardFrame = FindChildTransform(deskScene != null ? deskScene.transform : null, "BoardFrame");
        var oldBacking = FindChildTransform(board3D != null ? board3D.transform : null, "Backing");
        if (newBoard != null)
        {
            SetLayerRecursive(newBoard, 0);
            Bounds bb;
            if (board3D != null && TryGetCombinedBounds(newBoard, out bb))
            {
                Vector3 targetPos = new Vector3(bb.min.x - 0.025f, bb.center.y, bb.center.z);
                if (oldBoardFrame != null || oldBacking != null || Vector3.Distance(board3D.transform.position, targetPos) > 0.01f)
                {
                    board3D.transform.position = targetPos;
                    EditorUtility.SetDirty(board3D);
                }
            }
            if (oldBoardFrame != null) Object.DestroyImmediate(oldBoardFrame.gameObject);
            if (oldBacking != null) Object.DestroyImmediate(oldBacking.gameObject);
        }

        // 10. Газета: DeskScene/OldNewspapers -> gazet (новая 3D-модель со сцены)
        var newGazet = FindSceneObjectByName(scene, "gazet");
        var oldPapers = FindChildTransform(deskScene != null ? deskScene.transform : null, "OldNewspapers");
        if (newGazet == null && oldPapers != null)
        {
            var gazetFbx = AssetDatabase.LoadAssetAtPath<GameObject>("Assets/Models/Models/gazet.fbx");
            if (gazetFbx != null)
            {
                var inst = PrefabUtility.InstantiatePrefab(gazetFbx) as GameObject;
                if (inst == null) inst = Object.Instantiate(gazetFbx);
                inst.name = "gazet";
                inst.transform.position = oldPapers.position;
                inst.transform.rotation = oldPapers.rotation;
                inst.transform.localScale = Vector3.one * 1.9f;
                newGazet = inst;
            }
        }
        if (newGazet != null)
        {
            var gazetMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Models/Materials/gazet/gazetNormal.mat");
            if (gazetMat != null)
            {
                foreach (var rend in newGazet.GetComponentsInChildren<Renderer>(true))
                {
                    if (rend == null) continue;
                    var cur = rend.sharedMaterials;
                    if (cur == null || cur.Length == 0) continue;
                    bool changedMat = false;
                    var next = new Material[cur.Length];
                    for (int i = 0; i < cur.Length; i++)
                    {
                        bool isPlaceholderMat = cur[i] == null ||
                                                cur[i].name == "Lit" ||
                                                cur[i].name == "Default-Material" ||
                                                cur[i].name.StartsWith("No Name");
                        next[i] = isPlaceholderMat ? gazetMat : cur[i];
                        if (next[i] != cur[i]) changedMat = true;
                    }
                    if (changedMat) rend.sharedMaterials = next;
                }
            }

            SetLayerRecursive(newGazet, 0);
            var oldDi = oldPapers != null ? oldPapers.GetComponent<DeskInteractable>() : null;
            string disp = (oldDi != null && !string.IsNullOrEmpty(oldDi.displayName))
                ? oldDi.displayName
                : "Подшивка «Зареченской правды»";
            var di = EnsureDeskInteractable(newGazet, DeskKind.OldNewspapers, disp, GameScreen.Desk);
            if (oldDi != null && !string.IsNullOrEmpty(oldDi.actionHint))
                di.actionHint = oldDi.actionHint;

            FitBoxColliderToRenderersSafe(newGazet, 0.06f);
            EditorUtility.SetDirty(newGazet);

            var deskSetup = Object.FindFirstObjectByType<DeskSetup>(FindObjectsInactive.Include);
            if (deskSetup != null)
            {
                deskSetup.oldNewspapersProp = di;
                EditorUtility.SetDirty(deskSetup);
            }

            if (oldPapers != null) Object.DestroyImmediate(oldPapers.gameObject);
        }
    }

    static GameObject FindSceneObjectByName(Scene scene, string targetName)
    {
        if (!scene.IsValid() || !scene.isLoaded || string.IsNullOrEmpty(targetName)) return null;
        var roots = scene.GetRootGameObjects();

        foreach (var r in roots)
        {
            if (r != null && string.Equals(r.name, targetName, System.StringComparison.Ordinal))
                return r;
        }
        foreach (var r in roots)
        {
            if (r != null && string.Equals(r.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                return r;
        }
        foreach (var r in roots)
        {
            if (r == null) continue;
            foreach (var tr in r.GetComponentsInChildren<Transform>(true))
            {
                if (tr != null && string.Equals(tr.name, targetName, System.StringComparison.OrdinalIgnoreCase))
                    return tr.gameObject;
            }
        }
        foreach (var r in roots)
        {
            if (r != null && r.name.StartsWith(targetName, System.StringComparison.OrdinalIgnoreCase))
                return r;
        }
        return null;
    }

    static GameObject FindRootObject(GameObject[] roots, string exactName)
    {
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == exactName) return roots[i];
        }
        return null;
    }

    static GameObject FindNonPrefabExactRoot(GameObject[] roots, string exactName)
    {
        for (int i = 0; i < roots.Length; i++)
        {
            if (roots[i] != null && roots[i].name == exactName && !PrefabUtility.IsPartOfPrefabInstance(roots[i]))
                return roots[i];
        }
        return null;
    }

    static Transform FindChildTransform(Transform parent, string exactName)
    {
        return parent != null ? parent.Find(exactName) : null;
    }

    static void SetLayerRecursive(GameObject go, int layer)
    {
        if (go == null) return;
        foreach (var tr in go.GetComponentsInChildren<Transform>(true))
        {
            if (tr != null) tr.gameObject.layer = layer;
        }
    }

    static DeskInteractable EnsureDeskInteractable(GameObject go, DeskKind kind, string displayName, GameScreen screen)
    {
        var di = GetOrAdd<DeskInteractable>(go);
        di.kind = kind;
        di.displayName = displayName;
        di.screen = screen;
        di.RefreshBaseTransform();
        return di;
    }

    static bool TryGetCombinedBounds(GameObject root, out Bounds combined)
    {
        var rends = root != null ? root.GetComponentsInChildren<Renderer>(true) : null;
        if (rends == null || rends.Length == 0)
        {
            combined = new Bounds();
            return false;
        }
        combined = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++)
            combined.Encapsulate(rends[i].bounds);
        return true;
    }

    static void FitBoxColliderToRenderersSafe(GameObject go, float minLocalHeight)
    {
        if (go == null) return;
        bool wasActive = go.activeSelf;
        if (!wasActive) go.SetActive(true);
        FitBoxColliderToRenderers(go, minLocalHeight);
        if (!wasActive) go.SetActive(false);
    }

    static void FitBoxColliderToRenderers(GameObject go, float minLocalHeight)
    {
        Bounds wb;
        if (!TryGetCombinedBounds(go, out wb)) return;

        Transform tr = go.transform;
        Vector3 wMin = wb.min;
        Vector3 wMax = wb.max;
        Bounds lb = new Bounds(tr.InverseTransformPoint(wb.center), Vector3.zero);
        for (int ix = 0; ix < 2; ix++)
        for (int iy = 0; iy < 2; iy++)
        for (int iz = 0; iz < 2; iz++)
        {
            Vector3 wp = new Vector3(ix == 0 ? wMin.x : wMax.x, iy == 0 ? wMin.y : wMax.y, iz == 0 ? wMin.z : wMax.z);
            lb.Encapsulate(tr.InverseTransformPoint(wp));
        }

        foreach (var c in go.GetComponents<Collider>())
        {
            if (!(c is BoxCollider)) Object.DestroyImmediate(c);
        }
        var box = GetOrAdd<BoxCollider>(go);
        box.enabled = true;
        box.center = lb.center;
        box.size = new Vector3(
            Mathf.Max(0.04f, lb.size.x),
            Mathf.Max(minLocalHeight, lb.size.y),
            Mathf.Max(0.04f, lb.size.z));
    }

    static void AlignDeskPropY(Transform deskScene, string childName, float worldY)
    {
        if (deskScene == null) return;
        var tr = deskScene.Find(childName);
        if (tr == null) return;
        Vector3 p = tr.position;
        if (Mathf.Abs(p.y - worldY) > 0.002f)
        {
            p.y = worldY;
            tr.position = p;
            var di = tr.GetComponent<DeskInteractable>();
            if (di != null) di.RefreshBaseTransform();
            EditorUtility.SetDirty(tr.gameObject);
        }
    }

    static Transform FindMainCanvasTransform(UIManager ui, MainMenu menu)
    {
        if (ui != null && ui.navRoot != null && ui.navRoot.GetComponentInParent<Canvas>() != null)
            return ui.navRoot.GetComponentInParent<Canvas>().transform;
        if (menu != null && menu.root != null && menu.root.transform.parent != null)
            return menu.root.transform.parent;
        var c = Object.FindFirstObjectByType<Canvas>(FindObjectsInactive.Include);
        return c != null ? c.transform : null;
    }

    static TMP_FontAsset ResolveMainMenuFontFromOpenScene()
    {
        var menu = Object.FindFirstObjectByType<MainMenu>(FindObjectsInactive.Include);
        if (menu != null)
        {
            TMP_Text[] picks =
            {
                menu.newGameLabel,
                menu.continueLabel,
                menu.newGameButton != null ? menu.newGameButton.GetComponentInChildren<TMP_Text>(true) : null,
                menu.continueButton != null ? menu.continueButton.GetComponentInChildren<TMP_Text>(true) : null,
                menu.quitButton != null ? menu.quitButton.GetComponentInChildren<TMP_Text>(true) : null
            };
            foreach (var t in picks)
            {
                if (t != null && t.font != null && !t.font.name.StartsWith("LiberationSans"))
                    return t.font;
            }
        }
        var cfg = AssetDatabase.LoadAssetAtPath<GameConfig>("Assets/Detective/Config/GameConfig.asset");
        if (cfg != null && cfg.uiFont != null) return cfg.uiFont;
        return null;
    }

    static void CollectForbiddenObjects(Transform tr, List<GameObject> toDelete)
    {
        if (tr == null) return;
        string lower = tr.name.ToLowerInvariant();
        bool forbidden = lower.Contains("caseselect") ||
                         lower.Contains("clearthreads") ||
                         lower.Contains("ashtray") ||
                         lower.Contains("cigarette") ||
                         lower.Contains("пепельн") ||
                         lower.Contains("линейк") ||
                         lower == "teamug" ||
                         lower == "mugvisual" ||
                         lower == "steamanchor" ||
                         lower == "steamparticles" ||
                         lower == "cornercontrols" ||
                         lower == "cornerpause" ||
                         lower == "backtodeskbutton" ||
                         lower == "verdictnav" ||
                         lower == "cornersettings" ||
                         lower == "interrogationblackout" ||
                         lower == "putbackbutton" ||
                         lower == "ruler" || lower.StartsWith("ruler_") || lower.EndsWith("_ruler");

        if (forbidden && !PrefabUtility.IsPartOfPrefabInstance(tr.gameObject))
        {
            toDelete.Add(tr.gameObject);
            return;
        }
        for (int i = 0; i < tr.childCount; i++)
            CollectForbiddenObjects(tr.GetChild(i), toDelete);
    }

    static bool StripTempSuffixRecursive(Transform tr)
    {
        if (tr == null) return false;
        bool changed = false;
        if (!PrefabUtility.IsPartOfPrefabInstance(tr.gameObject) && TempSuffixRegex.IsMatch(tr.name))
        {
            string clean = TempSuffixRegex.Replace(tr.name, "");
            if (!string.IsNullOrEmpty(clean) && clean != tr.name)
            {
                tr.name = clean;
                EditorUtility.SetDirty(tr.gameObject);
                changed = true;
            }
        }
        for (int i = 0; i < tr.childCount; i++)
        {
            if (StripTempSuffixRecursive(tr.GetChild(i)))
                changed = true;
        }
        return changed;
    }
}
