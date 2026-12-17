using System;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

/// <summary>Serializable snapshot of one run. Stored as JSON in persistentDataPath.</summary>
[Serializable]
public class SaveData
{
    public int wood;
    public int berry;
    public int fiber;
    public int rawMeat;
    public int cookedMeat;
    public int rawFish;
    public int cookedFish;
    public int xp;
    public bool hasBoat;
    public bool hasRod;
    public bool hasGoldenRod;
    public int language;
    public float playerX;
    public float playerZ;
    public int hp;
    public float hunger;
    public List<BuildingRecord> buildings = new List<BuildingRecord>();
}

[Serializable]
public class BuildingRecord
{
    public string type;
    public float x;
    public float z;
    public float rotY;
    public int hp;
}

/// <summary>
/// Local save: one JSON file, newer wins. The Google Drive appData cloud
/// sync from the web version maps onto this same JSON once a Google Play
/// Games / Drive plugin is added; the file format is intentionally shared.
/// </summary>
public static class SaveSystem
{
    private static string SavePath => Path.Combine(Application.persistentDataPath, "bor-save.json");

    public static void SaveFromGame()
    {
        if (GameManager.Instance == null) return;
        try
        {
            SaveData data = GameManager.Instance.CaptureState();
            File.WriteAllText(SavePath, JsonUtility.ToJson(data, true));
        }
        catch (Exception e)
        {
            Debug.LogWarning("Save failed: " + e.Message);
        }
    }

    public static bool TryLoadIntoGame()
    {
        if (GameManager.Instance == null) return false;
        try
        {
            if (!File.Exists(SavePath)) return false;
            SaveData data = JsonUtility.FromJson<SaveData>(File.ReadAllText(SavePath));
            if (data == null) return false;
            GameManager.Instance.ApplyState(data);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Load failed: " + e.Message);
            return false;
        }
    }

    /// <summary>Raw save JSON for cloud sync (GoogleAuth), or null when there is no save.</summary>
    public static string ReadSaveJson()
    {
        try { return File.Exists(SavePath) ? File.ReadAllText(SavePath) : null; }
        catch (Exception e)
        {
            Debug.LogWarning("Read save failed: " + e.Message);
            return null;
        }
    }

    /// <summary>Writes a world JSON received from the cloud as the local save (newer wins).</summary>
    public static bool WriteSaveJson(string json)
    {
        if (string.IsNullOrEmpty(json)) return false;
        try
        {
            File.WriteAllText(SavePath, json);
            return true;
        }
        catch (Exception e)
        {
            Debug.LogWarning("Write save failed: " + e.Message);
            return false;
        }
    }

    public static void DeleteSave()
    {
        try { if (File.Exists(SavePath)) File.Delete(SavePath); }
        catch (Exception e) { Debug.LogWarning("Delete save failed: " + e.Message); }
    }
}
