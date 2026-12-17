using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Runtime material cache and procedural low-poly-but-shaped nature models:
/// four tree species, palm, bush. Everything is built from primitives with
/// per-part color variation, so the project needs no binary assets.
/// When a GLB slot in Assets/Models is filled, ModelSlots replaces these.
/// </summary>
public static class MatUtil
{
    private static readonly Dictionary<Color, Material> Cache = new Dictionary<Color, Material>();

    // Unity 7 disables the Built-In Render Pipeline, so every procedural
    // material uses URP Lit. Alpha below 1 (the build ghost) switches the
    // material to the URP transparent surface type; under Built-In
    // Standard that alpha was silently ignored.
    public static Material Get(Color color)
    {
        if (Cache.TryGetValue(color, out Material mat)) return mat;
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        mat = new Material(shader);
        mat.SetColor("_BaseColor", color);
        mat.SetFloat("_Smoothness", 0.15f);
        mat.SetFloat("_Metallic", 0f);
        if (color.a < 1f)
        {
            mat.SetFloat("_Surface", 1f); // 0 = Opaque, 1 = Transparent
            mat.SetFloat("_Blend", 0f); // alpha blending
            mat.SetOverrideTag("RenderType", "Transparent");
            mat.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            mat.DisableKeyword("_ALPHATEST_ON");
            mat.renderQueue = (int)UnityEngine.Rendering.RenderQueue.Transparent;
        }
        Cache[color] = mat;
        return mat;
    }

