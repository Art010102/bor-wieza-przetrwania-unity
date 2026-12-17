using UnityEngine;

public enum BeastKind { Bear, Boar, FastBoar, Dog }

/// <summary>
/// Beasts of the neighbour islands (web version expansion):
/// - Rocky island: bears (30 HP, damage 3) and a boar.
/// - Meadow island: fast boars.
/// - Small island: a feral dog pack.
/// They wander their island, chase the player when close or provoked,
/// bite on a cooldown, are slowed by lighthouses (BeastSlow), and drop
/// raw meat when killed by the player (axe or boat-free combat), like
/// wolves. Stats per kind are set in CreateBeast.
/// </summary>
public class BeastAI : MonoBehaviour
{
    public BeastKind Kind;
    public int MaxHp = 10;
    public float Speed = 3f;
    public float BiteRange = 1.8f;
    public float BiteCooldown = 1.2f;
    public int BiteDamage = 1;
    public float AggroRange = 9f;

    public int Hp { get; private set; }
    public bool IsAlive => Hp > 0;

    private PlayerController _player;
    private Vector3 _home;
    private Vector3 _wanderPoint;
    private float _wanderTimer;
    private float _biteTimer;
    private bool _provoked;

    public static BeastAI CreateBeast(BeastKind kind, Vector3 position)
    {
        GameObject root = new GameObject("Beast_" + kind);
        root.transform.position = position;
        BeastAI ai = root.AddComponent<BeastAI>();
        ai.Kind = kind;
        switch (kind)
        {
            case BeastKind.Bear: ai.MaxHp = 30; ai.BiteDamage = 3; ai.Speed = 2.7f; ai.BiteRange = 2.2f; break;
            case BeastKind.Boar: ai.MaxHp = 12; ai.BiteDamage = 2; ai.Speed = 3.4f; break;
            case BeastKind.FastBoar: ai.MaxHp = 10; ai.BiteDamage = 1; ai.Speed = 5.4f; break;
            case BeastKind.Dog: ai.MaxHp = 6; ai.BiteDamage = 1; ai.Speed = 4.8f; ai.AggroRange = 12f; break;
        }
        ai.Hp = ai.MaxHp;
        ai._home = position;
        ai.BuildVisual();
        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 0.6f, 0f);
        col.radius = 0.5f;
        col.height = 1.4f;
        col.direction = 2;
        return ai;
    }

    private void BuildVisual()
    {
        GameObject root = gameObject;
        switch (Kind)
        {
            case BeastKind.Bear:
                transform.localScale = Vector3.one * 1.6f;
                Color brown = new Color(0.32f, 0.22f, 0.13f);
                Color darkB = brown * 0.75f;
                MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.75f, 0f), new Vector3(0.85f, 1.1f, 0.85f), brown, "Body")
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 1.0f, 0.75f), new Vector3(0.55f, 0.5f, 0.55f), brown, "Head");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.88f, 1.08f), new Vector3(0.26f, 0.2f, 0.3f), darkB, "Snout");
                MatUtil.Cone(root, new Vector3(-0.18f, 1.28f, 0.65f), 0.09f, 0.18f, darkB, "EarL", 5);
                MatUtil.Cone(root, new Vector3(0.18f, 1.28f, 0.65f), 0.09f, 0.18f, darkB, "EarR", 5);
                foreach (float x in new[] { -0.24f, 0.24f })
                    foreach (float z in new[] { 0.4f, -0.4f })
                        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(x, 0.32f, z), new Vector3(0.17f, 0.32f, 0.17f), darkB, "Leg");
                break;
            case BeastKind.Boar:
            case BeastKind.FastBoar:
                Color grey = Kind == BeastKind.FastBoar ? new Color(0.45f, 0.38f, 0.30f) : new Color(0.36f, 0.33f, 0.30f);
                Color darkG = grey * 0.7f;
                MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.6f, 0f), new Vector3(0.62f, 0.95f, 0.62f), grey, "Body")
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.62f, 0.66f), new Vector3(0.44f, 0.4f, 0.44f), grey, "Head");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.5f, 0.98f), new Vector3(0.24f, 0.18f, 0.22f), darkG, "Snout");
                // Tusks.
                MatUtil.Cone(root, new Vector3(-0.12f, 0.42f, 1.02f), 0.04f, 0.18f, new Color(0.92f, 0.90f, 0.82f), "TuskL", 5);
                MatUtil.Cone(root, new Vector3(0.12f, 0.42f, 1.02f), 0.04f, 0.18f, new Color(0.92f, 0.90f, 0.82f), "TuskR", 5);
                // Bristle ridge along the back.
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 1.02f, 0f), new Vector3(0.08f, 0.22f, 0.9f), darkG, "Bristles");
                foreach (float x in new[] { -0.17f, 0.17f })
                    foreach (float z in new[] { 0.33f, -0.33f })
                        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(x, 0.24f, z), new Vector3(0.11f, 0.24f, 0.11f), darkG, "Leg");
                break;
            case BeastKind.Dog:
                transform.localScale = Vector3.one * 0.8f;
                Color tan = new Color(0.55f, 0.42f, 0.26f);
                Color darkD = tan * 0.7f;
                MatUtil.Part(root, PrimitiveType.Capsule, new Vector3(0f, 0.6f, 0f), new Vector3(0.48f, 0.8f, 0.48f), tan, "Body")
                    .transform.localRotation = Quaternion.Euler(90f, 0f, 0f);
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0f, 0.8f, 0.58f), new Vector3(0.38f, 0.34f, 0.42f), tan, "Head");
                MatUtil.Part(root, PrimitiveType.Cube, new Vector3(0f, 0.7f, 0.86f), new Vector3(0.18f, 0.14f, 0.24f), darkD, "Snout");
                MatUtil.Cone(root, new Vector3(-0.12f, 1.0f, 0.5f), 0.07f, 0.2f, darkD, "EarL", 5);
                MatUtil.Cone(root, new Vector3(0.12f, 1.0f, 0.5f), 0.07f, 0.2f, darkD, "EarR", 5);
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(-0.09f, 0.86f, 0.76f), Vector3.one * 0.06f, new Color(0.9f, 0.1f, 0.08f), "EyeL");
                MatUtil.Part(root, PrimitiveType.Sphere, new Vector3(0.09f, 0.86f, 0.76f), Vector3.one * 0.06f, new Color(0.9f, 0.1f, 0.08f), "EyeR");
                foreach (float x in new[] { -0.14f, 0.14f })
                    foreach (float z in new[] { 0.3f, -0.3f })
                        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(x, 0.24f, z), new Vector3(0.09f, 0.24f, 0.09f), darkD, "Leg");
                GameObject tail = MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 0.72f, -0.55f), new Vector3(0.08f, 0.26f, 0.08f), darkD, "Tail");
                tail.transform.localRotation = Quaternion.Euler(48f, 0f, 0f);
                break;
        }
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

        bool chase = false;
        if (_player != null && !_player.IsDead)
        {
            float d = Vector3.Distance(transform.position, _player.transform.position);
            chase = _provoked || d < AggroRange;
            if (chase)
            {
                MoveToward(_player.transform.position);
                if (d <= BiteRange + 0.6f) TryBite();
                return;
            }
        }
        _wanderTimer -= Time.deltaTime;
        if (_wanderTimer <= 0f) PickWanderPoint();
        MoveToward(_wanderPoint, 0.4f);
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

    private void TryBite()
    {
        if (_biteTimer > 0f || _player == null) return;
        _biteTimer = BiteCooldown;
        _player.TakeDamage(BiteDamage);
    }

    private void PickWanderPoint()
    {
        _wanderTimer = Random.Range(2.5f, 5f);
        _wanderPoint = _home + new Vector3(Random.Range(-10f, 10f), 0f, Random.Range(-10f, 10f));
    }

    public void TakeDamage(int amount, bool killedByPlayer)
    {
        if (!IsAlive) return;
        _provoked = true;
        Hp -= amount;
        AudioManager.Play("hit");
        if (Hp > 0) return;

        if (killedByPlayer)
        {
            SpawnMeatDrop();
            if (GameManager.Instance != null && GameManager.Instance.Progression != null)
                GameManager.Instance.Progression.AddXp(XpSource.Kill);
        }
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
