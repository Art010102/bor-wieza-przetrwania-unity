using System;
using UnityEngine;

public enum XpSource { Chop, Build, Kill, Craft, Fish }

/// <summary>
/// Ten-level progression from the web version. XP is cumulative; level
/// thresholds and the building unlock table match the web "Plan rozwoju".
/// Level also drives game rules elsewhere: alpha wolves join sieges from
/// player level 3 (SiegeManager), boat/rod crafting opens at level 5 and
/// the golden rod at level 10 (GameManager crafting).
/// </summary>
public class ProgressionSystem : MonoBehaviour
{
    public static readonly int[] Thresholds = { 0, 30, 80, 150, 240, 360, 520, 720, 980, 1300 };
    public const int MaxLevel = 10;

    public int TotalXp { get; private set; }
    public int Level => LevelForXp(TotalXp);
    public event Action OnXpChanged;
    public event Action<int> OnLevelUp;

    public static int LevelForXp(int xp)
    {
        int level = 1;
        for (int i = 0; i < Thresholds.Length; i++)
            if (xp >= Thresholds[i]) level = i + 1;
        return level;
    }

    /// <summary>XP needed to reach the next level, or 0 at max level.</summary>
    public int XpToNextLevel()
    {
        int level = Level;
        if (level >= MaxLevel) return 0;
        return Thresholds[level] - TotalXp; // Thresholds[level] is the next level's threshold (0-based)
    }

    /// <summary>Progress 0..1 inside the current level, for the HUD XP bar.</summary>
    public float LevelProgress()
    {
        int level = Level;
        if (level >= MaxLevel) return 1f;
        int cur = Thresholds[level - 1];
        int next = Thresholds[level];
        return Mathf.Clamp01((float)(TotalXp - cur) / (next - cur));
    }

    public static int XpValue(XpSource source)
    {
        switch (source)
        {
            case XpSource.Chop: return 2;
            case XpSource.Build: return 8;
            case XpSource.Kill: return 10;
            case XpSource.Craft: return 10;
            case XpSource.Fish: return 6;
            default: return 1;
        }
    }

    public void AddXp(XpSource source) => AddXp(XpValue(source));

    public void AddXp(int amount)
    {
        if (amount <= 0) return;
        int before = Level;
        TotalXp += amount;
        OnXpChanged?.Invoke();
        int after = Level;
        if (after > before)
        {
            Debug.Log("Level up: " + after);
            AudioManager.Play("levelup");
            OnLevelUp?.Invoke(after);
        }
    }

    public void RestoreXp(int xp)
    {
        TotalXp = Mathf.Max(0, xp);
        OnXpChanged?.Invoke();
    }

    // ---- Unlock table (web version) ----

    public static int RequiredLevel(BuildingType type)
    {
        switch (type)
        {
            case BuildingType.Floor:
            case BuildingType.Wall:
            case BuildingType.Door:
            case BuildingType.Bed:
            case BuildingType.Campfire:
                return 1;
            case BuildingType.Fence:
            case BuildingType.Workbench:
            case BuildingType.Catapult:
                return 2;
            case BuildingType.Watchtower:
                return 3;
            case BuildingType.Spikes:
            case BuildingType.Torch:
                return 4;
            case BuildingType.Pier:
                return 5;
            case BuildingType.StoneWall:
            case BuildingType.Ballista:
                return 6;
            case BuildingType.Smokehouse:
                return 7;
            case BuildingType.Lighthouse:
                return 8;
            case BuildingType.Keep:
                return 9;
            case BuildingType.Harbor:
                return 10;
            default:
                return 1;
        }
    }

    public bool IsUnlocked(BuildingType type) => Level >= RequiredLevel(type);

    /// <summary>Building types unlocked exactly at a level, for the plan panel.</summary>
    public static BuildingType[] UnlocksAtLevel(int level)
    {
        var list = new System.Collections.Generic.List<BuildingType>();
        foreach (BuildingType t in BuildingSystem.AllTypes)
            if (RequiredLevel(t) == level) list.Add(t);
        return list.ToArray();
    }
}