    /// <summary>
    /// Terrain material: the island tint is baked into a texture and
    /// rendered with stock URP Lit. The previous custom
    /// Bor/VertexColorLit shader was the only non-stock shader in the
    /// scene and the terrain disc did not draw in the real editor
    /// (water and trees rendered, land did not), so the terrain no
    /// longer depends on it. Cull is off so winding can never hide
    /// the disc from above.
    /// </summary>
    public static Material TerrainMaterial(Texture2D texture)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader);
        mat.SetColor("_BaseColor", Color.white);
        if (texture != null) mat.SetTexture("_BaseMap", texture);
        mat.SetFloat("_Smoothness", 0.05f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Cull", 0f); // Cull Off
        return mat;
    }

    public static GameObject Part(GameObject parent, PrimitiveType type, Vector3 pos, Vector3 scale, Color color, string name)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        Renderer r = go.GetComponent<Renderer>();
        if (r != null) r.sharedMaterial = Get(color);
        Collider c = go.GetComponent<Collider>();
        if (c != null) Object.Destroy(c); // harvest targets use one root collider
        return go;
    }


    // Displaced-icosahedron rock meshes, flat shaded, cached variants.
    // Competitor rocks (Genshin/Valheim) are faceted outcrops with a
    // real rock texture, never smooth spheres; displacement by
    // directional noise breaks the ball silhouette, flat shading
    // gives chiseled faces, spherical UVs carry the cliff texture.
    private static readonly Mesh[] RockVariants = new Mesh[6];

    public static Mesh RockMesh(int variant)
    {
        variant = ((variant % RockVariants.Length) + RockVariants.Length) % RockVariants.Length;
        if (RockVariants[variant] != null) return RockVariants[variant];

        // Icosahedron base, subdivided once (80 faces).
        float t = (1f + Mathf.Sqrt(5f)) / 2f;
        var baseVerts = new List<Vector3>();
        foreach (float a in new[] { -1f, 1f })
        foreach (float b in new[] { -1f, 1f })
        {
            baseVerts.Add(new Vector3(a, b * t, 0f).normalized);
            baseVerts.Add(new Vector3(0f, a, b * t).normalized);
            baseVerts.Add(new Vector3(b * t, 0f, a).normalized);
        }
        var faces = new List<int[]>();
        for (int i = 0; i < baseVerts.Count; i++)
        for (int j = i + 1; j < baseVerts.Count; j++)
        for (int k = j + 1; k < baseVerts.Count; k++)
        {
            // Icosahedron faces: triples at edge distance from each other.
            float d = Vector3.Distance(baseVerts[0], baseVerts[1]);
            if (Mathf.Abs(Vector3.Distance(baseVerts[i], baseVerts[j]) - d) > 0.01f) continue;
            if (Mathf.Abs(Vector3.Distance(baseVerts[j], baseVerts[k]) - d) > 0.01f) continue;
            if (Mathf.Abs(Vector3.Distance(baseVerts[i], baseVerts[k]) - d) > 0.01f) continue;
            Vector3 n = Vector3.Cross(baseVerts[j] - baseVerts[i],
                                      baseVerts[k] - baseVerts[i]);
            if (Vector3.Dot(n, baseVerts[i] + baseVerts[j] + baseVerts[k]) < 0f)
                faces.Add(new[] { i, k, j });
            else
                faces.Add(new[] { i, j, k });
        }

        float seed = variant * 37.7f + 11.3f;
        Vector3 Displace(Vector3 dir)
        {
            float n = Mathf.PerlinNoise(dir.x * 1.6f + seed, dir.y * 1.6f + dir.z * 1.3f + seed);
            float n2 = Mathf.PerlinNoise(dir.z * 3.1f + seed * 2f, dir.x * 3.1f + seed);
            float r = 0.5f * (0.78f + n * 0.38f + n2 * 0.16f);
            return dir * r;
        }

        var verts = new List<Vector3>();
        var uvs = new List<Vector2>();
        var tris = new List<int>();
        void AddFace(Vector3 a, Vector3 b, Vector3 c)
        {
            int start = verts.Count;
            foreach (Vector3 dir in new[] { a, b, c })
            {
                verts.Add(Displace(dir));
                uvs.Add(new Vector2(
                    Mathf.Atan2(dir.z, dir.x) / (Mathf.PI * 2f) + 0.5f,
                    Mathf.Asin(Mathf.Clamp(dir.y, -1f, 1f)) / Mathf.PI + 0.5f));
            }
            tris.Add(start); tris.Add(start + 1); tris.Add(start + 2);
        }
        foreach (int[] f in faces)
        {
            Vector3 a = baseVerts[f[0]], b = baseVerts[f[1]], c = baseVerts[f[2]];
            Vector3 ab = (a + b).normalized, bc = (b + c).normalized, ca = (c + a).normalized;
            AddFace(a, ab, ca);
            AddFace(ab, b, bc);
            AddFace(ca, bc, c);
            AddFace(ab, bc, ca);
        }

        Mesh mesh = new Mesh { name = "RockVariant" + variant };
        mesh.SetVertices(verts);
        mesh.SetUVs(0, uvs);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals(); // duplicated verts: flat facets
        mesh.RecalculateBounds();
        RockVariants[variant] = mesh;
        return mesh;
    }

    /// <summary>One textured faceted rock. Scale is full size in metres.</summary>
    public static GameObject Rock(GameObject parent, Vector3 pos, Vector3 scale,
        Color tint, string name, int variant)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        go.transform.localScale = scale;
        go.AddComponent<MeshFilter>().sharedMesh = RockMesh(variant);
        MeshRenderer r = go.AddComponent<MeshRenderer>();
        r.sharedMaterial = GroundTextures.RockMaterial(tint);
        r.receiveShadows = true;
        return go;
    }

    /// <summary>Procedural cone mesh (Unity has no cone primitive).</summary>
    public static GameObject Cone(GameObject parent, Vector3 pos, float radius, float height, Color color, string name, int segments = 10)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent.transform, false);
        go.transform.localPosition = pos;
        MeshFilter mf = go.AddComponent<MeshFilter>();
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = Get(color);
        mf.sharedMesh = ConeMesh(radius, height, segments);
        return go;
    }

    private static Mesh ConeMesh(float radius, float height, int segments)
    {
        var verts = new List<Vector3>();
        var tris = new List<int>();
        verts.Add(new Vector3(0f, height, 0f)); // apex 0
        verts.Add(Vector3.zero);                // base center 1
        for (int i = 0; i < segments; i++)
        {
            float a = (float)i / segments * Mathf.PI * 2f;
            verts.Add(new Vector3(Mathf.Cos(a) * radius, 0f, Mathf.Sin(a) * radius));
        }
        for (int i = 0; i < segments; i++)
        {
            int cur = 2 + i;
            int next = 2 + (i + 1) % segments;
            tris.Add(0); tris.Add(next); tris.Add(cur);       // side
            tris.Add(1); tris.Add(cur); tris.Add(next);       // base
        }
        Mesh mesh = new Mesh { name = "Cone" };
        mesh.SetVertices(verts);
        mesh.SetTriangles(tris, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }
}

