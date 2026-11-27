using UnityEngine;

/// <summary>Смена курсора при наведении. Текстура курсора рисуется кодом.</summary>
public static class CursorManager
{
    static Texture2D hoverTexture;
    static bool hover;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    static void ResetState()
    {
        hover = false;
        hoverTexture = null;
    }

    public static void SetHover(bool on)
    {
        if (on == hover) return;
        hover = on;
        if (on)
        {
            if (hoverTexture == null) hoverTexture = BuildTexture();
            Cursor.SetCursor(hoverTexture, new Vector2(16, 16), CursorMode.Auto);
        }
        else
        {
            Cursor.SetCursor(null, Vector2.zero, CursorMode.Auto);
        }
    }

    static Texture2D BuildTexture()
    {
        const int size = 32;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        var pixels = new Color32[size * size];
        var fill = new Color32(235, 235, 235, 255);
        var outline = new Color32(30, 30, 30, 255);
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x, y), new Vector2(15.5f, 15.5f));
                Color32 c = new Color32(0, 0, 0, 0);
                if (d < 3f) c = fill;
                else if (d < 4.5f) c = outline;
                else if (d > 9f && d < 12f) c = fill;
                else if ((d >= 7.5f && d <= 9f) || (d >= 12f && d < 13.5f)) c = outline;
                pixels[y * size + x] = c;
            }
        }
        tex.SetPixels32(pixels);
        tex.Apply();
        return tex;
    }
}
