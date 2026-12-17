using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The three neighbour islands of the web version expansion, reached by
/// boat. Each is a small textured disc with its own biome and
/// beasts:
/// - Rocky island: grey stone ground, 2 bears and a boar.
/// - Meadow island: bright grass, 4 fast boars, a few trees.
/// - Small island: sandy, a pack of 5 feral dogs.
/// Each island also hosts one fishing buoy spot (FishingSystem reads
/// FishingSpots). Island positions are far outside the main island so
/// sailing there takes a while, as in the web version.
/// </summary>
public class NeighborIslands : MonoBehaviour
{
    public class IslandInfo
    {
        public Vector3 Center;
        public float Radius;
        public string Name;
    }

    public readonly List<IslandInfo> Islands = new List<IslandInfo>();
    public readonly List<Vector3> FishingSpots = new List<Vector3>();

    private void Start()
    {
        BuildIsland(new Vector3(300f, 0f, -170f), 36f, "RockyIsland",
            new Color(0.48f, 0.47f, 0.45f), new Color(0.36f, 0.35f, 0.34f), rocky: true);
        BuildIsland(new Vector3(-320f, 0f, -120f), 42f, "MeadowIsland",
            new Color(0.35f, 0.50f, 0.23f), new Color(0.22f, 0.38f, 0.17f), rocky: false);
        BuildIsland(new Vector3(80f, 0f, 340f), 24f, "SmallIsland",
            new Color(0.88f, 0.78f, 0.55f), new Color(0.55f, 0.62f, 0.30f), rocky: false);

        // Beasts.
        SpawnBeasts(Islands[0].Center, Islands[0].Radius, BeastKind.Bear, 2);
        SpawnBeasts(Islands[0].Center, Islands[0].Radius, BeastKind.Boar, 1);
        SpawnBeasts(Islands[1].Center, Islands[1].Radius, BeastKind.FastBoar, 4);
        SpawnBeasts(Islands[2].Center, Islands[2].Radius, BeastKind.Dog, 5);
    }

    private void BuildIsland(Vector3 center, float radius, string name, Color main, Color accent, bool rocky)
    {
        Islands.Add(new IslandInfo { Center = center, Radius = radius, Name = name });

        const int radial = 40;
        const int rings = 8;
        float extent = radius * 1.15f;
        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        bool textured = !rocky && GroundTextures.Available;
        verts.Add(center + new Vector3(0f, IslandGenerator.PlateauHeight, 0f));
        uvs.Add(textured ? Vector2.zero : new Vector2(0.5f, 0.5f));
        for (int ring = 1; ring <= rings; ring++)
        {
            float t = (float)ring / rings;
            for (int i = 0; i < radial; i++)
            {
                float angle = (float)i / radial * Mathf.PI * 2f;
                float r = t * radius * (1f + 0.06f * Mathf.Sin(angle * 5f + ring));
                float y = IslandGenerator.TerrainHeightAt(t);
                float lx = Mathf.Cos(angle) * r;
                float lz = Mathf.Sin(angle) * r;
                verts.Add(center + new Vector3(lx, y, lz));
                // Textured islands tile the real grass/sand map in
                // world space; baked-tint fallback uses planar 0..1.
                uvs.Add(textured
                    ? new Vector2(lx / 5f, lz / 5f)
                    : new Vector2(lx / (2f * extent) + 0.5f, lz / (2f * extent) + 0.5f));
            }
        }
        for (int i = 0; i < radial; i++)
        {
            tris.Add(0); tris.Add(1 + (i + 1) % radial); tris.Add(1 + i);
        }
        for (int ring = 0; ring < rings - 1; ring++)
        {
            int a0 = 1 + ring * radial;
            int b0 = a0 + radial;
            for (int i = 0; i < radial; i++)
            {
                int a = a0 + i, b = a0 + (i + 1) % radial, c = b0 + i, d = b0 + (i + 1) % radial;
                tris.Add(a); tris.Add(b); tris.Add(c);
                tris.Add(b); tris.Add(d); tris.Add(c);
            }
        }
        Mesh mesh = new Mesh { name = name + "Terrain" };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        // Vertices are world-space and the GameObject sits at the
        // origin, so bounds must explicitly cover the island centre.
        mesh.bounds = new Bounds(
            center + new Vector3(0f, (IslandGenerator.PlateauHeight + IslandGenerator.SeabedHeight) * 0.5f, 0f),
            new Vector3(extent * 2f, 4f, extent * 2f));

        GameObject go = new GameObject(name);
        go.layer = 0;
        go.transform.SetParent(transform, false);
        go.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.enabled = true;
        mr.receiveShadows = true;
        if (textured && radius > 30f)
            mr.sharedMaterial = GroundTextures.GroundMaterial(
                GroundTextures.GrassDiffuse, GroundTextures.GrassNormal,
                new Color(0.84f, 0.90f, 0.80f));
        else if (textured)
            mr.sharedMaterial = GroundTextures.GroundMaterial(
                GroundTextures.SandDiffuse, GroundTextures.SandNormal,
                new Color(1f, 0.97f, 0.90f));
        else
            mr.sharedMaterial = MatUtil.TerrainMaterial(MakeIslandTexture(center, radius, extent, main, accent));

        // Decoration: rocks on the rocky island, trees on the meadow island.
        if (rocky)
        {
            for (int i = 0; i < 14; i++)
            {
                Vector2 p = RandomPoint(center, radius * 0.85f);
                // "go" sits at the world origin (mesh vertices are world-space), so parts use world positions.
                MatUtil.Part(go, PrimitiveType.Sphere, new Vector3(p.x, 0.1f, p.y),
                    new Vector3(Random.Range(0.9f, 2.0f), Random.Range(0.7f, 1.3f), Random.Range(0.9f, 2.0f)),
                    new Color(0.42f, 0.42f, 0.44f), "Rock");
            }
        }
        else if (radius > 30f)
        {
            var species = new[] { TreeSpecies.Maple, TreeSpecies.Oak, TreeSpecies.Pine, TreeSpecies.Birch };
            for (int i = 0; i < 22; i++)
            {
                Vector2 p = RandomPoint(center, radius * 0.8f);
                GameObject tree = TreeFactory.CreateTree(species[Random.Range(0, species.Length)], Random.Range(0.85f, 1.25f));
                tree.transform.SetParent(transform, false);
                tree.transform.position = new Vector3(p.x, 0f, p.y);
                tree.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
                ResourceNode.Attach(tree, ResourceKind.Wood, hits: 3, yieldPerHit: 1);
            }
        }

        // One fishing buoy just off the shore.
        float buoyAngle = Random.Range(0f, Mathf.PI * 2f);
        Vector3 buoy = center + new Vector3(Mathf.Cos(buoyAngle), 0f, Mathf.Sin(buoyAngle)) * (radius * 1.12f);
        FishingSpots.Add(buoy);
    }