public enum TreeSpecies { Maple, Birch, Pine, Oak, Palm }

public static class TreeFactory
{
    private static readonly Color BarkBrown = new Color(0.36f, 0.24f, 0.14f);
    private static readonly Color BirchBark = new Color(0.85f, 0.83f, 0.78f);
    private static readonly Color PineBark = new Color(0.30f, 0.19f, 0.11f);

    /// <summary>Creates a tree root object (no ResourceNode; caller adds it).</summary>
    public static GameObject CreateTree(TreeSpecies species, float scale = 1f)
    {
        GameObject root = new GameObject("Tree_" + species);
        root.transform.localScale = Vector3.one * scale;
        switch (species)
        {
            case TreeSpecies.Maple: BuildMaple(root); break;
            case TreeSpecies.Birch: BuildBirch(root); break;
            case TreeSpecies.Pine: BuildPine(root); break;
            case TreeSpecies.Oak: BuildOak(root); break;
            case TreeSpecies.Palm: BuildPalm(root); break;
        }
        CapsuleCollider col = root.AddComponent<CapsuleCollider>();
        col.center = new Vector3(0f, 1.6f, 0f);
        col.radius = 0.55f;
        col.height = 3.4f;
        return root;
    }

    private static void CanopyBlob(GameObject root, Vector3 pos, float size, Color color)
    {
        Color varied = Color.Lerp(color, color * 1.25f, Random.value);
        MatUtil.Part(root, PrimitiveType.Sphere, pos, Vector3.one * size, varied, "Canopy");
    }

