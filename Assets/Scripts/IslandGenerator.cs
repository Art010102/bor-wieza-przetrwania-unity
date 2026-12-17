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
    public int GrassTuftCount = 350; // harvestable tufts (fiber)
    public int GrassCoverCount = 5500; // decorative merged cover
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
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float t = Mathf.Sqrt(Random.value) * maxT;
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
    public const string BuildStamp = "2026-12-17 ground+hero v3";

    public void BuildWorld()
    {
        if (_built) return;
        _built = true;
        Debug.Log("Bor build " + BuildStamp + ": building world.");
        BuildTerrain();
        BuildWater();
        Populate();
    }

    // Grass/sand boundary: organic wobble around t=0.875 so the seam
    // follows the shoreline shape instead of a perfect circle.
    private static float BeachEdgeT(float angle)
    {
        return 0.875f + 0.02f * Mathf.Sin(angle * 7f + 2f)
                      + 0.012f * Mathf.Sin(angle * 13f + 0.7f);
    }

    private void BuildTerrain()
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
            return;
        }

        // Real CC0 textures: grass disc inland, sand ring on the
        // beach, partitioned at the wobbled BeachEdgeT boundary.
        // World-space tiling UVs keep detail crisp at gameplay
        // camera distance (grass tile 3.5 m, sand tile 6 m).
        Mesh grass = BuildDiscMesh(
            BeachEdgeT, RingSegments,
            (x, z) => new Vector2(x / 3.5f, z / 3.5f), extent);
        AddTerrainObject("TerrainGrass", grass,
            GroundTextures.GroundMaterial(
                GroundTextures.GrassDiffuse, GroundTextures.GrassNormal,
                new Color(0.72f, 0.80f, 0.64f)));

        Mesh sand = BuildRingMesh(
            BeachEdgeT, new[] { 0.92f, 0.96f, 1f },
            (x, z) => new Vector2(x / 6f, z / 6f), extent);
        AddTerrainObject("TerrainSand", sand,
            GroundTextures.GroundMaterial(
                GroundTextures.SandDiffuse, GroundTextures.SandNormal,
                new Color(1f, 0.97f, 0.90f)));

        Debug.Log("Bor: terrain built with CC0 grass/sand textures (grass tile 3.5m, sand tile 6m), plateauY=" +
                  PlateauHeight + " waterTopY=" + WaterLevel);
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
        return new Vector3(Mathf.Cos(angle) * r, TerrainHeightAt(t),
                           Mathf.Sin(angle) * r);
    }

    /// <summary>Disc from the centre out to tEdge(angle) per direction.</summary>
    private Mesh BuildDiscMesh(System.Func<float, float> tEdge, int rings,
        System.Func<float, float, Vector2> uvOf, float extent)
    {
        var verts = new List<Vector3> { new Vector3(0f, PlateauHeight, 0f) };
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
            new Vector3(0f, (PlateauHeight + SeabedHeight) * 0.5f, 0f),
            new Vector3(extent * 2f, 4f, extent * 2f));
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
        return tex;
    }

    private Color GroundColor(float t, float wx, float wz)
    {
        if (t > 0.92f) return new Color(0.72f, 0.62f, 0.44f); // wet sand at the waterline
        if (t > 0.84f) return new Color(0.85f, 0.76f, 0.56f); // dry sand beach ring
        return MeadowColor(wx, wz);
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
            Vector2 p = RandomLandPoint(0.84f);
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
            // Palms on dry/wet sand above the waterline (t about
            // 0.92): t 0.865..0.905 keeps ground height between
            // about -0.02 and -0.42, clear of WaterLevel -0.70.
            float t = Random.Range(0.865f, 0.905f);
            float r = IslandRadius * ShorelineFactor(angle) * t;
            Vector3 pos = new Vector3(Mathf.Cos(angle) * r, TerrainHeightAt(t) - 0.03f, Mathf.Sin(angle) * r);
            GameObject palm = TreeFactory.CreateTree(TreeSpecies.Palm, Random.Range(0.9f, 1.2f));
            palm.transform.SetParent(transform, false);
            palm.transform.position = pos;
            palm.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            ResourceNode.Attach(palm, ResourceKind.Wood, hits: 3, yieldPerHit: 1);
        }

        for (int i = 0; i < BushCount; i++)
        {
            Vector2 p = RandomLandPoint(0.84f);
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
                GameObject rock = MatUtil.Part(gameObject, PrimitiveType.Sphere,
                    new Vector3(p.x, GroundHeightAt(p) - 0.25f, p.y), new Vector3(Random.Range(0.8f, 1.6f), Random.Range(0.6f, 1.0f), Random.Range(0.8f, 1.6f)),
                    new Color(0.45f, 0.45f, 0.47f), "Rock");
                rock.name = "Rock";
                SphereCollider rockCol = rock.AddComponent<SphereCollider>();
                rockCol.radius = 0.5f; // scaled by the rock transform
            }
        }

        BuildGrassCover();

        // Harvestable grass tufts: fiber source (2 hits, 2 fiber in web version:
        // here 1 hit yields 2 to keep touch controls fast).
        GameObject tuftPrefab = TreeFactory.CreateGrassTuft();
        tuftPrefab.SetActive(false);
        for (int i = 0; i < GrassTuftCount; i++)
        {
            Vector2 p = RandomLandPoint(0.845f);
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

    /// <summary>
    /// Dense decorative grass cover over the whole meadow: thousands
    /// of three-blade tufts merged into 4 shade-bucket meshes (4 draw
    /// calls, no per-tuft GameObjects), so the ground reads as grass
    /// at gameplay distance even where the texture is subtle.
    /// Harvestable fiber tufts stay separate objects in Populate.
    /// </summary>
    private void BuildGrassCover()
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
            Vector2 p = RandomLandPoint(0.845f);
            float gy = GroundHeightAt(p);
            int bucket = Random.Range(0, shades.Length);
            for (int blade = 0; blade < 3; blade++)
            {
                float bx = p.x + Random.Range(-0.16f, 0.16f);
                float bz = p.y + Random.Range(-0.16f, 0.16f);
                float h = Random.Range(0.38f, 0.72f);
                float r = Random.Range(0.07f, 0.12f);
                float lean = Random.Range(-0.12f, 0.12f);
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
            mesh.bounds = new Bounds(new Vector3(0f, 0.4f, 0f),
                                     new Vector3(IslandRadius * 2.2f, 3f, IslandRadius * 2.2f));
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
