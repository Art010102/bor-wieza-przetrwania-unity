using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// UiTheme lives in its own file on purpose: Unity serializes a
// MonoBehaviour component by its script asset, and only the class
// matching the file name survives a scene save/reload.

/// <summary>
/// Genshin-style glass theme applier. SceneBuilder adds this to the
/// Canvas; in Awake it walks every widget (including inactive panels)
/// and assigns the procedural glass sprites by name convention, soft
/// text shadows, glass button states (brighten on hover, darken and
/// squash on press, dim glass when disabled). Layout comes from
/// SceneBuilder; colours baked into the sprites come from UiFactory.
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
        if (n == "AccentLine" || n == "IconDot" || n == "OrnamentDiamond")
        {
            if (n != "AccentLine") img.sprite = UiFactory.Circle;
            img.raycastTarget = false;
            return;
        }
        if (n == "Badge")
        {
            img.sprite = UiFactory.RingBadge;
            img.type = Image.Type.Simple;
            img.color = Color.white;
            img.raycastTarget = false;
            return;
        }
        bool circle = n.StartsWith("CircleBtn_") || n == "Joystick" || n == "Knob"
                      || n == "Handle";
        bool pill = n.StartsWith("Chip_") || n.StartsWith("Pill_") || n == "Slider"
                    || n == "BitePrompt" || n.EndsWith("Bar");
        bool rounded = n.StartsWith("Button_") || n.StartsWith("Card_")
                       || n.EndsWith("Panel") || n == "Fill";
        if (circle)
        {
            img.sprite = UiFactory.Circle;
            img.type = Image.Type.Simple;
            if (n == "Joystick" || n == "Knob" || n == "Handle")
            {
                // Not buttons: whiten, keep requested faintness.
                float a = img.color.a;
                img.color = new Color(1f, 1f, 1f, a);
            }
            // CircleBtn_* keep their requested colour here; StyleButton
            // maps it to a glass tint right after.
        }
        else if (pill)
        {
            img.sprite = UiFactory.Pill;
            img.type = Image.Type.Sliced;
            // Bite prompt asks for amber: give it the warm gold tint.
            img.color = Near(img.color, UiFactory.Amber)
                ? new Color(1f, 0.86f, 0.58f, 1f) : Color.white;
        }
        else if (rounded)
        {
            img.sprite = n == "Fill" ? UiFactory.Pill : UiFactory.Rounded;
            // Bar/slider fills keep their Filled type and their colour;
            // only the sprite changes so ends stay soft.
            if (img.type != Image.Type.Filled)
            {
                img.type = Image.Type.Sliced;
                if (n.EndsWith("Panel")) img.color = Color.white;
            }
        }
    }

    private static void StyleText(Text text)
    {
        text.raycastTarget = false;
        if (text.GetComponent<Shadow>() == null)
        {
            Shadow shadow = text.gameObject.AddComponent<Shadow>();
            shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
            shadow.effectDistance = new Vector2(1.5f, -1.5f);
        }
        if (text.gameObject.name == "TitleText" && text.GetComponent<Outline>() == null)
        {
            Outline outline = text.gameObject.AddComponent<Outline>();
            outline.effectColor = new Color(0.02f, 0.08f, 0.10f, 0.85f);
            outline.effectDistance = new Vector2(2.5f, -2.5f);
        }
    }

    private static void StyleButton(Button button)
    {
        button.transition = Selectable.Transition.ColorTint;
        Navigation nav = button.navigation;
        nav.mode = Navigation.Mode.None;
        button.navigation = nav;
        Image img = button.targetGraphic as Image;
        Color requested = img != null ? img.color : UiFactory.ButtonTeal;
        ApplyGlassStates(button, TintFor(requested));
        if (button.GetComponent<GlassPressScale>() == null)
            button.gameObject.AddComponent<GlassPressScale>();
    }

    /// <summary>
    /// Map a legacy palette colour to a glass tint: amber requests get
    /// a warm gold tint, locked gray gets dim glass, everything else is
    /// plain white (sprite colours show through).
    /// </summary>
    private static Color TintFor(Color requested)
    {
        if (Near(requested, UiFactory.Amber) || Near(requested, UiFactory.AmberSoft))
            return new Color(1f, 0.86f, 0.58f, 1f);
        if (Near(requested, UiFactory.LockedGray))
            return new Color(0.55f, 0.56f, 0.57f, 0.62f);
        if (Near(requested, UiFactory.ChipTeal))
            return new Color(0.92f, 0.94f, 0.95f, 0.88f);
        return Color.white;
    }

    private static bool Near(Color a, Color b)
    {
        return Mathf.Abs(a.r - b.r) < 0.03f && Mathf.Abs(a.g - b.g) < 0.03f
               && Mathf.Abs(a.b - b.b) < 0.03f;
    }

    private static void ApplyGlassStates(Button button, Color tint)
    {
        Image img = button.targetGraphic as Image;
        if (img != null) img.color = tint;
        ColorBlock colors = button.colors;
        colors.normalColor = tint;
        colors.highlightedColor = new Color(
            Mathf.Min(1.25f, tint.r * 1.18f + 0.10f),
            Mathf.Min(1.25f, tint.g * 1.18f + 0.10f),
            Mathf.Min(1.25f, tint.b * 1.18f + 0.10f),
            Mathf.Min(1f, tint.a + 0.15f));
        colors.pressedColor = new Color(tint.r * 0.82f, tint.g * 0.82f,
            tint.b * 0.82f, Mathf.Min(1f, tint.a + 0.20f));
        colors.selectedColor = colors.highlightedColor;
        colors.disabledColor = new Color(0.45f, 0.46f, 0.47f, 0.50f);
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

    /// <summary>Recolour a button including its glass transition states.</summary>
    public static void SetButtonColor(Button button, Color baseColor)
    {
        if (button == null) return;
        ApplyGlassStates(button, TintFor(baseColor));
    }
}

/// <summary>
/// Press squash for glass buttons. Added at runtime by UiTheme, so it
/// never needs scene serialization. BuildingButton cards keep their
/// own squash; this one yields to it to avoid double scaling.
/// </summary>
public class GlassPressScale : MonoBehaviour, IPointerDownHandler, IPointerUpHandler
{
    private Button _button;
    private bool _ownSquash;

    private void Awake()
    {
        _button = GetComponent<Button>();
        _ownSquash = GetComponent<BuildingButton>() == null;
    }

    public void OnPointerDown(PointerEventData eventData)
    {
        if (_ownSquash && _button != null && _button.interactable)
            transform.localScale = Vector3.one * 0.93f;
    }

    public void OnPointerUp(PointerEventData eventData)
    {
        if (_ownSquash) transform.localScale = Vector3.one;
    }

    private void OnDisable()
    {
        if (_ownSquash) transform.localScale = Vector3.one;
    }
}
