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

/// <summary>
/// Runtime theme applier. SceneBuilder adds this to the Canvas; in Awake
/// it walks every widget (including inactive panels) and assigns the
/// procedural sprites by name convention, soft text shadows, and modern
/// button colour transitions. Layout and colours come from SceneBuilder.
/// </summary>
public class UiTheme : MonoBehaviour
{
    private void Awake()
    {
        foreach (Image img in GetComponentsInChildren<Image>(true))
            StyleImage(img);
        foreach (Text text in GetComponentsInChildren<Text>(true))
            StyleText(text);
        foreach (Button button in GetComponentsInChildren<Button>(true))
            StyleButton(button);
    }

    private static void StyleImage(Image img)
    {
        string n = img.gameObject.name;
        if (n == "GradientOverlay")
        {
            img.sprite = UiFactory.Gradient;
            img.type = Image.Type.Simple;
            img.color = Color.white;
            img.raycastTarget = false;
            return;
        }
        if (n == "AccentLine" || n == "IconDot")
        {
            if (n == "IconDot") img.sprite = UiFactory.Circle;
            img.raycastTarget = false;
            return;
        }
        bool circle = n.StartsWith("CircleBtn_") || n == "Joystick" || n == "Knob"
                      || n == "Handle" || n == "Badge";
        bool pill = n.StartsWith("Chip_") || n.StartsWith("Pill_") || n == "Slider"
                    || n == "BitePrompt" || n.EndsWith("Bar");
        bool rounded = n.StartsWith("Button_") || n.StartsWith("Card_")
                       || n.EndsWith("Panel") || n == "Fill";
        if (circle)
        {
            img.sprite = UiFactory.Circle;
            img.type = Image.Type.Simple;
        }
        else if (pill)
        {
            img.sprite = UiFactory.Pill;
            img.type = Image.Type.Sliced;
        }
        else if (rounded)
        {
            img.sprite = UiFactory.Rounded;
            // Bar/slider fills keep their Filled type; the rounded sprite
            // gives them soft ends.
            if (img.type != Image.Type.Filled) img.type = Image.Type.Sliced;
        }
    }

    private static void StyleText(Text text)
    {
        text.raycastTarget = false;
        if (text.GetComponent<Shadow>() == null)
        {
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.45f);
            shadow.effectDistance = new Vector2(2f, -2f);
        }
        if (text.gameObject.name == "TitleText" && text.GetComponent<Outline>() == null)
        {
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.10f, 0.08f, 0.9f);
            outline.effectDistance = new Vector2(3f, -3f);
        }
    }

    private static void StyleButton(Button button)
    {
        button.transition = Selectable.Transition.ColorTint;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        Image img = button.targetGraphic as Image;
        Color baseColor = img != null ? img.color : UiFactory.ButtonTeal;
        ColorBlock colors = button.colors;
        colors.normalColor = baseColor;
        colors.highlightedColor = Lighten(baseColor, 1.18f);
        colors.pressedColor = Darken(baseColor, 0.78f);
        colors.selectedColor = Lighten(baseColor, 1.10f);
        colors.disabledColor = new Color(0.35f, 0.38f, 0.36f, 0.55f);
        colors.colorMultiplier = 1f;
        colors.fadeDuration = 0.08f;
        button.colors = colors;
    }

    public static Color Lighten(Color c, float factor)
    {
        return new Color(Mathf.Clamp01(c.r * factor + 0.04f),
                         Mathf.Clamp01(c.g * factor + 0.04f),
                         Mathf.Clamp01(c.b * factor + 0.04f), c.a);
    }

    public static Color Darken(Color c, float factor)
    {
        return new Color(c.r * factor, c.g * factor, c.b * factor, c.a);
    }

    /// <summary>Recolour a button including its transition states.</summary>
    public static void SetButtonColor(Button button, Color baseColor)
    {
        if (button == null) return;
        Image img = button.targetGraphic as Image;
        if (img != null) img.color = baseColor;
        ColorBlock colors = button.colors;
        colors.normalColor = baseColor;
        colors.highlightedColor = Lighten(baseColor, 1.18f);
        colors.pressedColor = Darken(baseColor, 0.78f);
        colors.selectedColor = Lighten(baseColor, 1.10f);
        button.colors = colors;
    }
}
