using UnityEngine;

/// <summary>
/// Real CC0 ground textures (Poly Haven), downloaded once by
/// BorAutoFetch into Assets/Resources/Textures and loaded here via
/// Resources, so they work in the editor and in builds made after
/// the first editor open. Until they arrive, callers fall back to
/// the baked tint texture; nothing breaks without them.
///
/// Grass: "Leafy Grass" by Charlotte Baglioni, Poly Haven, CC0.
/// Sand:  "Coast Sand 01" by Rob Tuytel, Poly Haven, CC0.
/// Source pages and licence: see CREDITS.md.
/// </summary>
public static class GroundTextures
{
    private static bool _loaded;
    private static Texture2D _grassDiffuse;
    private static Texture2D _grassNormal;
    private static Texture2D _sandDiffuse;
    private static Texture2D _sandNormal;

    public static Texture2D GrassDiffuse { get { Load(); return _grassDiffuse; } }
    public static Texture2D GrassNormal { get { Load(); return _grassNormal; } }
    public static Texture2D SandDiffuse { get { Load(); return _sandDiffuse; } }
    public static Texture2D SandNormal { get { Load(); return _sandNormal; } }

    /// <summary>True when both diffuse maps are present.</summary>
    public static bool Available
    {
        get { Load(); return _grassDiffuse != null && _sandDiffuse != null; }
    }

    private static void Load()
    {
        if (_loaded) return;
        _loaded = true;
        _grassDiffuse = Resources.Load<Texture2D>("Textures/leafy_grass_diff_1k");
        _grassNormal = Resources.Load<Texture2D>("Textures/leafy_grass_nor_gl_1k");
        _sandDiffuse = Resources.Load<Texture2D>("Textures/coast_sand_01_diff_1k");
        _sandNormal = Resources.Load<Texture2D>("Textures/coast_sand_01_nor_gl_1k");
        foreach (Texture2D tex in new[] { _grassDiffuse, _grassNormal, _sandDiffuse, _sandNormal })
        {
            if (tex == null) continue;
            tex.wrapMode = TextureWrapMode.Repeat;
            tex.anisoLevel = 8;
        }
    }

    /// <summary>
    /// Stock URP Lit ground material over a downloaded diffuse (and
    /// normal when present). Cull is off so terrain winding can
    /// never hide the disc from above.
    /// </summary>
    public static Material GroundMaterial(Texture2D diffuse, Texture2D normal, Color tint)
    {
        Shader shader = Shader.Find("Universal Render Pipeline/Lit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        Material mat = new Material(shader);
        mat.SetColor("_BaseColor", tint);
        if (diffuse != null) mat.SetTexture("_BaseMap", diffuse);
        if (normal != null)
        {
            mat.SetTexture("_BumpMap", normal);
            mat.SetFloat("_BumpScale", 0.55f);
            mat.EnableKeyword("_NORMALMAP");
        }
        mat.SetFloat("_Smoothness", 0.04f);
        mat.SetFloat("_Metallic", 0f);
        mat.SetFloat("_Cull", 0f); // Cull Off
        return mat;
    }
}
