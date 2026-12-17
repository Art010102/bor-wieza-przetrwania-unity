using UnityEngine;

/// <summary>Meat drop left by a wolf killed with the axe. Walks into it to pick up.</summary>
public class DropPickup : MonoBehaviour
{
    private void OnTriggerEnter(Collider other)
    {
        if (other.GetComponentInParent<PlayerController>() == null) return;
        GameManager.Instance.AddMeat(cooked: false, amount: 1);
        Destroy(gameObject);
    }
}

/// <summary>
/// Wolf: wild wolves wander and avoid the player until provoked; siege
/// wolves run at buildings first, then the player. Bites on a cooldown.
/// HP 7 in the web version; alpha wolves (siege, from player progress)
/// are bigger and tougher.
/// </summary>
public class WolfAI : MonoBehaviour
{
    public int MaxHp = 7;
    public float Speed = 3.4f;
    public float BiteRange = 1.7f;
    public float BiteCooldown = 1.1f;
    public int BiteDamage = 1;
    public bool IsSiege;
    public bool IsAlpha;

    public int Hp { get; private set; }
    public bool IsAlive => Hp > 0;

    private Transform _targetBuilding;
    private PlayerController _player;
    private Vector3 _wanderPoint;
    private float _wanderTimer;
    private float _biteTimer;
    private bool _provoked;

