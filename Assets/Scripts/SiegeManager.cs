using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Wolf siege from the web version: starts when the first building exists,
/// first wave 10 s later, then a wave every 20 s; wave size doubles every
/// minute of the siege (1, 2, 4, 8, ...), at most 50 siege wolves alive.
/// Wolves spawn at the four island edges. From the third wave on, an alpha
/// wolf may join. Siege pauses while there are no buildings.
/// </summary>
public class SiegeManager : MonoBehaviour
{
    public int MaxAlive = 50;
    public float FirstWaveDelay = 10f;
    public float WaveInterval = 20f;

    private readonly List<WolfAI> _alive = new List<WolfAI>();
    private Coroutine _loop;
    private float _siegeStartTime;
    private int _waveNumber;

    public int AliveCount => _alive.Count;
    public bool SiegeActive => _loop != null;

    /// <summary>Called by BuildingSystem when the first piece is placed.</summary>
    public void NotifyFirstBuilding()
    {
        if (_loop != null) return;
        _siegeStartTime = Time.time;
        _waveNumber = 0;
        _loop = StartCoroutine(SiegeLoop());
    }

    private IEnumerator SiegeLoop()
    {
        yield return new WaitForSeconds(FirstWaveDelay);
        while (true)
        {
            if (HasBuildings())
            {
                SpawnWave();
                yield return new WaitForSeconds(WaveInterval);
            }
            else
            {
                // No buildings: siege pauses until something is built again.
                yield return new WaitForSeconds(3f);
                _siegeStartTime = Time.time - _waveNumber * WaveInterval; // keep pressure level
            }
        }
    }

    private bool HasBuildings()
    {
        return GameManager.Instance != null
            && GameManager.Instance.Buildings != null
            && GameManager.Instance.Buildings.Pieces.Count > 0;
    }

    private void SpawnWave()
    {
        _waveNumber++;
        float minutes = (Time.time - _siegeStartTime) / 60f;
        int size = Mathf.Clamp((int)Mathf.Pow(2f, Mathf.Floor(minutes)), 1, MaxAlive);
        size = Mathf.Min(size, MaxAlive - _alive.Count);
        if (size <= 0) return;

        IslandGenerator island = GameManager.Instance.Island;
        // Alpha wolf joins from player level 3 (web version), or from wave 3 as a fallback.
        bool alphaUnlocked = (GameManager.Instance.Progression != null && GameManager.Instance.Progression.Level >= 3)
            || _waveNumber >= 3;
        for (int i = 0; i < size; i++)
        {
            Vector3 pos = EdgeSpawnPoint(island, i);
            bool alpha = alphaUnlocked && i == 0;
            WolfAI wolf = WolfAI.CreateWolf(pos, siege: true, alpha: alpha);
            _alive.Add(wolf);
        }
        Debug.Log("Siege wave " + _waveNumber + ": " + size + " wolves");
    }

    private Vector3 EdgeSpawnPoint(IslandGenerator island, int index)
    {
        // Four edges: N, E, S, W, rotated by wave index for variety.
        float[] angles = { 90f, 0f, 270f, 180f };
        float angle = angles[(index + _waveNumber) % 4] * Mathf.Deg2Rad + Random.Range(-0.25f, 0.25f);
        float r = island != null ? island.IslandRadius * island.ShorelineFactor(angle) * 0.98f : 80f;
        Vector3 pos = new Vector3(Mathf.Cos(angle) * r, 0f, Mathf.Sin(angle) * r);
        pos.y = TerrainHeight.GroundHeight(pos);
        return pos;
    }

    public void OnSiegeWolfKilled(WolfAI wolf)
    {
        _alive.Remove(wolf);
    }
}
