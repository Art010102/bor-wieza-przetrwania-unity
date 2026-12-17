using System.Collections;
using UnityEngine;

/// <summary>
/// Borys the forester. Movement from the HUD joystick or WASD/arrows,
/// smooth turning toward movement, axe swings that hit ResourceNodes and
/// wolves, hunger/HP simulation from the web version:
/// hunger 100 drains to 0 in about 150 s, starving costs 1 HP per 5 s,
/// berry +30 hunger, cooked meat +5 HP.
/// Death does not erase buildings: the player respawns on the shore.
/// </summary>
public class PlayerController : MonoBehaviour
{
    [Header("Movement")]
    public float MoveSpeed = 6.5f;
    public float TurnSpeed = 12f;
    public VirtualJoystick Joystick;

    [Header("Stats")]
    public int MaxHp = 10;
    public int Hp { get; private set; }
    public float Hunger { get; private set; }

    [Header("Axe")]
    public float AxeRange = 2.6f;
    public float AxeCooldown = 0.45f;

    private float _hungerDrainPerSecond;
    private float _starveTimer;
    private float _axeTimer;
    private bool _swinging;
    private Transform _axePivot;
    private GameObject _visualRoot;
    private GameObject _legL;
    private GameObject _legR;
    private GameObject _armL;
    private HeroAnimator _animator;
    private IslandGenerator _island;

    // Hero obstacle collision: movement writes the transform directly
    // (no Rigidbody/CharacterController), so tree trunks are enforced
    // by deterministic circle push-out against their colliders.
    private const float HeroRadius = 0.42f;
    private static readonly Collider[] ObstacleBuffer = new Collider[64];

    public bool IsDead => Hp <= 0;

    /// <summary>Disabled while sailing (BoatSystem drives the transform) .</summary>
    public bool ControlEnabled { get; set; } = true;

