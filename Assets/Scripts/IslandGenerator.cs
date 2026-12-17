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
    public int RadialSegments = 72;
    public int RingSegments = 24;

    [Header("Population")]
    public int TreeCount = 90;
    public int BushCount = 42;
    public int GrassTuftCount = 900;
    public int RockCount = 36;

    private Material _waterMaterial;
    private Texture2D _waterTexture;
    private readonly List<Vector3> _treePositions = new List<Vector3>();

    public float ShorelineFactor(float angle)
    {
        // Sum of sinusoids: bays and capes instead of a smooth ellipse.
        return 1f
            + 0.075f * Mathf.Sin(angle * 3f + 1.3f)
            + 0.055f * Mathf.Sin(angle * 5f + 4.1f)
            + 0.038f * Mathf.Sin(angle * 8f + 0.6f)
            + 0.026f * Mathf.Sin(angle * 13f + 2.9f);
    }

    // Height profile: flat plateau at gameplay ground level (hero and
    // trees stand at y=0), beach slope from t=0.86 down to the seabed.
    // Water surface sits at y=-0.70 (see BuildWater), so dry land and
    // a sand ring stand clearly above it; the waterline crosses the
    // slope at about t=0.92.
    public const float PlateauHeight = 0.02f;
    public const float SeabedHeight = -1.8f;
    public const float WaterLevel = -0.70f;

    public static float TerrainHeightAt(float t)
    {
        // NOTE: Unity's Mathf.SmoothStep(from, to, t) interpolates
        // BETWEEN from and to; it is not GLSL smoothstep(edge0, edge1, x).
        // The previous SmoothStep(0.86f, 1f, t) therefore returned
        // 0.86..1.0 for every t, putting the whole island at seabed
        // height under the water (and, once props were grounded via
        // GroundHeightAt, sinking every tree with it). Normalize t into
        // the slope band first, then smooth.
        float s = Mathf.Clamp01((t - 0.86f) / 0.14f);
        s = s * s * (3f - 2f * s);
        return Mathf.Lerp(PlateauHeight, SeabedHeight, s);
    }

    /// <summary>Terrain height under a world XZ point (for grounding props).</summary>
    public float GroundHeightAt(Vector2 p)
    {
        float angle = Mathf.Atan2(p.y, p.x);
        float t = p.magnitude / (IslandRadius * ShorelineFactor(angle));
        return TerrainHeightAt(Mathf.Clamp01(t));
    }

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

    /// <summary>Random point on land; maxRadiusFactor 1 = up to the beach.</summary>
    public Vector2 RandomLandPoint(float maxRadiusFactor = 0.92f)
    {
        for (int tries = 0; tries < 24; tries++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = Mathf.Sqrt(Random.value) * IslandRadius * maxRadiusFactor;
            Vector2 p = new Vector2(Mathf.Cos(angle) * r, Mathf.Sin(angle) * r);
            if (IsLand(new Vector3(p.x, 0f, p.y), 1.5f)) return p;
        }
        return Vector2.zero;
    }

    private bool _built;

    /// <summary>
    /// Builds terrain, water and population. Called by GameManager after
    /// ModelSlots.PreloadAll, so trees and rocks can use the real GLB
    /// variants when their slots are filled.
    /// </summary>
    public void BuildWorld()
    {
        if (_built) return;
        _built = true;
        BuildTerrain();
        BuildWater();
        Populate();
    }

    private void BuildTerrain()
    {
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        // Texture/bounds extent: shoreline factor peaks at about 1.19,
        // so the disc reaches about 105 units; 110 covers it.
        float extent = IslandRadius * 1.25f;

        verts.Add(new Vector3(0f, PlateauHeight, 0f));
        uvs.Add(new Vector2(0.5f, 0.5f));

        for (int ring = 1; ring <= RingSegments; ring++)
        {
            float t = (float)ring / RingSegments;
            for (int i = 0; i < RadialSegments; i++)
            {
                float angle = (float)i / RadialSegments * Mathf.PI * 2f;
                float r = t * IslandRadius * ShorelineFactor(angle);
                float y = TerrainHeightAt(t);
                float x = Mathf.Cos(angle) * r;
                float z = Mathf.Sin(angle) * r;
                verts.Add(new Vector3(x, y, z));
                uvs.Add(new Vector2(x / (2f * extent) + 0.5f, z / (2f * extent) + 0.5f));
            }
        }

        // Center fan.
        for (int i = 0; i < RadialSegments; i++)
        {
            int cur = 1 + i;
            int next = 1 + (i + 1) % RadialSegments;
            tris.Add(0); tris.Add(next); tris.Add(cur);
        }
        // Rings.
        for (int ring = 0; ring < RingSegments - 1; ring++)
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

        Mesh mesh = new Mesh { name = "IslandTerrain" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        // Explicit island-sized bounds: frustum culling must never
        // drop the whole disc because of a stale/zero bounding volume.
        mesh.bounds = new Bounds(
            new Vector3(0f, (PlateauHeight + SeabedHeight) * 0.5f, 0f),
            new Vector3(extent * 2f, 4f, extent * 2f));

        GameObject go = new GameObject("Terrain");
        go.layer = 0;
        go.transform.SetParent(transform, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.enabled = true;
        mr.receiveShadows = true;
        mr.sharedMaterial = MatUtil.TerrainMaterial(MakeTerrainTexture(extent));
        go.AddComponent<MeshCollider>().sharedMesh = mesh;
        Debug.Log("Bor: terrain built, plateauY=" + PlateauHeight +
                  " waterTopY=" + WaterLevel + " bounds=" + mesh.bounds.size +
                  " material=" + mr.sharedMaterial.shader.name);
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
        return tex;
    }

    private Color GroundColor(float t, float wx, float wz)
    {
        if (t > 0.92f) return new Color(0.82f, 0.70f, 0.46f); // wet sand at the waterline
        if (t > 0.84f) return new Color(0.93f, 0.83f, 0.59f); // dry sand beach ring
        return MeadowColor(wx, wz);
    }

    private Color MeadowColor(float wx, float wz)
    {
        float n = Mathf.PerlinNoise(wx * 0.08f + 10f, wz * 0.08f + 4f);
        Color light = new Color(0.47f, 0.69f, 0.29f);
        Color dark = new Color(0.27f, 0.49f, 0.21f);
        return Color.Lerp(dark, light, n);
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
            _waterMaterial.SetTextureOffset("_BaseMap", new Vector2(Time.time * 0.013f, Time.time * 0.009f));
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

    private void Populate()
    {
        var species = new[] { TreeSpecies.Maple, TreeSpecies.Birch, TreeSpecies.Pine, TreeSpecies.Oak };
        bool useGlbTrees = ModelSlots.Has(ModelSlots.TreeSceneFile) || ModelSlots.Has(ModelSlots.TreesFile);
        for (int i = 0; i < TreeCount; i++)
        {
            Vector2 p = RandomLandPoint(0.86f);
            if (p.magnitude < 6f) continue; // keep spawn clearing open
            GameObject tree = null;
            if (useGlbTrees)
                tree = SpawnGlbTree(i);
            if (tree == null)
            {
                tree = TreeFactory.CreateTree(species[Random.Range(0, species.Length)], Random.Range(0.85f, 1.3f));
                tree.transform.SetParent(transform, false);
            }
            tree.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
            tree.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            ResourceNode.Attach(tree, ResourceKind.Wood, hits: 3, yieldPerHit: 1);
            _treePositions.Add(tree.transform.position);
        }

        // Palms on the beach ring.
        for (int i = 0; i < 14; i++)
        {
            float angle = Random.Range(0f, Mathf.PI * 2f);
            float r = IslandRadius * ShorelineFactor(angle) * Random.Range(0.90f, 0.97f);
            Vector3 pos = new Vector3(Mathf.Cos(angle) * r, TerrainHeightAt(r / (IslandRadius * ShorelineFactor(angle))) - 0.05f, Mathf.Sin(angle) * r);
            GameObject palm = TreeFactory.CreateTree(TreeSpecies.Palm, Random.Range(0.9f, 1.2f));
            palm.transform.SetParent(transform, false);
            palm.transform.position = pos;
            palm.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            ResourceNode.Attach(palm, ResourceKind.Wood, hits: 3, yieldPerHit: 1);
        }

        for (int i = 0; i < BushCount; i++)
        {
            Vector2 p = RandomLandPoint(0.88f);
            GameObject bush = TreeFactory.CreateBush();
            bush.transform.SetParent(transform, false);
            bush.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
            ResourceNode.Attach(bush, ResourceKind.Berry, hits: 1, yieldPerHit: 2);
        }

        for (int i = 0; i < RockCount; i++)
        {
            Vector2 p = RandomLandPoint(0.95f);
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
                GameObject rock = MatUtil.Part(gameObject, PrimitiveType.Sphere,
                    new Vector3(p.x, GroundHeightAt(p) - 0.25f, p.y), new Vector3(Random.Range(0.8f, 1.6f), Random.Range(0.6f, 1.0f), Random.Range(0.8f, 1.6f)),
                    new Color(0.45f, 0.45f, 0.47f), "Rock");
                rock.name = "Rock";
                SphereCollider rockCol = rock.AddComponent<SphereCollider>();
                rockCol.radius = 0.5f; // scaled by the rock transform
            }
        }

        // Grass tufts: many light objects; fiber source (2 hits, 2 fiber in web version:
        // here 1 hit yields 2 to keep touch controls fast).
        GameObject tuftPrefab = TreeFactory.CreateGrassTuft();
        tuftPrefab.SetActive(false);
        for (int i = 0; i < GrassTuftCount; i++)
        {
            Vector2 p = RandomLandPoint(0.90f);
            GameObject tuft = Instantiate(tuftPrefab);
            tuft.SetActive(true);
            tuft.transform.SetParent(transform, false);
            tuft.transform.position = new Vector3(p.x, GroundHeightAt(p), p.y);
            tuft.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            float s = Random.Range(0.8f, 1.4f);
            tuft.transform.localScale = Vector3.one * s;
            ResourceNode.Attach(tuft, ResourceKind.Fiber, hits: 1, yieldPerHit: 2);
        }
        Destroy(tuftPrefab);
    }
}
