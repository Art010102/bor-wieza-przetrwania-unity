using System.Collections;
using UnityEngine;

/// <summary>
/// The boat of the web version expansion. Crafted at a workbench from
/// level 5 (GameManager.CraftBoat), it waits floating at the shore.
/// Board with the Use button near it (or from a pier / harbor), sail
/// with the joystick: Borys sits and rows (oars swing on pivots), the
/// hull bobs on the waves and leaves a foam wake. Use again near a
/// shore to step off. While sailing the player's own movement and the
/// island land-clamp are disabled; the boat can cross open water to the
/// neighbour islands.
/// </summary>
public class BoatSystem : MonoBehaviour
{
    public static BoatSystem Instance { get; private set; }

    public float SailSpeed = 8f;
    public float TurnSpeed = 90f;
    public bool HasBoat { get; private set; }
    public bool IsSailing { get; private set; }
    public GameObject Boat { get; private set; }

    private Transform _oarL;
    private Transform _oarR;
    private float _rowPhase;
    private float _wakeTimer;
    private Vector3 _boatBasePos;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    /// <summary>Called by GameManager when the boat is crafted or a save with a boat is loaded.</summary>
    public void SetHasBoat(bool hasBoat, Vector3? nearPlayer = null)
    {
        HasBoat = hasBoat;
        if (hasBoat && Boat == null) BuildBoat(nearPlayer);
        if (!hasBoat && Boat != null) { Destroy(Boat); Boat = null; }
    }

    private void BuildBoat(Vector3? nearPlayer)
    {
        Boat = new GameObject("Boat");
        Color wood = new Color(0.50f, 0.35f, 0.18f);
        Color woodDark = new Color(0.38f, 0.25f, 0.12f);
        // Hull: a tapered box floor plus raised sides and bow/stern.
        MatUtil.Part(Boat, PrimitiveType.Cube, new Vector3(0f, 0.25f, 0f), new Vector3(1.5f, 0.18f, 3.6f), woodDark, "HullFloor");
        MatUtil.Part(Boat, PrimitiveType.Cube, new Vector3(-0.72f, 0.55f, 0f), new Vector3(0.14f, 0.55f, 3.6f), wood, "SideL");
        MatUtil.Part(Boat, PrimitiveType.Cube, new Vector3(0.72f, 0.55f, 0f), new Vector3(0.14f, 0.55f, 3.6f), wood, "SideR");
        GameObject bow = MatUtil.Part(Boat, PrimitiveType.Cube, new Vector3(0f, 0.55f, 1.85f), new Vector3(1.5f, 0.55f, 0.14f), wood, "Bow");
        bow.transform.localRotation = Quaternion.Euler(0f, 0f, 0f);
        MatUtil.Part(Boat, PrimitiveType.Cube, new Vector3(0f, 0.55f, -1.85f), new Vector3(1.5f, 0.55f, 0.14f), wood, "Stern");
        MatUtil.Part(Boat, PrimitiveType.Cube, new Vector3(0f, 0.5f, -0.4f), new Vector3(1.3f, 0.12f, 0.5f), wood, "Bench");
        // Oars on pivots amidships.
        _oarL = MakeOar(Boat, -1f, woodDark);
        _oarR = MakeOar(Boat, 1f, woodDark);

        Vector3 anchor = nearPlayer ?? Vector3.zero;
        IslandGenerator island = GameManager.Instance != null ? GameManager.Instance.Island : null;
        if (island != null)
        {
            float angle = Mathf.Atan2(anchor.z, anchor.x);
            float r = island.IslandRadius * island.ShorelineFactor(angle) * 1.03f;
            Boat.transform.position = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
            Boat.transform.rotation = Quaternion.Euler(0f, -angle * Mathf.Rad2Deg + 90f, 0f);
        }
        else
        {
            Boat.transform.position = anchor + new Vector3(0f, 0f, 4f);
        }
        _boatBasePos = Boat.transform.position;
    }

    private Transform MakeOar(GameObject boat, float side, Color color)
    {
        GameObject pivot = new GameObject(side < 0 ? "OarPivotL" : "OarPivotR");
        pivot.transform.SetParent(boat.transform, false);
        pivot.transform.localPosition = new Vector3(side * 0.75f, 0.7f, 0.2f);
        MatUtil.Part(pivot, PrimitiveType.Cylinder, new Vector3(side * 0.55f, -0.1f, 0f), new Vector3(0.07f, 0.65f, 0.07f), color, "OarShaft")
            .transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
        MatUtil.Part(pivot, PrimitiveType.Cube, new Vector3(side * 1.15f, -0.18f, 0f), new Vector3(0.5f, 0.05f, 0.28f), color, "OarBlade");
        return pivot.transform;
    }

