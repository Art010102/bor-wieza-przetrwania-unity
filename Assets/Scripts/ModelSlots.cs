using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using System.Threading.Tasks;
using UnityEngine;
using UnityEngine.Networking;
using GLTFast;

/// <summary>
/// External CC BY model slots (see Assets/Models/README.md and
/// CREDITS.md). Files are loaded at runtime with glTFast
/// (com.unity.cloud.gltfast, declared in Packages/manifest.json):
/// GameManager preloads every filled slot before the world is built,
/// and gameplay code asks ModelSlots for a spawned instance; when a
/// slot is empty the procedural fallback model is used instead, so the
/// game runs identically with zero, some, or all files present.
///
/// Each slot exists in one of two on-disk forms:
///   A. A glTF folder set (the form the 9 models ship in):
///      <slot>/scene.gltf + <slot>/scene.bin + <slot>/textures/*
///      where <slot> is the slot file name without the ".glb" suffix.
///   B. A single binary .glb file with the slot file name (fallback,
///      kept for hand-made exports).
/// Both forms are looked for, in order:
///   1. <project>/Assets/Models/...          (Application.dataPath/Models)
///   2. <build>/StreamingAssets/Models/...
/// Android exception: in an APK, StreamingAssets files are packed
/// inside the archive, so File.Exists / File.ReadAllBytes cannot see
/// them. On Android the loader therefore skips the file-system lookup
/// entirely and loads from Application.streamingAssetsPath as a URL:
/// glTFast's GltfImport.Load(Uri) fetches scene.gltf through
/// UnityWebRequest and resolves the relative scene.bin / textures
/// itself; the single-file .glb form is downloaded as bytes with
/// UnityWebRequest and fed to LoadGltfBinary. A slot that fails to
/// load over the URL counts as empty, exactly like a missing file on
/// desktop, so the procedural fallbacks apply unchanged.
/// The public API is keyed by the slot file names below and is used
/// unchanged by IslandGenerator, BuildingSystem and PlayerController.
/// </summary>
public static class ModelSlots
{
    public const string TreeSceneFile = "tree-scene-nicholas.glb";
    public const string TreesFile = "trees-djmaesen.glb";
    public const string StoneFile = "stone-pack.glb";
    public const string HeroFile = "hero-viking.glb";
    public const string PalisadeFile = "palisade.glb";
    public const string VikingHouseFile = "viking-house.glb";
    public const string WatchtowerFile = "watchtower.glb";
    public const string CatapultFile = "catapult.glb";
    public const string FirePitFile = "fire-pit.glb";

    public static readonly string[] SlotFiles =
    {
        TreeSceneFile, TreesFile, StoneFile, HeroFile, PalisadeFile,
        VikingHouseFile, WatchtowerFile, CatapultFile, FirePitFile
    };

    private static readonly Dictionary<string, GameObject> Loaded = new Dictionary<string, GameObject>();
    private static GameObject _holder;

    /// <summary>
    /// Per-slot size normalization. The downloaded models keep their
    /// authors' original units (measured from the shipped scene.gltf
    /// files: the DJMaesen tree scene spans ~1560 units, the palisade
    /// segment is 0.65 units tall, the viking house is 42x32 units),
    /// while the game grid is 1 cell = 1 unit with procedural trees
    /// 4-6 units tall and the hero ~1.8 units. Every GLB instance is
    /// therefore rescaled at spawn time: uniformly, so its height
    /// matches Height; when MaxFootprint > 0 the scale is additionally
    /// capped so the footprint (max of width/depth) does not exceed
    /// it (rocks, house, catapult, fire pit). The instance is also
    /// shifted so its base (min Y) sits exactly on the spawn point
    /// and its footprint is centered on it (the fire pit's geometry
    /// sits ~8-15 units away from its own origin). Procedural
    /// fallbacks never pass through here and keep their authored
    /// scale.
    /// </summary>
    private struct SlotScale
    {
        public float Height;
        public float MaxFootprint;
        public SlotScale(float height, float maxFootprint)
        {
            Height = height;
            MaxFootprint = maxFootprint;
        }
    }