    private void Awake()
    {
        Hp = MaxHp;
        Hunger = 100f;
        _hungerDrainPerSecond = 100f / 150f;
        BuildVisual();
        _animator = gameObject.AddComponent<HeroAnimator>();
        _animator.InitPrimitive(
            _legL != null ? _legL.transform : null,
            _legR != null ? _legR.transform : null,
            _armL != null ? _armL.transform : null, null);
        // Soft dark disc under the hero so he reads against grass
        // and sand from the top-down camera.
        MatUtil.Part(gameObject, PrimitiveType.Cylinder,
            new Vector3(0f, 0.03f, 0f), new Vector3(1.15f, 0.02f, 1.15f),
            new Color(0.04f, 0.07f, 0.04f, 0.38f), "HeroGroundRing");
        CapsuleCollider col = gameObject.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.95f, 0f);
        col.radius = 0.42f;
        col.height = 1.9f;
    }

    private void Start()
    {
        _island = GameManager.Instance != null ? GameManager.Instance.Island : FindAnyObjectByType<IslandGenerator>();
    }

    /// <summary>Borys from primitives: legs, tunic, hooded cloak cone, head, arms, axe.</summary>
    private void BuildVisual()
    {
        GameObject root = new GameObject("BorysVisual");
        root.transform.SetParent(transform, false);
        _visualRoot = root;

        Color trousers = new Color(0.30f, 0.24f, 0.18f);
        Color boots = new Color(0.20f, 0.14f, 0.09f);
        Color tunic = new Color(0.55f, 0.48f, 0.32f);
        Color cloak = new Color(0.16f, 0.34f, 0.18f);
        Color skin = new Color(0.87f, 0.66f, 0.50f);
        Color leather = new Color(0.42f, 0.28f, 0.15f);

        _legL = MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(-0.16f, 0.45f, 0f), new Vector3(0.20f, 0.42f, 0.20f), trousers, "LegL");
        _legR = MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0.16f, 0.45f, 0f), new Vector3(0.20f, 0.42f, 0.20f), trousers, "LegR");
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(-0.16f, 0.06f, 0.05f), new Vector3(0.22f, 0.12f, 0.34f), boots, "BootL");
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0.16f, 0.06f, 0.05f), new Vector3(0.22f, 0.12f, 0.34f), boots, "BootR");
        MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0f, 1.12f, 0f), new Vector3(0.52f, 0.55f, 0.36f), tunic, "Tunic");
        // Cloak: cone behind the shoulders, hood cone over the head.
        GameObject cloakCone = MatUtil.Cone(root, new Vector3(0f, 0.82f, -0.10f), 0.46f, 1.05f, cloak, "Cloak");
        cloakCone.transform.localRotation = Quaternion.Euler(180f, 0f, 0f);
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 1.66f, 0f), Vector3.one * 0.34f, skin, "Head");
        GameObject hood = MatUtil.Cone(root, new Vector3(0f, 1.66f, -0.03f), 0.27f, 0.42f, cloak, "Hood");
        hood.transform.localRotation = Quaternion.Euler(-12f, 0f, 0f);
        // Red feather on the hood (Robin Hood nod from the web version).
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0.14f, 1.92f, -0.08f), new Vector3(0.05f, 0.22f, 0.02f), new Color(0.75f, 0.15f, 0.12f), "Feather");
        // Arms down at the sides.
        _armL = MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(-0.36f, 1.08f, 0f), new Vector3(0.15f, 0.42f, 0.15f), tunic, "ArmL");
        GameObject armR = MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0.36f, 1.08f, 0f), new Vector3(0.15f, 0.42f, 0.15f), tunic, "ArmR");
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.92f, 0.20f), new Vector3(0.44f, 0.09f, 0.05f), leather, "Belt");

        // Axe in the right hand, on a pivot so swings can rotate it.
        GameObject pivot = new GameObject("AxePivot");
        pivot.transform.SetParent(root.transform, false);
        pivot.transform.localPosition = new Vector3(0.40f, 0.86f, 0.10f);
        _axePivot = pivot.transform;
        MatUtil.Part(pivot, PrimitiveType.Cylinder, new Vector3(0f, 0.22f, 0.08f), new Vector3(0.06f, 0.30f, 0.06f), leather, "AxeHandle");
        MatUtil.Part(pivot, PrimitiveType.Cube, new Vector3(0.10f, 0.48f, 0.08f), new Vector3(0.26f, 0.16f, 0.04f), new Color(0.62f, 0.64f, 0.68f), "AxeHead");
        armR.transform.localPosition = new Vector3(0.36f, 1.02f, 0.06f);
    }

    /// <summary>
    /// Seated pose for the boat: legs bent forward. Used by BoatSystem
    /// while sailing; the procedural legs rotate, a GLB hero simply
    /// rides (its own pose comes from the model).
    /// </summary>
    public void SetSeated(bool seated)
    {
        Quaternion rot = seated ? Quaternion.Euler(-80f, 0f, 0f) : Quaternion.identity;
        if (_legL != null) _legL.transform.localRotation = rot;
        if (_legR != null) _legR.transform.localRotation = rot;
    }

    /// <summary>
    /// Replaces the procedural body with the downloaded hero GLB when
    /// the slot is filled. Called by GameManager after ModelSlots
    /// preload. The rigged model's own animations are not driven (no
    /// Animator controller ships with the project); movement, turning
    /// and the boat ride work through the player root transform.
    /// </summary>
    public void TryApplyExternalHero()
    {
        if (!ModelSlots.Has(ModelSlots.HeroFile)) return;
        GameObject glb = ModelSlots.Spawn(ModelSlots.HeroFile, transform);
        if (glb == null) return;
        glb.name = "HeroModel";
        glb.transform.localPosition = Vector3.zero;
        glb.transform.localRotation = Quaternion.identity;
        if (_visualRoot != null) _visualRoot.SetActive(false);
        // The GLB is rigged but has no embedded clips: pose it in code.
        if (_animator != null) _animator.InitGlb(glb.transform);
    }

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;
        if (GameManager.Instance != null && !GameManager.Instance.GameStarted) return;
        if (!ControlEnabled) return; // sailing: BoatSystem drives us
        if (IsDead) return;

        Vector2 input = ReadInput();
        Move(input);
        UpdateHunger();

        _axeTimer -= Time.deltaTime;
        if ((Input.GetKeyDown(KeyCode.Space) || Input.GetMouseButtonDown(0)) && _axeTimer <= 0f)
        {
            // Mouse click is also used by UI/building; BuildingSystem consumes clicks in build mode.
            if (GameManager.Instance == null || GameManager.Instance.Buildings == null || !GameManager.Instance.Buildings.IsBuildMode)
                SwingAxe();
        }
    }

    private Vector2 ReadInput()
    {
        Vector2 v = Vector2.zero;
        if (Joystick != null) v = Joystick.Value;
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(x) > 0.01f || Mathf.Abs(y) > 0.01f) v = new Vector2(x, y);
        return Vector2.ClampMagnitude(v, 1f);
    }

    private void ReportSpeed(float speed01)
    {
        if (_animator != null) _animator.SetMoveSpeed01(speed01);
    }

    private void Move(Vector2 input)
    {
        if (input.sqrMagnitude < 0.0001f)
        {
            // Idle: stay glued to the relief (also after load/respawn).
            Vector3 idle = transform.position;
            idle.y = TerrainHeight.SnapY(idle);
            transform.position = idle;
            ReportSpeed(0f);
            return;
        }
        // Camera-relative movement: the camera yaw follows the player facing,
        // and CameraFollow exposes it so controls stay intuitive while turning.
        float camYaw = CameraFollow.ActiveYaw;
        Vector3 forward = new Vector3(Mathf.Sin(camYaw), 0f, Mathf.Cos(camYaw));
        Vector3 right = new Vector3(forward.z, 0f, -forward.x);
        Vector3 dir = (right * input.x + forward * input.y);
        if (dir.sqrMagnitude < 0.0001f) return;
        dir.Normalize();

        Vector3 before = transform.position;
        Vector3 next = transform.position + dir * MoveSpeed * Time.deltaTime;
        next.y = TerrainHeight.SnapY(next);
        // Do not walk into deep water; neighbour islands count as land too.
        bool onLand = _island != null && _island.IsLand(next, -2.5f);
        if (!onLand && GameManager.Instance != null && GameManager.Instance.Neighbors != null)
            onLand = GameManager.Instance.Neighbors.IsLandAt(next, -2.5f);
        if (!onLand) { ReportSpeed(0f); return; }
        transform.position = ResolveObstacleCollision(next);
        ReportSpeed(Vector3.Distance(before, transform.position) /
                    Mathf.Max(0.0001f, MoveSpeed * Time.deltaTime));

        Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, TurnSpeed * Time.deltaTime);
    }

    /// <summary>
    /// Pushes the hero out of tree/palm trunks (ResourceNode Wood) and
    /// rocks. Bushes and grass stay walk-through. Push-out preserves
    /// the tangential movement component, so the hero slides around
    /// trunks instead of sticking. Axe range is unaffected: closest
    /// trunk-centre distance is trunk radius + HeroRadius (about
    /// 0.97-1.14), well inside the axe overlap sphere.
    /// </summary>
    private Vector3 ResolveObstacleCollision(Vector3 pos)
    {
        for (int iter = 0; iter < 3; iter++)
        {
            int count = Physics.OverlapSphereNonAlloc(
                pos + Vector3.up * 0.9f, HeroRadius + 0.9f, ObstacleBuffer);
            bool pushed = false;
            for (int i = 0; i < count; i++)
            {
                Collider col = ObstacleBuffer[i];
                if (col == null || col.transform.IsChildOf(transform)) continue;
                ResourceNode node = col.GetComponentInParent<ResourceNode>();
                bool isTrunk = node != null && node.Kind == ResourceKind.Wood && !node.IsDepleted;
                bool isRock = col.gameObject.name == "Rock" || col.gameObject.name == "Rock_Glb";
                if (!isTrunk && !isRock) continue;

                float obstacleRadius;
                Vector3 scale = col.transform.lossyScale;
                float scaleXZ = Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
                if (col is CapsuleCollider capsule) obstacleRadius = capsule.radius * scaleXZ;
                else if (col is SphereCollider sphere) obstacleRadius = sphere.radius * scaleXZ;
                else continue;

                Vector3 center = col.bounds.center;
                Vector2 delta = new Vector2(pos.x - center.x, pos.z - center.z);
                float minDist = obstacleRadius + HeroRadius;
                float dist = delta.magnitude;
                if (dist >= minDist) continue;
                delta = dist < 0.0001f ? Vector2.right : delta / dist;
                pos.x = center.x + delta.x * minDist;
                pos.z = center.z + delta.y * minDist;
                pushed = true;
            }
            if (!pushed) break;
        }
        pos.y = TerrainHeight.SnapY(pos);
        return pos;
    }

    private void UpdateHunger()
    {
        Hunger = Mathf.Max(0f, Hunger - _hungerDrainPerSecond * Time.deltaTime);
        if (Hunger <= 0f)
        {
            _starveTimer += Time.deltaTime;
            if (_starveTimer >= 5f)
            {
                _starveTimer = 0f;
                TakeDamage(1);
            }
        }
        else
        {
            _starveTimer = 0f;
        }
    }

    public void SwingAxe()
    {
        if (_swinging || IsDead) return;
        _axeTimer = AxeCooldown;
        if (_animator != null) _animator.TriggerChop();
        StartCoroutine(SwingRoutine());

        Vector3 center = transform.position + transform.forward * 1.5f + Vector3.up * 0.8f;
        Collider[] hits = Physics.OverlapSphere(center, AxeRange * 0.62f);
        bool hitSomething = false;
        foreach (Collider h in hits)
        {
            ResourceNode node = h.GetComponentInParent<ResourceNode>();
            if (node != null && !node.IsDepleted) { node.Hit(); hitSomething = true; continue; }
            WolfAI wolf = h.GetComponentInParent<WolfAI>();
            if (wolf != null && wolf.IsAlive) { wolf.TakeDamage(1, killedByPlayerAxe: true); hitSomething = true; continue; }
            BeastAI beast = h.GetComponentInParent<BeastAI>();
            if (beast != null && beast.IsAlive) { beast.TakeDamage(1, killedByPlayer: true); hitSomething = true; }
        }
        _ = hitSomething;
    }

    private IEnumerator SwingRoutine()
    {
        _swinging = true;
        if (_axePivot != null)
        {
            float t = 0f;
            while (t < 1f)
            {
                t += Time.deltaTime / 0.22f;
                float angle = Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * -95f;
                _axePivot.localRotation = Quaternion.Euler(angle, 0f, 0f);
                yield return null;
            }
            _axePivot.localRotation = Quaternion.identity;
        }
        _swinging = false;
    }

    public void TakeDamage(int amount)
    {
        if (IsDead) return;
        Hp = Mathf.Max(0, Hp - amount);
        AudioManager.Play("hurt");
        if (Hp <= 0) StartCoroutine(Respawn());
    }

    public void Heal(int amount) => Hp = Mathf.Min(MaxHp, Hp + amount);

    public void AddHunger(float amount) => Hunger = Mathf.Min(100f, Hunger + amount);

    public void RestoreStats(int hp, float hunger)
    {
        Hp = Mathf.Clamp(hp, 1, MaxHp);
        Hunger = Mathf.Clamp(hunger, 0f, 100f);
    }

    private IEnumerator Respawn()
    {
        yield return new WaitForSeconds(1.2f);
        // Respawn on the shore, buildings stay (web version rule).
        Vector3 shore = Vector3.zero;
        if (_island != null)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = _island.IslandRadius * _island.ShorelineFactor(angle) * 0.93f;
            shore = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            shore.y = TerrainHeight.GroundHeight(shore);
        }
        transform.position = shore;
        Hp = MaxHp;
        Hunger = Mathf.Max(Hunger, 50f);
    }
}
