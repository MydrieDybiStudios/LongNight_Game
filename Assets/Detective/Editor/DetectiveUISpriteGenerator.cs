using System.IO;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Генерирует 9-sliced спрайты интерфейса в единой тёплой нуарно-советской палитре 1988 года:
/// благородная тёмно-ореховая / архивная бумага без дешёвых рамок и синих плашек Unity UI,
/// тончайшая античная фаска на окнах и чистая альфа снаружи.
/// </summary>
public static class DetectiveUISpriteGenerator
{
    const string OutDir = "Assets/Detective/UI/Sprites/Generated";

    [MenuItem("Detective/Generate UI Frame Sprites")]
    public static void GenerateAll()
    {
        EnsureDir(OutDir);

        // 1. Обычная кнопка: матовая тёмно-бумажная плашка в тоне доски (без рамки и глянца)
        SaveRounded9Slice("UI_Btn_Normal.png", 128, 4f, 0f,
            new Color32(45, 36, 29, 230),
            new Color32(45, 36, 29, 230),
            new Color32(41, 32, 26, 230));

        // 2. Выделенный пункт списка / вкладки: тёплый пробково-картонный акцент (без прямоугольной рамки на Hover)
        SaveRounded9Slice("UI_Btn_Framed.png", 128, 4f, 0f,
            new Color32(76, 56, 38, 242),
            new Color32(76, 56, 38, 242),
            new Color32(68, 50, 34, 242));

        // 3. Тревожная / акцентная кнопка: приглушённый оттенок красной нити доски (без рамки)
        SaveRounded9Slice("UI_Btn_Danger.png", 128, 4f, 0f,
            new Color32(108, 36, 30, 244),
            new Color32(108, 36, 30, 244),
            new Color32(94, 30, 25, 244));

        // 4. Основное окно / панель: матовый тёмный картон с едва заметной пробковой кромкой
        SaveRounded9Slice("UI_Panel_Dark.png", 128, 4f, 1.5f,
            new Color32(34, 27, 22, 248),
            new Color32(112, 88, 64, 165),
            new Color32(78, 60, 44, 160));

        // 5. Внутренний текстовый/списочный контейнер: утопленный тёмно-графитовый лист
        SaveRounded9Slice("UI_Box_Dark.png", 128, 4f, 1.2f,
            new Color32(24, 19, 16, 246),
            new Color32(78, 62, 46, 125),
            new Color32(58, 46, 34, 125));

        // 6. Чистая матовая архивная бумага без пятен и шума
        SaveRounded9Slice("UI_Paper_Vintage.png", 128, 4f, 1.5f,
            new Color32(236, 229, 212, 255),
            new Color32(162, 148, 124, 180),
            new Color32(138, 124, 102, 185));

        // 7. Нейтральная матовая основа окна под динамическую окраску под цвет предмета
        SaveRounded9Slice("UI_Panel_Matte.png", 128, 4f, 1.5f,
            new Color32(255, 255, 255, 255),
            new Color32(226, 226, 226, 255),
            new Color32(204, 204, 204, 255));

        // 8. Нейтральная матовая основа внутреннего блока под динамическую окраску
        SaveRounded9Slice("UI_Box_Matte.png", 128, 4f, 1.0f,
            new Color32(255, 255, 255, 255),
            new Color32(232, 232, 232, 255),
            new Color32(214, 214, 214, 255));

        AssetDatabase.Refresh();
        EnsureBorders();
    }

    static void EnsureBorders()
    {
        foreach (var file in Directory.GetFiles(OutDir, "*.png"))
        {
            string assetPath = file.Replace('\\', '/');
            var importer = AssetImporter.GetAtPath(assetPath) as TextureImporter;
            if (importer == null) continue;
            if (importer.textureType != TextureImporterType.Sprite || importer.spriteBorder != new Vector4(24, 24, 24, 24))
            {
                importer.textureType = TextureImporterType.Sprite;
                importer.spriteImportMode = SpriteImportMode.Single;
                importer.spriteBorder = new Vector4(24, 24, 24, 24);
                importer.alphaIsTransparency = true;
                importer.mipmapEnabled = false;
                importer.textureCompression = TextureImporterCompression.Uncompressed;
                importer.SaveAndReimport();
            }
        }
    }

    static void SaveRounded9Slice(string fileName, int size, float radius, float borderWidth, Color32 fill, Color32 borderTop, Color32 borderBottom)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];

        float half = size * 0.5f;
        float boxHalf = half - radius - 1f;

        for (int y = 0; y < size; y++)
        {
            float py = y + 0.5f - half;
            float vGrad = y / (float)(size - 1);
            Color32 borderCol = Color32.Lerp(borderBottom, borderTop, vGrad);

            for (int x = 0; x < size; x++)
            {
                float px = x + 0.5f - half;
                float qx = Mathf.Abs(px) - boxHalf;
                float qy = Mathf.Abs(py) - boxHalf;
                float dist = Mathf.Sqrt(Mathf.Max(qx, 0f) * Mathf.Max(qx, 0f) + Mathf.Max(qy, 0f) * Mathf.Max(qy, 0f))
                           + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                // Сглаженный край снаружи (dist > 0 -> прозрачно!)
                float outerAlpha = Mathf.Clamp01(0.5f - dist);
                if (outerAlpha <= 0.001f)
                {
                    pixels[y * size + x] = new Color32(0, 0, 0, 0);
                    continue;
                }

                // Гладкая чистая матовая поверхность без грязи и шума
                float borderMix = borderWidth > 0.01f ? Mathf.Clamp01(dist + borderWidth + 0.5f) : 0f;
                Color32 col = Color32.Lerp(fill, borderCol, borderMix);
                col.a = (byte)Mathf.Clamp(Mathf.RoundToInt(col.a * outerAlpha), 0, 255);
                pixels[y * size + x] = col;
            }
        }

        tex.SetPixels32(pixels);
        tex.Apply();
        byte[] png = tex.EncodeToPNG();
        Object.DestroyImmediate(tex);
        File.WriteAllBytes(Path.Combine(OutDir, fileName), png);
    }

    static void EnsureDir(string assetDir)
    {
        if (AssetDatabase.IsValidFolder(assetDir)) return;
        int idx = assetDir.LastIndexOf('/');
        EnsureDir(assetDir.Substring(0, idx));
        AssetDatabase.CreateFolder(assetDir.Substring(0, idx), assetDir.Substring(idx + 1));
    }
}
