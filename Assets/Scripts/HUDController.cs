using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Modern mobile HUD (Genshin-style layout, see UiFactory for styling):
/// level badge + slim HP/hunger/XP bars top-left, resource pill chips
/// top-right, joystick bottom-left, circular action cluster bottom-right
/// (big axe button, Use/Fish/Build around it, eat buttons above), the
/// 18-piece build menu as a bottom sheet of cards, Development plan and
/// inventory sheets, pause panel and the fishing bite prompt. Widgets
/// are created by Assets/Editor/SceneBuilder.cs and wired into the
/// public fields below; texts re-localize at runtime through
/// Localization. Bars ease smoothly and pulse when low.
/// </summary>
public class HUDController : MonoBehaviour
{
    [Header("Bars")]
    public Image HpFill;
    public Image HungerFill;
    public Image XpFill;
    public Text HpText;
    public Text HungerText;
    public Text LevelText;

    [Header("Resources")]
    public Text WoodText;
    public Text BerryText;
    public Text FiberText;
    public Text MeatText;
    public Text FishText;
    public Text WoodCaption;
    public Text BerryCaption;
    public Text FiberCaption;
    public Text MeatCaption;
    public Text FishCaption;

    [Header("Panels")]
    public GameObject BuildMenuPanel;
    public GameObject PausePanel;
    public GameObject PlanPanel;
    public GameObject InventoryPanel;
    public Text PlanText;
    public Text InventoryText;
    public Text SiegeText;
    public GameObject BitePrompt;

    [Header("Build buttons (18, created by SceneBuilder)")]
    public Button[] BuildButtons;
    public Text[] BuildButtonLabels;
    public Text BuildTitleText;
    public Text BuildCloseText;

    [Header("Action button labels (re-localized at runtime)")]
    public Text AxeLabel;
    public Text BerryButtonLabel;
    public Text MeatButtonLabel;
    public Text FishButtonLabel;
    public Text UseLabel;
    public Text FishActionLabel;
    public Text BuildLabel;
    public Text PlanButtonLabel;
    public Text InventoryButtonLabel;
    public Text PlanCloseText;
    public Text InventoryCloseText;
    public Text CraftBoatLabel;
    public Text CraftRodLabel;
    public Text CraftGoldenLabel;
    public Text PauseTitleText;
    public Text ResumeLabel;
    public Text SaveLabel;

    private PlayerController _player;
    private ProgressionSystem _progression;

    // Displayed bar fractions, eased toward the real values each frame
    // so HP/hunger/XP drain smoothly instead of stepping.
    private float _hpShown = 1f;
    private float _hungerShown = 1f;
    private float _xpShown;

    private void Start()
    {
        _player = GameManager.Instance != null ? GameManager.Instance.Player : FindAnyObjectByType<PlayerController>();
        _progression = GameManager.Instance != null ? GameManager.Instance.Progression : FindAnyObjectByType<ProgressionSystem>();
        if (GameManager.Instance != null)
            GameManager.Instance.OnResourcesChanged += RefreshResources;
        if (_progression != null)
            _progression.OnXpChanged += RefreshProgression;
        Localization.OnLanguageChanged += RefreshAllTexts;
        RefreshResources();
        RefreshProgression();
        RefreshAllTexts();
        ShowPause(false);
        ShowBitePrompt(false);
        if (BuildMenuPanel != null) BuildMenuPanel.SetActive(false);
        if (PlanPanel != null) PlanPanel.SetActive(false);
        if (InventoryPanel != null) InventoryPanel.SetActive(false);
    }

    private void OnDestroy()
    {
        if (GameManager.Instance != null)
            GameManager.Instance.OnResourcesChanged -= RefreshResources;
        if (_progression != null)
            _progression.OnXpChanged -= RefreshProgression;
        Localization.OnLanguageChanged -= RefreshAllTexts;
    }

