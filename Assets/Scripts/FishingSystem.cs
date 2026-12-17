using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fishing from the web version expansion. Six buoy spots: three off
/// the main island shore and one at each neighbour island (collected
/// from NeighborIslands). Fish circle under the water at each spot and
/// a ring pulses on the surface. With a rod crafted (level 5), stand
/// near a buoy and press Fish to cast; when the bite comes (random
/// 1.5-4 s) a reaction window opens (1.2 s, longer with the golden rod)
/// and pressing Fish again lands the fish: raw fish +1 and Fish XP.
/// Raw fish is cooked at a campfire like meat; cooked fish restores
/// +50 hunger (GameManager.EatCookedFish).
/// </summary>
public class FishingSystem : MonoBehaviour
{
    public static FishingSystem Instance { get; private set; }

    public float SpotRange = 7f;
    public float BiteWindowSeconds = 1.2f;
    public float GoldenRodWindowSeconds = 2.0f;

    public bool IsCasting { get; private set; }
    public bool BiteActive { get; private set; }

    private readonly List<Vector3> _spots = new List<Vector3>();
    private Coroutine _castRoutine;

    private void Awake()
    {
        if (Instance != null && Instance != this) { Destroy(gameObject); return; }
        Instance = this;
    }

    private void Start()
    {
        // Main island buoys are placed once the island exists; neighbour
        // buoys are added when NeighborIslands has built itself.
        StartCoroutine(CollectSpots());
    }

