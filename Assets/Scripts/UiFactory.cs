using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Shared modern UI styling for the whole game (2026 mobile HUD look):
/// deep teal / forest translucent surfaces, warm amber accent, rounded
/// corners, pill chips and circular action buttons. Everything is
/// procedural at runtime, no external assets.
///
/// Why runtime: the scene is built by SceneBuilder in the editor and
/// saved as YAML; a Texture2D/Sprite created in the editor is not an
/// asset and would not survive the save. So SceneBuilder lays out the
/// widgets (positions, sizes, colours, names) and UiTheme, added to the
/// Canvas, assigns the procedural sprites and text shadows in Awake.
/// Widget names carry the style: CircleBtn_*, Chip_*, Pill_*, Card_*,
/// Button_*, *Panel, *Bar, Joystick/Knob/Handle/Badge.
/// </summary>
public static class UiFactory
{
    // Palette: deep teal/forest + warm amber.
    public static readonly Color DeepTeal = new Color(0.035f, 0.14f, 0.13f, 0.88f);
    public static readonly Color PanelTeal = new Color(0.05f, 0.17f, 0.15f, 0.92f);
    public static readonly Color ChipTeal = new Color(0.04f, 0.12f, 0.11f, 0.72f);
    public static readonly Color ButtonTeal = new Color(0.07f, 0.30f, 0.26f, 0.92f);
    public static readonly Color CardTeal = new Color(0.08f, 0.26f, 0.22f, 0.95f);
    public static readonly Color LockedGray = new Color(0.16f, 0.18f, 0.17f, 0.85f);
    public static readonly Color Amber = new Color(0.98f, 0.71f, 0.25f, 1f);
    public static readonly Color AmberSoft = new Color(0.98f, 0.71f, 0.25f, 0.92f);
    public static readonly Color TextWhite = new Color(0.97f, 0.98f, 0.96f, 1f);
    public static readonly Color TextDim = new Color(0.97f, 0.98f, 0.96f, 0.72f);
    public static readonly Color TextDark = new Color(0.10f, 0.16f, 0.12f, 1f);
    public static readonly Color HpRed = new Color(0.92f, 0.30f, 0.28f, 1f);
    public static readonly Color HungerOrange = new Color(0.98f, 0.62f, 0.20f, 1f);
    public static readonly Color XpTeal = new Color(0.25f, 0.85f, 0.72f, 1f);

    private static Sprite _rounded;
    private static Sprite _pill;
    private static Sprite _circle;
    private static Sprite _gradient;

    /// <summary>Rounded-rectangle 9-slice sprite (white, tint via Image.color).</summary>
    public static Sprite Rounded
    {
        get { if (_rounded == null) _rounded = MakeRoundedRect(96, 28, 30); return _rounded; }
    }

    /// <summary>Fully rounded pill 9-slice sprite.</summary>
    public static Sprite Pill
    {
        get { if (_pill == null) _pill = MakeRoundedRect(96, 47, 47); return _pill; }
    }

    /// <summary>Anti-aliased filled circle sprite.</summary>
    public static Sprite Circle
    {
        get { if (_circle == null) _circle = MakeCircle(160); return _circle; }
    }

    /// <summary>Vertical gradient: deep forest at the bottom fading up.</summary>
    public static Sprite Gradient
    {
        get { if (_gradient == null) _gradient = MakeGradient(); return _gradient; }
    }

    private static Sprite MakeRoundedRect(int size, int radius, int border)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                // Signed distance to the rounded rectangle edge.
                float qx = Mathf.Abs(x + 0.5f - half) - (half - radius);
                float qy = Mathf.Abs(y + 0.5f - half) - (half - radius);
                float ax = Mathf.Max(qx, 0f);
                float ay = Mathf.Max(qy, 0f);
                float dist = Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
                float alpha = Mathf.Clamp01(0.5f - dist);
                px[y * size + x] = new Color32(255, 255, 255, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    private static Sprite MakeCircle(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[size * size];
        float half = size * 0.5f;
        float r = half - 1f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float dist = Mathf.Sqrt(dx * dx + dy * dy) - r;
                float alpha = Mathf.Clamp01(0.5f - dist);
                // Soft inner rim light so circles read as glossy buttons.
                float shade = 0.92f + 0.08f * Mathf.Clamp01((y / (float)size - 0.35f) / 0.65f);
                byte v = (byte)(shade * 255f);
                px[y * size + x] = new Color32(v, v, v, (byte)(alpha * 255f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeGradient()
    {
        const int w = 4;
        const int h = 256;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color32[w * h];
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1); // 0 bottom, 1 top
            // Deep forest teal, effectively opaque: the main menu
            // covers the HUD, which must not show through it.
            float r = Mathf.Lerp(0.02f, 0.05f, t);
            float g = Mathf.Lerp(0.10f, 0.22f, t);
            float b = Mathf.Lerp(0.09f, 0.19f, t);
            float a = Mathf.Lerp(1f, 0.97f, t);
            for (int x = 0; x < w; x++)
                px[y * w + x] = new Color(r, g, b, a);
        }
        tex.SetPixels32(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
