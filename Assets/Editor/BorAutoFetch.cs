using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// First-open asset bootstrap. The 9 CC BY model archives and 14 sound
/// effects live in GitHub Releases (models-v1 / audio-v1), not in git,
/// so a fresh clone from Unity Hub "Add from repository" has empty
/// model and audio folders. On editor load this checks for missing
/// slots and downloads/unpacks them automatically, mirroring exactly
/// what fetch-models.ps1 does. No manual steps, no commands.
/// </summary>
[InitializeOnLoad]
public static class BorAutoFetch
{
    private const string ModelsBase =
        "https://github.com/Art010102/bor-wieza-przetrwania-unity/releases/download/models-v1";
    private const string AudioBase =
        "https://github.com/Art010102/bor-wieza-przetrwania-unity/releases/download/audio-v1";

    private static readonly string[] Slots =
    {
        "tree-scene-nicholas", "trees-djmaesen", "stone-pack", "hero-viking",
        "palisade", "viking-house", "watchtower", "catapult", "fire-pit"
    };

    private static readonly string[] Sounds =
    {
        "build", "catapult", "catch", "chop", "click", "craft", "day_chime",
        "eat", "hit", "hurt", "levelup", "place", "splash", "wolf_hit"
    };

    private sealed class Job
    {
        public string Url;
        public string Label;
        public Action<byte[]> OnDone;
    }

    private static readonly Queue<Job> Queue = new Queue<Job>();
    private static bool _running;
    private static int _total;
    private static int _done;
    private static int _failed;

    static BorAutoFetch()
    {
        EditorApplication.delayCall += CheckAndFetch;
    }

    [MenuItem("Bor/Download Models And Sounds")]
    public static void CheckAndFetch()
    {
        if (_running) return;
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;

        string root = ProjectRoot();
        foreach (string slot in Slots)
        {
            string modelDir = Path.Combine(root, "Assets/Models", slot);
            string streamDir = Path.Combine(root, "Assets/StreamingAssets/Models", slot);
            if (File.Exists(Path.Combine(modelDir, "scene.gltf")) &&
                File.Exists(Path.Combine(streamDir, "scene.gltf")))
                continue;
            string capturedSlot = slot;
            Queue.Enqueue(new Job
            {
                Url = ModelsBase + "/" + slot + ".zip",
                Label = "model " + slot,
                OnDone = bytes => InstallModel(root, capturedSlot, bytes)
            });
        }

        foreach (string sound in Sounds)
        {
            string resPath = Path.Combine(root, "Assets/Resources/Audio", sound + ".wav");
            string mirrorPath = Path.Combine(root, "Assets/Audio", sound + ".wav");
            if (File.Exists(resPath) && File.Exists(mirrorPath)) continue;
            string capturedSound = sound;
            Queue.Enqueue(new Job
            {
                Url = AudioBase + "/" + sound + ".wav",
                Label = "sound " + sound + ".wav",
                OnDone = bytes =>
                {
                    Directory.CreateDirectory(Path.GetDirectoryName(resPath));
                    Directory.CreateDirectory(Path.GetDirectoryName(mirrorPath));
                    File.WriteAllBytes(resPath, bytes);
                    File.WriteAllBytes(mirrorPath, bytes);
                    Debug.Log("Bor: sound " + capturedSound + ".wav installed.");
                }
            });
        }

        if (Queue.Count == 0) return;
        _total = Queue.Count;
        _done = 0;
        _failed = 0;
        _running = true;
        Debug.Log("Bor: downloading " + _total +
                  " missing model/sound files from GitHub Releases. This happens once.");
        Next();
    }

    private static string ProjectRoot()
    {
        // Application.dataPath is <root>/Assets in the editor.
        return Directory.GetParent(Application.dataPath).FullName;
    }

    private static void Next()
    {
        if (Queue.Count == 0)
        {
            _running = false;
            EditorUtility.ClearProgressBar();
            AssetDatabase.Refresh();
            if (_failed == 0)
                Debug.Log("Bor: all models and sounds are installed. " +
                          "Next: Bor -> Build Main Scene, then Play.");
            else
                Debug.LogError("Bor: " + _failed + " downloads failed. Check the internet " +
                               "connection and use Bor -> Download Models And Sounds to retry, " +
                               "or run fetch-models.ps1 in the project folder as a fallback.");
            return;
        }

        Job job = Queue.Dequeue();
        EditorUtility.DisplayProgressBar(
            "Bor: downloading game assets",
            job.Label + " (" + (_done + 1) + " of " + _total + ")",
            (float)_done / Mathf.Max(1, _total));

        UnityWebRequest request = UnityWebRequest.Get(job.Url);
        UnityWebRequestAsyncOperation op = request.SendWebRequest();
        op.completed += _ =>
        {
            try
            {
                if (request.result != UnityWebRequest.Result.Success)
                {
                    _failed++;
                    Debug.LogError("Bor: download failed for " + job.Label + ": " + request.error);
                }
                else
                {
                    job.OnDone(request.downloadHandler.data);
                }
            }
            catch (Exception e)
            {
                _failed++;
                Debug.LogError("Bor: install failed for " + job.Label + ": " + e.Message);
            }
            finally
            {
                request.Dispose();
                _done++;
                Next();
            }
        };
    }

    private static void InstallModel(string root, string slot, byte[] zipBytes)
    {
        string modelDir = Path.Combine(root, "Assets/Models", slot);
        string streamDir = Path.Combine(root, "Assets/StreamingAssets/Models", slot);
        Directory.CreateDirectory(modelDir);
        Directory.CreateDirectory(streamDir);

        string zipPath = Path.Combine(Path.GetTempPath(), "bor-" + slot + ".zip");
        File.WriteAllBytes(zipPath, zipBytes);
        try
        {
            using (ZipArchive archive = ZipFile.OpenRead(zipPath))
            {
                foreach (ZipArchiveEntry entry in archive.Entries)
                {
                    if (string.IsNullOrEmpty(entry.Name)) continue; // folder entry
                    string dest = Path.Combine(modelDir, entry.FullName);
                    Directory.CreateDirectory(Path.GetDirectoryName(dest));
                    entry.ExtractToFile(dest, true);
                }
            }
        }
        finally
        {
            try { File.Delete(zipPath); } catch { /* temp file, ignore */ }
        }

        CopyDirectory(modelDir, streamDir);
        Debug.Log("Bor: model " + slot + " installed.");
    }

    private static void CopyDirectory(string source, string dest)
    {
        Directory.CreateDirectory(dest);
        foreach (string file in Directory.GetFiles(source))
            File.Copy(file, Path.Combine(dest, Path.GetFileName(file)), true);
        foreach (string dir in Directory.GetDirectories(source))
            CopyDirectory(dir, Path.Combine(dest, Path.GetFileName(dir)));
    }
}
