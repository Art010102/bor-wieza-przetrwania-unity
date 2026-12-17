using UnityEngine;
using UnityEngine.UI;

// UiTheme lives in its own file on purpose: Unity serializes a
// MonoBehaviour component by its script asset, and only the class
// matching the file name survives a scene save/reload. When UiTheme
// was declared inside UiFactory.cs, the Canvas component came back
// as "The referenced script (Unknown) on this Behaviour is missing!"
// after every scene rebuild.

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