    private IEnumerator CollectSpots()
    {
        yield return null; // let IslandGenerator / NeighborIslands Start run first
        GameManager gm = GameManager.Instance;
        if (gm != null && gm.Island != null)
        {
            for (int i = 0; i < 3; i++)
            {
                float angle = (float)i / 3f * Mathf.PI * 2f + 0.6f;
                float r = gm.Island.IslandRadius * gm.Island.ShorelineFactor(angle) * 1.08f;
                AddSpot(new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r));
            }
        }
        if (gm != null && gm.Neighbors != null)
        {
            foreach (Vector3 spot in gm.Neighbors.FishingSpots) AddSpot(spot);
        }
    }

    private void AddSpot(Vector3 pos)
    {
        _spots.Add(pos);
        // Buoy: small red/white float.
        GameObject buoy = new GameObject("FishingBuoy");
        buoy.transform.SetParent(transform, false);
        buoy.transform.position = pos;
        MatUtil.Part(buoy, PrimitiveType.Sphere, new Vector3(0f, 0.05f, 0f), Vector3.one * 0.55f, new Color(0.85f, 0.20f, 0.15f), "BuoyBall");
        MatUtil.Part(buoy, PrimitiveType.Cylinder, new Vector3(0f, 0.35f, 0f), new Vector3(0.08f, 0.3f, 0.08f), new Color(0.9f, 0.9f, 0.9f), "BuoyPole");
        buoy.AddComponent<BuoyBob>();

        // Fish circling under the surface.
        for (int i = 0; i < 3; i++)
        {
            GameObject fish = new GameObject("Fish");
            fish.transform.SetParent(transform, false);
            Color fishColor = new Color(0.55f, 0.65f, 0.70f);
            MatUtil.Part(fish, PrimitiveType.Sphere, Vector3.zero, new Vector3(0.28f, 0.18f, 0.7f), fishColor, "FishBody");
            MatUtil.Cone(fish, new Vector3(0f, 0f, -0.45f), 0.16f, 0.3f, fishColor * 0.85f, "FishTail", 4)
                .transform.localRotation = Quaternion.Euler(-90f, 0f, 0f);
            FishSwim swim = fish.AddComponent<FishSwim>();
            swim.Center = pos;
            swim.Radius = Random.Range(1.6f, 3.2f);
            swim.Speed = Random.Range(0.5f, 0.9f) * (Random.value > 0.5f ? 1f : -1f);
            swim.Phase = Random.Range(0f, Mathf.PI * 2f);
            fish.transform.position = pos + new Vector3(swim.Radius, -0.5f, 0f);
        }

        // Expanding ring on the surface above the fish.
        GameObject ring = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        ring.name = "FishingRing";
        ring.transform.SetParent(transform, false);
        ring.transform.position = pos + new Vector3(0f, 0.03f, 0f);
        ring.transform.localScale = new Vector3(2.4f, 0.03f, 2.4f);
        Collider c = ring.GetComponent<Collider>();
        if (c != null) Destroy(c);
        ring.GetComponent<Renderer>().sharedMaterial = MatUtil.Get(new Color(0.9f, 0.95f, 0.95f));
        ring.AddComponent<BuoyBob>();
    }

    public bool PlayerNearSpot()
    {
        PlayerController player = GameManager.Instance != null ? GameManager.Instance.Player : null;
        if (player == null) return false;
        foreach (Vector3 spot in _spots)
            if (Vector3.Distance(player.transform.position, spot) < SpotRange) return true;
        return false;
    }

    /// <summary>Fish-button entry point: cast, or reel in while the bite window is open.</summary>
    public bool OnFishButton()
    {
        GameManager gm = GameManager.Instance;
        if (gm == null || !gm.HasRod) return false;
        if (BiteActive)
        {
            BiteActive = false;
            IsCasting = false;
            AudioManager.Play("catch");
            gm.AddFish(cooked: false, amount: 1);
            if (gm.Progression != null) gm.Progression.AddXp(XpSource.Fish);
            return true;
        }
        if (IsCasting) return false; // already waiting for a bite
        if (!PlayerNearSpot()) return false;
        _castRoutine = StartCoroutine(CastRoutine());
        return true;
    }

    private IEnumerator CastRoutine()
    {
        IsCasting = true;
        AudioManager.Play("splash");
        yield return new WaitForSeconds(Random.Range(1.5f, 4f));
        BiteActive = true;
        AudioManager.Play("splash");
        if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            GameManager.Instance.Hud.ShowBitePrompt(true);
        float window = GameManager.Instance != null && GameManager.Instance.HasGoldenRod
            ? GoldenRodWindowSeconds : BiteWindowSeconds;
        yield return new WaitForSeconds(window);
        BiteActive = false;
        IsCasting = false;
        if (GameManager.Instance != null && GameManager.Instance.Hud != null)
            GameManager.Instance.Hud.ShowBitePrompt(false);
        _castRoutine = null;
    }

    public void CancelCast()
    {
        if (_castRoutine != null) StopCoroutine(_castRoutine);
        _castRoutine = null;
        IsCasting = false;
        BiteActive = false;
    }
}

/// <summary>Gentle bobbing for buoys and surface rings.</summary>
public class BuoyBob : MonoBehaviour
{
    private float _baseY;
    private float _seed;

    private void Start()
    {
        _baseY = transform.position.y;
        _seed = Random.Range(0f, 100f);
    }

    private void Update()
    {
        Vector3 p = transform.position;
        p.y = _baseY + Mathf.Sin(Time.time * 1.8f + _seed) * 0.09f;
        transform.position = p;
    }
}

/// <summary>One fish circling its buoy spot under the surface.</summary>
public class FishSwim : MonoBehaviour
{
    public Vector3 Center;
    public float Radius = 2.4f;
    public float Speed = 0.7f;
    public float Phase;

    private void Update()
    {
        float a = Phase + Time.time * Speed;
        Vector3 pos = Center + new Vector3(Mathf.Cos(a) * Radius, -0.5f, Mathf.Sin(a) * Radius);
        transform.position = pos;
        Vector3 tangent = new Vector3(-Mathf.Sin(a), 0f, Mathf.Cos(a)) * Mathf.Sign(Speed);
        if (tangent.sqrMagnitude > 0.001f)
            transform.rotation = Quaternion.LookRotation(tangent, Vector3.up);
    }
}