    public static WolfAI CreateWolf(Vector3 position, bool siege, bool alpha = false)
    {
        GameObject root = new GameObject(alpha ? "AlphaWolf" : (siege ? "SiegeWolf" : "WildWolf"));
        root.transform.position = position;
        WolfAI ai = root.AddComponent<WolfAI>();
        ai.IsSiege = siege;
        ai.IsAlpha = alpha;
        if (alpha) { ai.MaxHp = 16; ai.Speed = 3.9f; ai.BiteDamage = 2; }
        ai.Hp = ai.MaxHp;
        ai.BuildVisual(alpha);
        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.55f, 0f);
        col.radius = 0.42f;
        col.height = 1.2f;
        col.direction = 2; // along Z, body axis
        return ai;
    }

    private void BuildVisual(bool alpha)
    {
        float s = alpha ? 1.35f : 1f;
        transform.localScale = Vector3.one * s;
        Color fur = alpha ? new Color(0.16f, 0.15f, 0.16f) : new Color(0.38f, 0.36f, 0.34f);
        Color dark = fur * 0.75f;
        GameObject root = gameObject;
        MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.62f, 0f), new Vector3(0.55f, 0.85f, 0.55f), fur, "Body")
            .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.82f, 0.62f), new Vector3(0.42f, 0.38f, 0.48f), fur, "Head");
        MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.72f, 0.95f), new Vector3(0.20f, 0.16f, 0.30f), dark, "Snout");
        MatUtil.Cone(root, new Vector3(-0.13f, 1.02f, 0.55f), 0.07f, 0.16f, dark, "EarL", 5);
        MatUtil.Cone(root, new Vector3(0.13f, 1.02f, 0.55f), 0.07f, 0.16f, dark, "EarR", 5);
        // Red eyes, visible in the dark (as the user spotted in the web build).
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(-0.10f, 0.88f, 0.82f), Vector3.one * 0.07f, new Color(0.9f, 0.1f, 0.08f), "EyeL");
        MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0.10f, 0.88f, 0.82f), Vector3.one * 0.07f, new Color(0.9f, 0.1f, 0.08f), "EyeR");
        float[] legX = { -0.16f, 0.16f };
        float[] legZ = { 0.32f, -0.32f };
        foreach (float x in legX)
            foreach (float z in legZ)
                MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(x, 0.25f, z), new Vector3(0.11f, 0.25f, 0.11f), dark, "Leg");
        GameObject tail = MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.78f, -0.62f), new Vector3(0.10f, 0.30f, 0.10f), dark, "Tail");
        tail.transform.localRotation = Quaternion.Euler(48f, 0f, 0f);
    }

    private void Start()
    {
        _player = GameManager.Instance != null ? GameManager.Instance.Player : FindAnyObjectByType<PlayerController>();
        PickWanderPoint();
    }

    private void Update()
    {
        if (!IsAlive) return;
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;
        _biteTimer -= Time.deltaTime;

        Transform chaseTarget = ChooseTarget();
        if (chaseTarget != null)
        {
            MoveToward(chaseTarget.position);
            float dist = Vector3.Distance(transform.position, chaseTarget.position);
            if (dist <= BiteRange + (chaseTarget == (_player != null ? _player.transform : null) ? 0f : 0.8f))
                TryBite(chaseTarget);
        }
        else
        {
            _wanderTimer -= Time.deltaTime;
            if (_wanderTimer <= 0f) PickWanderPoint();
            MoveToward(_wanderPoint, 0.45f);
        }
    }

    private Transform ChooseTarget()
    {
        if (_player == null || _player.IsDead) return _targetBuilding;
        float distToPlayer = Vector3.Distance(transform.position, _player.transform.position);

        if (IsSiege)
        {
            // Siege wolves prefer buildings; switch to the player when close.
            if (distToPlayer < 6f) return _player.transform;
            if (_targetBuilding == null || !_targetBuilding.gameObject.activeInHierarchy)
                _targetBuilding = FindNearestBuilding();
            return _targetBuilding != null ? _targetBuilding : _player.transform;
        }

        // Wild wolves only chase when provoked or very close.
        if (_provoked || distToPlayer < 4.5f) return _player.transform;
        return null;
    }

    private Transform FindNearestBuilding()
    {
        if (GameManager.Instance == null || GameManager.Instance.Buildings == null) return null;
        BuildingPiece nearest = null;
        float best = float.MaxValue;
        foreach (BuildingPiece piece in GameManager.Instance.Buildings.Pieces)
        {
            if (piece == null || piece.IsDestroyed) continue;
            float d = Vector3.Distance(transform.position, piece.transform.position);
            if (d < best) { best = d; nearest = piece; }
        }
        return nearest != null ? nearest.transform : null;
    }

    private void MoveToward(Vector3 target, float speedFactor = 1f)
    {
        Vector3 to = target - transform.position;
        to.y = 0f;
        if (to.sqrMagnitude < 0.04f) return;
        to.Normalize();
        float slow = BeastSlow.FactorAt(transform.position);
        transform.position += to * Speed * speedFactor * slow * Time.deltaTime;
        Vector3 grounded = transform.position;
        grounded.y = TerrainHeight.SnapY(grounded);
        transform.position = grounded;
        Quaternion look = Quaternion.LookRotation(to, Vector3.up);
        transform.rotation = Quaternion.Slerp(transform.rotation, look, 10f * Time.deltaTime);
    }

    private void TryBite(Transform target)
    {
        if (_biteTimer > 0f) return;
        _biteTimer = BiteCooldown;
        if (_player != null && target == _player.transform)
        {
            _player.TakeDamage(BiteDamage);
            return;
        }
        BuildingPiece piece = target.GetComponent<BuildingPiece>();
        if (piece != null) piece.TakeDamage(BiteDamage);
    }

    private void PickWanderPoint()
    {
        _wanderTimer = Random.Range(2.5f, 5f);
        IslandGenerator island = GameManager.Instance != null ? GameManager.Instance.Island : null;
        if (island != null)
        {
            Vector2 p = island.RandomLandPoint(0.9f);
            _wanderPoint = new Vector3(p.x, 0f, p.y);
        }
        else
        {
            _wanderPoint = transform.position + new Vector3(Random.Range(-8f, 8f), 0f, Random.Range(-8f, 8f));
        }
    }

    public void TakeDamage(int amount, bool killedByPlayerAxe)
    {
        if (!IsAlive) return;
        _provoked = true;
        Hp -= amount;
        AudioManager.Play("wolf_hit");
        if (Hp > 0) return;

        // Catapult kills leave no meat (web version rule); axe kills drop raw meat and grant Kill XP.
        if (killedByPlayerAxe)
        {
            SpawnMeatDrop();
            if (GameManager.Instance != null && GameManager.Instance.Progression != null)
                GameManager.Instance.Progression.AddXp(XpSource.Kill);
        }
        if (IsSiege && GameManager.Instance != null && GameManager.Instance.Siege != null)
            GameManager.Instance.Siege.OnSiegeWolfKilled(this);
        Destroy(gameObject);
    }

    private void SpawnMeatDrop()
    {
        GameObject drop = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        drop.name = "RawMeatDrop";
        drop.transform.position = transform.position + new Vector3(0f, 0.35f, 0f);
        drop.transform.localScale = Vector3.one * 0.42f;
        drop.GetComponent<Renderer>().sharedMaterial = MatUtil.Get(new Color(0.62f, 0.16f, 0.14f));
        SphereCollider col = drop.GetComponent<SphereCollider>();
        col.isTrigger = true;
        col.radius = 1.1f;
        drop.AddComponent<DropPickup>();
    }
}
