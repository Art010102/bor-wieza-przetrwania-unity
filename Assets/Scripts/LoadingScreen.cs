using System;
using System.Collections;
using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Studio loading screen in the Genshin title/loading language:
/// scenic gradient, small title with ornament, a row of seven
/// element orbs lighting up in sequence, thin gold progress bar
/// with percentage, rotating localized gameplay tips, fade in/out.
/// Built fully at runtime on its own top canvas so no scene rebuild
/// is needed. Progress is real: GameManager reports fractions from
/// model preload and stepped world generation.
/// </summary>
public class LoadingScreen : MonoBehaviour
{
    private static LoadingScreen _instance;

    private CanvasGroup _group;
    private Image _barFill;
    private Text _percentText;
    private Text _tipText;
    private Text _stageText;
    private Image[] _orbs;
    private float _shown;
    private float _target;
    private bool _visible;
    private float _tipTimer;
    private int _tipIndex;

    private static readonly Color[] OrbColors =
    {
        new Color(0.45f, 0.85f, 0.75f), // anemo teal
        new Color(0.55f, 0.45f, 0.95f), // electro violet
        new Color(0.95f, 0.55f, 0.30f), // pyro orange
        new Color(0.35f, 0.65f, 0.95f), // hydro blue
        new Color(0.55f, 0.85f, 0.40f), // dendro green
        new Color(0.65f, 0.90f, 0.95f), // cryo ice
        new Color(0.95f, 0.80f, 0.40f), // geo gold
    };