    private static readonly Dictionary<string, SlotScale> ScaleTargets =
        new Dictionary<string, SlotScale>
        {
            { TreeSceneFile,  new SlotScale(5.5f, 0f) },
            { TreesFile,      new SlotScale(5.5f, 0f) },
            { StoneFile,      new SlotScale(1.2f, 1.5f) },
            { HeroFile,       new SlotScale(2.0f, 0f) }, // taller so the hero reads from the top-down camera
            { PalisadeFile,   new SlotScale(2.6f, 0f) },
            { VikingHouseFile, new SlotScale(5f, 7f) },
            { WatchtowerFile, new SlotScale(7f, 0f) },
            { CatapultFile,   new SlotScale(2.2f, 3f) },
            { FirePitFile,    new SlotScale(0.7f, 1.6f) },
        };

    public static bool PreloadDone { get; private set; }

    /// <summary>Slot folder name for a slot file name: "hero-viking.glb" -> "hero-viking".</summary>
    public static string SlotFolder(string fileName)
    {
        return fileName.EndsWith(".glb")
            ? fileName.Substring(0, fileName.Length - ".glb".Length)
            : fileName;
    }

    /// <summary>
    /// Resolves a slot to a loadable path: the folder set's scene.gltf
    /// when present, otherwise the single .glb file. Null when the slot
    /// is empty in both forms.
    /// </summary>
    public static string FindFile(string fileName)
    {
        string folder = SlotFolder(fileName);
        string folderInAssets = Path.Combine(Application.dataPath, "Models", folder, "scene.gltf");
        if (File.Exists(folderInAssets)) return folderInAssets;
        string folderInStreaming = Path.Combine(Application.streamingAssetsPath, "Models", folder, "scene.gltf");
        if (File.Exists(folderInStreaming)) return folderInStreaming;
        string inAssets = Path.Combine(Application.dataPath, "Models", fileName);
        if (File.Exists(inAssets)) return inAssets;
        string inStreaming = Path.Combine(Application.streamingAssetsPath, "Models", fileName);
        if (File.Exists(inStreaming)) return inStreaming;
        return null;
    }

    public static bool IsFilled(string fileName) => FindFile(fileName) != null;

    /// <summary>
    /// True when slot files can only be reached as URLs: on Android
    /// StreamingAssets live inside the APK and the file system APIs
    /// used by FindFile cannot see them. (Editor/desktop always use
    /// plain file paths, including in the Android-target editor.)
    /// </summary>
    private static bool UseStreamingUrls =>
        Application.platform == RuntimePlatform.Android;

    /// <summary>
    /// URLs of a slot inside StreamingAssets. On Android
    /// Application.streamingAssetsPath is already a URL
    /// ("jar:file:///...apk!/assets"); the segments are joined with
    /// "/" so the result stays a valid absolute URI that glTFast can
    /// resolve the folder set's relative resources against.
    /// </summary>
    private static string StreamingFolderUrl(string fileName) =>
        Application.streamingAssetsPath + "/Models/" + SlotFolder(fileName) + "/scene.gltf";

    private static string StreamingFileUrl(string fileName) =>
        Application.streamingAssetsPath + "/Models/" + fileName;

    public static int FilledCount()
    {
        int n = 0;
        foreach (string f in SlotFiles) if (IsFilled(f)) n++;
        return n;
    }

    public static bool Has(string fileName) => Loaded.ContainsKey(fileName);

    /// <summary>Loads every filled slot. Run as a coroutine before world building.</summary>
    public static IEnumerator PreloadAll(System.Action<float> progress = null)
    {
        if (PreloadDone) yield break;
        if (_holder == null)
        {
            _holder = new GameObject("ModelSlotHolder");
            _holder.SetActive(false);
            UnityEngine.Object.DontDestroyOnLoad(_holder);
        }
        int slotIndex = 0;
        foreach (string fileName in SlotFiles)
        {
            progress?.Invoke(slotIndex / (float)SlotFiles.Length);
            slotIndex++;
            if (UseStreamingUrls)
            {
                // No existence check is possible inside the APK;
                // a failed load simply leaves the slot empty.
                yield return LoadOneFromStreaming(fileName);
                continue;
            }
            string path = FindFile(fileName);
            if (path == null) continue;
            yield return LoadOne(fileName, path);
        }
        progress?.Invoke(1f);
        PreloadDone = true;
        // FilledCount() counts files on disk; inside an APK there is
        // no disk view, so on Android only the loaded count is real.
        Debug.Log(UseStreamingUrls
            ? "ModelSlots: " + Loaded.Count + " glTF models loaded from StreamingAssets URLs."
            : "ModelSlots: " + Loaded.Count + " glTF models loaded, " + FilledCount() + " slots filled on disk.");
    }

