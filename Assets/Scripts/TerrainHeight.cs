using UnityEngine;

/// <summary>
/// Single deterministic ground-height function for the main island.
/// Every system that places or moves anything on the island (terrain
/// mesh, trees, rocks, grass, buildings, hero, wolves, camera) reads
/// height from here, so the relief can never disagree with gameplay.
///
/// Shape, inside out:
/// - Spawn clearing: relief flattened to zero within 8 m of centre,
///   fading in by 22 m, so early building stays on near-flat ground.
/// - Rolling hills: two Perlin octaves, 0 to about 1.25 m.
/// - Five distinct hill bumps, 2.0 to 2.8 m.
/// - Three small rocky mountains toward the edges, 5.6 to 7.6 m.
/// - Beach preserved: relief fades out between t=0.70 and t=0.86
///   (t = normalized shoreline radius), then the original profile
///   takes over: plateau 0.02, slope from t=0.86 to seabed -1.8,
///   waterline at y=-0.70 crossing near t=0.92, exactly as before.
/// Relief is never negative inland, so no inland ponds below water.
/// </summary>
public static class TerrainHeight
{
    public const float IslandRadius = 88f;
    public const float PlateauHeight = 0.02f;
    public const float SeabedHeight = -1.8f;
    public const float WaterLevel = -0.70f;

    // x, z, height, radius. Mountains first, then hill bumps.
    private static readonly float[,] Peaks =
    {
        { -44f, -34f, 6.8f, 17f },
        {  36f, -40f, 7.6f, 19f },
        { -48f,  24f, 5.6f, 15f },
    };

    private static readonly float[,] Hills =
    {
        {  26f,  30f, 2.6f, 14f },
        { -24f,  44f, 2.2f, 12f },
        {  38f,  18f, 2.4f, 13f },
        { -38f,  -8f, 2.0f, 11f },
        {   8f, -34f, 2.8f, 15f },
    };

    /// <summary>Mountain peak centres/heights, for rock outcrops.</summary>
    public static int PeakCount => Peaks.GetLength(0);
    public static Vector3 PeakAt(int i) =>
        new Vector3(Peaks[i, 0], Peaks[i, 2], Peaks[i, 1]);

    /// <summary>Uneven shoreline: bays and capes, as in the web version.</summary>
    public static float ShorelineFactor(float angle)
    {
        return 1f
            + 0.075f * Mathf.Sin(angle * 3f + 1.3f)
            + 0.055f * Mathf.Sin(angle * 5f + 4.1f)
            + 0.038f * Mathf.Sin(angle * 8f + 0.6f)
            + 0.026f * Mathf.Sin(angle * 13f + 2.9f);
    }

    /// <summary>Normalized shoreline radius t at a world XZ point.</summary>
    public static float NormalizedT(float x, float z)
    {
        float angle = Mathf.Atan2(z, x);
        float r = Mathf.Sqrt(x * x + z * z);
        return r / (IslandRadius * ShorelineFactor(angle));
    }

    /// <summary>Original flat profile: plateau, beach slope, seabed.</summary>
    public static float BaseProfile(float t)
    {
        float s = Mathf.Clamp01((t - 0.86f) / 0.14f);
        s = s * s * (3f - 2f * s);
        return Mathf.Lerp(PlateauHeight, SeabedHeight, s);
    }

    private static float Smooth01(float edge0, float edge1, float x)
    {
        float s = Mathf.Clamp01((x - edge0) / (edge1 - edge0));
        return s * s * (3f - 2f * s);
    }

    private static float Bump(float x, float z, float cx, float cz,
        float height, float radius)
    {
        float dx = x - cx;
        float dz = z - cz;
        float d2 = (dx * dx + dz * dz) / (radius * radius);
        if (d2 >= 1f) return 0f;
        // Smooth cosine dome: flat-ish summit, soft foot.
        float dome = 0.5f + 0.5f * Mathf.Cos(Mathf.Sqrt(d2) * Mathf.PI);
        return height * dome * dome;
    }

    /// <summary>Relief above the plateau at a world XZ point.</summary>
    public static float Relief(float x, float z)
    {
        float r = Mathf.Sqrt(x * x + z * z);
        float flatten = Smooth01(8f, 22f, r);          // spawn clearing
        float beachFade = 1f - Smooth01(0.70f, 0.86f, NormalizedT(x, z));
        float mask = flatten * beachFade;
        if (mask <= 0f) return 0f;

        float rolling =
            Mathf.PerlinNoise(x * 0.018f + 31f, z * 0.018f + 7f) * 0.9f +
            Mathf.PerlinNoise(x * 0.055f + 3f, z * 0.055f + 19f) * 0.35f;

        float bumps = 0f;
        for (int i = 0; i < Peaks.GetLength(0); i++)
        {
            float dome = Bump(x, z, Peaks[i, 0], Peaks[i, 1], Peaks[i, 2], Peaks[i, 3]);
            if (dome <= 0f) continue;
            // Ridge noise breaks the perfect cone/dome silhouette:
            // angular modulation plus a ridged-noise crest detail,
            // scaled by dome height so feet stay smooth.
            float shape = dome / Peaks[i, 2];
            float ang = Mathf.Atan2(z - Peaks[i, 1], x - Peaks[i, 0]);
            float spur = 0.84f + 0.32f * Mathf.PerlinNoise(
                Mathf.Cos(ang) * 1.7f + i * 13.1f, Mathf.Sin(ang) * 1.7f + i * 7.7f);
            float ridgeNoise = 1f - Mathf.Abs(
                Mathf.PerlinNoise(x * 0.045f + i * 29f, z * 0.045f + i * 17f) * 2f - 1f);
            bumps += dome * spur
                   + Peaks[i, 2] * 0.14f * ridgeNoise * ridgeNoise * shape * shape;
        }
        for (int i = 0; i < Hills.GetLength(0); i++)
            bumps += Bump(x, z, Hills[i, 0], Hills[i, 1], Hills[i, 2], Hills[i, 3]);

        return (rolling + bumps) * mask;
    }

    /// <summary>Ground height at a world XZ point on the main island.</summary>
    public static float GroundHeight(float x, float z)
    {
        return BaseProfile(NormalizedT(x, z)) + Relief(x, z);
    }

    public static float GroundHeight(Vector3 worldPos) =>
        GroundHeight(worldPos.x, worldPos.z);

    /// <summary>
    /// Height for movers that may leave the main island (hero, wolves,
    /// beasts): main-island relief inside t &lt; 1.02, otherwise the
    /// caller's current y (neighbour islands stay flat at y=0, boat
    /// and water heights are untouched).
    /// </summary>
    public static float SnapY(Vector3 worldPos)
    {
        return NormalizedT(worldPos.x, worldPos.z) < 1.02f
            ? GroundHeight(worldPos.x, worldPos.z)
            : worldPos.y;
    }

    /// <summary>Approximate slope (rise over run) at a world XZ point.</summary>
    public static float Slope(float x, float z)
    {
        const float e = 1.5f;
        float dx = GroundHeight(x + e, z) - GroundHeight(x - e, z);
        float dz = GroundHeight(x, z + e) - GroundHeight(x, z - e);
        return Mathf.Sqrt(dx * dx + dz * dz) / (2f * e);
    }
}
