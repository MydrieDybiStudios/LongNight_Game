using UnityEditor;
using UnityEngine;

/// <summary>
/// Автоматически настраивает все текстуры в Assets/Detective/UI/Sprites/ как Sprite (Single).
/// Для процедурных 9-sliced UI-фонов в папке Generated/ выставляет границы нарезки (border = 24 px),
/// чтобы рамки не искажались при любом размере кнопок и окон.
/// </summary>
public class DetectiveSpriteImporter : AssetPostprocessor
{
    const string SpriteRoot = "Assets/Detective/UI/Sprites/";
    const string GeneratedRoot = "Assets/Detective/UI/Sprites/Generated/";

    void OnPreprocessTexture()
    {
        if (!assetPath.StartsWith(SpriteRoot)) return;
        var importer = (TextureImporter)assetImporter;
        importer.textureType = TextureImporterType.Sprite;
        importer.spriteImportMode = SpriteImportMode.Single;
        importer.alphaIsTransparency = true;
        importer.mipmapEnabled = false;
        importer.filterMode = FilterMode.Bilinear;
        importer.textureCompression = TextureImporterCompression.Uncompressed;
        if (assetPath.StartsWith(GeneratedRoot))
        {
            importer.spriteBorder = new Vector4(24, 24, 24, 24);
            importer.spritePixelsPerUnit = 100f;
        }
    }
}