    private static IEnumerator LoadOne(string fileName, string path)
    {
        var import = new GltfImport();
        Task<bool> loadTask;
        if (path.EndsWith(".gltf"))
        {
            // Folder set: load from the file path so glTFast resolves
            // the external scene.bin and textures/ relative to it.
            loadTask = import.Load(path);
        }
        else
        {
            byte[] bytes;
            try { bytes = File.ReadAllBytes(path); }
            catch (System.Exception e)
            {
                Debug.LogWarning("ModelSlots: cannot read " + path + ": " + e.Message);
                yield break;
            }
            loadTask = import.LoadGltfBinary(bytes);
        }
        while (!loadTask.IsCompleted) yield return null;
        if (loadTask.IsFaulted || !loadTask.Result)
        {
            Debug.LogWarning("ModelSlots: glTF load failed for " + fileName);
            yield break;
        }

        yield return InstantiateLoaded(import, fileName);
    }

    /// <summary>
    /// Android path: the slot lives inside the APK's StreamingAssets,
    /// reachable only as a URL. Tries the folder set first by handing
    /// glTFast the scene.gltf URI (its default download provider
    /// fetches it and all relative resources, scene.bin and
    /// textures/, through UnityWebRequest), then the single .glb
    /// form as downloaded bytes. Any failure leaves the slot empty,
    /// which is a supported state (procedural fallback), so a missing
    /// slot is not logged as an error.
    /// </summary>
    private static IEnumerator LoadOneFromStreaming(string fileName)
    {
        var import = new GltfImport();
        Task<bool> loadTask = import.Load(new Uri(StreamingFolderUrl(fileName)));
        while (!loadTask.IsCompleted) yield return null;
        if (!loadTask.IsFaulted && loadTask.Result)
        {
            yield return InstantiateLoaded(import, fileName);
            yield break;
        }

        using (UnityWebRequest req = UnityWebRequest.Get(StreamingFileUrl(fileName)))
        {
            yield return req.SendWebRequest();
            if (req.result != UnityWebRequest.Result.Success) yield break;
            var binImport = new GltfImport();
            Task<bool> binTask = binImport.LoadGltfBinary(req.downloadHandler.data);
            while (!binTask.IsCompleted) yield return null;
            if (binTask.IsFaulted || !binTask.Result)
            {
                Debug.LogWarning("ModelSlots: glTF load failed for " + fileName);
                yield break;
            }
            yield return InstantiateLoaded(binImport, fileName);
        }
    }

    /// <summary>Instantiates a successfully loaded import into the holder and registers it.</summary>
    private static IEnumerator InstantiateLoaded(GltfImport import, string fileName)
    {
        GameObject root = new GameObject(fileName);
        root.transform.SetParent(_holder.transform, false);
        Task<bool> instTask = import.InstantiateMainSceneAsync(root.transform);
        while (!instTask.IsCompleted) yield return null;
        if (instTask.IsFaulted || !instTask.Result)
        {
            Debug.LogWarning("ModelSlots: glTF instantiate failed for " + fileName);
            UnityEngine.Object.Destroy(root);
            yield break;
        }
        Loaded[fileName] = root;
    }

    /// <summary>Instantiates the whole loaded model under a parent. Null when the slot is empty.</summary>
    public static GameObject Spawn(string fileName, Transform parent)
    {
        if (!Loaded.TryGetValue(fileName, out GameObject src)) return null;
        GameObject clone = UnityEngine.Object.Instantiate(src, parent);
        clone.SetActive(true);
        NormalizeInstance(clone, fileName);
        return clone;
    }

