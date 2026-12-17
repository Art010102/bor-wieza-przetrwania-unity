using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Main menu flow: the game starts on the main menu (time frozen),
/// drawn over a full-screen gradient with big rounded buttons (amber
/// Continue is the primary action). New Game deletes the local save and
/// reloads the scene fresh; Continue closes the menu (the save was
/// already auto-loaded by GameManager). Settings holds the 7-language
/// pill selector (Localization) and a camera distance slider. The
/// how-to panel shows the localized rules text. All panels and labels
/// are created by SceneBuilder and wired into the public fields below;
/// this class only holds behaviour and re-applies localized texts and
/// pill highlighting on language change. Styling: UiFactory.
/// </summary>
public class MenuController : MonoBehaviour
{
    [Header("Panels")]
    public GameObject MainMenuPanel;
    public GameObject SettingsPanel;
    public GameObject HowToPanel;

    [Header("Labels (re-localized at runtime)")]
    public Text TitleText;
    public Text NewButtonText;
    public Text ContinueButtonText;
    public Text SettingsButtonText;
    public Text HowToButtonText;
    public Text GoogleButtonText;
    public Text SettingsTitleText;
    public Text LanguageLabelText;
    public Text CameraLabelText;
    public Text SettingsBackText;
    public Text HowToTitleText;
    public Text HowToBodyText;
    public Text HowToBackText;

    [Header("Settings controls")]
    public Button LanguageCycleButton;
    public Text LanguageValueText;
    public Slider CameraSlider;
    public Button[] LanguagePillButtons;
    public Text[] LanguagePillTexts;

    private static bool _startFreshAfterReload;

    private void Start()
    {
        if (LanguageCycleButton != null)
            LanguageCycleButton.onClick.AddListener(OnLanguageCycle);
        if (CameraSlider != null)
        {
            CameraSlider.minValue = 9f;
            CameraSlider.maxValue = 30f;
            CameraSlider.value = 11f;
            CameraSlider.onValueChanged.AddListener(OnCameraDistanceChanged);
            // Enforce the design distance at startup: CameraFollow.Distance
            // is serialized into the generated scene, so a scene built
            // before an update keeps the old framing until rebuilt.
            OnCameraDistanceChanged(CameraSlider.value);
        }
        Localization.OnLanguageChanged += RefreshTexts;
        if (GoogleAuth.Instance != null)
            GoogleAuth.Instance.OnSignInChanged += OnGoogleSignInChanged;
        RefreshTexts();

        // Menu panel waits under the loading screen; entrance runs
        // from OnWorldReady once the island backdrop is live.
        ShowMainMenu(animate: false);
    }

    private void OnDestroy()
    {
        Localization.OnLanguageChanged -= RefreshTexts;
        if (GoogleAuth.Instance != null)
            GoogleAuth.Instance.OnSignInChanged -= OnGoogleSignInChanged;
    }

    public void ShowMainMenu() => ShowMainMenu(animate: true);

    private void ShowMainMenu(bool animate)
    {
        if (MainMenuPanel != null) MainMenuPanel.SetActive(true);
        if (SettingsPanel != null) SettingsPanel.SetActive(false);
        if (HowToPanel != null) HowToPanel.SetActive(false);
        Time.timeScale = 0f;
        if (GameManager.Instance != null) GameManager.Instance.GameStarted = false;
        if (animate) PlayEntrance();
    }

    /// <summary>Map preload finished: live island backdrop, entrance.</summary>
    public void OnWorldReady()
    {
        if (_startFreshAfterReload)
        {
            _startFreshAfterReload = false;
            BeginGame();
            return;
        }
        MenuBackdrop.Instance.SetActive(true);
        FadeGradientToVignette();
        PlayEntrance();
    }

    // Gradient overlay fades to a soft vignette so the 3D island
    // shows through while title and buttons stay legible.
    private void FadeGradientToVignette()
    {
        if (MainMenuPanel == null) return;
        Transform grad = MainMenuPanel.transform.Find("GradientOverlay");
        if (grad == null) return;
        Image img = grad.GetComponent<Image>();
        if (img == null) return;
        UiTween.Run(GradientRoutine(img));
    }

    private IEnumerator GradientRoutine(Image img)
    {
        float t = 0f;
        const float duration = 1.4f;
        while (t < duration)
        {
            t += Time.unscaledDeltaTime;
            float e = UiTween.EaseOutCubic(Mathf.Clamp01(t / duration));
            img.color = new Color(1f, 1f, 1f, Mathf.Lerp(1f, 0.38f, e));
            yield return null;
        }
    }

    /// <summary>Staggered title and button entrance, Genshin style.</summary>
    private void PlayEntrance()
    {
        if (MainMenuPanel == null) return;
        int index = 0;
        foreach (Transform child in MainMenuPanel.transform)
        {
            if (child.name == "GradientOverlay") continue;
            RectTransform rt = child.GetComponent<RectTransform>();
            if (rt == null) continue;
            UiTween.RiseIn(rt, delay: 0.10f + index * 0.08f,
                duration: 0.6f, rise: child.name == "TitleText" ? 26f : 48f);
            index++;
        }
    }

    private void BeginGame()
    {
        StartCoroutine(BeginGameRoutine());
    }

