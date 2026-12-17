using UnityEngine;

/// <summary>
/// Living main-menu backdrop: the real island (already built by the
/// preload, reused for gameplay, no double build) seen from a slow
/// cinematic orbit camera, warm drifting fireflies over the meadow.
/// CameraFollow owns the orbit pose while MenuMode is on and blends
/// into gameplay framing when the game starts.
/// </summary>
public class MenuBackdrop : MonoBehaviour
{
    private static MenuBackdrop _instance;
    private ParticleSystem _fireflies;

    public static MenuBackdrop Instance
    {
        get
        {
            if (_instance == null)
            {
                var go = new GameObject("MenuBackdrop");
                DontDestroyOnLoad(go);
                _instance = go.AddComponent<MenuBackdrop>();
            }
            return _instance;
        }
    }

    public void SetActive(bool active)
    {
        CameraFollow.MenuMode = active;
        if (active && _fireflies == null) BuildFireflies();
        if (_fireflies != null)
        {
            if (active) _fireflies.Play();
            else _fireflies.Stop();
            _fireflies.gameObject.SetActive(active);
        }
    }

    private void BuildFireflies()
    {
        var go = new GameObject("MenuFireflies");
        go.transform.SetParent(transform, false);
        go.transform.position = new Vector3(0f, 3f, 0f);
        _fireflies = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = _fireflies.main;
        main.loop = true;
        main.startLifetime = 7f;
        main.startSpeed = 0.55f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.34f);
        main.startColor = new Color(1f, 0.88f, 0.55f, 0.85f);
        main.maxParticles = 90;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.useUnscaledTime = true; // menu freezes gameplay time
        ParticleSystem.EmissionModule emission = _fireflies.emission;
        emission.rateOverTime = 13f;
        ParticleSystem.ShapeModule shape = _fireflies.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(70f, 7f, 70f);
        ParticleSystem.ColorOverLifetimeModule col = _fireflies.colorOverLifetime;
        col.enabled = true;
        var gradient = new Gradient();
        gradient.SetKeys(
            new[]
            {
                new GradientColorKey(new Color(1f, 0.88f, 0.55f), 0f),
                new GradientColorKey(new Color(1f, 0.88f, 0.55f), 1f)
            },
            new[]
            {
                new GradientAlphaKey(0f, 0f),
                new GradientAlphaKey(0.9f, 0.25f),
                new GradientAlphaKey(0.9f, 0.75f),
                new GradientAlphaKey(0f, 1f)
            });
        col.color = new ParticleSystem.MinMaxGradient(gradient);
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (shader == null) shader = Shader.Find("Universal Render Pipeline/Unlit");
        var mat = new Material(shader);
        mat.SetTexture("_BaseMap", UiFactory.Circle.texture);
        mat.SetColor("_BaseColor", Color.white);
        renderer.material = mat;
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
    }
}
