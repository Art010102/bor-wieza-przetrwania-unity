using UnityEngine;

/// <summary>
/// Catapult building: auto-aims at the nearest wolf within 7.5 cells
/// (about 15 world units at GridSize 2, matching the web version radius in
/// spirit), fires an arcing stone every 1.75 s, damage 5. Catapult kills
/// drop no meat (handled in WolfAI.TakeDamage via killedByPlayerAxe=false).
/// </summary>
public class CatapultTower : MonoBehaviour
{
    public float Range = 15f;
    public float FireInterval = 1.75f;
    public int Damage = 5;
    public float ArcHeight = 5f;
    public float ProjectileFlightTime = 0.48f;
    /// <summary>Shots per volley: 1 normally, 2 for the keep (level 9, double shots).</summary>
    public int VolleyCount = 1;

    private float _timer;

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;
        _timer -= Time.deltaTime;
        if (_timer > 0f) return;

        WolfAI first = FindTarget(null);
        if (first == null) { _timer = 0.25f; return; }
        _timer = FireInterval;
        var fired = new System.Collections.Generic.List<WolfAI> { first };
        Fire(first);
        for (int v = 1; v < VolleyCount; v++)
        {
            WolfAI extra = FindTarget(fired);
            if (extra == null) break;
            fired.Add(extra);
            Fire(extra);
        }
    }

    private WolfAI FindTarget(System.Collections.Generic.List<WolfAI> exclude)
    {
        WolfAI best = null;
        float bestDist = Range;
        foreach (WolfAI wolf in FindObjectsByType<WolfAI>())
        {
            if (!wolf.IsAlive) continue;
            if (exclude != null && exclude.Contains(wolf)) continue;
            float d = Vector3.Distance(transform.position, wolf.transform.position);
            if (d < bestDist) { bestDist = d; best = wolf; }
        }
        return best;
    }

    private void Fire(WolfAI target)
    {
        AudioManager.Play("catapult");
        Transform arm = transform.Find("CatapultArm");
        if (arm != null) StartCoroutine(SwingArm(arm));

        GameObject stone = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        stone.name = "CatapultStone";
        stone.transform.position = transform.position + Vector3.up * 1.8f;
        stone.transform.localScale = Vector3.one * 0.42f;
        stone.GetComponent<Renderer>().sharedMaterial = MatUtil.Get(new Color(0.40f, 0.40f, 0.43f));
        Collider c = stone.GetComponent<Collider>();
        if (c != null) Destroy(c);
        CatapultProjectile proj = stone.AddComponent<CatapultProjectile>();
        proj.Launch(transform.position + Vector3.up * 1.8f, target, ArcHeight, ProjectileFlightTime, Damage);
    }

    private System.Collections.IEnumerator SwingArm(Transform arm)
    {
        Quaternion start = arm.localRotation;
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / 0.28f;
            arm.localRotation = start * Quaternion.Euler(Mathf.Sin(Mathf.Clamp01(t) * Mathf.PI) * -55f, 0f, 0f);
            yield return null;
        }
        arm.localRotation = start;
    }
}

/// <summary>One arcing stone. Re-aims at the target's live position each frame.</summary>
public class CatapultProjectile : MonoBehaviour
{
    private Vector3 _from;
    private Vector3 _to;
    private WolfAI _target;
    private float _height;
    private float _duration;
    private int _damage;
    private float _t;

    public void Launch(Vector3 from, WolfAI target, float height, float duration, int damage)
    {
        _from = from;
        _target = target;
        _to = target != null ? target.transform.position : from + Vector3.forward * 5f;
        _height = height;
        _duration = duration;
        _damage = damage;
        _t = 0f;
    }

    private void Update()
    {
        _t += Time.deltaTime / Mathf.Max(0.05f, _duration);
        if (_target != null && _target.IsAlive) _to = _target.transform.position;
        Vector3 pos = Vector3.Lerp(_from, _to, Mathf.Clamp01(_t));
        pos.y += Mathf.Sin(Mathf.Clamp01(_t) * Mathf.PI) * _height;
        transform.position = pos;
        if (_t >= 1f)
        {
            if (_target != null && _target.IsAlive
                && Vector3.Distance(_to, _target.transform.position) < 2.2f)
            {
                _target.TakeDamage(_damage, killedByPlayerAxe: false);
            }
            Destroy(gameObject);
        }
    }
}
