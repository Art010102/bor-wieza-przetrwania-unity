using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Genshin Impact style glass UI: translucent dark glass surfaces with a
/// thin bright rim, soft inner glow, white text, soft gold as the only
/// accent. No solid opaque rectangles anywhere. Everything procedural
/// at runtime, no external assets.
///
/// Sprites bake their colours (dark glass fill + near-white rim) and are
/// tinted white by UiTheme; button states multiply that tint (brighten
/// on hover, darken on press, dim when disabled). Runtime generation is
/// required because editor-created sprites do not survive the scene
/// YAML save; SceneBuilder lays widgets out, UiTheme styles them in
/// Awake by name convention: CircleBtn_*, Chip_*/Pill_*, Card_*,
/// Button_*, *Panel, *Bar, Badge, Joystick/Knob/Handle.
/// </summary>
public static class UiFactory
{
    // Palette: dark glass + white + soft gold. The teal names are kept
    // as semantic aliases so existing call sites keep compiling; their
    // values are now glass tints, mapped by UiTheme.SetButtonColor.
    public static readonly Color DeepTeal = new Color(0.04f, 0.07f, 0.09f, 0.55f);
    public static readonly Color PanelTeal = new Color(0.05f, 0.08f, 0.10f, 0.62f);
    public static readonly Color ChipTeal = new Color(0.04f, 0.06f, 0.08f, 0.45f);
    public static readonly Color ButtonTeal = new Color(0.06f, 0.09f, 0.11f, 0.50f);
    public static readonly Color CardTeal = new Color(0.06f, 0.09f, 0.11f, 0.55f);
    public static readonly Color LockedGray = new Color(0.35f, 0.36f, 0.37f, 0.45f);
    public static readonly Color Amber = new Color(0.92f, 0.76f, 0.42f, 1f);
    public static readonly Color AmberSoft = new Color(0.92f, 0.76f, 0.42f, 0.95f);
    public static readonly Color Gold = Amber;
    public static readonly Color TextWhite = new Color(0.98f, 0.98f, 0.97f, 1f);
    public static readonly Color TextDim = new Color(0.98f, 0.98f, 0.97f, 0.68f);
    public static readonly Color TextDark = new Color(0.12f, 0.10f, 0.06f, 1f);
    public static readonly Color HpRed = new Color(0.85f, 0.32f, 0.30f, 0.95f);
    public static readonly Color HungerOrange = new Color(0.94f, 0.62f, 0.28f, 0.95f);
    public static readonly Color XpTeal = new Color(0.55f, 0.85f, 0.78f, 0.95f);

    // Baked glass colours inside the sprites.
    private static readonly Color GlassFill = new Color(0.05f, 0.08f, 0.10f, 0.52f);
    private static readonly Color GlassFillDeep = new Color(0.04f, 0.06f, 0.08f, 0.68f);
    private static readonly Color Rim = new Color(0.96f, 0.97f, 0.95f, 0.85f);
    private static readonly Color RimSoft = new Color(0.96f, 0.97f, 0.95f, 0.45f);

    private static Sprite _glassPanel;
    private static Sprite _glassPill;
    private static Sprite _glassCircle;
    private static Sprite _ringBadge;
    private static Sprite _gradient;

    /// <summary>Rounded glass panel, 9-slice, thin bright rim.</summary>
    public static Sprite Rounded
    {
        get { if (_glassPanel == null) _glassPanel = MakeGlassRect(128, 26, 30, GlassFillDeep); return _glassPanel; }
    }

    /// <summary>Fully rounded glass pill, 9-slice, thin bright rim.</summary>
    public static Sprite Pill
    {
        get { if (_glassPill == null) _glassPill = MakeGlassRect(128, 63, 63, GlassFill); return _glassPill; }
    }

    /// <summary>Glass circle: translucent fill, bright rim, inner glow.</summary>
    public static Sprite Circle
    {
        get { if (_glassCircle == null) _glassCircle = MakeGlassCircle(192); return _glassCircle; }
    }

    /// <summary>Minimap-style ring badge with compass ticks.</summary>
    public static Sprite RingBadge
    {
        get { if (_ringBadge == null) _ringBadge = MakeRingBadge(224); return _ringBadge; }
    }

    /// <summary>Scenic title gradient: deep teal sky to warm horizon.</summary>
    public static Sprite Gradient
    {
        get { if (_gradient == null) _gradient = MakeGradient(); return _gradient; }
    }

    private static float RoundedRectDist(float x, float y, float half, float radius)
    {
        float qx = Mathf.Abs(x - half) - (half - radius);
        float qy = Mathf.Abs(y - half) - (half - radius);
        float ax = Mathf.Max(qx, 0f);
        float ay = Mathf.Max(qy, 0f);
        return Mathf.Sqrt(ax * ax + ay * ay) + Mathf.Min(Mathf.Max(qx, qy), 0f) - radius;
    }

