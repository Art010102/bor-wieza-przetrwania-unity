using System;
using System.Collections.Generic;
using System.IO;
using System.IO.Compression;
using UnityEditor;
using UnityEngine;
using UnityEngine.Networking;

/// <summary>
/// First-open asset bootstrap. The 9 CC BY model archives and 14 sound
/// effects live in GitHub Releases (models-v1 / audio-v1), and the
/// CC0 grass/sand ground textures come from the Poly Haven CDN;
/// none of these binaries live in git,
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

    // CC0 ground textures (Poly Haven): grass, sand, cliff rock,
    // dirt and scree, diffuse and
    // OpenGL normal, 1K. Stored under Assets/Resources/Textures so
    // GroundTextures can Resources.Load them at runtime and in
    // builds. Normal-map failure is non-fatal (diffuse still works).
    private static readonly (string File, string Url, bool Optional)[] Textures =
    {
        ("leafy_grass_diff_1k.jpg",
         "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/leafy_grass/leafy_grass_diff_1k.jpg", false),
        ("leafy_grass_nor_gl_1k.png",
         "https://dl.polyhaven.org/file/ph-assets/Textures/png/1k/leafy_grass/leafy_grass_nor_gl_1k.png", true),
        ("coast_sand_01_diff_1k.jpg",
         "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/coast_sand_01/coast_sand_01_diff_1k.jpg", false),
        ("coast_sand_01_nor_gl_1k.png",
         "https://dl.polyhaven.org/file/ph-assets/Textures/png/1k/coast_sand_01/coast_sand_01_nor_gl_1k.png", true),
        // Rock/cliff + dirt + scree for slope-blended terrain bake
        // and textured procedural rocks (URLs HEAD-verified 2026-12-17).
        ("cliff_side_diff_1k.jpg",
         "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/cliff_side/cliff_side_diff_1k.jpg", false),
        ("cliff_side_nor_gl_1k.png",
         "https://dl.polyhaven.org/file/ph-assets/Textures/png/1k/cliff_side/cliff_side_nor_gl_1k.png", true),
        ("brown_mud_02_diff_1k.jpg",
         "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/brown_mud_02/brown_mud_02_diff_1k.jpg", false),
        ("rocks_ground_06_diff_1k.jpg",
         "https://dl.polyhaven.org/file/ph-assets/Textures/jpg/1k/rocks_ground_06/rocks_ground_06_diff_1k.jpg", false),
    };

    private sealed class Job
    {
        public string Url;
        public string Label;
        public bool Optional;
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
        // Ground textures first: terrain generation needs them, and
        // they are small next to the model archives. Presence is
        // logged every check so a missing texture is never silent.
        int texturesPresent = 0;
        foreach ((string file, string _, bool _) in Textures)
            if (File.Exists(Path.Combine(root, "Assets/Resources/Textures", file)))
                texturesPresent++;
        Debug.Log("Bor: ground textures on disk " + texturesPresent + "/" + Textures.Length +
                  " (Assets/Resources/Textures).");
        foreach ((string file, string url, bool optional) in Textures)
        {
            string texPath = Path.Combine(root, "Assets/Resources/Textures", file);
            if (File.Exists(texPath)) continue;
            string capturedFile = file;
            Queue.Enqueue(new Job
            {
                Url = url,
                Label = "ground texture " + file,
                Optional = optional,
                OnDone = bytes =>
                {
                    // Guard against a CDN error page saved as .jpg:
                    // require real JPEG/PNG magic and sane size.
                    bool jpeg = bytes.Length > 10000 && bytes[0] == 0xFF && bytes[1] == 0xD8;
                    bool png = bytes.Length > 10000 && bytes[0] == 0x89 && bytes[1] == 0x50;
                    if (!jpeg && !png)
                        throw new Exception("downloaded " + capturedFile + " is not a valid image (" +
                                            bytes.Length + " bytes)");
                    Directory.CreateDirectory(Path.GetDirectoryName(texPath));
                    File.WriteAllBytes(texPath, bytes);
                    Debug.Log("Bor: ground texture " + capturedFile + " installed (" +
                              bytes.Length + " bytes).");
                }
            });
        }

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

        if (Queue.Count == 0)
        {
            ApplyTextureImportSettings(root);
            return;
        }
        _total = Queue.Count;
        _done = 0;
        _failed = 0;
        _running = true;
        Debug.Log("Bor: downloading " + _total +
                  " missing model/sound files from GitHub Releases. This happens once.");
        Next();
    }

    /// <summary>
    /// Import settings for downloaded ground textures: diffuse as
    /// sRGB colour, normal maps as NormalMap (otherwise URP decodes
    /// them wrong), repeat wrap for world-space tiling, aniso 8.
    /// </summary>
    private static void ApplyTextureImportSettings(string root)
    {
        foreach ((string file, string _, bool _) in Textures)
        {
            string assetPath = "Assets/Resources/Textures/" + file;
            if (!File.Exists(Path.Combine(root, assetPath))) continue;
            AssetDatabase.ImportAsset(assetPath, ImportAssetOptions.ForceUpdate);
            if (AssetImporter.GetAtPath(assetPath) is TextureImporter importer)
            {
                bool isNormal = file.Contains("_nor_");
                importer.textureType = isNormal
                    ? TextureImporterType.NormalMap
                    : TextureImporterType.Default;
                importer.sRGBTexture = !isNormal;
                importer.wrapMode = TextureWrapMode.Repeat;
                importer.anisoLevel = 8;
                importer.maxTextureSize = 1024;
                // Readable: IslandGenerator samples diffuse maps on
                // the CPU to bake the slope-blended terrain texture.
                importer.isReadable = true;
                importer.SaveAndReimport();
            }
        }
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
            ApplyTextureImportSettings(ProjectRoot());
            AssetDatabase.Refresh();
            if (_failed == 0)
                Debug.Log("Bor: all models, sounds and ground textures are installed. " +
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
                    if (job.Optional)
                        Debug.LogWarning("Bor: optional download failed for " + job.Label +
                                         ": " + request.error + " (continuing without it)");
                    else
                    {
                        _failed++;
                        Debug.LogError("Bor: download failed for " + job.Label + ": " + request.error);
                    }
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