    private static void BuildMaple(GameObject root)
    {
        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.2f, 0f), new Vector3(0.55f, 1.2f, 0.55f), BarkBrown, "Trunk");
        Color leaf = new Color(0.72f, 0.38f, 0.10f); // autumn maple
        CanopyBlob(root, new Vector3(0f, 3.1f, 0f), 2.3f, leaf);
        CanopyBlob(root, new Vector3(0.9f, 2.6f, 0.4f), 1.6f, leaf);
        CanopyBlob(root, new Vector3(-0.8f, 2.7f, -0.5f), 1.5f, leaf * 1.1f);
        CanopyBlob(root, new Vector3(0.1f, 3.9f, -0.2f), 1.3f, leaf * 0.9f);
    }

    private static void BuildBirch(GameObject root)
    {
        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.6f, 0f), new Vector3(0.34f, 1.6f, 0.34f), BirchBark, "Trunk");
        Color leaf = new Color(0.45f, 0.66f, 0.25f);
        CanopyBlob(root, new Vector3(0f, 3.9f, 0f), 1.7f, leaf);
        CanopyBlob(root, new Vector3(0.6f, 3.3f, 0.3f), 1.2f, leaf);
        CanopyBlob(root, new Vector3(-0.6f, 3.4f, -0.3f), 1.1f, leaf * 1.1f);
    }

    private static void BuildPine(GameObject root)
    {
        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.4f, 0f), new Vector3(0.42f, 1.4f, 0.42f), PineBark, "Trunk");
        Color needle = new Color(0.13f, 0.34f, 0.18f);
        MatUtil.Cone(root, new Vector3(0f, 1.9f, 0f), 1.9f, 2.2f, needle, "NeedlesLow");
        MatUtil.Cone(root, new Vector3(0f, 3.1f, 0f), 1.45f, 1.9f, needle * 1.12f, "NeedlesMid");
        MatUtil.Cone(root, new Vector3(0f, 4.2f, 0f), 0.95f, 1.6f, needle * 1.2f, "NeedlesTop");
    }

    private static void BuildOak(GameObject root)
    {
        MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0f, 1.0f, 0f), new Vector3(0.8f, 1.0f, 0.8f), BarkBrown * 0.9f, "Trunk");
        Color leaf = new Color(0.25f, 0.48f, 0.16f);
        CanopyBlob(root, new Vector3(0f, 3.0f, 0f), 2.8f, leaf);
        CanopyBlob(root, new Vector3(1.3f, 2.5f, 0.6f), 1.8f, leaf);
        CanopyBlob(root, new Vector3(-1.2f, 2.6f, -0.7f), 1.9f, leaf * 1.08f);
        CanopyBlob(root, new Vector3(-0.3f, 3.8f, 0.5f), 1.6f, leaf * 0.92f);
        CanopyBlob(root, new Vector3(0.7f, 3.6f, -0.9f), 1.4f, leaf);
    }

    private static void BuildPalm(GameObject root)
    {
        GameObject trunk = MatUtil.Part(root, PrimitiveType.Cylinder, new Vector3(0.25f, 1.7f, 0f), new Vector3(0.36f, 1.7f, 0.36f), new Color(0.55f, 0.42f, 0.25f), "Trunk");
        trunk.transform.localRotation = Quaternion.Euler(0f, 0f, -8f);
        Color frond = new Color(0.22f, 0.55f, 0.22f);
        for (int i = 0; i < 6; i++)
        {
            float a = (float)i / 6f * Mathf.PI * 2f;
            GameObject leaf = MatUtil.Part(root, PrimitiveType.Sphere,
                new Vector3(0.5f + Mathf.Cos(a) * 0.9f, 3.55f, Mathf.Sin(a) * 0.9f),
                new Vector3(2.0f, 0.16f, 0.55f), frond, "Frond");
            leaf.transform.localRotation = Quaternion.Euler(0f, -a * Mathf.Rad2Deg, 18f);
        }
    }

    public static GameObject CreateBush()
    {
        GameObject root = new GameObject("BerryBush");
        Color leaf = new Color(0.20f, 0.45f, 0.18f);
        CanopyBlob(root, new Vector3(0f, 0.55f, 0f), 1.1f, leaf);
        CanopyBlob(root, new Vector3(0.5f, 0.4f, 0.3f), 0.7f, leaf * 1.1f);
        Color berry = new Color(0.75f, 0.12f, 0.20f);
        for (int i = 0; i < 6; i++)
        {
            Vector3 p = Random.onUnitSphere;
            p.y = Mathf.Abs(p.y) * 0.6f + 0.35f;
            MatUtil.Part(root, PrimitiveType.Sphere, p * 0.62f, Vector3.one * 0.14f, berry, "Berry");
        }
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.5f, 0f);
        col.radius = 0.8f;
        return root;
    }

    /// <summary>One grass tuft: three crossed blades. Instanced in bulk by IslandGenerator.</summary>
    public static GameObject CreateGrassTuft()
    {
        GameObject root = new GameObject("GrassTuft");
        Color grass = Color.Lerp(new Color(0.25f, 0.46f, 0.17f), new Color(0.37f, 0.55f, 0.21f), Random.value);
        for (int i = 0; i < 3; i++)
        {
            GameObject blade = MatUtil.Cone(root, new Vector3((i - 1) * 0.14f, 0f, (i % 2) * 0.12f - 0.06f), 0.09f, Random.Range(0.45f, 0.75f), grass, "Blade", 5);
            blade.transform.localRotation = Quaternion.Euler(Random.Range(-9f, 9f), 0f, Random.Range(-9f, 9f));
        }
        SphereCollider col = root.AddComponent<SphereCollider>();
        col.center = new Vector3(0f, 0.3f, 0f);
        col.radius = 0.55f;
        return root;
    }
}