    private static Texture2D MakeIslandTexture(Vector3 center, float radius, float extent, Color main, Color accent)
    {
        const int size = 256;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, true)
        {
            wrapMode = TextureWrapMode.Clamp,
            filterMode = FilterMode.Bilinear,
            anisoLevel = 4
        };
        var px = new Color32[size * size];
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float lx = (x / (float)(size - 1) - 0.5f) * 2f * extent;
                float lz = (y / (float)(size - 1) - 0.5f) * 2f * extent;
                float t = Mathf.Sqrt(lx * lx + lz * lz) / radius;
                px[y * size + x] = t > 0.88f
                    ? new Color(0.90f, 0.82f, 0.58f)
                    : Color.Lerp(main, accent, Mathf.PerlinNoise((center.x + lx) * 0.08f, (center.z + lz) * 0.08f));
            }
        }
        tex.SetPixels32(px);
        tex.Apply();
        return tex;
    }

    private static Vector2 RandomPoint(Vector3 center, float maxR)
    {
        float angle = Random.Range(0f, Mathf.PI * 2f);
        float r = Mathf.Sqrt(Random.value) * maxR;
        return new Vector2(center.x + Mathf.Cos(angle) * r, center.z + Mathf.Sin(angle) * r);
    }

    private void SpawnBeasts(Vector3 center, float radius, BeastKind kind, int count)
    {
        for (int i = 0; i < count; i++)
        {
            Vector2 p = RandomPoint(center, radius * 0.7f);
            BeastAI.CreateBeast(kind, new Vector3(p.x, 0f, p.y));
        }
    }

    /// <summary>True when the position is on any neighbour island (used for boat disembark and player swimming limits).</summary>
    public bool IsLandAt(Vector3 worldPos, float margin = 0f)
    {
        foreach (IslandInfo info in Islands)
        {
            Vector2 d = new Vector2(worldPos.x - info.Center.x, worldPos.z - info.Center.z);
            if (d.magnitude < info.Radius - margin) return true;
        }
        return false;
    }
}
