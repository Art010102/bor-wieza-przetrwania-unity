using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural round island: a disc mesh with a baked ground texture (sand ring,
/// meadow with noise variation, darker forest floor patches), an animated
/// water disc around it, trees, bushes, rocks and instanced grass tufts.
/// Land shape uses an uneven shoreline factor, as in the web version.
/// </summary>
public class IslandGenerator : MonoBehaviour
{
    [Header("Shape")]
    public float IslandRadius = 88f;
    public int RadialSegments = 128;
    public int RingSegments = 64;

    [Header("Population")]
    public int TreeCount = 90;
    public int BushCount = 42;
    public int GrassTuftCount = 350; // harvestable tufts (fiber)
    public int GrassCoverCount = 5500; // decorative merged cover
    public int RockCount = 36;

    private Material _waterMaterial;
    private Texture2D _waterTexture;
    private readonly List<Vector3> _treePositions = new List<Vector3>();

    public float ShorelineFactor(float angle) =>
        TerrainHeight.ShorelineFactor(angle);

    // Height profile: flat plateau at gameplay ground level (hero and
    // trees stand at y=0), beach slope from t=0.86 down to the seabed.
    // Water surface sits at y=-0.70 (see BuildWater), so dry land and
    // a sand ring stand clearly above it; the waterline crosses the
    // slope at about t=0.92.
    public const float PlateauHeight = TerrainHeight.PlateauHeight;
    public const float SeabedHeight = TerrainHeight.SeabedHeight;
    public const float WaterLevel = TerrainHeight.WaterLevel;

    // Flat beach profile only (plateau, slope, seabed). Full relief
    // height at a point is TerrainHeight.GroundHeight(x, z).
    // NOTE: Unity's Mathf.SmoothStep(from, to, t) interpolates
    // BETWEEN from and to; it is not GLSL smoothstep(edge0, edge1, x).
    // That misuse once put the whole island at seabed height.
    public static float TerrainHeightAt(float t) =>
        TerrainHeight.BaseProfile(t);

    /// <summary>Terrain height under a world XZ point (for grounding props).</summary>
    public float GroundHeightAt(Vector2 p) =>
        TerrainHeight.GroundHeight(p.x, p.y);

    /// <summary>Land radius at a world direction.</summary>
    public float LandRadiusAt(Vector3 worldPos)
    {
        float angle = Mathf.Atan2(worldPos.z, worldPos.x);
        return IslandRadius * ShorelineFactor(angle);
    }

    public bool IsLand(Vector3 worldPos, float margin = 0f)
    {
        float r = new Vector2(worldPos.x, worldPos.z).magnitude;
        return r < LandRadiusAt(worldPos) - margin;
    }

    /// <summary>
    /// Random point at normalized shoreline radius t &lt;= maxT, where
    /// t = r / (IslandRadius * ShorelineFactor(angle)) and the
    /// waterline sits at t about 0.92. Sampling t directly (instead
    /// of metres against the nominal radius) guarantees the limit in
    /// every direction: the old metre sampling let trees reach
    /// t about 0.98 in bays where the shoreline factor dips to 0.81,
    /// which put trees in the sea.
    /// </summary>
    public Vector2 RandomLandPoint(float maxT = 0.84f)
    {
        float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
        float t = Mathf.Sqrt(UnityEngine.Random.value) * maxT;
        float r = t * IslandRadius * ShorelineFactor(angle);
        return new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
    }

    private bool _built;

    /// <summary>
    /// Builds terrain, water and population. Called by GameManager after
    /// ModelSlots.PreloadAll, so trees and rocks can use the real GLB
    /// variants when their slots are filled.
    /// </summary>
    // Build stamp logged every Play so a screenshot proves which
    // code actually ran in the editor (stale-code rounds cost days).
    public const string BuildStamp = "2026-12-17 studio-menu v7";

    public void BuildWorld()
    {
        // Synchronous wrapper for any legacy caller: drives the
        // stepped build to completion in one frame.
        IEnumerator routine = BuildWorldAsync(null);
        while (routine.MoveNext()) { }
    }

    /// <summary>
    /// Stepped map preload with real progress for the loading
    /// screen: terrain bake 0-0.45, water, population 0.5-1.
    /// Yields between chunks so the loading animation animates.
    /// The built island doubles as the main-menu backdrop.
    /// </summary>
    public IEnumerator BuildWorldAsync(Action<float> progress)
    {
        if (_built) { progress?.Invoke(1f); yield break; }
        _built = true;
        Debug.Log("Bor build " + BuildStamp + ": building world.");
        yield return BuildTerrainAsync(f => progress?.Invoke(f * 0.45f));
        BuildWater();
        progress?.Invoke(0.5f);
        yield return null;
        yield return PopulateAsync(f => progress?.Invoke(0.5f + f * 0.5f));
        progress?.Invoke(1f);
    }

    // Grass/sand boundary: organic wobble around t=0.875 so the seam
    // follows the shoreline shape instead of a perfect circle.
    private static float BeachEdgeT(float angle)
    {
        return 0.875f + 0.02f * Mathf.Sin(angle * 7f + 2f)
                      + 0.012f * Mathf.Sin(angle * 13f + 0.7f);
    }

    private IEnumerator BuildTerrainAsync(Action<float> progress)
    {
        // Bounds extent: shoreline factor peaks at about 1.19, so the
        // disc reaches about 105 units; 110 covers it.
        float extent = IslandRadius * 1.25f;

        if (!GroundTextures.Available)
        {
            // Textures not downloaded yet: single disc with the baked
            // tint texture (natural colours, no neon) until
            // BorAutoFetch delivers the real grass/sand maps.
            Mesh fallback = BuildDiscMesh(
                angle => 1f, RingSegments,
                (x, z) => new Vector2(x / (2f * extent) + 0.5f, z / (2f * extent) + 0.5f),
                extent);
            AddTerrainObject("Terrain", fallback,
                MatUtil.TerrainMaterial(MakeTerrainTexture(extent)));
            Debug.LogWarning("Bor: ground textures not present yet, using baked tint. " +
                             "BorAutoFetch downloads them on editor open.");
            progress?.Invoke(1f);
            yield break;
        }

        // Slope/height blended bake (competitor approach: Genshin
        // mixes up to 8 terrain layers with tint variation, Valheim
        // blends grass/dirt/rock by slope; a single tiled grass disc
        // with a hard sand seam reads as a field, not a landscape).
        // One 2048 bake over the island blends grass, dirt, scree,
        // cliff rock and sand by height, slope and noise breakup;
        // a neutral detail map in URP Lit restores close-up grain
        // that a single bake over 220 m cannot carry, and the 5500
        // grass tufts cover the meadow. Falls back to the split
        // grass/sand discs if source textures are not CPU-readable.
        if (GroundTextures.BlendAvailable)
        {
            // Bake catches its own failures (yield cannot live in try).
            yield return BakeBlendedTerrainAsync(extent, progress);
            if (_bakeResult != null)
            {
                Texture2D baked = _bakeResult;
                Mesh disc = BuildDiscMesh(
                    angle => 1f, RingSegments,
                    (x, z) => new Vector2(x / (2f * extent) + 0.5f,
                                          z / (2f * extent) + 0.5f),
                    extent);
                Material mat = MatUtil.TerrainMaterial(baked);
                Texture2D detail = MakeDetailNoiseTexture();
                mat.SetTexture("_DetailAlbedoMap", detail);
                mat.SetTextureScale("_DetailAlbedoMap", new Vector2(90f, 90f));
                mat.EnableKeyword("_DETAIL_MULX2");
                if (GroundTextures.RockNormal != null)
                {
                    mat.SetTexture("_DetailNormalMap", GroundTextures.RockNormal);
                    mat.SetTextureScale("_DetailNormalMap", new Vector2(90f, 90f));
                    mat.SetFloat("_DetailNormalMapScale", 0.35f);
                }
                AddTerrainObject("Terrain", disc, mat);
                Debug.Log("Bor: terrain built with slope-blended bake " +
                          "(grass/dirt/scree/rock/sand, 2048, detail grain), plateauY=" +
                          PlateauHeight + " waterTopY=" + WaterLevel);
                progress?.Invoke(1f);
                yield break;
            }
            Debug.LogWarning("Bor: terrain bake failed, using split grass/sand discs.");
        }

        // Fallback: grass disc inland, sand ring on the beach,
        // partitioned at the wobbled BeachEdgeT boundary.
        Mesh grass = BuildDiscMesh(
            BeachEdgeT, RingSegments,
            (x, z) => new Vector2(x / 3.5f, z / 3.5f), extent);
        AddTerrainObject("TerrainGrass", grass,
            GroundTextures.GroundMaterial(
                GroundTextures.GrassDiffuse, GroundTextures.GrassNormal,
                new Color(0.72f, 0.80f, 0.64f)));

        Mesh sand = BuildRingMesh(
            BeachEdgeT, new[] { 0.895f, 0.92f, 0.945f, 0.97f, 1f },
            (x, z) => new Vector2(x / 6f, z / 6f), extent);
        AddTerrainObject("TerrainSand", sand,
            GroundTextures.GroundMaterial(
                GroundTextures.SandDiffuse, GroundTextures.SandNormal,
                new Color(1f, 0.97f, 0.90f)));

        Debug.Log("Bor: terrain built with CC0 grass/sand textures (grass tile 3.5m, sand tile 6m), plateauY=" +
                  PlateauHeight + " waterTopY=" + WaterLevel);
        progress?.Invoke(1f);
    }

    private static float Smooth01(float edge0, float edge1, float x)
    {
        float v = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return v * v * (3f - 2f * v);
    }

    /// <summary>
    /// Bakes the whole island albedo at 2048: each texel blends the
    /// CC0 source textures (sampled at world tiling scales) by
    /// height, slope and multi-scale noise, so cliffs turn to rock,
    /// mid slopes to dirt/scree, meadow keeps grass with worn dirt
    /// patches, and the beach fades grass to dry then wet sand.
    /// Height/slope come from a precomputed grid for speed.
    /// </summary>
    private Texture2D _bakeResult;

    private IEnumerator BakeBlendedTerrainAsync(float extent, Action<float> progress)
    {
        _bakeResult = null;
        const int size = 2048;
        const int grid = 512;
        var heights = new float[(grid + 1) * (grid + 1)];
        for (int gy = 0; gy <= grid; gy++)
        {
            for (int gx = 0; gx <= grid; gx++)
            {
                float wx = (gx / (float)grid - 0.5f) * 2f * extent;
                float wz = (gy / (float)grid - 0.5f) * 2f * extent;
                heights[gy * (grid + 1) + gx] = TerrainHeight.GroundHeight(wx, wz);
            }
            if (gy % 64 == 0)
            {
                progress?.Invoke(gy / (float)grid * 0.15f);
                yield return null;
            }
        }
        float HeightAt(float wx, float wz)
        {
            float fx = Mathf.Clamp01(wx / (2f * extent) + 0.5f) * grid;
            float fz = Mathf.Clamp01(wz / (2f * extent) + 0.5f) * grid;
            int ix = Mathf.Min((int)fx, grid - 1);
            int iz = Mathf.Min((int)fz, grid - 1);
            float tx = fx - ix, tz = fz - iz;
            float h00 = heights[iz * (grid + 1) + ix];
            float h10 = heights[iz * (grid + 1) + ix + 1];
            float h01 = heights[(iz + 1) * (grid + 1) + ix];
            float h11 = heights[(iz + 1) * (grid + 1) + ix + 1];
            return Mathf.Lerp(Mathf.Lerp(h00, h10, tx), Mathf.Lerp(h01, h11, tx), tz);
        }

        Texture2D grassTex = GroundTextures.GrassDiffuse;
        Texture2D sandTex = GroundTextures.SandDiffuse;
        Texture2D rockTex = GroundTextures.RockDiffuse;
        Texture2D dirtTex = GroundTextures.DirtDiffuse;
        Texture2D screeTex = GroundTextures.ScreeDiffuse;
        Color grassTint = new Color(0.72f, 0.80f, 0.64f);
        Color sandTint = new Color(1f, 0.97f, 0.90f);
        Color rockTint = new Color(0.92f, 0.90f, 0.88f);
        Color dirtTint = new Color(0.85f, 0.78f, 0.70f);
        Color screeTint = new Color(0.95f, 0.93f, 0.90f);

        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Trilinear,
            anisoLevel = 8,
            name = "IslandBlendedTerrain"
        };
        var px = new Color32[size * size];
        float cell = 2f * extent / grid;
        for (int y = 0; y < size; y++)
        {
            if (y % 96 == 0)
            {
                progress?.Invoke(0.15f + y / (float)size * 0.85f);
                yield return null;
            }
            float wz = (y / (float)(size - 1) - 0.5f) * 2f * extent;
            for (int x = 0; x < size; x++)
            {
                float wx = (x / (float)(size - 1) - 0.5f) * 2f * extent;
                float h = HeightAt(wx, wz);
                float slope = Mathf.Sqrt(
                    Mathf.Pow(HeightAt(wx + cell, wz) - HeightAt(wx - cell, wz), 2f) +
                    Mathf.Pow(HeightAt(wx, wz + cell) - HeightAt(wx, wz - cell), 2f))
                    / (2f * cell);
                float t = TerrainHeight.NormalizedT(wx, wz);
                float angle = Mathf.Atan2(wz, wx);
                float breakup = Mathf.PerlinNoise(wx * 0.06f + 51f, wz * 0.06f + 23f);
                float fine = Mathf.PerlinNoise(wx * 0.22f + 9f, wz * 0.22f + 77f);
                float macro = Mathf.PerlinNoise(wx * 0.016f + 31f, wz * 0.016f + 7f);

                float sandW = Smooth01(BeachEdgeT(angle) - 0.035f,
                                       BeachEdgeT(angle) + 0.025f,
                                       t + (breakup - 0.5f) * 0.03f);
                float rockW = Mathf.Clamp01(
                    Smooth01(0.34f, 0.72f, slope + (fine - 0.5f) * 0.22f) +
                    Smooth01(3.4f, 5.2f, h + (breakup - 0.5f) * 1.2f) * 0.85f);
                float screeW = Smooth01(0.20f, 0.42f, slope) *
                               (1f - Smooth01(3.2f, 4.6f, h)) *
                               Smooth01(0.9f, 1.8f, h) * 0.9f;
                float dirtW = Mathf.Clamp01(
                    Smooth01(0.14f, 0.34f, slope) * 0.55f +
                    Smooth01(0.60f, 0.74f, macro) * 0.55f +
                    Smooth01(0.66f, 0.80f, breakup) * 0.35f);
                float grassW = 1f;

                rockW *= 1f - sandW;
                screeW *= (1f - sandW) * (1f - rockW);
                dirtW *= (1f - sandW) * (1f - rockW) * (1f - screeW);
                grassW *= (1f - sandW) * (1f - rockW) * (1f - screeW) * (1f - dirtW);
                float sum = grassW + dirtW + screeW + rockW + sandW + 0.0001f;

                Color c =
                    grassTex.GetPixelBilinear((wx + 400f) / 3.5f, (wz + 400f) / 3.5f) * grassTint * (grassW / sum) +
                    dirtTex.GetPixelBilinear((wx + 400f) / 3f, (wz + 400f) / 3f) * dirtTint * (dirtW / sum) +
                    screeTex.GetPixelBilinear((wx + 400f) / 3f, (wz + 400f) / 3f) * screeTint * (screeW / sum) +
                    rockTex.GetPixelBilinear((wx + 400f) / 4f, (wz + 400f) / 4f) * rockTint * (rockW / sum) +
                    sandTex.GetPixelBilinear((wx + 400f) / 6f, (wz + 400f) / 6f) * sandTint * (sandW / sum);
                // Macro tint variation like Genshin terrain tint
                // functions: meadow shifts hue in broad patches.
                c *= 0.92f + macro * 0.16f;
                // Wet sand darkening below the waterline approach.
                if (h < -0.15f) c *= Mathf.Lerp(1f, 0.72f, Mathf.Clamp01((-0.15f - h) / 0.6f));
                px[y * size + x] = c;
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _bakeResult = tex;
        progress?.Invoke(1f);
    }

    /// <summary>Neutral grain detail map (multiplied x2 by URP).</summary>
    private static Texture2D MakeDetailNoiseTexture()
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Repeat,
            filterMode = FilterMode.Trilinear,
            name = "TerrainDetailNoise"
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        for (int x = 0; x < size; x++)
        {
            float n = Mathf.PerlinNoise(x * 0.09f, y * 0.09f) * 0.6f
                    + Mathf.PerlinNoise(x * 0.28f + 40f, y * 0.28f + 40f) * 0.4f;
            byte v = (byte)Mathf.Lerp(104f, 152f, n);
            px[y * size + x] = new Color32(v, v, v, 255);
        }
        tex.SetPixels32(px);
        tex.Apply();
        _bakeResult = tex;
        progress?.Invoke(1f);
    }

    private void AddTerrainObject(string name, Mesh mesh, Material material)
    {
        GameObject go = new GameObject(name);
        go.layer = 0;
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.enabled = true;
        mr.receiveShadows = true;
        mr.sharedMaterial = material;
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
    }

    private Vector3 RingVertex(float angle, float t)
    {
        float r = t * IslandRadius * ShorelineFactor(angle);
        float x = Mathf.Cos(angle) * r;
        float z = Mathf.Sin(angle) * r;
        return new Vector3(x, TerrainHeight.GroundHeight(x, z), z);
    }

    /// <summary>Disc from the centre out to tEdge(angle) per direction.</summary>
    private Mesh BuildDiscMesh(System.Func<float, float> tEdge, int rings,
        System.Func<float, float, Vector2> uvOf, float extent)
    {
        var verts = new List<Vector3> { new Vector3(0f, TerrainHeight.GroundHeight(0f, 0f), 0f) };
        var uvs = new List<Vector2> { uvOf(0f, 0f) };
        var tris = new List<int>();

        for (int ring = 1; ring <= rings; ring++)
        {
            float f = (float)ring / rings;
            for (int i = 0; i < RadialSegments; i++)
            {
                float angle = (float)i / RadialSegments * Mathf.PI * 2f;
                Vector3 v = RingVertex(angle, tEdge(angle) * f);
                verts.Add(v);
                uvs.Add(uvOf(v.x, v.z));
            }
        }
        for (int i = 0; i < RadialSegments; i++)
        {
            int cur = 1 + i;
            int next = 1 + (i + 1) % RadialSegments;
            tris.Add(0); tris.Add(next); tris.Add(cur);
        }
        for (int ring = 0; ring < rings - 1; ring++)
        {
            int startA = 1 + ring * RadialSegments;
            int startB = startA + RadialSegments;
            for (int i = 0; i < RadialSegments; i++)
            {
                int a = startA + i;
                int b = startA + (i + 1) % RadialSegments;
                int c = startB + i;
                int d = startB + (i + 1) % RadialSegments;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        return FinishMesh(verts, uvs, tris, extent);
    }

    /// <summary>Ring from tInner(angle) out through fixed outer t rings.</summary>
    private Mesh BuildRingMesh(System.Func<float, float> tInner, float[] outerTs,
        System.Func<float, float, Vector2> uvOf, float extent)
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        int ringCount = 1 + outerTs.Length;

        for (int ring = 0; ring < ringCount; ring++)
        {
            for (int i = 0; i < RadialSegments; i++)
            {
                float angle = (float)i / RadialSegments * Mathf.PI * 2f;
                float t = ring == 0 ? tInner(angle) : outerTs[ring - 1];
                Vector3 v = RingVertex(angle, t);
                verts.Add(v);
                uvs.Add(uvOf(v.x, v.z));
            }
        }
        for (int ring = 0; ring < ringCount - 1; ring++)
        {
            int startA = ring * RadialSegments;
            int startB = startA + RadialSegments;
            for (int i = 0; i < RadialSegments; i++)
            {
                int a = startA + i;
                int b = startA + (i + 1) % RadialSegments;
                int c = startB + i;
                int d = startB + (i + 1) % RadialSegments;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        return FinishMesh(verts, uvs, tris, extent);
    }

    private static Mesh FinishMesh(List<Vector3> verts, List<Vector2> uvs,
        List<int> tris, float extent)
    {
        Mesh mesh = new Mesh { name = "IslandTerrain" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        // Explicit island-sized bounds: frustum culling must never
        // drop the whole disc because of a stale/zero bounding volume.
        mesh.bounds = new Bounds(
            new Vector3(0f, 3f, 0f),
            new Vector3(extent * 2f, 18f, extent * 2f));
        return mesh;
    }

    /// <summary>
    /// Bakes meadow/sand tint into a texture sampled by planar UVs.
    /// Stock URP Lit + texture replaces the custom vertex-colour
    /// shader, which was the only non-stock shader in the scene while
    /// the land failed to draw in the real editor.
    /// </summary>
    private Texture2D MakeTerrainTexture(float extent)
    {
        const int size = 512;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4,
            name = "IslandTerrainTexture"
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float wx = (x / (float)(size - 1) - 0.5f) * 2f * extent;
                float wz = (y / (float)(size - 1) - 0.5f) * 2f * extent;
                float angle = Mathf.Atan2(wz, wx);
                float r = Mathf.Sqrt(wx * wx + wz * wz);
                float t = r / (IslandRadius * ShorelineFactor(angle));
                px[y * size + x] = GroundColor(t, wx, wz);
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        _bakeResult = tex;
        progress?.Invoke(1f);
    }

    private Color GroundColor(float t, float wx, float wz)
    {
        if (t > 0.92f) return new Color(0.72f, 0.62f, 0.44f); // wet sand at the waterline
        if (t > 0.84f) return new Color(0.85f, 0.76f, 0.56f); // dry sand beach ring
        Color c = MeadowColor(wx, wz);
        // Rocky tint on high/steep ground so mountains read as rock
        // even in the baked-tint fallback.
        float h = TerrainHeight.GroundHeight(wx, wz);
        float rock = Mathf.Clamp01((h - 2.6f) / 2.4f) * 0.75f
                   + Mathf.Clamp01((TerrainHeight.Slope(wx, wz) - 0.45f) / 0.5f) * 0.5f;
        return Color.Lerp(c, new Color(0.42f, 0.41f, 0.40f), Mathf.Clamp01(rock));
    }

    private Color MeadowColor(float wx, float wz)
    {
        float n = Mathf.PerlinNoise(wx * 0.08f + 10f, wz * 0.08f + 4f);
        Color light = new Color(0.27f, 0.41f, 0.19f);
        Color dark = new Color(0.15f, 0.29f, 0.12f);
        Color c = Color.Lerp(dark, light, n);
        // Worn dirt and moss patches so even the fallback ground
        // reads as earth, never flat neon plastic.
        float dirt = Mathf.PerlinNoise(wx * 0.045f + 40f, wz * 0.045f + 17f);
        if (dirt > 0.62f)
            c = Color.Lerp(c, new Color(0.36f, 0.29f, 0.18f),
                           Mathf.Clamp01((dirt - 0.62f) * 2.2f));
        float moss = Mathf.PerlinNoise(wx * 0.16f + 71f, wz * 0.16f + 33f);
        if (moss > 0.66f)
            c = Color.Lerp(c, new Color(0.12f, 0.26f, 0.11f),
                           Mathf.Clamp01((moss - 0.66f) * 2.4f));
        return c;
    }

    private void BuildWater()
    {
        GameObject go = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        go.name = "Water";
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, WaterLevel - 0.1f, 0f); // cylinder half-height 0.1 after scale: top cap at WaterLevel
        go.transform.localScale = new Vector3(IslandRadius * 3.2f, 0.1f, IslandRadius * 3.2f);
        Collider c = go.GetComponent<Collider>();
        if (c != null) Destroy(c);

        _waterTexture = MakeWaveTexture();
        Shader waterShader = Shader.Find("Universal Render Pipeline/Lit");
        if (waterShader == null) waterShader = Shader.Find("Universal Render Pipeline/Unlit");
        _waterMaterial = new Material(waterShader);
        _waterMaterial.SetColor("_BaseColor", new Color(0.11f, 0.46f, 0.56f));
        _waterMaterial.SetTexture("_BaseMap", _waterTexture);
        _waterMaterial.SetFloat("_Smoothness", 0.9f);
        _waterMaterial.SetFloat("_Metallic", 0f);
        _waterMaterial.SetTextureScale("_BaseMap", new Vector2(24f, 24f));
        go.GetComponent<Renderer>().sharedMaterial = _waterMaterial;
    }

    private static Texture2D MakeWaveTexture()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Repeat };
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float v = 0.5f + 0.5f * Mathf.Sin((x + y) * 0.35f) * Mathf.Sin(x * 0.11f);
                byte b = (byte)Mathf.Lerp(215, 255, v);
                tex.SetPixel(x, y, new Color32(b, b, b, 255));
            }
        }
        tex.Apply();
        return tex;
    }

    private void Update()
    {
        // Shader-less water animation: drift the texture offset and bob gently.
        if (_waterMaterial != null)
        {
            _waterMaterial.SetTextureOffset("_BaseMap", new Vector2(Time.unscaledTime * 0.013f, Time.unscaledTime * 0.009f));
        }
    }

    /// <summary>
    /// One tree from a downloaded GLB scene (Nicholas-3D scene first,
    /// DJMaesen pack as extra variants), wrapped in a harvestable root
    /// with a collider, matching the procedural trees' footprint.
    /// </summary>
    private GameObject SpawnGlbTree(int index)
    {
        string file = ModelSlots.Has(ModelSlots.TreeSceneFile) && (index % 3 != 2 || !ModelSlots.Has(ModelSlots.TreesFile))
            ? ModelSlots.TreeSceneFile : ModelSlots.TreesFile;
        if (!ModelSlots.Has(file)) file = ModelSlots.TreeSceneFile;
        GameObject wrapper = new GameObject("Tree_Glb");
        wrapper.transform.SetParent(transform, false);
        GameObject visual = ModelSlots.SpawnChildVariant(file, index, wrapper.transform);
        if (visual == null)
        {
            Destroy(wrapper);
            return null;
        }
        visual.transform.localPosition = Vector3.zero;
        CapsuleCollider col = wrapper.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.6f, 0f);
        col.radius = 0.55f;
        col.height = 3.4f;
        return wrapper;
    }

    private IEnumerator PopulateAsync(Action<float> progress)
    {
        var species = new[] { TreeSpecies.Maple, TreeSpecies.Birch, TreeSpecies.Pine, TreeSpecies.Oak };
        bool useGlbTrees = ModelSlots.Has(ModelSlots.TreeSceneFile) || ModelSlots.Has(ModelSlots.TreesFile);
        for (int i = 0; i < TreeCount; i++)
        {
            Vector2 p = RandomLandPoint(0.84f);
            if (p.magnitude < 6f) continue; // keep spawn clearing open
            // No trees on mountain tops or cliff slopes.
            if (GroundHeightAt(p) > 3.4f || TerrainHeight.Slope(p.x, p.y) > 0.6f) continue;
            GameObject tree = null;
            if (useGlbTrees)
                tree = SpawnGlbTree(i);
            if (tree == null)
            {
                tree = TreeFactory.CreateTree(species[UnityEngine.Random.Range(0, species.Length)], UnityEngine.Random.Range(0.85f, 1.3f));
                tree.transform.SetParent(transform, false);
            }
            tree.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
            tree.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            ResourceNode.Attach(tree, ResourceKind.Wood, hits: 3, yieldPerHit: 1);
            _treePositions.Add(tree.transform.position);
            if (i % 10 == 0)
            {
                progress?.Invoke(i / (float)TreeCount * 0.45f);
                yield return null;
            }
        }
        progress?.Invoke(0.45f);

        // Palms on the beach ring.
        for (int i = 0; i < 14; i++)
        {
            float angle = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
            // Palms on dry/wet sand above the waterline (t about
            // 0.92): t 0.865..0.905 keeps ground height between
            // about -0.02 and -0.42, clear of WaterLevel -0.70.
            float t = UnityEngine.Random.Range(0.865f, 0.905f);
            float r = IslandRadius * ShorelineFactor(angle) * t;
            Vector3 pos = new Vector3(Mathf.Cos(angle) * r, TerrainHeightAt(t) - 0.03f, Mathf.Sin(angle) * r);
            GameObject palm = TreeFactory.CreateTree(TreeSpecies.Palm, UnityEngine.Random.Range(0.9f, 1.2f));
            palm.transform.SetParent(transform, false);
            palm.transform.position = pos;
            palm.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            ResourceNode.Attach(palm, ResourceKind.Wood, hits: 3, yieldPerHit: 1);
        }

        for (int i = 0; i < BushCount; i++)
        {
            Vector2 p = RandomLandPoint(0.84f);
            if (GroundHeightAt(p) > 4.2f) continue;
            GameObject bush = TreeFactory.CreateBush();
            bush.transform.SetParent(transform, false);
            bush.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
            ResourceNode.Attach(bush, ResourceKind.Berry, hits: 1, yieldPerHit: 2);
        }

        for (int i = 0; i < RockCount; i++)
        {
            Vector2 p = RandomLandPoint(0.89f);
            GameObject glbRock = null;
            if (ModelSlots.Has(ModelSlots.StoneFile))
            {
                GameObject wrapper = new GameObject("Rock_Glb");
                wrapper.transform.SetParent(transform, false);
                wrapper.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
                glbRock = ModelSlots.SpawnChildVariant(ModelSlots.StoneFile, i, wrapper.transform);
                if (glbRock == null) Destroy(wrapper);
                else
                {
                    SphereCollider rockCol = wrapper.AddComponent<SphereCollider>();
                    rockCol.center = new Vector3(0f, 0.5f, 0f);
                    rockCol.radius = 0.7f;
                }
            }
            if (glbRock == null)
            {
                float rs = UnityEngine.Random.Range(1.1f, 2.0f);
                GameObject rock = MatUtil.Rock(gameObject,
                    new Vector3(p.x, GroundHeightAt(p) + rs * 0.18f, p.y),
                    new Vector3(rs, rs * UnityEngine.Random.Range(0.65f, 0.9f), rs * UnityEngine.Random.Range(0.85f, 1.15f)),
                    Color.Lerp(new Color(0.82f, 0.80f, 0.78f), new Color(1.05f, 1.0f, 0.94f), UnityEngine.Random.value),
                    "Rock", UnityEngine.Random.Range(0, 6));
                rock.transform.rotation = Quaternion.Euler(
                    UnityEngine.Random.Range(-12f, 12f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-12f, 12f));
                SphereCollider rockCol = rock.AddComponent<SphereCollider>();
                rockCol.radius = 0.5f; // scaled by the rock transform
            }
        }

        progress?.Invoke(0.58f);
        yield return null;
        BuildRockOutcrops();
        progress?.Invoke(0.66f);
        yield return BuildGrassCoverAsync(f => progress?.Invoke(0.66f + f * 0.22f));

        // Harvestable grass tufts: fiber source (2 hits, 2 fiber in web version:
        // here 1 hit yields 2 to keep touch controls fast).
        GameObject tuftPrefab = TreeFactory.CreateGrassTuft();
        tuftPrefab.SetActive(false);
        for (int i = 0; i < GrassTuftCount; i++)
        {
            Vector2 p = RandomLandPoint(0.845f);
            if (GroundHeightAt(p) > 4.2f) continue;
            GameObject tuft = Instantiate(tuftPrefab);
            tuft.SetActive(true);
            tuft.transform.SetParent(transform, false);
            tuft.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
            tuft.transform.rotation = Quaternion.Euler(0f, UnityEngine.Random.Range(0f, 360f), 0f);
            float s = UnityEngine.Random.Range(0.8f, 1.4f);
            tuft.transform.localScale = Vector3.one * s;
            ResourceNode.Attach(tuft, ResourceKind.Fiber, hits: 1, yieldPerHit: 2);
        }
        Destroy(tuftPrefab);
        progress?.Invoke(1f);
    }

    /// <summary>
    /// Decorative rock clusters on mountain slopes and summits:
    /// textured faceted outcrops partially buried in the slope plus
    /// scree/talus rings of small rocks at mountain feet, the way
    /// competitor games dress cliffs (rock meshes blended into
    /// terrain, vegetation exclusion on steep ground). Named Rock
    /// so hero collision treats them like harvestable rocks.
    /// </summary>
    private void BuildRockOutcrops()
    {
        Color rockA = new Color(0.88f, 0.86f, 0.84f);
        Color rockB = new Color(0.68f, 0.66f, 0.64f);
        Color rockC = new Color(1.04f, 0.99f, 0.92f);
        int placed = 0;

        void Cluster(Vector2 p, float scale)
        {
            int count = UnityEngine.Random.Range(1, 4);
            for (int k = 0; k < count; k++)
            {
                Vector2 q = p + UnityEngine.Random.insideUnitCircle * 1.1f * scale;
                float s = UnityEngine.Random.Range(1.2f, 2.8f) * scale;
                Color tint = UnityEngine.Random.value < 0.4f ? rockA
                           : UnityEngine.Random.value < 0.7f ? rockB : rockC;
                GameObject rock = MatUtil.Rock(gameObject,
                    new Vector3(q.x, GroundHeightAt(q) + s * 0.10f, q.y),
                    new Vector3(s, s * UnityEngine.Random.Range(0.6f, 0.95f), s * UnityEngine.Random.Range(0.8f, 1.2f)),
                    tint, "Rock", UnityEngine.Random.Range(0, 6));
                rock.transform.rotation = Quaternion.Euler(
                    UnityEngine.Random.Range(-14f, 14f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-14f, 14f));
                SphereCollider col = rock.AddComponent<SphereCollider>();
                col.radius = 0.5f;
                placed++;
            }
        }

        // Summit clusters on each mountain.
        for (int i = 0; i < TerrainHeight.PeakCount; i++)
        {
            Vector3 peak = TerrainHeight.PeakAt(i);
            Cluster(new Vector2(peak.x, peak.z), 1.5f);
            for (int k = 0; k < 5; k++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float d = UnityEngine.Random.Range(3f, 9f);
                Cluster(new Vector2(peak.x + Mathf.Cos(a) * d,
                                    peak.z + Mathf.Sin(a) * d), 1.1f);
            }
        }

        // Scree/talus: small fallen rocks ringing each mountain foot.
        for (int i = 0; i < TerrainHeight.PeakCount; i++)
        {
            Vector3 peak = TerrainHeight.PeakAt(i);
            for (int k = 0; k < 42; k++)
            {
                float a = UnityEngine.Random.Range(0f, Mathf.PI * 2f);
                float d = UnityEngine.Random.Range(11f, 19f);
                Vector2 q = new Vector2(peak.x + Mathf.Cos(a) * d,
                                        peak.z + Mathf.Sin(a) * d);
                if (TerrainHeight.NormalizedT(q.x, q.y) > 0.86f) continue;
                float s = UnityEngine.Random.Range(0.35f, 1.0f);
                GameObject rock = MatUtil.Rock(gameObject,
                    new Vector3(q.x, GroundHeightAt(q) + s * 0.12f, q.y),
                    new Vector3(s, s * UnityEngine.Random.Range(0.55f, 0.85f), s),
                    UnityEngine.Random.value < 0.5f ? rockA : rockB, "Rock", UnityEngine.Random.Range(0, 6));
                rock.transform.rotation = Quaternion.Euler(
                    UnityEngine.Random.Range(-20f, 20f), UnityEngine.Random.Range(0f, 360f), UnityEngine.Random.Range(-20f, 20f));
                placed++;
            }
        }

        // Scattered outcrops wherever the ground is high or steep.
        for (int i = 0; i < 260; i++)
        {
            Vector2 p = RandomLandPoint(0.84f);
            if (GroundHeightAt(p) > 2.4f || TerrainHeight.Slope(p.x, p.y) > 0.42f)
                Cluster(p, 0.9f);
        }
        Debug.Log("Bor: rock outcrops placed: " + placed + ".");
    }

    /// <summary>
    /// Dense decorative grass cover over the whole meadow: thousands
    /// of three-blade tufts merged into 4 shade-bucket meshes (4 draw
    /// calls, no per-tuft GameObjects), so the ground reads as grass
    /// at gameplay distance even where the texture is subtle.
    /// Harvestable fiber tufts stay separate objects in Populate.
    /// </summary>
    private IEnumerator BuildGrassCoverAsync(Action<float> progress)
    {
        Color[] shades =
        {
            new Color(0.16f, 0.34f, 0.12f),
            new Color(0.21f, 0.42f, 0.15f),
            new Color(0.27f, 0.49f, 0.18f),
            new Color(0.34f, 0.55f, 0.22f),
        };
        var verts = new List<Vector3>[shades.Length];
        var tris = new List<int>[shades.Length];
        for (int i = 0; i < shades.Length; i++)
        {
            verts[i] = new List<Vector3>();
            tris[i] = new List<int>();
        }

        for (int i = 0; i < GrassCoverCount; i++)
        {
            if (i % 700 == 0)
            {
                progress?.Invoke(i / (float)GrassCoverCount);
                yield return null;
            }
            Vector2 p = RandomLandPoint(0.845f);
            float gy = GroundHeightAt(p);
            if (gy > 3.6f) continue; // bare rock on the peaks
            if (TerrainHeight.Slope(p.x, p.y) > 0.45f) continue; // no grass on cliffs
            int bucket = UnityEngine.Random.Range(0, shades.Length);
            for (int blade = 0; blade < 3; blade++)
            {
                float bx = p.x + UnityEngine.Random.Range(-0.16f, 0.16f);
                float bz = p.y + UnityEngine.Random.Range(-0.16f, 0.16f);
                float h = UnityEngine.Random.Range(0.38f, 0.72f);
                float r = UnityEngine.Random.Range(0.07f, 0.12f);
                float lean = UnityEngine.Random.Range(-0.12f, 0.12f);
                int baseIndex = verts[bucket].Count;
                verts[bucket].Add(new Vector3(bx + lean, gy + h, bz + lean * 0.5f)); // apex
                const int seg = 5;
                for (int k = 0; k < seg; k++)
                {
                    float a = (float)k / seg * Mathf.PI * 2f;
                    verts[bucket].Add(new Vector3(
                        bx + Mathf.Cos(a) * r, gy - 0.02f, bz + Mathf.Sin(a) * r));
                }
                for (int k = 0; k < seg; k++)
                {
                    int cur = baseIndex + 1 + k;
                    int next = baseIndex + 1 + (k + 1) % seg;
                    tris[bucket].Add(baseIndex);
                    tris[bucket].Add(next);
                    tris[bucket].Add(cur);
                }
            }
        }

        int triTotal = 0;
        for (int i = 0; i < shades.Length; i++)
        {
            if (verts[i].Count == 0) continue;
            Mesh mesh = new Mesh { name = "GrassCover" + i };
            mesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            mesh.SetVertices(verts[i]);
            mesh.SetTriangles(tris[i], 0);
            mesh.RecalculateNormals();
            mesh.bounds = new Bounds(new Vector3(0f, 2f, 0f),
                                     new Vector3(IslandRadius * 2.2f, 10f, IslandRadius * 2.2f));
            GameObject go = new GameObject("GrassCover" + i);
            go.transform.SetParent(transform, false);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            MeshRenderer mr = go.AddComponent<MeshRenderer>();
            mr.sharedMaterial = MatUtil.Get(shades[i]);
            mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            mr.receiveShadows = true;
            triTotal += tris[i].Count / 3;
        }
        Debug.Log("Bor: grass cover built, " + GrassCoverCount + " tufts merged into " +
                  shades.Length + " meshes, " + triTotal + " triangles.");
    }
}
