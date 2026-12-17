using System.Collections;
using UnityEngine;

public enum ResourceKind { Wood, Berry, Fiber }

/// <summary>
/// A harvestable world object: tree, bush or grass tuft.
/// Takes hits from the player's axe, yields resources, hides and respawns
/// after RespawnSeconds (about 80 s, as in the web version).
/// </summary>
public class ResourceNode : MonoBehaviour
{
    public ResourceKind Kind = ResourceKind.Wood;
    public int HitsToHarvest = 3;
    public int YieldPerHit = 1;
    public float RespawnSeconds = 80f;

    private int _hitsTaken;
    private bool _depleted;
    private Vector3 _fullScale;

    public bool IsDepleted => _depleted;

    private void Awake()
    {
        _fullScale = transform.localScale;
    }

    public static ResourceNode Attach(GameObject go, ResourceKind kind, int hits, int yieldPerHit)
    {
        ResourceNode node = go.AddComponent<ResourceNode>();
        node.Kind = kind;
        node.HitsToHarvest = hits;
        node.YieldPerHit = yieldPerHit;
        if (kind == ResourceKind.Fiber) node.RespawnSeconds = 80f;
        return node;
    }

    /// <summary>Called by PlayerController when the axe connects.</summary>
    public void Hit()
    {
        if (_depleted) return;
        _hitsTaken++;
        AudioManager.Play("chop");
        GameManager.Instance.AddResource(Kind, YieldPerHit);
        if (GameManager.Instance.Progression != null)
            GameManager.Instance.Progression.AddXp(XpSource.Chop);
        transform.localScale = _fullScale * Mathf.Lerp(1f, 0.82f, (float)_hitsTaken / HitsToHarvest);
        if (_hitsTaken >= HitsToHarvest) StartCoroutine(DepleteAndRespawn());
    }

    private IEnumerator DepleteAndRespawn()
    {
        _depleted = true;
        SetVisible(false);
        yield return new WaitForSeconds(RespawnSeconds);
        _hitsTaken = 0;
        _depleted = false;
        transform.localScale = _fullScale;
        SetVisible(true);
    }

    private void SetVisible(bool visible)
    {
        foreach (Renderer r in GetComponentsInChildren<Renderer>()) r.enabled = visible;
        foreach (Collider c in GetComponentsInChildren<Collider>()) c.enabled = visible;
    }
}
