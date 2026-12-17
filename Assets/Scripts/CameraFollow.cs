using UnityEngine;

/// <summary>
/// Close top-down camera with a slight tilt (not strictly vertical), so the
/// hero is seen a little from behind. The yaw follows the player's facing
/// smoothly; PlayerController reads ActiveYaw for camera-relative movement.
/// Distance 26 world units is the Unity-scale equivalent of the web
/// version's close view after its 20 percent zoom-in.
/// </summary>
public class CameraFollow : MonoBehaviour
{
    public Transform Target;
    public float Distance = 26f;
    [Tooltip("Elevation angle in degrees: 90 would be straight down, 62 gives the slight tilt.")]
    public float ElevationDegrees = 62f;
    public float YawFollowSpeed = 2.6f;
    public float PositionSmooth = 8f;

    public static float ActiveYaw { get; private set; }

    private float _yaw;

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
        if (Target == null) return;

        float targetYaw = Target.eulerAngles.y * Mathf.Deg2Rad;
        _yaw = Mathf.LerpAngle(_yaw * Mathf.Rad2Deg, targetYaw * Mathf.Rad2Deg, YawFollowSpeed * Time.deltaTime) * Mathf.Deg2Rad;
        ActiveYaw = _yaw;

        float elevation = ElevationDegrees * Mathf.Deg2Rad;
        Vector3 back = new Vector3(-Mathf.Sin(_yaw), 0f, -Mathf.Cos(_yaw));
        Vector3 offset = back * (Mathf.Cos(elevation) * Distance) + Vector3.up * (Mathf.Sin(elevation) * Distance);
        Vector3 desired = Target.position + offset + Vector3.up * 1.2f;
        transform.position = Vector3.Lerp(transform.position, desired, PositionSmooth * Time.deltaTime);
        transform.LookAt(Target.position + Vector3.up * 1.2f);
    }
}
