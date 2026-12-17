using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Shared slow field produced by lighthouses (level 8 building): beasts
/// and wolves inside the radius move slower. Static registry so WolfAI
/// and BeastAI can query it without scene references.
/// </summary>
public static class BeastSlow
{
    public static readonly List<LighthouseTower> Active = new List<LighthouseTower>();

    public static float FactorAt(Vector3 position)
    {
        float factor = 1f;
        for (int i = Active.Count - 1; i >= 0; i--)
        {
            LighthouseTower tower = Active[i];
            if (tower == null) { Active.RemoveAt(i); continue; }
            float d = Vector3.Distance(position, tower.transform.position);
            if (d < tower.SlowRadius) factor = Mathf.Min(factor, tower.SlowFactor);
        }
        return factor;
    }
}

/// <summary>
/// Lighthouse: a rotating light beam (spot light on a rotating head plus
/// a translucent cone) and the BeastSlow field above.
/// </summary>
public class LighthouseTower : MonoBehaviour
{
    public float SlowRadius = 18f;
    public float SlowFactor = 0.55f;
    public float BeamRotateSpeed = 45f;

    private Transform _beamPivot;

    private void OnEnable() => BeastSlow.Active.Add(this);
    private void OnDisable() => BeastSlow.Active.Remove(this);
    private void OnDestroy() => BeastSlow.Active.Remove(this);

    private void Start()
    {
        _beamPivot = transform.Find("BeamPivot");
    }

    private void Update()
    {
        if (_beamPivot != null)
            _beamPivot.Rotate(0f, BeamRotateSpeed * Time.deltaTime, 0f, Space.Self);
    }
}

/// <summary>
/// Floor spikes (level 4): periodically damage every enemy standing on
/// the piece. Enemies have no rigidbodies, so this polls by distance,
/// like the rest of the game's combat.
/// </summary>
public class SpikesTrap : MonoBehaviour
{
    public float Radius = 1.6f;
    public float TickSeconds = 0.6f;
    public int DamagePerTick = 1;

    private float _timer;

    private void Update()
    {
        if (GameManager.Instance != null && GameManager.Instance.IsPaused) return;
        _timer -= Time.deltaTime;
        if (_timer > 0f) return;
        _timer = TickSeconds;

        foreach (WolfAI wolf in FindObjectsByType<WolfAI>())
        {
            if (wolf.IsAlive && Vector3.Distance(transform.position, wolf.transform.position) < Radius)
                wolf.TakeDamage(DamagePerTick, killedByPlayerAxe: false);
        }
        foreach (BeastAI beast in FindObjectsByType<BeastAI>())
        {
            if (beast.IsAlive && Vector3.Distance(transform.position, beast.transform.position) < Radius)
                beast.TakeDamage(DamagePerTick, killedByPlayer: false);
        }
    }
}