    public bool PlayerNearBoat(float range = 4.5f)
    {
        if (!HasBoat || Boat == null) return false;
        PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null) return false;
        return Vector3.Distance(player.transform.position, Boat.transform.position) < range;
    }

    /// <summary>Use-button entry point: board when near the boat, disembark when sailing near land.</summary>
    public bool ToggleBoard()
    {
        if (IsSailing) return TryDisembark();
        if (!PlayerNearBoat()) return false;
        Board();
        return true;
    }

    private void Board()
    {
        PlayerController player = GameManager.Instance.Player;
        if (player == null || Boat == null) return;
        IsSailing = true;
        player.ControlEnabled = false;
        player.SetSeated(true);
        player.transform.position = Boat.transform.position + new Vector3(0f, 0.45f, -0.4f);
        player.transform.rotation = Boat.transform.rotation;
    }

    private bool TryDisembark()
    {
        PlayerController player = GameManager.Instance.Player;
        if (player == null || Boat == null) return false;
        // Look for land in a ring around the boat.
        for (int i = 0; i < 16; i++)
        {
            float a = (float)i / 16f * Mathf.PI * 2f;
            Vector3 candidate = Boat.transform.position + new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a)) * 3.2f;
            if (IsLandPoint(candidate))
            {
                IsSailing = false;
                player.ControlEnabled = true;
                player.SetSeated(false);
                player.transform.position = candidate;
                return true;
            }
        }
        return false;
    }

    public static bool IsLandPoint(Vector3 pos)
    {
        GameManager gm = GameManager.Instance;
        if (gm == null) return false;
        if (gm.Island != null && gm.Island.IsLand(pos, 1.0f)) return true;
        if (gm.Neighbors != null && gm.Neighbors.IsLandAt(pos, 1.0f)) return true;
        return false;
    }

    private void Update()
    {
        if (Boat == null) return;

        // Bobbing, sailing or moored.
        float bob = Mathf.Sin(Time.time * 1.6f) * 0.12f;
        Boat.transform.position = new Vector3(Boat.transform.position.x, bob - 0.05f, Boat.transform.position.z);
        Boat.transform.rotation = Quaternion.Euler(
            Mathf.Sin(Time.time * 1.3f) * 2.2f, Boat.transform.eulerAngles.y, Mathf.Sin(Time.time * 1.1f + 1f) * 2.2f);

        if (!IsSailing) return;
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;

        PlayerController player = GameManager.Instance.Player;
        Vector2 input = ReadInput(player);
        bool moving = input.sqrMagnitude > 0.01f;
        if (moving)
        {
            float camYaw = CameraFollow.ActiveYaw;
            Vector3 forward = new Vector3(Mathf.Sin(camYaw), 0f, Mathf.Cos(camYaw));
            Vector3 right = new Vector3(forward.z, 0f, -forward.x);
            Vector3 dir = (right * input.x + forward * input.y);
            if (dir.sqrMagnitude > 0.0001f)
            {
                dir.Normalize();
                Quaternion target = Quaternion.LookRotation(dir, Vector3.up);
                float keepTiltX = Boat.transform.eulerAngles.x;
                float keepTiltZ = Boat.transform.eulerAngles.z;
                Boat.transform.rotation = Quaternion.Slerp(Boat.transform.rotation,
                    Quaternion.Euler(keepTiltX, target.eulerAngles.y, keepTiltZ),
                    4f * Time.deltaTime);
                Boat.transform.position += Boat.transform.forward * SailSpeed * Time.deltaTime * Mathf.Clamp01(input.magnitude + 0.35f);
            }
            // Rowing: oars swing while there is input.
            _rowPhase += Time.deltaTime * 5.2f;
            float swing = Mathf.Sin(_rowPhase) * 0.55f;
            if (_oarL != null) _oarL.localRotation = Quaternion.Euler(swing, 0f, 0f);
            if (_oarR != null) _oarR.localRotation = Quaternion.Euler(swing, 0f, 0f);

            // Foam wake.
            _wakeTimer -= Time.deltaTime;
            if (_wakeTimer <= 0f)
            {
                _wakeTimer = 0.22f;
                SpawnWake(Boat.transform.position - Boat.transform.forward * 2.0f);
            }
        }
        else
        {
            if (_oarL != null) _oarL.localRotation = Quaternion.Slerp(_oarL.localRotation, Quaternion.identity, 6f * Time.deltaTime);
            if (_oarR != null) _oarR.localRotation = Quaternion.Slerp(_oarR.localRotation, Quaternion.identity, 6f * Time.deltaTime);
        }

        // Borys rides seated on the bench.
        if (player != null)
        {
            player.transform.position = Boat.transform.position + new Vector3(0f, 0.45f, 0f)
                - Boat.transform.forward * 0.4f;
            player.transform.rotation = Quaternion.Euler(0f, Boat.transform.eulerAngles.y, 0f);
        }
    }

    private Vector2 ReadInput(PlayerController player)
    {
        Vector2 v = Vector2.zero;
        if (player != null && player.Joystick != null) v = player.Joystick.Value;
        float x = Input.GetAxisRaw("Horizontal");
        float y = Input.GetAxisRaw("Vertical");
        if (Mathf.Abs(x) > 0.01f || Mathf.Abs(y) > 0.01f) v = new Vector2(x, y);
        return Vector2.ClampMagnitude(v, 1f);
    }

    private void SpawnWake(Vector3 pos)
    {
        GameObject puff = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        puff.name = "BoatWake";
        puff.transform.position = new Vector3(pos.x, 0.02f, pos.z);
        puff.transform.localScale = new Vector3(1.6f, 0.06f, 1.6f);
        Collider c = puff.GetComponent<Collider>();
        if (c != null) Destroy(c);
        puff.GetComponent<Renderer>().sharedMaterial = MatUtil.Get(new Color(0.92f, 0.97f, 0.98f));
        puff.AddComponent<WakePuff>();
    }
}

/// <summary>Foam wake puff: grows and fades, then destroys itself.</summary>
public class WakePuff : MonoBehaviour
{
    private float _life = 1.4f;
    private float _age;

    private void Update()
    {
        _age += Time.deltaTime;
        float t = _age / _life;
        transform.localScale = Vector3.Lerp(new Vector3(1.2f, 0.06f, 1.2f), new Vector3(3.2f, 0.06f, 3.2f), t);
        if (_age >= _life) Destroy(gameObject);
    }
}
