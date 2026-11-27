using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Сборка минималистичных 3D-плейсхолдеров кабинета и 9 вещдоков из стандартных примитивов Unity.
/// </summary>
public static class StylizedPropsBuilder
{
    public delegate Material MaterialResolver(string name, Color color, float smoothness, bool transparent, bool emissive);

    static MaterialResolver defaultResolver = RuntimeMaterial;

    static Material Resolve(MaterialResolver r, string name, Color color, float smoothness = 0.25f, bool transparent = false, bool emissive = false)
    {
        return (r ?? defaultResolver)(name, color, smoothness, transparent, emissive);
    }

    static Material RuntimeMaterial(string name, Color color, float smoothness, bool transparent, bool emissive)
    {
        var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
        var m = new Material(shader) { name = name, color = color };
        if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", color);
        if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smoothness);
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smoothness);
        if (transparent && m.HasProperty("_Surface"))
        {
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 0f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
        }
        if (emissive)
        {
            m.EnableKeyword("_EMISSION");
            m.SetColor("_EmissionColor", color * 1.6f);
        }
        return m;
    }

    static GameObject P(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material mat,
        Vector3 euler = default(Vector3), bool keepCollider = false, bool castShadows = true)
    {
        var go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.layer = parent != null ? parent.gameObject.layer : 0;
        go.transform.SetParent(parent, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.transform.localEulerAngles = euler;
        var rend = go.GetComponent<Renderer>();
        if (rend != null)
        {
            rend.sharedMaterial = mat;
            if (!castShadows)
            {
                rend.shadowCastingMode = ShadowCastingMode.Off;
                rend.receiveShadows = false;
            }
        }
        if (!keepCollider)
        {
            var col = go.GetComponent<Collider>();
            if (col != null)
            {
                if (Application.isPlaying) UnityEngine.Object.Destroy(col);
                else UnityEngine.Object.DestroyImmediate(col);
            }
        }
        return go;
    }

    public static void ClearVisualChildren(Transform root, params string[] preserveNames)
    {
        var keep = new HashSet<string>(preserveNames ?? Array.Empty<string>());
        for (int i = root.childCount - 1; i >= 0; i--)
        {
            var child = root.GetChild(i);
            if (keep.Contains(child.name)) continue;
            if (Application.isPlaying) UnityEngine.Object.Destroy(child.gameObject);
            else UnityEngine.Object.DestroyImmediate(child.gameObject);
        }
    }

    public static void BuildInterrogationChair(Transform chairRoot, Material wood, Material darkWood, MaterialResolver resolver = null)
    {
        ClearVisualChildren(chairRoot);
        var wMat = wood ?? Resolve(resolver, "Wood", new Color(0.36f, 0.22f, 0.12f), 0.30f);
        var dwMat = darkWood ?? Resolve(resolver, "DarkWood", new Color(0.20f, 0.12f, 0.07f), 0.30f);

        P(PrimitiveType.Cube, "Seat", chairRoot, new Vector3(0f, 0.45f, 0f), new Vector3(0.50f, 0.045f, 0.48f), dwMat);
        float lx = 0.20f, lz = 0.19f;
        P(PrimitiveType.Cylinder, "LegFL", chairRoot, new Vector3(-lx, 0.22f, -lz), new Vector3(0.045f, 0.22f, 0.045f), dwMat);
        P(PrimitiveType.Cylinder, "LegFR", chairRoot, new Vector3(lx, 0.22f, -lz), new Vector3(0.045f, 0.22f, 0.045f), dwMat);
        P(PrimitiveType.Cylinder, "LegBL", chairRoot, new Vector3(-lx, 0.22f, lz), new Vector3(0.045f, 0.22f, 0.045f), dwMat);
        P(PrimitiveType.Cylinder, "LegBR", chairRoot, new Vector3(lx, 0.22f, lz), new Vector3(0.045f, 0.22f, 0.045f), dwMat);

        P(PrimitiveType.Cylinder, "BackPostL", chairRoot, new Vector3(-lx, 0.72f, 0.21f), new Vector3(0.042f, 0.27f, 0.042f), dwMat);
        P(PrimitiveType.Cylinder, "BackPostR", chairRoot, new Vector3(lx, 0.72f, 0.21f), new Vector3(0.042f, 0.27f, 0.042f), dwMat);
        P(PrimitiveType.Cube, "BackSlatTop", chairRoot, new Vector3(0f, 0.92f, 0.21f), new Vector3(0.45f, 0.11f, 0.032f), wMat);
        P(PrimitiveType.Cube, "BackSlatMid", chairRoot, new Vector3(0f, 0.73f, 0.21f), new Vector3(0.43f, 0.06f, 0.028f), wMat);
    }

    public static void BuildSeatedSuspectFor(Transform figureRoot, SuspectData suspect,
        out List<Renderer> clothRenderers, out Renderer headRenderer, MaterialResolver resolver = null)
    {
        Color clothColor = suspect != null ? suspect.clothColor : new Color(0.40f, 0.40f, 0.45f);
        var clothMat = Resolve(resolver, "SuspectCloth", clothColor, 0.18f);
        var skinMat = Resolve(resolver, "Skin", new Color(0.85f, 0.67f, 0.55f), 0.22f);
        BuildSeatedSuspect(figureRoot, clothMat, skinMat, out clothRenderers, out headRenderer, resolver);
    }

    public static void BuildSeatedSuspect(Transform figureRoot, Material clothMat, Material skinMat,
        out List<Renderer> clothRenderers, out Renderer headRenderer, MaterialResolver resolver = null)
    {
        ClearVisualChildren(figureRoot, "SuspectSpawnPoint");
        clothRenderers = new List<Renderer>();

        Transform spawnPoint = figureRoot.Find("SuspectSpawnPoint");
        if (spawnPoint == null)
        {
            var spGo = new GameObject("SuspectSpawnPoint");
            spGo.layer = figureRoot.gameObject.layer;
            spGo.transform.SetParent(figureRoot, false);
            spawnPoint = spGo.transform;
        }

        Transform silhouette = spawnPoint.Find("NeutralSilhouette");
        if (silhouette != null)
        {
            if (Application.isPlaying) UnityEngine.Object.Destroy(silhouette.gameObject);
            else UnityEngine.Object.DestroyImmediate(silhouette.gameObject);
        }
        var silGo = new GameObject("NeutralSilhouette");
        silGo.layer = figureRoot.gameObject.layer;
        silGo.transform.SetParent(spawnPoint, false);
        silhouette = silGo.transform;

        var bodyMat = clothMat ?? Resolve(resolver, "SuspectSilhouette", new Color(0.16f, 0.17f, 0.20f), 0.12f);
        var headMat = Resolve(resolver, "SuspectHeadSilhouette", new Color(0.24f, 0.23f, 0.24f), 0.10f);

        var torso = P(PrimitiveType.Capsule, "TorsoSilhouette", silhouette, new Vector3(0f, 0.90f, 0.04f), new Vector3(0.44f, 0.44f, 0.28f), bodyMat);
        var shoulders = P(PrimitiveType.Capsule, "ShouldersSilhouette", silhouette, new Vector3(0f, 1.18f, 0.04f), new Vector3(0.22f, 0.26f, 0.22f), bodyMat, new Vector3(0f, 0f, 90f));
        clothRenderers.Add(torso.GetComponent<Renderer>());
        clothRenderers.Add(shoulders.GetComponent<Renderer>());

        var headGo = P(PrimitiveType.Sphere, "HeadSilhouette", silhouette, new Vector3(0f, 1.48f, 0f), new Vector3(0.26f, 0.30f, 0.27f), headMat);
        headRenderer = headGo.GetComponent<Renderer>();
    }

    public static void BuildDeskLamp(Transform lampRoot, out Renderer shadeRenderer, out Renderer bulbRenderer, MaterialResolver resolver = null)
    {
        ClearVisualChildren(lampRoot, "LampLight", "InterrogationSpotLight");

        var brass = Resolve(resolver, "BrassMetal", new Color(0.72f, 0.56f, 0.28f), 0.72f);
        var darkBrass = Resolve(resolver, "DarkBrass", new Color(0.42f, 0.32f, 0.16f), 0.60f);
        var shadeMat = Resolve(resolver, "LampShade", new Color(0.08f, 0.44f, 0.22f), 0.62f, false, true);
        var bulbMat = Resolve(resolver, "LampBulbGlow", new Color(1.0f, 0.86f, 0.55f), 0.2f, false, true);

        P(PrimitiveType.Cylinder, "Base", lampRoot, new Vector3(0f, 0.02f, 0f), new Vector3(0.30f, 0.02f, 0.30f), brass);
        P(PrimitiveType.Cylinder, "StemLower", lampRoot, new Vector3(-0.04f, 0.24f, 0.04f), new Vector3(0.036f, 0.20f, 0.036f), brass, new Vector3(10f, 0f, -8f));
        P(PrimitiveType.Cylinder, "StemNeck", lampRoot, new Vector3(0.05f, 0.45f, -0.05f), new Vector3(0.030f, 0.14f, 0.030f), darkBrass, new Vector3(42f, -34f, 0f));

        var shade = P(PrimitiveType.Sphere, "Shade", lampRoot, new Vector3(0.14f, 0.46f, -0.14f), new Vector3(0.42f, 0.22f, 0.30f), shadeMat, new Vector3(14f, -32f, -6f), false, false);
        shadeRenderer = shade.GetComponent<Renderer>();
        var bulb = P(PrimitiveType.Sphere, "Bulb", lampRoot, new Vector3(0.15f, 0.40f, -0.15f), new Vector3(0.10f, 0.11f, 0.10f), bulbMat, Vector3.zero, false, false);
        bulbRenderer = bulb.GetComponent<Renderer>();
    }

    public static void BuildCaseFolder(Transform root, MaterialResolver resolver = null)
    {
        ClearVisualChildren(root);
        var manila = Resolve(resolver, "Manila", new Color(0.80f, 0.64f, 0.35f), 0.15f);
        var paper = Resolve(resolver, "Paper", new Color(0.93f, 0.90f, 0.83f), 0.12f);

        P(PrimitiveType.Cube, "BackCover", root, new Vector3(0f, 0.014f, 0f), new Vector3(0.78f, 0.024f, 0.56f), manila);
        P(PrimitiveType.Cube, "Pages", root, new Vector3(0.01f, 0.028f, 0f), new Vector3(0.72f, 0.016f, 0.50f), paper);
        P(PrimitiveType.Cube, "TopCover", root, new Vector3(0f, 0.040f, 0f), new Vector3(0.78f, 0.012f, 0.56f), manila);
    }

    public static void BuildOldNewspapers(Transform root, MaterialResolver resolver = null)
    {
        ClearVisualChildren(root);
        var agedNews = Resolve(resolver, "NewsArchive", new Color(0.81f, 0.76f, 0.66f), 0.10f);
        var paper = Resolve(resolver, "Paper", new Color(0.92f, 0.89f, 0.82f), 0.10f);

        P(PrimitiveType.Cube, "Issue1", root, new Vector3(0f, 0.014f, 0f), new Vector3(0.62f, 0.024f, 0.44f), agedNews);
        P(PrimitiveType.Cube, "Issue2", root, new Vector3(0.015f, 0.032f, 0.01f), new Vector3(0.60f, 0.018f, 0.42f), paper, new Vector3(0f, 6f, 0f));
    }

    public static void BuildPhone(Transform root, MaterialResolver resolver = null)
    {
        ClearVisualChildren(root);
        var black = Resolve(resolver, "Black", new Color(0.07f, 0.07f, 0.08f), 0.45f);
        var steel = Resolve(resolver, "Steel", new Color(0.58f, 0.60f, 0.63f), 0.72f);

        P(PrimitiveType.Cube, "Base", root, new Vector3(0f, 0.06f, 0f), new Vector3(0.42f, 0.11f, 0.46f), black);
        P(PrimitiveType.Cylinder, "DialRotor", root, new Vector3(0f, 0.125f, -0.08f), new Vector3(0.18f, 0.012f, 0.18f), steel);
        P(PrimitiveType.Cube, "Handset", root, new Vector3(0f, 0.18f, 0.10f), new Vector3(0.46f, 0.07f, 0.11f), black);
    }

    public static void BuildNotebook(Transform root, MaterialResolver resolver = null)
    {
        ClearVisualChildren(root);
        var cover = Resolve(resolver, "NotebookCover", new Color(0.13f, 0.18f, 0.34f), 0.24f);
        var paper = Resolve(resolver, "Paper", new Color(0.93f, 0.90f, 0.83f), 0.10f);

        P(PrimitiveType.Cube, "Cover", root, new Vector3(0f, 0.015f, 0f), new Vector3(0.84f, 0.028f, 0.58f), cover);
        P(PrimitiveType.Cube, "Pages", root, new Vector3(0f, 0.034f, 0f), new Vector3(0.78f, 0.014f, 0.53f), paper);
    }

    public static void BuildArchiveCabinets(Transform root, MaterialResolver resolver = null)
    {
        ClearVisualChildren(root);
        var metal = Resolve(resolver, "Cabinet", new Color(0.22f, 0.27f, 0.23f), 0.40f);
        var front = Resolve(resolver, "CabinetDrawer", new Color(0.26f, 0.31f, 0.27f), 0.36f);
        var brass = Resolve(resolver, "BrassMetal", new Color(0.72f, 0.56f, 0.28f), 0.75f);

        P(PrimitiveType.Cube, "Body", root, new Vector3(0f, 0.95f, 0f), new Vector3(0.58f, 1.90f, 2.70f), metal);
        // 3 секции x 4 выдвижных ящика (сохраняются имена Drawer_* для ArchiveCabinetAnimator)
        for (int col = 0; col < 3; col++)
        {
            float z = -0.86f + col * 0.86f;
            for (int row = 0; row < 4; row++)
            {
                float y = 0.32f + row * 0.42f;
                var d = P(PrimitiveType.Cube, "Drawer_" + col + "_" + row, root, new Vector3(0.30f, y, z), new Vector3(0.03f, 0.34f, 0.74f), front);
                P(PrimitiveType.Cube, "Handle", d.transform, new Vector3(0.6f, -0.14f, 0f), new Vector3(0.8f, 0.08f, 0.22f), brass);
            }
        }
    }

    public static void BuildMagnifierTool(Transform magnifierRoot, MaterialResolver resolver = null)
    {
        ClearVisualChildren(magnifierRoot);
        var steel = Resolve(resolver, "Steel", new Color(0.65f, 0.68f, 0.72f), 0.78f);
        var lensMat = Resolve(resolver, "LensGlass", new Color(0.90f, 0.95f, 1.0f, 0.12f), 0.85f, true);
        if (lensMat != null)
        {
            lensMat.DisableKeyword("_ALPHAPREMULTIPLY_ON");
            if (lensMat.HasProperty("_Surface")) lensMat.SetFloat("_Surface", 1f);
            if (lensMat.HasProperty("_Blend")) lensMat.SetFloat("_Blend", 0f);
            if (lensMat.HasProperty("_SrcBlend")) lensMat.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            if (lensMat.HasProperty("_DstBlend")) lensMat.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha);
            if (lensMat.HasProperty("_ZWrite")) lensMat.SetFloat("_ZWrite", 0f);
            if (lensMat.HasProperty("_Smoothness")) lensMat.SetFloat("_Smoothness", 0.85f);
            if (lensMat.HasProperty("_Glossiness")) lensMat.SetFloat("_Glossiness", 0.85f);
            if (lensMat.HasProperty("_ReceiveShadows")) lensMat.SetFloat("_ReceiveShadows", 0f);
            var col = new Color(0.90f, 0.95f, 1.0f, 0.12f);
            lensMat.color = col;
            if (lensMat.HasProperty("_BaseColor")) lensMat.SetColor("_BaseColor", col);
            lensMat.renderQueue = (int)RenderQueue.Transparent;
        }
        var darkWood = Resolve(resolver, "DarkWood", new Color(0.20f, 0.12f, 0.07f), 0.35f);

        // Полый ободок из 24 сегментов: центр линзы остаётся полностью открытым для чтения текста
        var rimRoot = new GameObject("Rim").transform;
        rimRoot.gameObject.layer = magnifierRoot.gameObject.layer;
        rimRoot.SetParent(magnifierRoot, false);
        const int segCount = 24;
        const float rimRadius = 0.205f;
        for (int i = 0; i < segCount; i++)
        {
            float ang = i * (360f / segCount);
            float rad = ang * Mathf.Deg2Rad;
            Vector3 pos = new Vector3(Mathf.Cos(rad) * rimRadius, Mathf.Sin(rad) * rimRadius, 0f);
            P(PrimitiveType.Cube, "RimSeg_" + i, rimRoot, pos, new Vector3(0.062f, 0.022f, 0.028f), steel, new Vector3(0f, 0f, ang + 90f), false, false);
        }

        P(PrimitiveType.Cylinder, "Lens", magnifierRoot, Vector3.zero, new Vector3(0.388f, 0.008f, 0.388f), lensMat, new Vector3(90f, 0f, 0f), false, false);
        P(PrimitiveType.Cylinder, "Handle", magnifierRoot, new Vector3(0f, -0.39f, 0f), new Vector3(0.056f, 0.19f, 0.056f), darkWood, Vector3.zero, false, false);
    }

    public static void BuildUVLampTool(Transform uvRoot, MaterialResolver resolver = null)
    {
        ClearVisualChildren(uvRoot, "UVLight");

        var black = Resolve(resolver, "Black", new Color(0.08f, 0.09f, 0.11f), 0.45f);
        var steel = Resolve(resolver, "Steel", new Color(0.55f, 0.58f, 0.62f), 0.75f);
        var uvGlow = Resolve(resolver, "UVGlow", new Color(0.56f, 0.28f, 1.0f), 0.65f, false, true);

        P(PrimitiveType.Cylinder, "Body", uvRoot, new Vector3(0f, 0f, -0.22f), new Vector3(0.11f, 0.22f, 0.11f), black, new Vector3(90f, 0f, 0f), false, false);
        P(PrimitiveType.Cylinder, "Reflector", uvRoot, new Vector3(0f, 0f, -0.02f), new Vector3(0.15f, 0.05f, 0.15f), steel, new Vector3(90f, 0f, 0f), false, false);
        P(PrimitiveType.Cylinder, "Head", uvRoot, new Vector3(0f, 0f, 0.03f), new Vector3(0.13f, 0.015f, 0.13f), uvGlow, new Vector3(90f, 0f, 0f), false, false);
    }

    public static Transform BuildEvidenceModel(string id, Transform parent, bool stage, MaterialResolver resolver = null)
    {
        var root = new GameObject(id).transform;
        root.gameObject.layer = parent != null ? parent.gameObject.layer : 0;
        root.SetParent(parent, false);

        var white = Resolve(resolver, "Paper", new Color(0.93f, 0.91f, 0.85f), 0.12f);
        var darkWood = Resolve(resolver, "DarkWood", new Color(0.20f, 0.12f, 0.07f), 0.30f);
        var steel = Resolve(resolver, "Steel", new Color(0.58f, 0.60f, 0.63f), 0.75f);
        var brass = Resolve(resolver, "BrassMetal", new Color(0.72f, 0.56f, 0.28f), 0.78f);

        Vector3 stageTilt = Vector3.zero;
        switch (id)
        {
            case "showcase":
            {
                var glass = Resolve(resolver, "ShowcaseGlass", new Color(0.72f, 0.86f, 0.94f, 0.34f), 0.90f, true);
                P(PrimitiveType.Cube, "Pedestal", root, new Vector3(0f, -0.34f, 0f), new Vector3(1.02f, 0.14f, 0.82f), darkWood, Vector3.zero, stage);
                P(PrimitiveType.Cube, "BackWall", root, new Vector3(0f, 0.04f, 0.39f), new Vector3(0.96f, 0.64f, 0.02f), glass, Vector3.zero, false, false);
                P(PrimitiveType.Cube, "LeftWall", root, new Vector3(-0.47f, 0.04f, 0f), new Vector3(0.02f, 0.64f, 0.78f), glass, Vector3.zero, false, false);
                P(PrimitiveType.Cube, "RightWall", root, new Vector3(0.47f, 0.04f, 0f), new Vector3(0.02f, 0.64f, 0.78f), glass, Vector3.zero, false, false);
                P(PrimitiveType.Cube, "TopGlass", root, new Vector3(0f, 0.36f, 0f), new Vector3(0.96f, 0.02f, 0.78f), glass, Vector3.zero, false, false);
                P(PrimitiveType.Cube, "Shard1", root, new Vector3(0.18f, -0.35f, -0.50f), new Vector3(0.14f, 0.015f, 0.12f), glass, new Vector3(0f, 24f, 0f), false, false);
                P(PrimitiveType.Cube, "Shard2", root, new Vector3(0.02f, -0.35f, -0.54f), new Vector3(0.11f, 0.015f, 0.09f), glass, new Vector3(0f, -35f, 0f), false, false);
                break;
            }
            case "footprint":
            {
                var plaster = Resolve(resolver, "Plaster", new Color(0.76f, 0.72f, 0.64f), 0.12f);
                var castDark = Resolve(resolver, "PlasterShadow", new Color(0.56f, 0.52f, 0.46f), 0.08f);
                P(PrimitiveType.Cube, "PlasterBase", root, new Vector3(0f, -0.05f, 0f), new Vector3(1.16f, 0.10f, 0.88f), plaster, Vector3.zero, stage);
                P(PrimitiveType.Cube, "SoleFront", root, new Vector3(0.06f, 0.012f, 0.02f), new Vector3(0.48f, 0.025f, 0.42f), castDark);
                P(PrimitiveType.Cube, "SoleHeel", root, new Vector3(-0.32f, 0.012f, 0.02f), new Vector3(0.26f, 0.025f, 0.34f), castDark);
                break;
            }
            case "card":
            {
                P(PrimitiveType.Cube, "CardBody", root, Vector3.zero, new Vector3(1.0f, 0.028f, 0.62f), white, Vector3.zero, stage);
                P(PrimitiveType.Cube, "AttachedSlip", root, new Vector3(-0.18f, -0.018f, 0.08f), new Vector3(0.56f, 0.008f, 0.36f), white, new Vector3(0f, 11f, 0f));
                break;
            }
            case "canister":
            {
                var green = Resolve(resolver, "CanisterGreen", new Color(0.18f, 0.27f, 0.16f), 0.35f);
                P(PrimitiveType.Cube, "Body", root, Vector3.zero, new Vector3(0.50f, 0.62f, 0.28f), green, Vector3.zero, stage);
                P(PrimitiveType.Cube, "HandleTop", root, new Vector3(-0.04f, 0.34f, 0f), new Vector3(0.28f, 0.055f, 0.07f), green);
                P(PrimitiveType.Cylinder, "Spout", root, new Vector3(0.16f, 0.34f, 0f), new Vector3(0.07f, 0.05f, 0.07f), steel, new Vector3(0f, 0f, -22f));
                break;
            }
            case "invoice":
            {
                P(PrimitiveType.Cube, "Sheet", root, Vector3.zero, new Vector3(0.82f, 0.014f, 1.12f), white, Vector3.zero, stage);
                stageTilt = new Vector3(-55f, 0f, 0f);
                break;
            }
            case "waybill":
            {
                var waybill = Resolve(resolver, "Waybill", new Color(0.86f, 0.83f, 0.67f), 0.10f);
                P(PrimitiveType.Cube, "Sheet", root, Vector3.zero, new Vector3(0.82f, 0.014f, 1.12f), waybill, Vector3.zero, stage);
                stageTilt = new Vector3(-55f, 0f, 0f);
                break;
            }
            case "padlock":
            {
                P(PrimitiveType.Cube, "LockBody", root, new Vector3(0f, -0.10f, 0f), new Vector3(0.48f, 0.42f, 0.16f), steel, Vector3.zero, stage);
                P(PrimitiveType.Cylinder, "ShackleL", root, new Vector3(-0.14f, 0.18f, 0f), new Vector3(0.075f, 0.16f, 0.075f), steel);
                P(PrimitiveType.Cylinder, "ShackleR", root, new Vector3(0.14f, 0.18f, 0f), new Vector3(0.075f, 0.16f, 0.075f), steel);
                P(PrimitiveType.Cylinder, "ShackleTop", root, new Vector3(0f, 0.33f, 0f), new Vector3(0.075f, 0.15f, 0.075f), steel, new Vector3(0f, 0f, 90f));
                break;
            }
            case "headlight":
            {
                var glass = Resolve(resolver, "HeadlightGlass", new Color(0.76f, 0.87f, 0.93f, 0.52f), 0.90f, true);
                P(PrimitiveType.Cylinder, "Bezel", root, new Vector3(0f, -0.10f, 0f), new Vector3(0.78f, 0.045f, 0.78f), steel, Vector3.zero, stage);
                P(PrimitiveType.Cylinder, "LensLeft", root, new Vector3(-0.08f, -0.06f, 0.04f), new Vector3(0.58f, 0.025f, 0.56f), glass, Vector3.zero, false, false);
                P(PrimitiveType.Cube, "MarkedShard", root, new Vector3(0.26f, -0.04f, -0.14f), new Vector3(0.20f, 0.022f, 0.24f), glass, new Vector3(0f, 28f, 0f), false, false);
                stageTilt = new Vector3(-35f, 0f, 0f);
                break;
            }
            case "watch":
            {
                var face = Resolve(resolver, "WatchFace", new Color(0.92f, 0.89f, 0.80f), 0.55f);
                var leather = Resolve(resolver, "DarkWood", new Color(0.18f, 0.10f, 0.06f), 0.22f);
                P(PrimitiveType.Cylinder, "CaseRim", root, Vector3.zero, new Vector3(0.48f, 0.045f, 0.48f), brass, Vector3.zero, stage);
                P(PrimitiveType.Cylinder, "Dial", root, new Vector3(0f, 0.032f, 0f), new Vector3(0.41f, 0.014f, 0.41f), face);
                P(PrimitiveType.Cube, "StrapTop", root, new Vector3(0f, -0.01f, 0.42f), new Vector3(0.22f, 0.025f, 0.42f), leather);
                P(PrimitiveType.Cube, "StrapBottom", root, new Vector3(0f, -0.01f, -0.42f), new Vector3(0.22f, 0.025f, 0.42f), leather);
                stageTilt = new Vector3(-50f, 0f, 0f);
                break;
            }
        }
        if (stage) root.localEulerAngles = stageTilt;
        return root;
    }
}