    /// <summary>
    /// Rescales a freshly spawned GLB instance to the slot's target
    /// size (see ScaleTargets) and grounds it: after this call the
    /// model's base sits at the instance origin's Y and its footprint
    /// is centered on the origin in XZ. The scale is applied to the
    /// instance root, the grounding shift to its children, because
    /// callers (PlayerController, IslandGenerator) reset the spawned
    /// root's localPosition after Spawn returns; child offsets and
    /// root scale survive that. Bounds are measured on the live
    /// instance's renderers, so the result is correct whatever units
    /// or origin the author used. No-op for slots without a target
    /// entry or instances without renderers.
    /// </summary>
    private static void NormalizeInstance(GameObject clone, string fileName)
    {
        // Hero: glTFast converts glTF Y-up to Unity Y-up, so the model
        // already stands. An earlier -90 degree X rotation (based on raw
        // file-space bounds) laid him on his back in the first real run
        // (2026-12-17); no corrective rotation is applied.
        if (!ScaleTargets.TryGetValue(fileName, out SlotScale target)) return;
        Renderer[] renderers = clone.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return;

        // Combined world bounds of the instance.
        Bounds world = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) world.Encapsulate(renderers[i].bounds);

        // The same bounds in the instance root's local space, where
        // the corrective scale and shift are applied.
        Matrix4x4 toLocal = clone.transform.worldToLocalMatrix;
        Vector3 lMin = new Vector3(float.MaxValue, float.MaxValue, float.MaxValue);
        Vector3 lMax = new Vector3(float.MinValue, float.MinValue, float.MinValue);
        for (int xi = 0; xi < 2; xi++)
        for (int yi = 0; yi < 2; yi++)
        for (int zi = 0; zi < 2; zi++)
        {
            Vector3 corner = new Vector3(
                xi == 0 ? world.min.x : world.max.x,
                yi == 0 ? world.min.y : world.max.y,
                zi == 0 ? world.min.z : world.max.z);
            Vector3 p = toLocal.MultiplyPoint3x4(corner);
            lMin = Vector3.Min(lMin, p);
            lMax = Vector3.Max(lMax, p);
        }
        Vector3 size = lMax - lMin;
        if (size.y <= 0.0001f) return;

        float factor = target.Height / size.y;
        if (target.MaxFootprint > 0f)
        {
            float footprint = Mathf.Max(size.x, size.z);
            if (footprint > 0.0001f)
                factor = Mathf.Min(factor, target.MaxFootprint / footprint);
        }
        if (factor <= 0f || float.IsNaN(factor) || float.IsInfinity(factor)) return;

        clone.transform.localScale *= factor;

        // In root-local space the geometry bounds scale by the same
        // factor; shift the children so min Y lands on 0 and the
        // footprint center lands on the origin.
        Vector3 shift = new Vector3(
            -(lMin.x + lMax.x) * 0.5f * factor,
            -lMin.y * factor,
            -(lMin.z + lMax.z) * 0.5f * factor);
        Transform root = clone.transform;
        for (int i = 0; i < root.childCount; i++)
            root.GetChild(i).localPosition += shift;
    }

    /// <summary>
    /// Instantiates one top-level child of a loaded scene (tree scenes
    /// and stone packs ship as one scene with many variants). Falls back
    /// to the whole scene when it has no children. Null when unloaded.
    /// </summary>
    public static GameObject SpawnChildVariant(string fileName, int childIndex, Transform parent)
    {
        if (!Loaded.TryGetValue(fileName, out GameObject src)) return null;
        if (src.transform.childCount == 0) return Spawn(fileName, parent);
        Transform child = src.transform.GetChild(Mathf.Abs(childIndex) % src.transform.childCount);
        GameObject clone = UnityEngine.Object.Instantiate(child.gameObject, parent);
        clone.SetActive(true);
        NormalizeInstance(clone, fileName);
        return clone;
    }

    public static int VariantCount(string fileName)
    {
        if (!Loaded.TryGetValue(fileName, out GameObject src)) return 0;
        return Mathf.Max(1, src.transform.childCount);
    }
}
