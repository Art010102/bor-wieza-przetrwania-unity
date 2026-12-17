using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public enum BuildingType
{
    Floor, Wall, Door, Bed, Campfire,
    Fence, Workbench, Catapult,
    Watchtower, Spikes, Torch, Pier,
    StoneWall, Ballista, Smokehouse, Lighthouse, Keep, Harbor
}

/// <summary>One placed building piece. Wolves bite it; durability in hits (web version: 5, catapult 2, stone 12).</summary>
public class BuildingPiece : MonoBehaviour
{
    public BuildingType Type;
    public int MaxHp = 5;
    public int Hp { get; private set; }
    public bool IsDestroyed => Hp <= 0;

    private void Awake() => Hp = MaxHp;

    public void RestoreHp(int hp) => Hp = Mathf.Clamp(hp, 1, MaxHp);

    public void TakeDamage(int amount)
    {
        if (IsDestroyed) return;
        Hp -= amount;
        transform.localScale = Vector3.one * Mathf.Lerp(0.8f, 1f, (float)Hp / MaxHp);
        if (Hp <= 0)
        {
            if (GameManager.Instance != null && GameManager.Instance.Buildings != null)
                GameManager.Instance.Buildings.Unregister(this);
            Destroy(gameObject);
        }
    }
}

/// <summary>
/// Building placement for all 18 parts of the web version. Pick a piece
/// in the HUD build menu (locked pieces show their required level and
/// cannot be selected), a ghost follows the grid cell in front of the
/// player, tap/click to place. Placing the first piece starts the wolf
/// siege and every placement grants Build XP.
///
/// Functional pieces: campfire cooks meat and fish (4 s; 2 s while a
/// smokehouse stands), catapult / ballista / watchtower / keep are
/// CatapultTower shooters with different stats (keep fires double
/// shots), lighthouse slows beasts around it, spikes damage enemies
/// standing on them, workbench enables boat/rod crafting nearby,
/// pier and harbor are shore platforms the boat can moor at.
/// Where a GLB slot is filled (palisade, fire pit, catapult,
/// watchtower, viking house), the real model replaces the procedural
/// visual; the ghost always stays procedural.
/// </summary>
public class BuildingSystem : MonoBehaviour
{
    public float GridSize = 2f;
    public float PlaceRange = 9f;

    public bool IsBuildMode => _selected.HasValue;
    public IReadOnlyList<BuildingPiece> Pieces => _pieces;

    public static readonly BuildingType[] AllTypes =
    {
        BuildingType.Floor, BuildingType.Wall, BuildingType.Door, BuildingType.Bed, BuildingType.Campfire,
        BuildingType.Fence, BuildingType.Workbench, BuildingType.Catapult,
        BuildingType.Watchtower, BuildingType.Spikes, BuildingType.Torch, BuildingType.Pier,
        BuildingType.StoneWall, BuildingType.Ballista, BuildingType.Smokehouse,
        BuildingType.Lighthouse, BuildingType.Keep, BuildingType.Harbor
    };

    private readonly List<BuildingPiece> _pieces = new List<BuildingPiece>();
    private BuildingType? _selected;
    private GameObject _ghost;
    private float _cookTimer;

    public static void GetCost(BuildingType type, out int wood, out int fiber)
    {
        switch (type)
        {
            case BuildingType.Floor: wood = 3; fiber = 0; break;
            case BuildingType.Wall: wood = 4; fiber = 0; break;
            case BuildingType.Door: wood = 4; fiber = 2; break;
            case BuildingType.Bed: wood = 6; fiber = 4; break;
            case BuildingType.Campfire: wood = 5; fiber = 2; break;
            case BuildingType.Fence: wood = 2; fiber = 0; break;
            case BuildingType.Workbench: wood = 6; fiber = 2; break;
            case BuildingType.Catapult: wood = 8; fiber = 4; break;
            case BuildingType.Watchtower: wood = 10; fiber = 4; break;
            case BuildingType.Spikes: wood = 3; fiber = 2; break;
            case BuildingType.Torch: wood = 2; fiber = 1; break;
            case BuildingType.Pier: wood = 6; fiber = 0; break;
            case BuildingType.StoneWall: wood = 10; fiber = 0; break;
            case BuildingType.Ballista: wood = 12; fiber = 6; break;
            case BuildingType.Smokehouse: wood = 10; fiber = 4; break;
            case BuildingType.Lighthouse: wood = 14; fiber = 6; break;
            case BuildingType.Keep: wood = 16; fiber = 8; break;
            case BuildingType.Harbor: wood = 14; fiber = 6; break;
            default: wood = 0; fiber = 0; break;
        }
    }