    private static Sprite MakeGlassRect(int size, int radius, int border, Color fill)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[size * size];
        float half = size * 0.5f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dist = RoundedRectDist(x + 0.5f, y + 0.5f, half, radius);
                float cover = Mathf.Clamp01(0.5f - dist);
                // Rim band just inside the edge, soft inner glow below it.
                float rim = Mathf.Clamp01(1f - Mathf.Abs(dist + 1.6f) / 1.8f);
                float glow = Mathf.Clamp01(1f - Mathf.Abs(dist + 7f) / 9f) * 0.35f;
                Color c = fill;
                // Gentle top light so the glass feels lit from above.
                float light = 0.85f + 0.30f * (y / (float)size);
                c.r *= light; c.g *= light; c.b *= light;
                c = Color.Lerp(c, RimSoft, glow);
                c = Color.Lerp(c, Rim, rim);
                c.a = Mathf.Max(fill.a, rim * Rim.a) * cover;
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f),
            100f, 0, SpriteMeshType.FullRect, new Vector4(border, border, border, border));
    }

    private static Sprite MakeGlassCircle(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[size * size];
        float half = size * 0.5f;
        float r = half - 2f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float dist = d - r;
                float cover = Mathf.Clamp01(0.5f - dist);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(dist + 1.8f) / 2.0f);
                float innerRing = Mathf.Clamp01(1f - Mathf.Abs(d - r * 0.82f) / 1.6f) * 0.35f;
                float glow = Mathf.Clamp01(1f - d / r) * 0.18f;
                // Highlight toward the top, like light on a glass dome.
                float light = 0.80f + 0.45f * Mathf.Clamp01((dy / r) * 0.5f + 0.5f);
                Color c = GlassFill;
                c.r *= light; c.g *= light; c.b *= light;
                c = Color.Lerp(c, RimSoft, Mathf.Max(innerRing, glow));
                c = Color.Lerp(c, Rim, rim);
                c.a = Mathf.Max(GlassFill.a, rim * Rim.a) * cover;
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeRingBadge(int size)
    {
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[size * size];
        float half = size * 0.5f;
        float r = half - 3f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x + 0.5f - half;
                float dy = y + 0.5f - half;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                float dist = d - r;
                float cover = Mathf.Clamp01(0.5f - dist);
                float rim = Mathf.Clamp01(1f - Mathf.Abs(dist + 2.2f) / 2.4f);
                float innerRing = Mathf.Clamp01(1f - Mathf.Abs(d - r * 0.78f) / 1.8f) * 0.55f;
                // Compass ticks every 30 degrees on the outer ring.
                float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                float tickPhase = Mathf.Abs(Mathf.Repeat(ang + 15f, 30f) - 15f);
                float tick = (d > r * 0.86f && d < r * 0.99f && tickPhase > 13.4f) ? 0.8f : 0f;
                float light = 0.85f + 0.35f * Mathf.Clamp01((dy / r) * 0.5f + 0.5f);
                Color c = GlassFillDeep;
                c.r *= light; c.g *= light; c.b *= light;
                c = Color.Lerp(c, RimSoft, Mathf.Max(innerRing, tick));
                c = Color.Lerp(c, Rim, rim);
                c.a = Mathf.Max(GlassFillDeep.a, rim * Rim.a) * cover;
                px[y * size + x] = c;
            }
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private static Sprite MakeGradient()
    {
        const int w = 4;
        const int h = 512;
        var tex = new Texture2D(w, h, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * h];
        // Genshin title-screen sky: deep teal zenith, soft teal middle,
        // warm amber horizon glow near the bottom, dark base.
        Color zenith = new Color(0.03f, 0.16f, 0.22f, 1f);
        Color mid = new Color(0.10f, 0.38f, 0.42f, 1f);
        Color horizon = new Color(0.85f, 0.62f, 0.34f, 1f);
        Color baseDark = new Color(0.03f, 0.07f, 0.08f, 1f);
        for (int y = 0; y < h; y++)
        {
            float t = y / (float)(h - 1); // 0 bottom, 1 top
            Color c;
            if (t < 0.16f) c = Color.Lerp(baseDark, horizon, Mathf.SmoothStep(0f, 1f, t / 0.16f));
            else if (t < 0.38f) c = Color.Lerp(horizon, mid, Mathf.SmoothStep(0f, 1f, (t - 0.16f) / 0.22f));
            else c = Color.Lerp(mid, zenith, Mathf.SmoothStep(0f, 1f, (t - 0.38f) / 0.62f));
            c.a = 1f; // opaque: menu must cover the HUD
            for (int x = 0; x < w; x++)
                px[y * w + x] = c;
        }
        tex.SetPixels(px);
        tex.Apply();
        return Sprite.Create(tex, new Rect(0, 0, w, h), new Vector2(0.5f, 0.5f), 100f);
    }
}
