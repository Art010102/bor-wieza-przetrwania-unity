using UnityEngine;

/// <summary>
/// Close top-down camera with a slight tilt (not strictly vertical), so the
/// hero is seen a little from behind. The yaw follows the player's facing
/// smoothly; PlayerController reads ActiveYaw for camera-relative movement.
/// Distance 12.5 world units at 54 degrees elevation: the 1.85-unit
/// hero fills about an eighth of the screen height (mobile framing),
/// while the lower tilt still shows incoming wolves with warning.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public Transform Target;
    public float Distance = 11f;
    [Tooltip("Elevation angle in degrees: 90 would be straight down, 54 gives the slight tilt.")]
    public float ElevationDegrees = 54f;
    public float YawFollowSpeed = 2.6f;
    public float PositionSmooth = 8f;

    public static float ActiveYaw { get; private set; }

    /// <summary>True on the main menu: slow cinematic orbit of the island.</summary>
    public static bool MenuMode { get; set; }

    private float _yaw;
    private float _menuAngle;
    private float _menuBlend;
    private Vector3 _orbitPos;
    private Vector3 _orbitLook;

    private void Start()
    {
        if (Target == null)
        {
            PlayerController p = FindAnyObjectByType<PlayerController>();
            if (p != null) Target = p.transform;
        }
        if (Target != null)
        {
            _yaw = Target.eulerAngles.y * Mathf.Deg2Rad;
            ActiveYaw = _yaw;
        }
    }

    private void LateUpdate()
    {
        // Menu backdrop: orbit the island slowly, hero idle in frame.
        // Blend factor eases between orbit pose and gameplay framing
        // so starting the game is one continuous camera move.
        _menuBlend = Mathf.MoveTowards(_menuBlend, MenuMode ? 1f : 0f,
            Time.unscaledDeltaTime / 1.6f);
        if (_menuBlend > 0.001f)
        {
            _menuAngle += Time.unscaledDeltaTime * 0.045f;
            float radius = 58f;
            Vector3 orbitPos = new Vector3(
                Mathf.Sin(_menuAngle) * radius, 30f,
                Mathf.Cos(_menuAngle) * radius);
            Vector3 look = new Vector3(0f, 2f, 0f);
            if (_menuBlend >= 0.999f)
            {
                transform.position = orbitPos;
                transform.LookAt(look);
                return;
            }
            // Partial blend falls through to gameplay pose below and
            // mixes the two poses at the end of LateUpdate.
            _orbitPos = orbitPos;
            _orbitLook = look;
        }
        if (Target == null) return;

        float targetYaw = Target.eulerAngles.y * Mathf.Deg2Rad;
        _yaw = Mathf.LerpAngle(_yaw * Mathf.Rad2Deg, targetYaw * Mathf.Rad2Deg, YawFollowSpeed * Time.deltaTime) * Mathf.Deg2Rad;
        ActiveYaw = _yaw;

        float elevation = ElevationDegrees * Mathf.Deg2Rad;
        Vector3 back = new Vector3(-Mathf.Sin(_yaw), 0f, -Mathf.Cos(_yaw));
        Vector3 offset = back * (Mathf.Cos(elevation) * Distance) + Vector3.up * (Mathf.Sin(elevation) * Distance);
        Vector3 desired = Target.position + offset + Vector3.up * 1.2f;
        // Never sink into a hill behind the hero.
        if (TerrainHeight.NormalizedT(desired.x, desired.z) < 1.1f)
            desired.y = Mathf.Max(desired.y,
                TerrainHeight.GroundHeight(desired.x, desired.z) + 2.2f);
        transform.position = Vector3.Lerp(transform.position, desired, PositionSmooth * Time.deltaTime);
        Vector3 lookTarget = Target.position + Vector3.up * 1.2f;
        if (_menuBlend > 0.001f)
        {
            float e = UiTween.EaseInOut(_menuBlend);
            transform.position = Vector3.Lerp(transform.position, _orbitPos, e);
            lookTarget = Vector3.Lerp(lookTarget, _orbitLook, e);
        }
        transform.LookAt(lookTarget);
    }
}
