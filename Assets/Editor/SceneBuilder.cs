using UnityEditor;
using UnityEditor.Build;
using UnityEditor.Events;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using UnityEngine.UI;

/// <summary>
/// Builds Assets/Scenes/Main.unity entirely from code (scenes are YAML and
/// this project is kept text-only). Run from the Unity menu:
///   Bor -> Build Main Scene
/// Then press Play, or build Android via Bor -> Configure Android, then
/// File -> Build Settings -> Android -> Build.
///
/// The scene contains: world systems (island, neighbours, buildings,
/// siege, progression, boat, fishing, Google auth stub), Borys, camera,
/// the modern mobile HUD (level badge + slim bars, resource pill chips,
/// joystick bottom-left, circular action cluster bottom-right, build
/// bottom sheet, plan and inventory sheets) and the menu flow (gradient
/// main menu, settings with 7-language pills, how-to). Styling lives in
/// UiFactory/UiTheme; this class only lays widgets out and wires them.
/// </summary>
public static class SceneBuilder
{
    private const string ScenePath = "Assets/Scenes/Main.unity";

    [MenuItem("Bor/Build Main Scene")]
    public static void BuildMainScene()
    {
        // Unity 7 renders black without a URP asset assigned; make sure
        // the pipeline exists before building anything.
        BorUrpSetup.EnsureUrpSetup();

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- World systems ----
        GameObject systems = new GameObject("GameSystems");
        GameManager gm = systems.AddComponent<GameManager>();
        IslandGenerator island = systems.AddComponent<IslandGenerator>();
        BuildingSystem buildings = systems.AddComponent<BuildingSystem>();
        SiegeManager siege = systems.AddComponent<SiegeManager>();
        ProgressionSystem progression = systems.AddComponent<ProgressionSystem>();
        NeighborIslands neighbors = systems.AddComponent<NeighborIslands>();
        BoatSystem boat = systems.AddComponent<BoatSystem>();
        FishingSystem fishing = systems.AddComponent<FishingSystem>();
        GoogleAuth auth = systems.AddComponent<GoogleAuth>();
        gm.Island = island;
        gm.Buildings = buildings;
        gm.Siege = siege;
        gm.Progression = progression;
        gm.Neighbors = neighbors;
        gm.Boat = boat;
        gm.Fishing = fishing;
        gm.Auth = auth;

        // ---- Sound (clips load from Resources/Audio, no wiring needed) ----
        GameObject audio = new GameObject("AudioManager");
        audio.AddComponent<AudioManager>();

        // ---- Player ----
        GameObject player = new GameObject("Borys");
        player.transform.position = new Vector3(0f, 0f, 3f);
        PlayerController pc = player.AddComponent<PlayerController>();
        gm.Player = pc;

        // ---- Light ----
        GameObject lightGo = new GameObject("Sun");
        Light sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.color = new Color(1f, 0.94f, 0.80f);
        sun.intensity = 1.3f; // directional: unchanged by the Unity 7 punctual-light 1/PI correction
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        lightGo.transform.rotation = Quaternion.Euler(48f, 35f, 0f);
        // Trilight ambient: sky/equator/ground bounce. (ambientLight
        // alone was ignored before because the mode stayed Skybox.)
        RenderSettings.ambientMode = AmbientMode.Trilight;
        RenderSettings.ambientSkyColor = new Color(0.50f, 0.60f, 0.75f);
        RenderSettings.ambientEquatorColor = new Color(0.40f, 0.48f, 0.36f);
        RenderSettings.ambientGroundColor = new Color(0.26f, 0.32f, 0.22f);
        RenderSettings.fog = true;
        RenderSettings.fogColor = new Color(0.66f, 0.78f, 0.82f);
        RenderSettings.fogMode = FogMode.Linear;
        RenderSettings.fogStartDistance = 70f;
        RenderSettings.fogEndDistance = 240f;

        // ---- Camera ----
        GameObject camGo = new GameObject("Main Camera");
        camGo.tag = "MainCamera";
        Camera cam = camGo.AddComponent<Camera>();
        cam.clearFlags = CameraClearFlags.Skybox;
        cam.farClipPlane = 900f;
        camGo.AddComponent<AudioListener>();
        CameraFollow follow = camGo.AddComponent<CameraFollow>();
        follow.Target = player.transform;
        camGo.transform.position = new Vector3(0f, 11f, -4f); // matches CameraFollow framing; it takes over in LateUpdate

        // ---- HUD + menus ----
        HUDController hud = BuildHud(pc, out VirtualJoystick joystick);
        pc.Joystick = joystick;
        gm.Hud = hud;

        // ---- Save ----
        EditorSceneManager.SaveScene(scene, ScenePath);
        EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };
        Debug.Log("Bor: Main scene built at " + ScenePath);
    }

    [MenuItem("Bor/Configure Android")]
    public static void ConfigureAndroid()
    {
        PlayerSettings.companyName = "Art010102";
        PlayerSettings.productName = "Bór: Wieża Przetrwania";
        PlayerSettings.SetApplicationIdentifier(NamedBuildTarget.Android, "com.bor.wiezaprzetrwania");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.AutoRotation;
        // API 24 is below the minimum Unity supports now (26 since
        // Unity 6.5); ARM64 requires the IL2CPP scripting backend.
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel26;
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64;
        PlayerSettings.SetScriptingBackend(NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        Debug.Log("Bor: Android player settings applied (bundle com.bor.wiezaprzetrwania).");
    }

    // ---------- HUD + menu construction ----------
    //
    // Modern mobile layout (reference 1080x1920, Genshin-style):
    //   top-left     level badge + slim HP / hunger / XP bars, plan and
    //                inventory round buttons under them
    //   top-right    pause circle, resource pill chips below it
    //   top-centre   siege counter chip
    //   bottom-left  virtual joystick
    //   bottom-right circular action cluster: big amber axe button,
    //                Use / Fish / Build around it, eat buttons above
    //   build menu   bottom sheet, 6x3 grid of cards
    //   menus        full-screen gradient, big rounded buttons,
    //                language pills in settings
    // Colours come from UiFactory; rounded/circle/pill sprites and text
    // shadows are applied at runtime by UiTheme (editor-created sprites
    // would not survive the scene save). Widget names carry the style.

    private static HUDController BuildHud(PlayerController pc, out VirtualJoystick joystick)
    {
        GameObject canvasGo = new GameObject("Canvas");
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        CanvasScaler scaler = canvasGo.AddComponent<CanvasScaler>();
        scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1080f, 1920f);
        scaler.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        canvasGo.AddComponent<UiTheme>();

        GameObject es = new GameObject("EventSystem");
        es.AddComponent<EventSystem>();
        es.AddComponent<StandaloneInputModule>();

        HUDController hud = canvasGo.AddComponent<HUDController>();
        MenuController menu = canvasGo.AddComponent<MenuController>();

        // ---- Top-left: level badge + slim bars ----
        GameObject badge = MakeShape(canvasGo.transform, "Badge", new Vector2(30f, -30f),
            new Vector2(112f, 112f), Color.white, anchor: new Vector2(0f, 1f), pivot: new Vector2(0f, 1f));
        Text badgeStar = MakeCenterText(badge.transform, "★", Vector2.zero, new Vector2(112f, 112f), 42, TextAnchor.MiddleCenter);
        badgeStar.color = UiFactory.Gold;
        badgeStar.fontStyle = FontStyle.Bold;

        hud.HpFill = MakeBar(canvasGo.transform, "HpBar", new Vector2(162f, -42f), new Vector2(390f, 22f),
            UiFactory.HpRed, out Text hpText);
        hud.HpText = hpText;
        hud.HungerFill = MakeBar(canvasGo.transform, "HungerBar", new Vector2(162f, -72f), new Vector2(390f, 18f),
            UiFactory.HungerOrange, out Text hungerText);
        hud.HungerText = hungerText;
        hud.XpFill = MakeBar(canvasGo.transform, "XpBar", new Vector2(162f, -98f), new Vector2(390f, 8f),
            UiFactory.XpTeal, out Text xpBarText);
        xpBarText.text = "";
        hud.LevelText = MakeLabel(canvasGo.transform, "Poziom 1", new Vector2(162f, -114f), TextAnchor.MiddleLeft, "LevelText");
        hud.LevelText.color = UiFactory.Amber;
        hud.LevelText.fontStyle = FontStyle.Bold;
        hud.LevelText.GetComponent<RectTransform>().sizeDelta = new Vector2(440f, 36f);

        // ---- Top-right: round glass icon row (plan, inventory, pause) ----
        Button planBtn = MakeCircleButton(canvasGo.transform, "Plan", new Vector2(-224f, -30f), 86f,
            anchor: new Vector2(1f, 1f), pivot: new Vector2(1f, 1f), fontSize: 19);
        hud.PlanButtonLabel = FindLabel(planBtn);
        UnityEventTools.AddVoidPersistentListener(planBtn.onClick, hud.OnTogglePlan);
        Button invBtn = MakeCircleButton(canvasGo.transform, "Plecak", new Vector2(-127f, -30f), 86f,
            anchor: new Vector2(1f, 1f), pivot: new Vector2(1f, 1f), fontSize: 19);
        hud.InventoryButtonLabel = FindLabel(invBtn);
        UnityEventTools.AddVoidPersistentListener(invBtn.onClick, hud.OnToggleInventory);
        Button pauseBtn = MakeCircleButton(canvasGo.transform, "II", new Vector2(-30f, -30f), 86f,
            anchor: new Vector2(1f, 1f), pivot: new Vector2(1f, 1f), fontSize: 28);
        UnityEventTools.AddVoidPersistentListener(pauseBtn.onClick, hud.OnPauseButton);

        hud.WoodText = MakeChip(canvasGo.transform, -136f, "Drewno", out Text woodCaption);
        hud.WoodCaption = woodCaption;
        hud.BerryText = MakeChip(canvasGo.transform, -182f, "Jagody", out Text berryCaption);
        hud.BerryCaption = berryCaption;
        hud.FiberText = MakeChip(canvasGo.transform, -228f, "Włókno", out Text fiberCaption);
        hud.FiberCaption = fiberCaption;
        hud.MeatText = MakeChip(canvasGo.transform, -274f, "Mięso", out Text meatCaption);
        hud.MeatCaption = meatCaption;
        hud.FishText = MakeChip(canvasGo.transform, -320f, "Ryba", out Text fishCaption);
        hud.FishCaption = fishCaption;

        // Siege counter chip, top-centre.
        GameObject siegeChip = MakeShape(canvasGo.transform, "Chip_Siege", new Vector2(0f, -36f),
            new Vector2(520f, 54f), UiFactory.ChipTeal, anchor: new Vector2(0.5f, 1f), pivot: new Vector2(0.5f, 1f));
        hud.SiegeText = MakeCenterText(siegeChip.transform, "", Vector2.zero, new Vector2(500f, 54f), 26, TextAnchor.MiddleCenter);
        hud.SiegeText.fontStyle = FontStyle.Bold;
        hud.SiegeText.color = new Color(1f, 0.62f, 0.45f, 1f);

        // Fishing bite prompt: amber pill, centre-top, hidden.
        GameObject bite = MakeShape(canvasGo.transform, "BitePrompt", new Vector2(0f, -300f),
            new Vector2(580f, 88f), UiFactory.Amber, anchor: new Vector2(0.5f, 1f), pivot: new Vector2(0.5f, 1f));
        Text biteText = MakeCenterText(bite.transform, "Brania!", Vector2.zero, new Vector2(560f, 88f), 36, TextAnchor.MiddleCenter);
        biteText.color = UiFactory.TextWhite;
        biteText.fontStyle = FontStyle.Bold;
        hud.BitePrompt = bite;
        hud.BitePrompt.SetActive(false);

        // ---- Bottom-left: joystick ----
        joystick = MakeJoystick(canvasGo.transform);
        pc.Joystick = joystick;

        // ---- Bottom-right: circular action cluster ----
        // Big amber axe button is the primary action.
        Button axeBtn = MakeCircleButton(canvasGo.transform, "Topór", new Vector2(-44f, 56f), 204f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 32,
            color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        hud.AxeLabel = FindLabel(axeBtn);
        hud.AxeLabel.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(axeBtn.onClick, hud.OnAxeButton);

        Button buildBtn = MakeCircleButton(canvasGo.transform, "Budowa", new Vector2(-272f, 56f), 152f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 27);
        hud.BuildLabel = FindLabel(buildBtn);
        hud.BuildLabel.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(buildBtn.onClick, hud.OnToggleBuildMenu);

        Button useBtn = MakeCircleButton(canvasGo.transform, "Użyj", new Vector2(-44f, 286f), 134f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 27);
        hud.UseLabel = FindLabel(useBtn);
        UnityEventTools.AddVoidPersistentListener(useBtn.onClick, hud.OnUseButton);

        Button castBtn = MakeCircleButton(canvasGo.transform, "Łów", new Vector2(-204f, 262f), 134f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 27);
        hud.FishActionLabel = FindLabel(castBtn);
        UnityEventTools.AddVoidPersistentListener(castBtn.onClick, hud.OnFishButton);

        // Eat buttons: small circles in a row above the cluster.
        Button berryBtn = MakeCircleButton(canvasGo.transform, "Jagoda", new Vector2(-44f, 444f), 98f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 20);
        hud.BerryButtonLabel = FindLabel(berryBtn);
        UnityEventTools.AddVoidPersistentListener(berryBtn.onClick, hud.OnEatBerryButton);
        Button meatBtn = MakeCircleButton(canvasGo.transform, "Mięso", new Vector2(-158f, 444f), 98f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 20);
        hud.MeatButtonLabel = FindLabel(meatBtn);
        UnityEventTools.AddVoidPersistentListener(meatBtn.onClick, hud.OnEatMeatButton);
        Button fishBtn = MakeCircleButton(canvasGo.transform, "Ryba", new Vector2(-272f, 444f), 98f,
            anchor: new Vector2(1f, 0f), pivot: new Vector2(1f, 0f), fontSize: 20);
        hud.FishButtonLabel = FindLabel(fishBtn);
        UnityEventTools.AddVoidPersistentListener(fishBtn.onClick, hud.OnEatFishButton);

        // ---- Build menu: bottom sheet, 6x3 grid of cards ----
        GameObject sheet = MakePanel(canvasGo.transform, "BuildMenuPanel", Vector2.zero, new Vector2(1060f, 640f));
        hud.BuildMenuPanel = sheet;
        hud.BuildTitleText = MakeCenterText(sheet.transform, "Budowa", new Vector2(0f, 268f),
            new Vector2(700f, 64f), 38, TextAnchor.MiddleCenter);
        hud.BuildTitleText.color = UiFactory.TextWhite;
        hud.BuildTitleText.fontStyle = FontStyle.Bold;
        Button sheetClose = MakeButton(sheet.transform, "Zamknij", new Vector2(400f, 268f), new Vector2(220f, 68f),
            centerAnchor: true, fontSize: 24);
        hud.BuildCloseText = FindLabel(sheetClose);
        UnityEventTools.AddVoidPersistentListener(sheetClose.onClick, hud.OnToggleBuildMenu);

        var buildButtons = new Button[BuildingSystem.AllTypes.Length];
        var buildLabels = new Text[BuildingSystem.AllTypes.Length];
        for (int i = 0; i < BuildingSystem.AllTypes.Length; i++)
        {
            int row = i / 6;
            int col = i % 6;
            Vector2 pos = new Vector2(-437f + col * 175f, 158f - row * 162f);
            Button card = MakeButton(sheet.transform, "?", pos, new Vector2(160f, 146f),
                centerAnchor: true, fontSize: 21, color: UiFactory.CardTeal);
            card.gameObject.name = "Card_" + BuildingSystem.AllTypes[i];
            Text label = FindLabel(card);
            label.fontStyle = FontStyle.Bold;
            BuildingButton bb = card.gameObject.AddComponent<BuildingButton>();
            bb.TypeIndex = (int)BuildingSystem.AllTypes[i];
            buildButtons[i] = card;
            buildLabels[i] = label;
        }
        hud.BuildButtons = buildButtons;
        hud.BuildButtonLabels = buildLabels;
        sheet.SetActive(false);

        // ---- Development plan sheet ----
        GameObject planPanel = MakePanel(canvasGo.transform, "PlanPanel", Vector2.zero, new Vector2(920f, 1180f), center: true);
        hud.PlanPanel = planPanel;
        hud.PlanText = MakeCenterText(planPanel.transform, "", new Vector2(0f, 30f), new Vector2(840f, 980f), 27, TextAnchor.UpperLeft);
        Button planClose = MakeButton(planPanel.transform, "Zamknij", new Vector2(0f, -520f), new Vector2(340f, 92f),
            centerAnchor: true, fontSize: 28, color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        hud.PlanCloseText = FindLabel(planClose);
        hud.PlanCloseText.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(planClose.onClick, hud.OnTogglePlan);
        planPanel.SetActive(false);

        // ---- Inventory sheet with workbench crafting ----
        GameObject invPanel = MakePanel(canvasGo.transform, "InventoryPanel", Vector2.zero, new Vector2(860f, 1040f), center: true);
        hud.InventoryPanel = invPanel;
        hud.InventoryText = MakeCenterText(invPanel.transform, "", new Vector2(0f, 110f), new Vector2(780f, 640f), 29, TextAnchor.UpperLeft);
        Button craftBoat = MakeButton(invPanel.transform, "Łódź", new Vector2(-268f, -300f), new Vector2(248f, 116f),
            centerAnchor: true, fontSize: 26, color: UiFactory.CardTeal);
        hud.CraftBoatLabel = FindLabel(craftBoat);
        UnityEventTools.AddVoidPersistentListener(craftBoat.onClick, hud.OnCraftBoat);
        Button craftRod = MakeButton(invPanel.transform, "Wędka", new Vector2(0f, -300f), new Vector2(248f, 116f),
            centerAnchor: true, fontSize: 26, color: UiFactory.CardTeal);
        hud.CraftRodLabel = FindLabel(craftRod);
        UnityEventTools.AddVoidPersistentListener(craftRod.onClick, hud.OnCraftRod);
        Button craftGold = MakeButton(invPanel.transform, "Złota wędka", new Vector2(268f, -300f), new Vector2(248f, 116f),
            centerAnchor: true, fontSize: 26, color: UiFactory.CardTeal);
        hud.CraftGoldenLabel = FindLabel(craftGold);
        UnityEventTools.AddVoidPersistentListener(craftGold.onClick, hud.OnCraftGoldenRod);
        Button invClose = MakeButton(invPanel.transform, "Zamknij", new Vector2(0f, -440f), new Vector2(340f, 92f),
            centerAnchor: true, fontSize: 28, color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        hud.InventoryCloseText = FindLabel(invClose);
        hud.InventoryCloseText.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(invClose.onClick, hud.OnToggleInventory);
        invPanel.SetActive(false);

        // ---- Pause panel ----
        GameObject pausePanel = MakePanel(canvasGo.transform, "PausePanel", Vector2.zero, new Vector2(640f, 640f), center: true);
        hud.PausePanel = pausePanel;
        hud.PauseTitleText = MakeCenterText(pausePanel.transform, "Pauza", new Vector2(0f, 230f),
            new Vector2(560f, 80f), 44, TextAnchor.MiddleCenter);
        hud.PauseTitleText.color = UiFactory.TextWhite;
        hud.PauseTitleText.fontStyle = FontStyle.Bold;
        Button resumeBtn = MakeButton(pausePanel.transform, "Wznów", new Vector2(0f, 80f), new Vector2(420f, 116f),
            centerAnchor: true, fontSize: 32, color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        hud.ResumeLabel = FindLabel(resumeBtn);
        hud.ResumeLabel.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(resumeBtn.onClick, hud.OnResumeButton);
        Button saveBtn = MakeButton(pausePanel.transform, "Zapisz", new Vector2(0f, -70f), new Vector2(420f, 116f),
            centerAnchor: true, fontSize: 32);
        hud.SaveLabel = FindLabel(saveBtn);
        UnityEventTools.AddVoidPersistentListener(saveBtn.onClick, hud.OnSaveButton);
        pausePanel.SetActive(false);

        BuildMenus(canvasGo.transform, menu);
        return hud;
    }

    // ---------- Main menu / settings / how-to ----------

    private static void BuildMenus(Transform canvas, MenuController menu)
    {
        // Main menu: full-screen gradient overlay, big title, big rounded
        // buttons (amber Continue is the primary action). Layout fits a
        // landscape editor Game view too: with the 1080x1920 reference
        // and match 0.5, a 2560x1440 view shows only +-540 canvas units
        // vertically, so the title top must stay under 540.
        GameObject main = MakeOverlay(canvas, "MainMenuPanel");
        menu.MainMenuPanel = main;
        menu.TitleText = MakeCenterText(main.transform, "Bór: Wieża Przetrwania", new Vector2(0f, 420f),
            new Vector2(980f, 120f), 78, TextAnchor.MiddleCenter, "TitleText");
        menu.TitleText.fontStyle = FontStyle.Bold;
        menu.TitleText.color = UiFactory.TextWhite;
        MakeShape(main.transform, "AccentLine", new Vector2(-86f, 348f), new Vector2(150f, 3f),
            UiFactory.Gold, anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f));
        MakeShape(main.transform, "AccentLine", new Vector2(86f, 348f), new Vector2(150f, 3f),
            UiFactory.Gold, anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f));
        GameObject diamond = MakeShape(main.transform, "OrnamentDiamond", new Vector2(0f, 348f),
            new Vector2(18f, 18f), UiFactory.Gold, anchor: new Vector2(0.5f, 0.5f), pivot: new Vector2(0.5f, 0.5f));
        diamond.transform.localRotation = Quaternion.Euler(0f, 0f, 45f);

        Button contBtn = MakeButton(main.transform, "Kontynuuj", new Vector2(0f, 110f), new Vector2(600f, 112f),
            centerAnchor: true, fontSize: 40, color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        menu.ContinueButtonText = FindLabel(contBtn);
        menu.ContinueButtonText.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(contBtn.onClick, menu.OnContinue);
        Button newBtn = MakeButton(main.transform, "Nowa gra", new Vector2(0f, -18f), new Vector2(600f, 112f),
            centerAnchor: true, fontSize: 40);
        menu.NewButtonText = FindLabel(newBtn);
        UnityEventTools.AddVoidPersistentListener(newBtn.onClick, menu.OnNewGame);
        Button setBtn = MakeButton(main.transform, "Ustawienia", new Vector2(0f, -146f), new Vector2(600f, 112f),
            centerAnchor: true, fontSize: 40);
        menu.SettingsButtonText = FindLabel(setBtn);
        UnityEventTools.AddVoidPersistentListener(setBtn.onClick, menu.OnOpenSettings);
        Button howBtn = MakeButton(main.transform, "Jak grać", new Vector2(0f, -274f), new Vector2(600f, 112f),
            centerAnchor: true, fontSize: 40);
        menu.HowToButtonText = FindLabel(howBtn);
        UnityEventTools.AddVoidPersistentListener(howBtn.onClick, menu.OnOpenHowTo);
        Button googleBtn = MakeButton(main.transform, "Google: Sign in", new Vector2(0f, -398f), new Vector2(520f, 92f),
            centerAnchor: true, fontSize: 32, color: UiFactory.ChipTeal);
        menu.GoogleButtonText = FindLabel(googleBtn);
        UnityEventTools.AddVoidPersistentListener(googleBtn.onClick, menu.OnGoogleButton);
        // Subtitle under the ornament, Genshin title treatment.
        Text subtitle = MakeCenterText(main.transform, "Wieża Przetrwania",
            new Vector2(0f, 292f), new Vector2(900f, 64f), 36,
            TextAnchor.MiddleCenter, "SubtitleText");
        subtitle.color = UiFactory.TextDim;
        // Language pill top-right on the title screen.
        Button langBtn = MakeButton(main.transform, "Polski",
            new Vector2(0f, 0f), new Vector2(300f, 84f),
            centerAnchor: true, fontSize: 30, color: UiFactory.ChipTeal);
        langBtn.gameObject.name = "Pill_Language";
        RectTransform lrt = langBtn.GetComponent<RectTransform>();
        lrt.anchorMin = lrt.anchorMax = new Vector2(1f, 1f);
        lrt.pivot = new Vector2(1f, 1f);
        lrt.anchoredPosition = new Vector2(-36f, -36f);
        menu.LanguageCycleButton = langBtn;
        menu.LanguageValueText = FindLabel(langBtn);
        UnityEventTools.AddVoidPersistentListener(langBtn.onClick, menu.OnLanguageCycle);
        Text version = MakeLabel(main.transform, "v7", new Vector2(28f, -28f), TextAnchor.MiddleLeft, "VersionText");
        version.fontSize = 20;
        version.color = UiFactory.TextDim;
        RectTransform vrt = version.GetComponent<RectTransform>();
        vrt.anchorMin = vrt.anchorMax = new Vector2(0f, 0f);
        vrt.pivot = new Vector2(0f, 0f);
        vrt.anchoredPosition = new Vector2(28f, 22f);

        // Settings: language pills (7) + camera slider.
        GameObject settings = MakePanel(canvas, "SettingsPanel", Vector2.zero, new Vector2(920f, 1020f), center: true);
        menu.SettingsPanel = settings;
        menu.SettingsTitleText = MakeCenterText(settings.transform, "Ustawienia", new Vector2(0f, 420f),
            new Vector2(820f, 90f), 46, TextAnchor.MiddleCenter);
        menu.SettingsTitleText.color = UiFactory.TextWhite;
        menu.SettingsTitleText.fontStyle = FontStyle.Bold;
        menu.LanguageLabelText = MakeCenterText(settings.transform, "Język", new Vector2(0f, 322f),
            new Vector2(820f, 60f), 32, TextAnchor.MiddleCenter);
        menu.LanguageLabelText.color = UiFactory.TextDim;

        var pillButtons = new Button[Localization.LanguageNames.Length];
        var pillTexts = new Text[Localization.LanguageNames.Length];
        for (int i = 0; i < Localization.LanguageNames.Length; i++)
        {
            int row = i / 4;
            int col = i % 4;
            int inRow = row == 0 ? 4 : Localization.LanguageNames.Length - 4;
            float x = (col - (inRow - 1) * 0.5f) * 212f;
            float y = row == 0 ? 228f : 128f;
            Button pill = MakeButton(settings.transform, Localization.LanguageNames[i],
                new Vector2(x, y), new Vector2(198f, 82f), centerAnchor: true, fontSize: 27);
            pill.gameObject.name = "Pill_" + i;
            pillButtons[i] = pill;
            pillTexts[i] = FindLabel(pill);
            UnityEventTools.AddIntPersistentListener(pill.onClick, menu.OnLanguagePill, i);
        }
        menu.LanguagePillButtons = pillButtons;
        menu.LanguagePillTexts = pillTexts;

        menu.CameraLabelText = MakeCenterText(settings.transform, "Odległość kamery", new Vector2(0f, 6f),
            new Vector2(820f, 60f), 32, TextAnchor.MiddleCenter);
        menu.CameraLabelText.color = UiFactory.TextDim;
        menu.CameraSlider = MakeSlider(settings.transform, new Vector2(0f, -76f), new Vector2(640f, 52f));
        Button setBack = MakeButton(settings.transform, "Wstecz", new Vector2(0f, -250f), new Vector2(380f, 110f),
            centerAnchor: true, fontSize: 34, color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        menu.SettingsBackText = FindLabel(setBack);
        menu.SettingsBackText.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(setBack.onClick, menu.OnBackToMenu);
        settings.SetActive(false);

        // How-to panel.
        GameObject howto = MakePanel(canvas, "HowToPanel", Vector2.zero, new Vector2(940f, 1280f), center: true);
        menu.HowToPanel = howto;
        menu.HowToTitleText = MakeCenterText(howto.transform, "Jak grać", new Vector2(0f, 560f),
            new Vector2(840f, 90f), 46, TextAnchor.MiddleCenter);
        menu.HowToTitleText.color = UiFactory.TextWhite;
        menu.HowToTitleText.fontStyle = FontStyle.Bold;
        menu.HowToBodyText = MakeCenterText(howto.transform, "", new Vector2(0f, 60f),
            new Vector2(840f, 880f), 30, TextAnchor.UpperLeft);
        Button howBack = MakeButton(howto.transform, "Wstecz", new Vector2(0f, -540f), new Vector2(380f, 110f),
            centerAnchor: true, fontSize: 34, color: UiFactory.AmberSoft, labelColor: UiFactory.TextWhite);
        menu.HowToBackText = FindLabel(howBack);
        menu.HowToBackText.fontStyle = FontStyle.Bold;
        UnityEventTools.AddVoidPersistentListener(howBack.onClick, menu.OnBackToMenu);
        howto.SetActive(false);
    }

    // ---------- Widget helpers ----------

    private static Font UiFont =>
        Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf") ?? Resources.GetBuiltinResource<Font>("Arial.ttf");

    private static Text FindLabel(Button button) => button.GetComponentInChildren<Text>();

    private static Text MakeCenterText(Transform parent, string text, Vector2 pos, Vector2 size,
        int fontSize, TextAnchor anchor, string name = "Text")
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Text t = go.AddComponent<Text>();
        t.font = UiFont;
        t.fontSize = fontSize;
        t.alignment = anchor;
        t.color = UiFactory.TextWhite;
        t.text = text;
        return t;
    }

    /// <summary>Plain coloured shape; UiTheme gives it the sprite its name asks for.</summary>
    private static GameObject MakeShape(Transform parent, string name, Vector2 pos, Vector2 size,
        Color color, Vector2 anchor, Vector2 pivot)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.color = color;
        img.raycastTarget = false;
        return go;
    }

    /// <summary>Full-screen gradient overlay panel (main menu).</summary>
    private static GameObject MakeOverlay(Transform parent, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Image img = go.AddComponent<Image>();
        img.color = new Color(0f, 0f, 0f, 0f);
        // Gradient backdrop as first child (UiTheme assigns the sprite).
        GameObject grad = new GameObject("GradientOverlay");
        grad.transform.SetParent(go.transform, false);
        RectTransform grt = grad.AddComponent<RectTransform>();
        grt.anchorMin = Vector2.zero;
        grt.anchorMax = Vector2.one;
        grt.offsetMin = Vector2.zero;
        grt.offsetMax = Vector2.zero;
        Image gradImg = grad.AddComponent<Image>();
        gradImg.color = UiFactory.DeepTeal;
        gradImg.raycastTarget = false;
        return go;
    }

    private static Slider MakeSlider(Transform parent, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject("Slider");
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image bg = go.AddComponent<Image>();
        bg.color = new Color(0f, 0f, 0f, 0.45f);

        GameObject fillGo = new GameObject("Fill");
        fillGo.transform.SetParent(go.transform, false);
        RectTransform frt = fillGo.AddComponent<RectTransform>();
        frt.anchorMin = new Vector2(0f, 0.18f);
        frt.anchorMax = new Vector2(1f, 0.82f);
        frt.offsetMin = new Vector2(6f, 0f);
        frt.offsetMax = new Vector2(-6f, 0f);
        Image fillImg = fillGo.AddComponent<Image>();
        fillImg.color = UiFactory.Amber;

        GameObject handleGo = new GameObject("Handle");
        handleGo.transform.SetParent(go.transform, false);
        RectTransform hrt = handleGo.AddComponent<RectTransform>();
        hrt.anchorMin = hrt.anchorMax = new Vector2(0f, 0.5f);
        hrt.sizeDelta = new Vector2(64f, 64f);
        Image handleImg = handleGo.AddComponent<Image>();
        handleImg.color = UiFactory.TextWhite;

        Slider slider = go.AddComponent<Slider>();
        slider.fillRect = frt;
        slider.handleRect = hrt;
        slider.targetGraphic = handleImg;
        slider.direction = Slider.Direction.LeftToRight;
        return slider;
    }

    /// <summary>Slim rounded bar with a coloured icon dot and value text.</summary>
    private static Image MakeBar(Transform parent, string name, Vector2 offset, Vector2 size,
        Color fillColor, out Text valueText)
    {
        GameObject bg = new GameObject(name);
        bg.transform.SetParent(parent, false);
        RectTransform rt = bg.AddComponent<RectTransform>();
        rt.anchorMin = new Vector2(0f, 1f);
        rt.anchorMax = new Vector2(0f, 1f);
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = offset;
        rt.sizeDelta = size;
        Image bgImg = bg.AddComponent<Image>();
        bgImg.color = new Color(0.02f, 0.07f, 0.06f, 0.68f);
        bgImg.raycastTarget = false;

        GameObject fill = new GameObject("Fill");
        fill.transform.SetParent(bg.transform, false);
        RectTransform frt = fill.AddComponent<RectTransform>();
        frt.anchorMin = Vector2.zero;
        frt.anchorMax = Vector2.one;
        frt.offsetMin = new Vector2(3f, 3f);
        frt.offsetMax = new Vector2(-3f, -3f);
        Image fillImg = fill.AddComponent<Image>();
        fillImg.color = fillColor;
        fillImg.type = Image.Type.Filled;
        fillImg.fillMethod = Image.FillMethod.Horizontal;
        fillImg.fillOrigin = 0;
        fillImg.fillAmount = 1f;
        fillImg.raycastTarget = false;

        valueText = MakeCenterText(bg.transform, "", new Vector2(-14f, 0f),
            new Vector2(size.x - 28f, size.y), 20, TextAnchor.MiddleRight);
        valueText.fontStyle = FontStyle.Bold;
        return fillImg;
    }

    private static Text MakeLabel(Transform parent, string text, Vector2 anchoredPos, TextAnchor anchor, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        bool right = anchor == TextAnchor.MiddleRight;
        bool center = anchor == TextAnchor.MiddleCenter;
        rt.anchorMin = new Vector2(right ? 1f : (center ? 0.5f : 0f), 1f);
        rt.anchorMax = rt.anchorMin;
        rt.pivot = new Vector2(right ? 1f : (center ? 0.5f : 0f), 1f);
        rt.anchoredPosition = anchoredPos;
        rt.sizeDelta = new Vector2(220f, 34f);
        Text t = go.AddComponent<Text>();
        t.font = UiFont;
        t.fontSize = 26;
        t.alignment = anchor;
        t.color = UiFactory.TextWhite;
        t.text = text;
        return t;
    }

    /// <summary>Minimal resource row top-right: dim caption, bold value, no box.</summary>
    private static Text MakeChip(Transform parent, float y, string caption, out Text captionText)
    {
        GameObject chip = MakeShape(parent, "Res_" + caption, new Vector2(-36f, y),
            new Vector2(320f, 42f), new Color(0f, 0f, 0f, 0f), anchor: new Vector2(1f, 1f), pivot: new Vector2(1f, 1f));
        captionText = MakeCenterText(chip.transform, caption, new Vector2(-64f, 0f),
            new Vector2(192f, 42f), 23, TextAnchor.MiddleRight);
        captionText.color = UiFactory.TextDim;
        Text value = MakeCenterText(chip.transform, "0", new Vector2(112f, 0f),
            new Vector2(96f, 42f), 27, TextAnchor.MiddleRight);
        value.fontStyle = FontStyle.Bold;
        return value;
    }

    private static Button MakeButton(Transform parent, string text, Vector2 pos, Vector2 size,
        bool centerAnchor = false, int fontSize = 28, Color? color = null, Color? labelColor = null)
    {
        GameObject go = new GameObject("Button_" + text.Replace("\n", "_"));
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        if (centerAnchor)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
        }
        else
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
            rt.pivot = new Vector2(0f, 0f);
        }
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.color = color ?? UiFactory.ButtonTeal;
        Button btn = go.AddComponent<Button>();
        btn.targetGraphic = img;

        GameObject labelGo = new GameObject("Label");
        labelGo.transform.SetParent(go.transform, false);
        RectTransform lrt = labelGo.AddComponent<RectTransform>();
        lrt.anchorMin = Vector2.zero;
        lrt.anchorMax = Vector2.one;
        lrt.offsetMin = new Vector2(10f, 4f);
        lrt.offsetMax = new Vector2(-10f, -4f);
        Text label = labelGo.AddComponent<Text>();
        label.font = UiFont;
        label.fontSize = fontSize;
        label.alignment = TextAnchor.MiddleCenter;
        label.color = labelColor ?? UiFactory.TextWhite;
        label.text = text;
        return btn;
    }

    /// <summary>Circular action button (UiTheme assigns the circle sprite).</summary>
    private static Button MakeCircleButton(Transform parent, string text, Vector2 pos, float diameter,
        Vector2 anchor, Vector2 pivot, int fontSize = 26, Color? color = null, Color? labelColor = null)
    {
        Button btn = MakeButton(parent, text, pos, new Vector2(diameter, diameter),
            fontSize: fontSize, color: color, labelColor: labelColor);
        btn.gameObject.name = "CircleBtn_" + text;
        RectTransform rt = btn.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = pivot;
        rt.anchoredPosition = pos;
        return btn;
    }

    private static GameObject MakePanel(Transform parent, string name, Vector2 pos, Vector2 size, bool center = false)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        RectTransform rt = go.AddComponent<RectTransform>();
        if (center)
        {
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
            rt.pivot = new Vector2(0.5f, 0.5f);
            rt.anchoredPosition = Vector2.zero;
        }
        else
        {
            // Bottom sheet: anchored to the bottom edge, full width.
            rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0f);
            rt.pivot = new Vector2(0.5f, 0f);
            rt.anchoredPosition = pos;
        }
        rt.sizeDelta = size;
        Image img = go.AddComponent<Image>();
        img.color = UiFactory.PanelTeal;
        return go;
    }

    private static VirtualJoystick MakeJoystick(Transform parent)
    {
        // Bottom-left, pivot at the centre so drag math is centre-relative.
        GameObject baseGo = new GameObject("Joystick");
        baseGo.transform.SetParent(parent, false);
        RectTransform rt = baseGo.AddComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0f, 0f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = new Vector2(206f, 206f);
        rt.sizeDelta = new Vector2(284f, 284f);
        Image baseImg = baseGo.AddComponent<Image>();
        baseImg.color = new Color(1f, 1f, 1f, 0.42f);

        // Rim ring behind the knob.
        GameObject ringGo = new GameObject("IconDot");
        ringGo.transform.SetParent(baseGo.transform, false);
        RectTransform rrt = ringGo.AddComponent<RectTransform>();
        rrt.anchorMin = rrt.anchorMax = new Vector2(0.5f, 0.5f);
        rrt.sizeDelta = new Vector2(222f, 222f);
        Image ringImg = ringGo.AddComponent<Image>();
        ringImg.color = new Color(1f, 1f, 1f, 0.16f);
        ringImg.raycastTarget = false;

        GameObject knobGo = new GameObject("Knob");
        knobGo.transform.SetParent(baseGo.transform, false);
        RectTransform krt = knobGo.AddComponent<RectTransform>();
        krt.anchorMin = krt.anchorMax = new Vector2(0.5f, 0.5f);
        krt.sizeDelta = new Vector2(118f, 118f);
        Image knobImg = knobGo.AddComponent<Image>();
        knobImg.color = new Color(1f, 1f, 1f, 0.72f);
        knobImg.raycastTarget = false;

        VirtualJoystick joy = baseGo.AddComponent<VirtualJoystick>();
        joy.Knob = krt;
        joy.BaseImage = baseImg;
        joy.KnobImage = knobImg;
        joy.Radius = 95f;
        return joy;
    }
}
