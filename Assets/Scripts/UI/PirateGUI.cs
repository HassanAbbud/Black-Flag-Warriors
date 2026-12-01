using UnityEngine;

// One shared look for the on-screen HUD pieces: dark wood panel, gold trim, parchment text.
// Built from code (rounded 9-slice textures made once), so there are no art assets to wire up.
public static class PirateGUI
{
    public static readonly Color Wood = new Color(0.17f, 0.10f, 0.06f, 0.94f);
    public static readonly Color Gold = new Color(0.93f, 0.74f, 0.29f, 1f);
    public static readonly Color GoldDark = new Color(0.55f, 0.38f, 0.12f, 1f);
    public static readonly Color Parchment = new Color(0.96f, 0.91f, 0.78f, 1f);
    public static readonly Color ParchmentDim = new Color(0.96f, 0.91f, 0.78f, 0.72f);
    public static readonly Color Ink = new Color(0.14f, 0.08f, 0.04f, 1f);

    private const int TextureSize = 32;
    private static GUIStyle panel, keyCap;

    // Big rounded wood panel with a gold edge.
    public static GUIStyle Panel
    {
        get
        {
            if (panel == null || panel.normal.background == null)
                panel = MakeBox(10, 2f, Wood, Gold, TextAnchor.UpperLeft);
            return panel;
        }
    }

    // Small gold key cap, for showing which key to press. Caller sets font size each frame.
    public static GUIStyle KeyCap
    {
        get
        {
            if (keyCap == null || keyCap.normal.background == null)
            {
                keyCap = MakeBox(8, 2f, Gold, GoldDark, TextAnchor.MiddleCenter);
                keyCap.fontStyle = FontStyle.Bold;
                keyCap.normal.textColor = Ink;
            }
            return keyCap;
        }
    }

    // A plain text style. Make it once, not every frame.
    public static GUIStyle Label(Font font, TextAnchor anchor, FontStyle fontStyle, Color color)
    {
        var style = new GUIStyle
        {
            alignment = anchor,
            fontStyle = fontStyle,
            clipping = TextClipping.Clip,
            wordWrap = false
        };
        if (font != null) style.font = font;
        style.normal.textColor = color;
        return style;
    }

    // Flat coloured rectangle (dividers, progress bars). Respects GUI.color so fades work.
    public static void Fill(Rect rect, Color color)
    {
        Color old = GUI.color;
        GUI.color = old * color;
        GUI.DrawTexture(rect, Texture2D.whiteTexture);
        GUI.color = old;
    }

    private static GUIStyle MakeBox(int radius, float border, Color fill, Color edge, TextAnchor anchor)
    {
        var tex = new Texture2D(TextureSize, TextureSize, TextureFormat.RGBA32, false)
        {
            hideFlags = HideFlags.HideAndDontSave,
            filterMode = FilterMode.Bilinear,
            wrapMode = TextureWrapMode.Clamp
        };

        var pixels = new Color[TextureSize * TextureSize];
        float half = TextureSize * 0.5f;
        for (int y = 0; y < TextureSize; y++)
        {
            for (int x = 0; x < TextureSize; x++)
            {
                // Signed distance to a rounded square: negative inside, zero on the edge.
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float ox = Mathf.Max(qx, 0f), oy = Mathf.Max(qy, 0f);
                float d = Mathf.Sqrt(ox * ox + oy * oy) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;

                Color c = Color.Lerp(fill, edge, Mathf.Clamp01(d + border + 0.5f));
                c.a *= Mathf.Clamp01(0.5f - d);
                pixels[y * TextureSize + x] = c;
            }
        }
        tex.SetPixels(pixels);
        tex.Apply();

        int slice = radius + Mathf.CeilToInt(border);
        var style = new GUIStyle
        {
            border = new RectOffset(slice, slice, slice, slice),
            alignment = anchor
        };
        style.normal.background = tex;
        return style;
    }
}