    private void Update()
    {
        float ease = 1f - Mathf.Exp(-8f * Time.unscaledDeltaTime);
        if (XpFill != null)
        {
            float target = _progression != null ? _progression.LevelProgress() : 0f;
            _xpShown = Mathf.Lerp(_xpShown, target, ease);
            XpFill.fillAmount = _xpShown;
        }
        if (BitePrompt != null && BitePrompt.activeSelf)
        {
            float pulse = 1f + 0.07f * Mathf.Sin(Time.unscaledTime * 10f);
            BitePrompt.transform.localScale = Vector3.one * pulse;
        }
        if (_player == null) return;
        float hpFrac = _player.MaxHp > 0 ? (float)_player.Hp / _player.MaxHp : 0f;
        float hungerFrac = Mathf.Clamp01(_player.Hunger / 100f);
        _hpShown = Mathf.Lerp(_hpShown, hpFrac, ease);
        _hungerShown = Mathf.Lerp(_hungerShown, hungerFrac, ease);
        if (HpFill != null)
        {
            HpFill.fillAmount = _hpShown;
            // Low HP: pulse toward white so it catches the eye.
            HpFill.color = hpFrac < 0.3f
                ? Color.Lerp(UiFactory.HpRed, Color.white, 0.35f + 0.35f * Mathf.Sin(Time.unscaledTime * 6f))
                : UiFactory.HpRed;
        }
        if (HungerFill != null)
        {
            HungerFill.fillAmount = _hungerShown;
            HungerFill.color = hungerFrac < 0.25f
                ? Color.Lerp(UiFactory.HungerOrange, UiFactory.HpRed, 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * 6f))
                : UiFactory.HungerOrange;
        }
        if (HpText != null) HpText.text = _player.Hp + " / " + _player.MaxHp;
        if (HungerText != null) HungerText.text = Mathf.CeilToInt(_player.Hunger).ToString();
        if (SiegeText != null && GameManager.Instance != null && GameManager.Instance.Siege != null)
        {
            int alive = GameManager.Instance.Siege.AliveCount;
            SiegeText.text = alive > 0 ? Localization.Format("siege_wolves", alive) : "";
        }
    }

    public void RefreshResources()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        if (WoodText != null) WoodText.text = gm.Wood.ToString();
        if (BerryText != null) BerryText.text = gm.Berry.ToString();
        if (FiberText != null) FiberText.text = gm.Fiber.ToString();
        if (MeatText != null) MeatText.text = gm.RawMeat + " / " + gm.CookedMeat;
        if (FishText != null) FishText.text = gm.RawFish + " / " + gm.CookedFish;
        RefreshBuildButtons();
        RefreshInventoryText();
    }

    public void RefreshProgression()
    {
        if (_progression == null) return;
        if (LevelText != null)
            LevelText.text = Localization.Get("level") + " " + _progression.Level + "  •  " + _progression.TotalXp + " " + Localization.Get("xp");
        // XpFill is eased toward LevelProgress() in Update.
        RefreshBuildButtons();
        RefreshPlanText();
        RefreshInventoryText();
    }

    private void RefreshAllTexts()
    {
        if (WoodCaption != null) WoodCaption.text = Localization.Get("wood");
        if (BerryCaption != null) BerryCaption.text = Localization.Get("berry");
        if (FiberCaption != null) FiberCaption.text = Localization.Get("fiber");
        if (MeatCaption != null) MeatCaption.text = Localization.Get("meat_cooked");
        if (FishCaption != null) FishCaption.text = Localization.Get("fish_cooked");
        if (AxeLabel != null) AxeLabel.text = Localization.Get("axe");
        if (BerryButtonLabel != null) BerryButtonLabel.text = Localization.Get("berry");
        if (MeatButtonLabel != null) MeatButtonLabel.text = Localization.Get("meat_cooked");
        if (FishButtonLabel != null) FishButtonLabel.text = Localization.Get("fish_cooked");
        if (UseLabel != null) UseLabel.text = Localization.Get("use");
        if (FishActionLabel != null) FishActionLabel.text = Localization.Get("fish_action");
        if (BuildLabel != null) BuildLabel.text = Localization.Get("build");
        if (BuildTitleText != null) BuildTitleText.text = Localization.Get("build");
        if (PlanButtonLabel != null) PlanButtonLabel.text = Localization.Get("plan_title");
        if (InventoryButtonLabel != null) InventoryButtonLabel.text = Localization.Get("inventory_title");
        if (BuildCloseText != null) BuildCloseText.text = Localization.Get("close");
        if (PlanCloseText != null) PlanCloseText.text = Localization.Get("close");
        if (InventoryCloseText != null) InventoryCloseText.text = Localization.Get("close");
        if (CraftBoatLabel != null) CraftBoatLabel.text = Localization.Get("craft_boat");
        if (CraftRodLabel != null) CraftRodLabel.text = Localization.Get("craft_rod");
        if (CraftGoldenLabel != null) CraftGoldenLabel.text = Localization.Get("craft_golden_rod");
        if (PauseTitleText != null) PauseTitleText.text = Localization.Get("pause_title");
        if (ResumeLabel != null) ResumeLabel.text = Localization.Get("resume");
        if (SaveLabel != null) SaveLabel.text = Localization.Get("save_game");
        RefreshProgression();
        RefreshResources();
    }

    /// <summary>Build buttons show name + cost, or the required level while locked.</summary>
    public void RefreshBuildButtons()
    {
        if (BuildButtons == null) return;
        for (int i = 0; i < BuildButtons.Length && i < BuildingSystem.AllTypes.Length; i++)
        {
            BuildingType type = BuildingSystem.AllTypes[i];
            bool unlocked = _progression == null || _progression.IsUnlocked(type);
            if (BuildButtons[i] != null)
            {
                BuildButtons[i].interactable = unlocked;
                UiTheme.SetButtonColor(BuildButtons[i],
                    unlocked ? UiFactory.CardTeal : UiFactory.LockedGray);
            }
            if (BuildButtonLabels != null && i < BuildButtonLabels.Length && BuildButtonLabels[i] != null)
            {
                if (unlocked)
                {
                    BuildingSystem.GetCost(type, out int wood, out int fiber);
                    BuildButtonLabels[i].text = Localization.BuildingName(type) + "\n"
                        + Localization.Format("cost", wood, fiber);
                    BuildButtonLabels[i].color = UiFactory.TextWhite;
                }
                else
                {
                    BuildButtonLabels[i].text = Localization.BuildingName(type) + "\n"
                        + Localization.Format("locked_level", ProgressionSystem.RequiredLevel(type));
                    BuildButtonLabels[i].color = UiFactory.TextDim;
                }
            }
        }
    }

    public void RefreshPlanText()
    {
        if (PlanText == null || _progression == null) return;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Localization.Get("plan_title"));
        for (int level = 1; level <= ProgressionSystem.MaxLevel; level++)
        {
            string marker = level == _progression.Level ? "▶ " : (level < _progression.Level ? "✓ " : "  ");
            sb.Append(marker);
            sb.Append(Localization.Get("level")).Append(' ').Append(level);
            sb.Append(" (").Append(ProgressionSystem.Thresholds[level - 1]).Append(' ').Append(Localization.Get("xp")).Append("): ");
            var names = new System.Collections.Generic.List<string>();
            foreach (BuildingType t in ProgressionSystem.UnlocksAtLevel(level))
                names.Add(Localization.BuildingName(t));
            if (level == 5) { names.Add(Localization.Get("craft_boat")); names.Add(Localization.Get("craft_rod")); }
            if (level == 10) names.Add(Localization.Get("craft_golden_rod"));
            sb.AppendLine(string.Join(", ", names));
        }
        PlanText.text = sb.ToString();
    }

    public void RefreshInventoryText()
    {
        if (InventoryText == null) return;
        GameManager gm = GameManager.Instance;
        if (gm == null) return;
        var sb = new System.Text.StringBuilder();
        sb.AppendLine(Localization.Get("inventory_title"));
        sb.AppendLine(Localization.Get("wood") + ": " + gm.Wood);
        sb.AppendLine(Localization.Get("berry") + ": " + gm.Berry);
        sb.AppendLine(Localization.Get("fiber") + ": " + gm.Fiber);
        sb.AppendLine(Localization.Get("meat_raw") + ": " + gm.RawMeat + "  •  " + Localization.Get("meat_cooked") + ": " + gm.CookedMeat);
        sb.AppendLine(Localization.Get("fish_raw") + ": " + gm.RawFish + "  •  " + Localization.Get("fish_cooked") + ": " + gm.CookedFish);
        sb.AppendLine(Localization.Get("craft_boat") + ": " + (gm.HasBoat ? Localization.Get("owned") : "-"));
        sb.AppendLine(Localization.Get("craft_rod") + ": " + (gm.HasRod ? Localization.Get("owned") : "-"));
        sb.AppendLine(Localization.Get("craft_golden_rod") + ": " + (gm.HasGoldenRod ? Localization.Get("owned") : "-"));
        InventoryText.text = sb.ToString();
    }

    public void ShowBitePrompt(bool show)
    {
        if (BitePrompt != null) BitePrompt.SetActive(show);
    }

    // ---- Button handlers (wired in SceneBuilder) ----

    public void OnAxeButton()
    {
        if (_player != null) _player.SwingAxe();
    }

    public void OnEatBerryButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.EatBerry();
    }

    public void OnEatMeatButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.EatCookedMeat();
    }

    public void OnEatFishButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.EatCookedFish();
    }

    public void OnUseButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.Interact();
    }

    public void OnFishButton()
    {
        FishingSystem fishing = GameManager.Instance != null ? GameManager.Instance.Fishing : null;
        if (fishing != null && fishing.OnFishButton()) ShowBitePrompt(false);
    }

    public void OnToggleBuildMenu()
    {
        bool show = BuildMenuPanel != null && !BuildMenuPanel.activeSelf;
        UiTween.Sheet(BuildMenuPanel, show, new Vector2(0f, -260f));
        if (show)
        {
            if (PlanPanel != null) PlanPanel.SetActive(false);
            if (InventoryPanel != null) InventoryPanel.SetActive(false);
        }
        RefreshBuildButtons();
    }

    public void OnTogglePlan()
    {
        bool show = PlanPanel != null && !PlanPanel.activeSelf;
        UiTween.Sheet(PlanPanel, show, new Vector2(0f, -120f));
        if (show)
        {
            if (BuildMenuPanel != null) BuildMenuPanel.SetActive(false);
            if (InventoryPanel != null) InventoryPanel.SetActive(false);
        }
        RefreshPlanText();
    }

    public void OnToggleInventory()
    {
        bool show = InventoryPanel != null && !InventoryPanel.activeSelf;
        UiTween.Sheet(InventoryPanel, show, new Vector2(0f, -120f));
        if (show)
        {
            if (BuildMenuPanel != null) BuildMenuPanel.SetActive(false);
            if (PlanPanel != null) PlanPanel.SetActive(false);
        }
        RefreshInventoryText();
    }

    public void OnCraftBoat()
    {
        if (GameManager.Instance != null) GameManager.Instance.CraftBoat();
        RefreshInventoryText();
    }

    public void OnCraftRod()
    {
        if (GameManager.Instance != null) GameManager.Instance.CraftRod();
        RefreshInventoryText();
    }

    public void OnCraftGoldenRod()
    {
        if (GameManager.Instance != null) GameManager.Instance.CraftGoldenRod();
        RefreshInventoryText();
    }

    public void OnSelectBuilding(int typeIndex)
    {
        if (GameManager.Instance != null && GameManager.Instance.Buildings != null)
        {
            // typeIndex is the BuildingType value; SceneBuilder passes the enum value.
            if (typeIndex >= 0 && typeIndex < System.Enum.GetValues(typeof(BuildingType)).Length)
                GameManager.Instance.Buildings.Select((BuildingType)typeIndex);
        }
    }

    public void OnCancelBuilding()
    {
        if (GameManager.Instance != null && GameManager.Instance.Buildings != null)
            GameManager.Instance.Buildings.CancelSelection();
    }

    public void OnPauseButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.TogglePause();
    }

    public void OnResumeButton()
    {
        if (GameManager.Instance != null) GameManager.Instance.SetPaused(false);
    }

    public void OnSaveButton()
    {
        SaveSystem.SaveFromGame();
        if (GoogleAuth.Instance != null) GoogleAuth.Instance.SyncCurrentSaveToCloud();
    }

    public void ShowPause(bool show)
    {
        if (PausePanel == null) return;
        if (show) UiTween.Sheet(PausePanel, true, new Vector2(0f, -70f), 0.32f);
        else PausePanel.SetActive(false);
    }

    /// <summary>
    /// HUD entrance at game start: widgets rise in with a short
    /// stagger, Genshin style. Widgets live as canvas siblings;
    /// panels and menu are skipped.
    /// </summary>
    public void PlayEntrance()
    {
        int index = 0;
        foreach (Transform child in transform)
        {
            string n = child.name;
            if (n.EndsWith("Panel") || n == "GradientOverlay") continue;
            RectTransform rt = child.GetComponent<RectTransform>();
            if (rt == null) continue;
            UiTween.RiseIn(rt, delay: 0.05f + index * 0.035f,
                duration: 0.5f, rise: 34f);
            index++;
        }
    }
}
