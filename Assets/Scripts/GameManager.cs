using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Central game state: resources (wood, berry, fiber, meat, fish),
/// crafting state (boat, rods), references to the main systems, pause,
/// save/load hooks. Startup is a coroutine: GLB model slots are
/// preloaded first, then the island is built (so trees and rocks can
/// use the real models), the hero model is swapped in if its slot is
/// filled, wild wolves spawn, and the save is applied. The main menu
/// (MenuController) freezes time until New Game / Continue.
/// </summary>
public class GameManager : MonoBehaviour
{
    public static GameManager Instance { get; private set; }

    public int Wood { get; private set; }
    public int Berry { get; private set; }
    public int Fiber { get; private set; }
    public int RawMeat { get; private set; }
    public int CookedMeat { get; private set; }
    public int RawFish { get; private set; }
    public int CookedFish { get; private set; }

    public bool HasRod { get; private set; }
    public bool HasGoldenRod { get; private set; }
    public bool HasBoat => Boat != null && Boat.HasBoat;

    public event Action OnResourcesChanged;

    public PlayerController Player;
    public IslandGenerator Island;
    public BuildingSystem Buildings;
    public SiegeManager Siege;
    public HUDController Hud;
    public ProgressionSystem Progression;
    public NeighborIslands Neighbors;
    public BoatSystem Boat;
    public FishingSystem Fishing;
    public GoogleAuth Auth;