    public static LoadingScreen Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("LoadingScreen");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<LoadingScreen>();
                _instance.Build();
            }
            return _instance;
        }
    }

    private static Font UiFont =>
        Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf")
        ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

    private void Build()
    {
        var canvasGo = new GameObject("LoadingCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = 1000;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        _group = canvasGo.AddComponent<CanvasGroup>();
        _group.alpha = 0f;
        _group.blocksRaycasts = false;
        canvasGo.SetActive(false);

        // Scenic gradient backdrop.
        Image bg = MakeImage(canvasGo.transform, "Gradient", UiFactory.Gradient);
        Stretch(bg.rectTransform);
        bg.color = Color.white;

        // Small title with ornament, upper third.
        Text title = MakeText(canvasGo.transform, Localization.Get("game_title"),
            new Vector2(0f, 300f), new Vector2(980f, 110f), 64, FontStyle.Bold);
        title.color = UiFactory.TextWhite;
        Outline outline = title.gameObject.AddComponent<Outline>();
        outline.effectColor = new Color(0.02f, 0.08f, 0.10f, 0.85f);
        outline.effectDistance = new Vector2(2.5f, -2.5f);
        MakeLine(canvasGo.transform, new Vector2(-110f, 238f));
        MakeLine(canvasGo.transform, new Vector2(110f, 238f));
        Image diamond = MakeImage(canvasGo.transform, "Diamond", UiFactory.Circle);
        diamond.rectTransform.anchoredPosition = new Vector2(0f, 238f);
        diamond.rectTransform.sizeDelta = new Vector2(20f, 20f);
        diamond.color = UiFactory.Gold;
        diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        // Seven element orbs lighting in sequence, Genshin loading style.
        _orbs = new Image[OrbColors.Length];
        for (int i = 0; i < OrbColors.Length; i++)
        {
            Image orb = MakeImage(canvasGo.transform, "Orb" + i, UiFactory.Circle);
            orb.rectTransform.anchoredPosition =
                new Vector2((i - 3) * 92f, 60f);
            orb.rectTransform.sizeDelta = new Vector2(64f, 64f);
            orb.color = Dim(OrbColors[i]);
            _orbs[i] = orb;
        }

        _stageText = MakeText(canvasGo.transform, "", new Vector2(0f, -40f),
            new Vector2(900f, 56f), 32, FontStyle.Normal);
        _stageText.color = UiFactory.TextDim;

        // Thin gold progress bar with glass track.
        Image track = MakeImage(canvasGo.transform, "BarTrack", UiFactory.Pill);
        track.rectTransform.anchoredPosition = new Vector2(0f, -110f);
        track.rectTransform.sizeDelta = new Vector2(760f, 16f);
        track.type = Image.Type.Sliced;
        _barFill = MakeImage(canvasGo.transform, "BarFill", UiFactory.Pill);
        _barFill.rectTransform.anchoredPosition = new Vector2(0f, -110f);
        _barFill.rectTransform.sizeDelta = new Vector2(760f, 16f);
        _barFill.type = Image.Type.Filled;
        _barFill.fillMethod = Image.FillMethod.Horizontal;
        _barFill.fillOrigin = 0;
        _barFill.fillAmount = 0f;
        _barFill.color = UiFactory.Gold;

        _percentText = MakeText(canvasGo.transform, "0%", new Vector2(0f, -168f),
            new Vector2(300f, 56f), 34, FontStyle.Bold);
        _percentText.color = UiFactory.TextWhite;

        _tipText = MakeText(canvasGo.transform, "", new Vector2(0f, -330f),
            new Vector2(920f, 130f), 32, FontStyle.Normal);
        _tipText.color = UiFactory.TextDim;
    }

    private static Color Dim(Color c) => new Color(c.r, c.g, c.b, 0.22f);

    private Image MakeImage(Transform parent, string name, Sprite sprite)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        return img;
    }

    private Text MakeText(Transform parent, string value, Vector2 pos,
        Vector2 size, int fontSize, FontStyle style)
    {
        var go = new GameObject("Text");
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Text text = go.AddComponent<Text>();
        text.font = UiFont;
        text.text = value;
        text.fontSize = fontSize;
        text.fontStyle = style;
        text.alignment = TextAnchor.MiddleCenter;
        text.raycastTarget = false;
        Shadow shadow = go.AddComponent<Shadow>();
        shadow.effectColor = new Color(0f, 0f, 0f, 0.55f);
        shadow.effectDistance = new Vector2(1.5f, -1.5f);
        return text;
    }

    private void MakeLine(Transform parent, Vector2 pos)
    {
        Image line = MakeImage(parent, "AccentLine", null);
        line.rectTransform.anchoredPosition = pos;
        line.rectTransform.sizeDelta = new Vector2(180f, 3f);
        line.color = UiFactory.Gold;
    }

    private static void Stretch(RectTransform rt)
    {
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
    }

    // ---- Public flow ----

    public void Show()
    {
        _visible = true;
        _shown = 0f;
        _target = 0f;
        _tipIndex = UnityEngine.Random.Range(0, 5);
        _tipTimer = 0f;
        RefreshTip();
        transform.GetChild(0).gameObject.SetActive(true);
        _group.blocksRaycasts = true;
        UiTween.Fade(_group, _group.alpha, 1f, 0.35f);
    }

    public void SetProgress(float fraction, string stageKey = null)
    {
        _target = Mathf.Clamp01(fraction);
        if (stageKey != null && _stageText != null)
            _stageText.text = Localization.Get(stageKey);
    }

    public IEnumerator HideRoutine()
    {
        _target = 1f;
        // Let the bar visibly complete before fading, studio style.
        float end = Time.unscaledTime + 0.45f;
        while (Time.unscaledTime < end) yield return null;
        yield return UiTween.FadeRoutinePublic(_group, 1f, 0f, 0.5f);
        _visible = false;
        _group.blocksRaycasts = false;
        transform.GetChild(0).gameObject.SetActive(false);
    }

    /// <summary>Fade to dark, run action mid-fade, fade back. Menu to game.</summary>
    public IEnumerator FadeThrough(Action midAction)
    {
        transform.GetChild(0).gameObject.SetActive(true);
        _group.blocksRaycasts = true;
        yield return UiTween.FadeRoutinePublic(_group, _group.alpha, 1f, 0.4f);
        midAction?.Invoke();
        yield return UiTween.WaitUnscaled(0.15f);
        yield return UiTween.FadeRoutinePublic(_group, 1f, 0f, 0.55f);
        _group.blocksRaycasts = false;
        if (!_visible) transform.GetChild(0).gameObject.SetActive(false);
    }

    private void RefreshTip()
    {
        if (_tipText != null)
            _tipText.text = Localization.Get("tip_" + (_tipIndex % 5 + 1));
    }

    private void Update()
    {
        if (!_visible && _group.alpha <= 0f) return;
        float ease = 1f - Mathf.Exp(-6f * Time.unscaledDeltaTime);
        _shown = Mathf.Lerp(_shown, _target, ease);
        if (_barFill != null) _barFill.fillAmount = _shown;
        if (_percentText != null)
            _percentText.text = Mathf.RoundToInt(_shown * 100f) + "%";

        // Orbs light up in sequence, wave travelling left to right.
        float wave = Time.unscaledTime * 2.2f;
        for (int i = 0; i < _orbs.Length; i++)
        {
            float phase = Mathf.Clamp01(1f - Mathf.Abs((wave % 9f) - i) / 1.6f);
            Color c = OrbColors[i];
            _orbs[i].color = new Color(c.r, c.g, c.b, 0.22f + 0.78f * phase);
            float s = 64f * (1f + 0.16f * phase);
            _orbs[i].rectTransform.sizeDelta = new Vector2(s, s);
        }

        _tipTimer += Time.unscaledDeltaTime;
        if (_tipTimer > 4.5f)
        {
            _tipTimer = 0f;
            _tipIndex++;
            CanvasGroup tipGroup = UiTween.EnsureGroup(_tipText.gameObject);
            UiTween.Run(TipSwap(tipGroup));
        }
    }

    private IEnumerator TipSwap(CanvasGroup tipGroup)
    {
        yield return UiTween.FadeRoutinePublic(tipGroup, 1f, 0f, 0.3f);
        RefreshTip();
        yield return UiTween.FadeRoutinePublic(tipGroup, 0f, 1f, 0.3f);
    }
}