    private IEnumerator BeginGameRoutine()
    {
        // Fade through dark into gameplay, camera blends from the
        // menu orbit to hero framing, HUD elements slide in.
        yield return LoadingScreen.Instance.FadeThrough(() =>
        {
            if (MainMenuPanel != null) MainMenuPanel.SetActive(false);
            if (SettingsPanel != null) SettingsPanel.SetActive(false);
            if (HowToPanel != null) HowToPanel.SetActive(false);
            MenuBackdrop.Instance.SetActive(false);
            Time.timeScale = 1f;
            if (GameManager.Instance != null)
            {
                GameManager.Instance.GameStarted = true;
                if (GameManager.Instance.Hud != null)
                    GameManager.Instance.Hud.PlayEntrance();
            }
        });
    }

    // ---- Button handlers (wired in SceneBuilder) ----

    public void OnNewGame()
    {
        SaveSystem.DeleteSave();
        _startFreshAfterReload = true;
        Time.timeScale = 1f;
        SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
    }

    public void OnContinue()
    {
        BeginGame();
    }

    public void OnOpenSettings()
    {
        if (MainMenuPanel != null) MainMenuPanel.SetActive(false);
        UiTween.Sheet(SettingsPanel, true, new Vector2(0f, -90f));
    }

    public void OnOpenHowTo()
    {
        if (MainMenuPanel != null) MainMenuPanel.SetActive(false);
        UiTween.Sheet(HowToPanel, true, new Vector2(0f, -90f));
    }

    public void OnBackToMenu()
    {
        if (SettingsPanel != null && SettingsPanel.activeSelf)
            UiTween.Sheet(SettingsPanel, false, new Vector2(0f, -90f));
        if (HowToPanel != null && HowToPanel.activeSelf)
            UiTween.Sheet(HowToPanel, false, new Vector2(0f, -90f));
        if (MainMenuPanel != null) MainMenuPanel.SetActive(true);
        PlayEntrance();
    }

    public void OnGoogleButton()
    {
        if (GoogleAuth.Instance == null) return;
        if (GoogleAuth.Instance.IsSignedIn) GoogleAuth.Instance.SignOut();
        else GoogleAuth.Instance.SignIn();
    }

    private void OnGoogleSignInChanged(bool signedIn)
    {
        RefreshTexts();
    }

    /// <summary>Cycles to the next of the 7 languages.</summary>
    public void OnLanguageCycle()
    {
        int next = ((int)Localization.Current + 1) % Localization.LanguageNames.Length;
        Localization.SetLanguageByIndex(next);
    }

    /// <summary>Language pill tapped in settings (index = GameLanguage).</summary>
    public void OnLanguagePill(int index)
    {
        Localization.SetLanguageByIndex(index);
    }

    private void OnCameraDistanceChanged(float value)
    {
        CameraFollow cam = FindAnyObjectByType<CameraFollow>();
        if (cam != null) cam.Distance = value;
    }

    private void RefreshTexts()
    {
        if (TitleText != null) TitleText.text = Localization.Get("game_title");
        if (NewButtonText != null) NewButtonText.text = Localization.Get("menu_new");
        if (ContinueButtonText != null) ContinueButtonText.text = Localization.Get("menu_continue");
        if (SettingsButtonText != null) SettingsButtonText.text = Localization.Get("menu_settings");
        if (HowToButtonText != null) HowToButtonText.text = Localization.Get("menu_howto");
        if (SettingsTitleText != null) SettingsTitleText.text = Localization.Get("settings_title");
        if (LanguageLabelText != null) LanguageLabelText.text = Localization.Get("settings_language");
        if (CameraLabelText != null) CameraLabelText.text = Localization.Get("settings_camera");
        if (SettingsBackText != null) SettingsBackText.text = Localization.Get("back");
        if (HowToTitleText != null) HowToTitleText.text = Localization.Get("howto_title");
        if (HowToBodyText != null) HowToBodyText.text = Localization.Get("howto_body");
        if (HowToBackText != null) HowToBackText.text = Localization.Get("back");
        if (GoogleButtonText != null)
        {
            GoogleAuth auth = GoogleAuth.Instance;
            GoogleButtonText.text = auth != null && auth.IsSignedIn
                ? "Google: " + auth.PlayerName
                : "Google: Sign in";
        }
        if (LanguageValueText != null)
            LanguageValueText.text = Localization.LanguageNames[(int)Localization.Current];
        RefreshLanguagePills();
    }

    /// <summary>Amber-highlight the active language pill, dim the rest.</summary>
    private void RefreshLanguagePills()
    {
        if (LanguagePillButtons == null) return;
        for (int i = 0; i < LanguagePillButtons.Length; i++)
        {
            bool active = i == (int)Localization.Current;
            UiTheme.SetButtonColor(LanguagePillButtons[i],
                active ? UiFactory.AmberSoft : UiFactory.ButtonTeal);
            if (LanguagePillTexts != null && i < LanguagePillTexts.Length && LanguagePillTexts[i] != null)
            {
                LanguagePillTexts[i].text = Localization.LanguageNames[i];
                LanguagePillTexts[i].color = active ? UiFactory.Gold : UiFactory.TextWhite;
                LanguagePillTexts[i].fontStyle = active ? FontStyle.Bold : FontStyle.Normal;
            }
        }
    }
}