    public bool IsPaused { get; private set; }
    /// <summary>True once map preload finished; menu backdrop is live.</summary>
    public bool WorldReady { get; private set; }
    /// <summary>False while the main menu is open; gameplay input checks this.</summary>
    public bool GameStarted { get; set; }

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
        Application.targetFrameRate = 60;
    }

    private IEnumerator Start()
    {
        if (Player == null) Player = FindAnyObjectByType<PlayerController>();
        if (Island == null) Island = FindAnyObjectByType<IslandGenerator>();
        if (Buildings == null) Buildings = FindAnyObjectByType<BuildingSystem>();
        if (Siege == null) Siege = FindAnyObjectByType<SiegeManager>();
        if (Hud == null) Hud = FindAnyObjectByType<HUDController>();
        if (Progression == null) Progression = FindAnyObjectByType<ProgressionSystem>();
        if (Neighbors == null) Neighbors = FindAnyObjectByType<NeighborIslands>();
        if (Boat == null) Boat = FindAnyObjectByType<BoatSystem>();
        if (Fishing == null) Fishing = FindAnyObjectByType<FishingSystem>();
        if (Auth == null) Auth = FindAnyObjectByType<GoogleAuth>();

        // Studio loading flow: loading screen with real progress
        // while models preload and the map generates in steps.
        // The finished island becomes the main-menu backdrop.
        LoadingScreen loading = LoadingScreen.Instance;
        loading.Show();
        loading.SetProgress(0.02f, "loading_models");
        yield return ModelSlots.PreloadAll(
            f => loading.SetProgress(0.02f + f * 0.33f, "loading_models"));
        loading.SetProgress(0.35f, "loading_map");
        if (Island != null)
            yield return Island.BuildWorldAsync(
                f => loading.SetProgress(0.35f + f * 0.55f, "loading_map"));
        loading.SetProgress(0.92f, "loading_world");
        yield return null;
        if (Player != null) Player.TryApplyExternalHero();

        // Six wild wolves live on the island from the start (web version rule).
        if (Island != null)
        {
            for (int i = 0; i < 6; i++)
            {
                Vector2 p = Island.RandomLandPoint(0.75f);
                WolfAI.CreateWolf(new Vector3(p.x, TerrainHeight.GroundHeight(p.x, p.y), p.y), siege: false);
            }
        }
        SaveSystem.TryLoadIntoGame();
        WorldReady = true;
        loading.SetProgress(1f, "loading_world");
        yield return loading.HideRoutine();
        MenuController menu = FindAnyObjectByType<MenuController>();
        if (menu != null) menu.OnWorldReady();
    }

    public void AddResource(ResourceKind kind, int amount)
    {
        switch (kind)
        {
            case ResourceKind.Wood: Wood += amount; break;
            case ResourceKind.Berry: Berry += amount; break;
            case ResourceKind.Fiber: Fiber += amount; break;
        }
        OnResourcesChanged?.Invoke();
    }

    public void AddMeat(bool cooked, int amount)
    {
        if (cooked) CookedMeat += amount; else RawMeat += amount;
        OnResourcesChanged?.Invoke();
    }

    public void AddFish(bool cooked, int amount)
    {
        if (cooked) CookedFish += amount; else RawFish += amount;
        OnResourcesChanged?.Invoke();
    }

    public bool Spend(int wood, int fiber)
    {
        if (Wood < wood || Fiber < fiber) return false;
        Wood -= wood;
        Fiber -= fiber;
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool EatBerry()
    {
        if (Berry <= 0 || Player == null) return false;
        Berry--;
        AudioManager.Play("eat");
        Player.AddHunger(30f);
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool EatCookedMeat()
    {
        if (CookedMeat <= 0 || Player == null) return false;
        CookedMeat--;
        AudioManager.Play("eat");
        Player.Heal(5);
        Player.AddHunger(20f);
        OnResourcesChanged?.Invoke();
        return true;
    }

    /// <summary>Cooked fish restores +50 hunger (web version rule).</summary>
    public bool EatCookedFish()
    {
        if (CookedFish <= 0 || Player == null) return false;
        CookedFish--;
        AudioManager.Play("eat");
        Player.AddHunger(50f);
        OnResourcesChanged?.Invoke();
        return true;
    }

    /// <summary>Campfire cooking: one raw meat becomes cooked (timing handled by BuildingSystem).</summary>
    public bool ConvertRawMeatToCooked()
    {
        if (RawMeat <= 0) return false;
        RawMeat--;
        CookedMeat++;
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool ConvertRawFishToCooked()
    {
        if (RawFish <= 0) return false;
        RawFish--;
        CookedFish++;
        OnResourcesChanged?.Invoke();
        return true;
    }

    // ---- Crafting (workbench, from level 5; golden rod from level 10) ----

    public static void GetCraftCost(string recipe, out int wood, out int fiber)
    {
        switch (recipe)
        {
            case "boat": wood = 12; fiber = 6; break;
            case "rod": wood = 3; fiber = 2; break;
            case "goldenrod": wood = 6; fiber = 4; break;
            default: wood = 0; fiber = 0; break;
        }
    }

    private bool CanCraft(int requiredLevel)
    {
        return Progression != null && Progression.Level >= requiredLevel
            && Buildings != null && Buildings.PlayerNearWorkbench();
    }

    public bool CraftBoat()
    {
        if (HasBoat || !CanCraft(5)) return false;
        GetCraftCost("boat", out int wood, out int fiber);
        if (!Spend(wood, fiber)) return false;
        if (Boat != null) Boat.SetHasBoat(true, Player != null ? Player.transform.position : Vector3.zero);
        AudioManager.Play("craft");
        if (Progression != null) Progression.AddXp(XpSource.Craft);
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool CraftRod()
    {
        if (HasRod || !CanCraft(5)) return false;
        GetCraftCost("rod", out int wood, out int fiber);
        if (!Spend(wood, fiber)) return false;
        HasRod = true;
        AudioManager.Play("craft");
        if (Progression != null) Progression.AddXp(XpSource.Craft);
        OnResourcesChanged?.Invoke();
        return true;
    }

    public bool CraftGoldenRod()
    {
        if (HasGoldenRod || !HasRod || !CanCraft(10)) return false;
        GetCraftCost("goldenrod", out int wood, out int fiber);
        if (!Spend(wood, fiber)) return false;
        HasGoldenRod = true;
        AudioManager.Play("craft");
        if (Progression != null) Progression.AddXp(XpSource.Craft);
        OnResourcesChanged?.Invoke();
        return true;
    }

    /// <summary>Use-button routing: board/disembark the boat when relevant.</summary>
    public bool Interact()
    {
        if (Boat != null) return Boat.ToggleBoard();
        return false;
    }

    public void SetPaused(bool paused)
    {
        IsPaused = paused;
        Time.timeScale = paused ? 0f : 1f;
        if (Hud != null) Hud.ShowPause(paused);
    }

    public void TogglePause() => SetPaused(!IsPaused);

    private void Update()
    {
        if (!GameStarted) return;
        if (Input.GetKeyDown(KeyCode.Escape)) TogglePause();
        if (Input.GetKeyDown(KeyCode.F5)) SaveSystem.SaveFromGame();
    }

    private void OnApplicationPause(bool pauseStatus)
    {
        if (pauseStatus) SaveSystem.SaveFromGame();
    }

    // ---- Save data application (used by SaveSystem) ----

    public SaveData CaptureState()
    {
        var data = new SaveData
        {
            wood = Wood, berry = Berry, fiber = Fiber,
            rawMeat = RawMeat, cookedMeat = CookedMeat,
            rawFish = RawFish, cookedFish = CookedFish,
            xp = Progression != null ? Progression.TotalXp : 0,
            hasBoat = HasBoat, hasRod = HasRod, hasGoldenRod = HasGoldenRod,
            language = (int)Localization.Current
        };
        if (Player != null)
        {
            data.playerX = Player.transform.position.x;
            data.playerZ = Player.transform.position.z;
            data.hp = Player.Hp;
            data.hunger = Player.Hunger;
        }
        if (Buildings != null) data.buildings = Buildings.CaptureBuildings();
        return data;
    }

    public void ApplyState(SaveData data)
    {
        Wood = data.wood; Berry = data.berry; Fiber = data.fiber;
        RawMeat = data.rawMeat; CookedMeat = data.cookedMeat;
        RawFish = data.rawFish; CookedFish = data.cookedFish;
        HasRod = data.hasRod; HasGoldenRod = data.hasGoldenRod;
        if (Progression != null) Progression.RestoreXp(data.xp);
        if (Boat != null && data.hasBoat)
            Boat.SetHasBoat(true, new Vector3(data.playerX, 0f, data.playerZ));
        if (data.language >= 0 && data.language <= 6)
            Localization.SetLanguage((GameLanguage)data.language);
        if (Player != null)
        {
            Vector3 loaded = new Vector3(data.playerX, 0f, data.playerZ);
            loaded.y = TerrainHeight.SnapY(loaded);
            Player.transform.position = loaded;
            Player.RestoreStats(data.hp, data.hunger);
        }
        if (Buildings != null) Buildings.RestoreBuildings(data.buildings);
        OnResourcesChanged?.Invoke();
    }
}