    public static int GetDurability(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Catapult: return 2;
            case BuildingType.Ballista: return 4;
            case BuildingType.StoneWall: return 12;
            case BuildingType.Keep: return 12;
            default: return 5;
        }
    }

    /// <summary>GLB slot file that replaces this type's procedural visual, or null.</summary>
    public static string SlotFileFor(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Wall: return ModelSlots.PalisadeFile;
            case BuildingType.Campfire: return ModelSlots.FirePitFile;
            case BuildingType.Catapult: return ModelSlots.CatapultFile;
            case BuildingType.Watchtower: return ModelSlots.WatchtowerFile;
            case BuildingType.Smokehouse: return ModelSlots.VikingHouseFile;
            default: return null;
        }
    }

    public bool Select(BuildingType type)
    {
        ProgressionSystem prog = GameManager.Instance != null ? GameManager.Instance.Progression : null;
        if (prog != null && !prog.IsUnlocked(type)) return false;
        _selected = type;
        RefreshGhost();
        return true;
    }

    public void CancelSelection()
    {
        _selected = null;
        RefreshGhost();
    }

    private void RefreshGhost()
    {
        if (_ghost != null) Destroy(_ghost);
        _ghost = null;
        if (_selected.HasValue)
        {
            _ghost = BuildPieceVisual(_selected.Value, ghost: true);
            _ghost.name = "BuildGhost";
        }
    }

    private void Update()
    {
        UpdateCooking();

        if (!IsBuildMode) return;
        Vector3 cell = CurrentTargetCell();
        if (_ghost != null)
        {
            _ghost.transform.position = cell;
            if (GameManager.Instance.Player != null)
            {
                Vector3 look = cell - GameManager.Instance.Player.transform.position;
                look.y = 0f;
                if (look.sqrMagnitude > 0.01f)
                    _ghost.transform.rotation = Quaternion.LookRotation(look, Vector3.up);
            }
        }

        bool placePressed = Input.GetMouseButtonDown(0) || (Input.touchCount > 0 && Input.GetTouch(0).phase == TouchPhase.Began);
        if (placePressed && !IsPointerOverBuildButton()) TryPlace(cell);
        if (Input.GetKeyDown(KeyCode.Escape) || Input.GetKeyDown(KeyCode.Q)) CancelSelection();
    }

    private bool IsPointerOverBuildButton()
    {
        Vector2 p = Input.touchCount > 0 ? Input.GetTouch(0).position : (Vector2)Input.mousePosition;
        return p.y < Screen.height * 0.22f;
    }

    private Vector3 CurrentTargetCell()
    {
        PlayerController player = GameManager.Instance.Player;
        Vector3 raw;
        Camera cam = Camera.main;
        if (cam != null && Input.touchCount == 0 && Application.isEditor)
        {
            Ray ray = cam.ScreenPointToRay(Input.mousePosition);
            raw = ray.origin + ray.direction * (ray.origin.y / Mathf.Max(0.2f, -ray.direction.y));
            raw.y = 0f;
            if (player != null && Vector3.Distance(raw, player.transform.position) > PlaceRange)
                raw = player.transform.position + player.transform.forward * 4f;
        }
        else if (player != null)
        {
            raw = player.transform.position + player.transform.forward * 4f;
        }
        else
        {
            raw = Vector3.zero;
        }
        float cx = Mathf.Round(raw.x / GridSize) * GridSize;
        float cz = Mathf.Round(raw.z / GridSize) * GridSize;
        return new Vector3(cx, TerrainHeight.GroundHeight(cx, cz), cz);
    }

    private void TryPlace(Vector3 cell)
    {
        if (!_selected.HasValue) return;
        BuildingType type = _selected.Value;
        GetCost(type, out int wood, out int fiber);
        if (!GameManager.Instance.Spend(wood, fiber)) return;

        PlacePiece(type, cell, GameManager.Instance.Player != null ? GameManager.Instance.Player.transform.eulerAngles.y : 0f, GetDurability(type));
        AudioManager.Play("build");
        AudioManager.Play("place");
        if (GameManager.Instance.Progression != null)
            GameManager.Instance.Progression.AddXp(XpSource.Build);
    }

    public BuildingPiece PlacePiece(BuildingType type, Vector3 position, float rotY, int hp)
    {
        GameObject go = BuildPieceVisual(type, ghost: false);
        // Snap base to the relief, stay upright. Pier/Harbor keep
        // their water-level placement.
        if (type != BuildingType.Pier && type != BuildingType.Harbor
            && TerrainHeight.NormalizedT(position.x, position.z) < 1.02f)
            position.y = TerrainHeight.GroundHeight(position);
        go.transform.position = position;
        go.transform.rotation = Quaternion.Euler(0f, rotY, 0f);
        BuildingPiece piece = go.AddComponent<BuildingPiece>();
        piece.Type = type;
        piece.MaxHp = GetDurability(type);
        piece.RestoreHp(hp);
        _pieces.Add(piece);

        switch (type)
        {
            case BuildingType.Catapult:
                CatapultTower ct = go.AddComponent<CatapultTower>();
                ct.Damage = 5; ct.FireInterval = 1.75f; ct.Range = 15f; ct.VolleyCount = 1;
                break;
            case BuildingType.Ballista:
                CatapultTower bt = go.AddComponent<CatapultTower>();
                bt.Damage = 8; bt.FireInterval = 2.6f; bt.Range = 19f; bt.VolleyCount = 1;
                break;
            case BuildingType.Watchtower:
                CatapultTower wt = go.AddComponent<CatapultTower>();
                wt.Damage = 3; wt.FireInterval = 2.2f; wt.Range = 17f; wt.VolleyCount = 1;
                break;
            case BuildingType.Keep:
                // The keep is a stone tower with a double-shot engine.
                CatapultTower kt = go.AddComponent<CatapultTower>();
                kt.Damage = 5; kt.FireInterval = 1.75f; kt.Range = 17f; kt.VolleyCount = 2;
                break;
            case BuildingType.Lighthouse:
                go.AddComponent<LighthouseTower>();
                break;
            case BuildingType.Spikes:
                go.AddComponent<SpikesTrap>();
                break;
        }

        if (_pieces.Count == 1 && GameManager.Instance.Siege != null)
            GameManager.Instance.Siege.NotifyFirstBuilding();
        return piece;
    }

    public void Unregister(BuildingPiece piece) => _pieces.Remove(piece);

    public bool HasType(BuildingType type)
    {
        foreach (BuildingPiece piece in _pieces)
            if (piece.Type == type && !piece.IsDestroyed) return true;
        return false;
    }

    /// <summary>Crafting (boat, rods) requires standing near a built workbench.</summary>
    public bool PlayerNearWorkbench(float range = 4.5f)
    {
        PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null) return false;
        foreach (BuildingPiece piece in _pieces)
        {
            if (piece.Type == BuildingType.Workbench && !piece.IsDestroyed
                && Vector3.Distance(piece.transform.position, player.transform.position) < range)
                return true;
        }
        return false;
    }

    // ---- Campfire cooking (meat and fish; smokehouse doubles the speed) ----

    private void UpdateCooking()
    {
        GameManager gm = GameManager.Instance;
        PlayerController player = gm != null ? gm.Player : null;
        if (player == null || (gm.RawMeat <= 0 && gm.RawFish <= 0)) { _cookTimer = 0f; return; }
        bool nearFire = false;
        foreach (BuildingPiece piece in _pieces)
        {
            if (piece.Type == BuildingType.Campfire && !piece.IsDestroyed
                && Vector3.Distance(piece.transform.position, player.transform.position) < 3.5f)
            {
                nearFire = true;
                break;
            }
        }
        if (!nearFire) { _cookTimer = 0f; return; }
        float cookTime = HasType(BuildingType.Smokehouse) ? 2f : 4f;
        _cookTimer += Time.deltaTime;
        if (_cookTimer >= cookTime)
        {
            _cookTimer = 0f;
            // Meat first, then fish; both use the same fire.
            if (gm.RawMeat > 0) gm.ConvertRawMeatToCooked();
            else gm.ConvertRawFishToCooked();
        }
    }

    // ---- Save / restore ----

    public List<BuildingRecord> CaptureBuildings()
    {
        var list = new List<BuildingRecord>();
        foreach (BuildingPiece piece in _pieces)
        {
            list.Add(new BuildingRecord
            {
                type = piece.Type.ToString(),
                x = piece.transform.position.x,
                z = piece.transform.position.z,
                rotY = piece.transform.eulerAngles.y,
                hp = piece.Hp
            });
        }
        return list;
    }

    public void RestoreBuildings(List<BuildingRecord> records)
    {
        if (records == null) return;
        foreach (BuildingRecord r in records)
        {
            if (System.Enum.TryParse(r.type, out BuildingType type))
                PlacePiece(type, new Vector3(r.x, 0f, r.z), r.rotY, Mathf.Max(1, r.hp));
        }
    }

    // ---- Visuals ----

    public static GameObject BuildPieceVisual(BuildingType type, bool ghost)
    {
        GameObject root = new GameObject(type.ToString());

        // Real GLB model when its slot is filled (never for the ghost).
        if (!ghost)
        {
            string slot = SlotFileFor(type);
            if (slot != null && ModelSlots.Has(slot))
            {
                GameObject glb = ModelSlots.Spawn(slot, root.transform);
                if (glb != null)
                {
                    glb.name = "GlbVisual";
                    AddRootCollider(root, type);
                    return root;
                }
            }
        }

        Color wood = new Color(0.55f, 0.38f, 0.20f);
        Color woodDark = new Color(0.42f, 0.28f, 0.14f);
        Color stone = new Color(0.45f, 0.45f, 0.47f);
        Color stoneDark = new Color(0.34f, 0.34f, 0.37f);
        Color cloth = new Color(0.80f, 0.74f, 0.60f);

        switch (type)
        {
            case BuildingType.Floor:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.08f, 0f), new Vector3(2f, 0.16f, 2f), wood, "Planks");
                break;
            case BuildingType.Wall:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 1.1f, -0.9f), new Vector3(2f, 2.2f, 0.18f), wood, "WallPlanks");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 2.25f, -0.9f), new Vector3(2.1f, 0.16f, 0.24f), woodDark, "WallTop");
                break;
            case BuildingType.Door:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(-0.85f, 1.1f, -0.9f), new Vector3(0.3f, 2.2f, 0.18f), wood, "PostL");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0.85f, 1.1f, -0.9f), new Vector3(0.3f, 2.2f, 0.18f), wood, "PostR");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 2.2f, -0.9f), new Vector3(2f, 0.2f, 0.2f), woodDark, "Lintel");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.95f, -0.88f), new Vector3(1.3f, 1.9f, 0.10f), wood * 1.08f, "DoorLeaf");
                break;
            case BuildingType.Bed:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(1.1f, 0.3f, 2f), woodDark, "BedFrame");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.45f, 0.1f), new Vector3(1.0f, 0.14f, 1.8f), cloth, "Mattress");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.55f, -0.75f), new Vector3(0.8f, 0.14f, 0.4f), new Color(0.9f, 0.88f, 0.82f), "Pillow");
                break;
            case BuildingType.Campfire:
                BuildCampfire(root, stone, woodDark);
                break;
            case BuildingType.Fence:
                for (int i = -1; i <= 1; i++)
                    MatUtil.Part(root, PrimitiveType.Cube, new Vector3(i * 0.9f, 0.55f, -0.9f), new Vector3(0.14f, 1.1f, 0.14f), wood, "FencePost");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.75f, -0.9f), new Vector3(2f, 0.12f, 0.08f), wood * 1.05f, "RailTop");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.35f, -0.9f), new Vector3(2f, 0.12f, 0.08f), wood * 0.95f, "RailLow");
                break;
            case BuildingType.Workbench:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.75f, 0f), new Vector3(2f, 0.14f, 1f), wood, "BenchTop");
                foreach (float x in new[] { -0.85f, 0.85f })
                    foreach (float z in new[] { -0.38f, 0.38f })
                        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(x, 0.36f, z), new Vector3(0.14f, 0.72f, 0.14f), woodDark, "BenchLeg");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(-0.5f, 0.9f, 0.1f), new Vector3(0.5f, 0.12f, 0.3f), stone, "AnvilStone");
                MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0.45f, 0.88f, -0.15f), new Vector3(0.07f, 0.22f, 0.07f), woodDark, "ToolHandle")
                    .transform.localRotation = Quaternion.Euler(0f, 0f, 70f);
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0.62f, 0.95f, -0.15f), new Vector3(0.3f, 0.1f, 0.05f), stone, "ToolHead");
                break;
            case BuildingType.Catapult:
                BuildCatapultVisual(root, wood, woodDark, stone, big: false);
                break;
            case BuildingType.Ballista:
                BuildCatapultVisual(root, woodDark, wood, stoneDark, big: true);
                break;
            case BuildingType.Watchtower:
                foreach (float x in new[] { -0.8f, 0.8f })
                    foreach (float z in new[] { -0.8f, 0.8f })
                        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(x, 1.6f, z), new Vector3(0.18f, 3.2f, 0.18f), woodDark, "TowerLeg");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.3f, 0f), new Vector3(2.1f, 0.16f, 2.1f), wood, "TowerDeck");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.85f, -0.95f), new Vector3(2.1f, 0.9f, 0.12f), wood, "RailBack");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.85f, 0.95f), new Vector3(2.1f, 0.9f, 0.12f), wood, "RailFront");
                GameObject roof = MatUtil.Cone(root, new Vector3(0f, 4.3f, 0f), 1.7f, 1.0f, woodDark, "TowerRoof", 4);
                roof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                // Small bow frame on the deck (it auto-fires like a catapult).
                GameObject armW = MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.6f, 0f), new Vector3(1.4f, 0.1f, 0.1f), woodDark, "WatchArm");
                armW.name = "CatapultArm";
                break;
            case BuildingType.Spikes:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.07f, 0f), new Vector3(2f, 0.14f, 2f), woodDark, "SpikeBase");
                for (int ix = -1; ix <= 1; ix++)
                    for (int iz = -1; iz <= 1; iz++)
                        MatUtil.Cone(root, new Vector3(ix * 0.6f, 0.14f, iz * 0.6f), 0.16f, 0.8f, wood * 1.1f, "Spike", 6);
                break;
            case BuildingType.Torch:
                MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.9f, 0f), new Vector3(0.12f, 0.9f, 0.12f), woodDark, "TorchPole");
                GameObject torchFlame = MatUtil.Cone(root, new Vector3(0f, 1.85f, 0f), 0.2f, 0.55f, new Color(1f, 0.55f, 0.12f), "TorchFlame", 8);
                torchFlame.AddComponent<FlameFlicker>();
                PointLight(root, 1.2f * Mathf.PI, 6f); // x PI: Unity 7 URP 1/PI light correction
                break;
            case BuildingType.Pier:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.35f, 1.2f), new Vector3(1.6f, 0.14f, 4.4f), wood, "PierDeck");
                foreach (float x in new[] { -0.65f, 0.65f })
                    foreach (float z in new[] { -0.6f, 1.2f, 3.0f })
                        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(x, -0.2f, z), new Vector3(0.14f, 0.6f, 0.14f), woodDark, "PierPost");
                break;
            case BuildingType.StoneWall:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 1.15f, -0.85f), new Vector3(2f, 2.3f, 0.3f), stone, "StoneBlocks");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 2.4f, -0.85f), new Vector3(2.15f, 0.22f, 0.4f), stoneDark, "StoneTop");
                break;
            case BuildingType.Smokehouse:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.9f, 0f), new Vector3(1.9f, 1.8f, 1.9f), wood, "HutWalls");
                GameObject hutRoof = MatUtil.Cone(root, new Vector3(0f, 1.8f, 0f), 1.6f, 0.9f, woodDark, "HutRoof", 4);
                hutRoof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0.5f, 2.6f, 0.3f), new Vector3(0.22f, 0.5f, 0.22f), stone, "Chimney");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.75f, 0.97f), new Vector3(0.7f, 1.5f, 0.08f), woodDark, "HutDoor");
                break;
            case BuildingType.Lighthouse:
                MatUtil.Cone(root, new Vector3(0f, 0f, 0f), 0.95f, 4.6f, new Color(0.88f, 0.86f, 0.80f), "TowerBody", 12)
                    .transform.localScale = new Vector3(1f, 1f, 1f);
                MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 2.2f, 0f), new Vector3(1.55f, 0.35f, 1.55f), new Color(0.70f, 0.16f, 0.13f), "TowerBand");
                MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 4.85f, 0f), new Vector3(1.15f, 0.5f, 1.15f), woodDark, "LampRoom");
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 4.85f, 0f), Vector3.one * 0.55f, new Color(1f, 0.85f, 0.35f), "Lamp");
                GameObject lampRoof = MatUtil.Cone(root, new Vector3(0f, 5.1f, 0f), 0.85f, 0.6f, woodDark, "LampRoof", 8);
                // Rotating beam: pivot at lamp height with a spot light and a translucent cone.
                GameObject pivot = new GameObject("BeamPivot");
                pivot.transform.SetParent(root.transform, false);
                pivot.transform.localPosition = new Vector3(0f, 4.85f, 0f);
                GameObject beam = MatUtil.Cone(pivot, new Vector3(-8.4f, 0f, 0f), 1.5f, 8.4f, new Color(1f, 0.9f, 0.5f), "Beam", 10);
                beam.transform.localRotation = Quaternion.Euler(0f, 0f, -90f);
                GameObject spotGo = new GameObject("BeamSpot");
                spotGo.transform.SetParent(pivot.transform, false);
                spotGo.transform.localPosition = Vector3.zero;
                Light spot = spotGo.AddComponent<Light>();
                spot.type = LightType.Spot;
                spot.color = new Color(1f, 0.9f, 0.55f);
                spot.intensity = 2.2f * Mathf.PI; // x PI: Unity 7 URP 1/PI light correction
                spot.range = 22f;
                spot.spotAngle = 28f;
                spotGo.transform.localRotation = Quaternion.Euler(0f, -90f, 0f);
                break;
            case BuildingType.Keep:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 1.4f, 0f), new Vector3(2.2f, 2.8f, 2.2f), stone, "KeepBase");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.0f, 0f), new Vector3(2.4f, 0.35f, 2.4f), stoneDark, "KeepTop");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.6f, 0f), new Vector3(1.6f, 0.9f, 1.6f), wood, "KeepCabin");
                GameObject keepRoof = MatUtil.Cone(root, new Vector3(0f, 4.05f, 0f), 1.45f, 0.9f, woodDark, "KeepRoof", 4);
                keepRoof.transform.localRotation = Quaternion.Euler(0f, 45f, 0f);
                GameObject keepArm = MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 3.35f, -0.3f), new Vector3(0.16f, 0.16f, 2.0f), wood, "KeepArm");
                keepArm.name = "CatapultArm";
                break;
            case BuildingType.Harbor:
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.35f, 1.4f), new Vector3(2.2f, 0.14f, 5.2f), wood, "HarborDeck");
                foreach (float x in new[] { -0.9f, 0.9f })
                    foreach (float z in new[] { -0.8f, 1.4f, 3.6f })
                        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(x, -0.2f, z), new Vector3(0.16f, 0.6f, 0.16f), woodDark, "HarborPost");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(-0.8f, 1.0f, -0.9f), new Vector3(0.16f, 1.1f, 0.16f), woodDark, "CranePost");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(-0.3f, 1.55f, -0.9f), new Vector3(1.2f, 0.14f, 0.14f), woodDark, "CraneArm");
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0.85f, 0.95f, 3.4f), Vector3.one * 0.22f, new Color(1f, 0.8f, 0.3f), "HarborLamp");
                break;
        }

        if (ghost)
        {
            foreach (Collider c in root.GetComponentsInChildren<Collider>()) Destroy(c);
            foreach (Renderer r in root.GetComponentsInChildren<Renderer>())
            {
                r.sharedMaterial = MatUtil.Get(new Color(0.4f, 1f, 0.5f, 0.55f));
            }
        }
        else
        {
            AddRootCollider(root, type);
        }
        return root;
    }

    private static void AddRootCollider(GameObject root, BuildingType type)
    {
        if (type == BuildingType.Floor || type == BuildingType.Spikes) return;
        if (root.GetComponent<Collider>() != null) return;
        BoxCollider col = root.AddComponent<BoxCollider>();
        col.center = new Vector3(0f, 0.8f, 0f);
        col.size = new Vector3(2f, 1.6f, 2f);
    }

    private static void BuildCampfire(GameObject root, Color stone, Color woodDark)
    {
        for (int i = 0; i < 7; i++)
        {
            float a = (float)i / 7f * Mathf.PI * 2f;
            MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(Mathf.Cos(a) * 0.75f, 0.12f, Mathf.Sin(a) * 0.75f),
                Vector3.one * 0.34f, stone, "FireStone");
        }
        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.16f, 0.16f, 0.16f), woodDark, "LogA")
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.16f, 0f), new Vector3(0.16f, 0.16f, 0.16f), woodDark, "LogB")
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        GameObject flame = MatUtil.Cone(root, new Vector3(0f, 0.25f, 0f), 0.34f, 0.85f, new Color(1f, 0.52f, 0.10f), "Flame", 8);
        flame.AddComponent<FlameFlicker>();
        PointLight(root, 1.6f * Mathf.PI, 7f); // x PI: Unity 7 URP 1/PI light correction
    }

    private static void BuildCatapultVisual(GameObject root, Color wood, Color woodDark, Color stone, bool big)
    {
        float s = big ? 1.3f : 1f;
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.3f, 0f), new Vector3(1.8f * s, 0.3f, 1.4f * s), woodDark, "Base");
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(-0.7f * s, 0.9f, 0f), new Vector3(0.18f, 1.2f, 0.18f), wood, "LegL");
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0.7f * s, 0.9f, 0f), new Vector3(0.18f, 1.2f, 0.18f), wood, "LegR");
        GameObject arm = MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 1.35f, -0.3f), new Vector3(0.16f, 0.16f, 2.2f * s), wood, "Arm");
        arm.name = "CatapultArm";
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 1.5f, 0.75f), Vector3.one * 0.4f, stone, "Counterweight");
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(-0.55f, 0.35f, 0.45f), Vector3.one * 0.5f, stone, "WheelL");
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0.55f, 0.35f, 0.45f), Vector3.one * 0.5f, stone, "WheelR");
    }

    private static void PointLight(GameObject root, float intensity, float range)
    {
        GameObject lightGo = new GameObject("FireLight");
        lightGo.transform.SetParent(root.transform, false);
        lightGo.transform.localPosition = new Vector3(0f, 1.1f, 0f);
        Light light = lightGo.AddComponent<Light>();
        light.type = LightType.Point;
        light.color = new Color(1f, 0.62f, 0.25f);
        light.intensity = intensity;
        light.range = range;
    }
}

/// <summary>Simple campfire flame animation: scale flicker.</summary>
public class FlameFlicker : MonoBehaviour
{
    private Vector3 _baseScale;
    private float _seed;

    private void Awake()
    {
        _baseScale = transform.localScale;
        _seed = Random.Range(0f, 100f);
    }

    private void Update()
    {
        float f = 0.9f + 0.18f * Mathf.Sin(Time.time * 11f + _seed) + 0.07f * Mathf.Sin(Time.time * 23f + _seed);
        transform.localScale = new Vector3(_baseScale.x, _baseScale.y * f, _baseScale.z);
    }
}
