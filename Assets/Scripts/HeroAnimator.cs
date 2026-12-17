using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Procedural hero animation. The viking GLB is rigged (68 joints:
/// upperarm/lowerarm/hand, thigh/calf/foot, spine, pelvis) but ships
/// NO embedded animation clips, and no Animator controller exists in
/// the project, so the hero stood in bind pose with arms sideways.
/// This component poses the rig in code every LateUpdate: arms hang
/// down at idle, walk cycle swings arms/legs opposite with bob and
/// forward lean synced to actual movement speed, and a chop arc
/// (windup overhead, fast strike, recover) synced to SwingAxe.
///
/// Method: snapshot rest local rotations, reset animated bones each
/// frame, then apply world-axis rotations (hero forward/right), so
/// rig local-axis conventions do not matter. The arm-down rotation
/// sign is self-calibrated at init by testing which sign lowers the
/// hand. The primitive fallback body (no GLB) gets leg/arm swing
/// through the same state machine.
/// </summary>
public class HeroAnimator : MonoBehaviour
{
    private Transform _upperArmL, _upperArmR, _lowerArmL, _lowerArmR;
    private Transform _thighL, _thighR, _calfL, _calfR, _spine;
    private Transform _glbRoot;
    private Vector3 _glbRestPos;
    private float _armDownSignL = 1f, _armDownSignR = -1f;
    private readonly Dictionary<Transform, Quaternion> _rest = new Dictionary<Transform, Quaternion>();

    // Primitive fallback parts.
    private Transform _primLegL, _primLegR, _primArmL, _primArmR;
    private readonly Dictionary<Transform, Quaternion> _primRest = new Dictionary<Transform, Quaternion>();

    private float _speed01;
    private float _walkWeight;
    private float _phase;
    private float _chopT = -1f; // <0 idle, 0..1 chopping
    private const float ChopDuration = 0.45f; // matches AxeCooldown

    public bool HasRig => _upperArmL != null && _upperArmR != null;

    /// <summary>Call after the GLB hero is spawned under the player root.</summary>
    public void InitGlb(Transform glbRoot)
    {
        _glbRoot = glbRoot;
        _glbRestPos = glbRoot.localPosition;
        _upperArmL = FindBone(glbRoot, "upperarm_l");
        _upperArmR = FindBone(glbRoot, "upperarm_r");
        _lowerArmL = FindBone(glbRoot, "lowerarm_l");
        _lowerArmR = FindBone(glbRoot, "lowerarm_r");
        _thighL = FindBone(glbRoot, "thigh_l");
        _thighR = FindBone(glbRoot, "thigh_r");
        _calfL = FindBone(glbRoot, "calf_l");
        _calfR = FindBone(glbRoot, "calf_r");
        _spine = FindBone(glbRoot, "spine_02");
        _rest.Clear();
        foreach (Transform bone in new[]
                 { _upperArmL, _upperArmR, _lowerArmL, _lowerArmR,
                   _thighL, _thighR, _calfL, _calfR, _spine })
        {
            if (bone != null) _rest[bone] = bone.localRotation;
        }
        _armDownSignL = CalibrateArmDown(_upperArmL, FindBone(glbRoot, "hand_l"));
        _armDownSignR = CalibrateArmDown(_upperArmR, FindBone(glbRoot, "hand_r"));
        string NameOf(Transform t) => t != null ? t.name : "MISSING";
        Debug.Log("Bor: hero rig " + (HasRig ? "found, procedural animation on" : "NOT found, hero stays in bind pose") +
                  ". Bones: " + NameOf(_upperArmL) + ", " + NameOf(_upperArmR) + ", " +
                  NameOf(_lowerArmL) + ", " + NameOf(_lowerArmR) + ", " +
                  NameOf(_thighL) + ", " + NameOf(_thighR) + ", " +
                  NameOf(_calfL) + ", " + NameOf(_calfR) + ", " + NameOf(_spine) +
                  ". Arm-down signs L/R " + _armDownSignL + "/" + _armDownSignR + ".");
    }

    /// <summary>Primitive fallback body parts (used when no GLB hero).</summary>
    public void InitPrimitive(Transform legL, Transform legR, Transform armL, Transform armR)
    {
        _primLegL = legL; _primLegR = legR; _primArmL = armL; _primArmR = armR;
        _primRest.Clear();
        foreach (Transform part in new[] { legL, legR, armL, armR })
            if (part != null) _primRest[part] = part.localRotation;
    }

    /// <summary>Actual movement speed as 0..1 of MoveSpeed, set every frame.</summary>
    public void SetMoveSpeed01(float value) => _speed01 = Mathf.Clamp01(value);

    public void TriggerChop() => _chopT = 0f;

    private static Transform FindBone(Transform root, string namePart)
    {
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLowerInvariant();
            if (n.Contains(namePart) && !n.Contains("twist") && !n.Contains("ik_"))
                return t;
        }
        return null;
    }

    private float CalibrateArmDown(Transform upperArm, Transform hand)
    {
        if (upperArm == null || hand == null) return 1f;
        ResetBones();
        float restY = hand.position.y;
        upperArm.Rotate(transform.forward, 70f, Space.World);
        float raised = hand.position.y;
        ResetBones();
        // Positive rotation must lower the hand; flip sign if it raised it.
        return raised < restY ? 1f : -1f;
    }

    private void ResetBones()
    {
        foreach (KeyValuePair<Transform, Quaternion> kv in _rest)
            if (kv.Key != null) kv.Key.localRotation = kv.Value;
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;
        _walkWeight = Mathf.MoveTowards(_walkWeight, _speed01, dt * 6f);
        // Stride phase synced to speed: full speed 6.5 u/s, stride
        // about 1.7 u, so about 1.9 cycles/s = 12 rad/s at speed01=1.
        _phase += dt * 12f * _speed01;
        if (_chopT >= 0f)
        {
            _chopT += dt / ChopDuration;
            if (_chopT >= 1f) _chopT = -1f;
        }

        if (HasRig) PoseRig();
        else PosePrimitive();
    }

    private void PoseRig()
    {
        ResetBones();
        Vector3 fwd = transform.forward;
        Vector3 right = transform.right;
        float swing = Mathf.Sin(_phase) * _walkWeight;
        float swingOpp = Mathf.Sin(_phase + Mathf.PI) * _walkWeight;
        float breathe = Mathf.Sin(Time.time * 1.6f) * (1f - _walkWeight);

        // Arms hang down (bind pose has them sideways), slight elbow bend.
        Rotate(_upperArmL, fwd, _armDownSignL * (72f + breathe * 2f));
        Rotate(_upperArmR, fwd, _armDownSignR * (72f + breathe * 2f));
        Rotate(_lowerArmL, right, -14f);
        Rotate(_lowerArmR, right, -14f);

        // Walk: arms swing opposite to same-side legs. Negative angle
        // around the hero's right axis swings a hanging limb forward.
        Rotate(_upperArmL, right, -30f * swingOpp);
        Rotate(_upperArmR, right, -30f * swing);
        Rotate(_thighL, right, -34f * swing);
        Rotate(_thighR, right, -34f * swingOpp);
        // Knees bend while the leg swings through.
        Rotate(_calfL, right, 38f * Mathf.Max(0f, -Mathf.Cos(_phase)) * _walkWeight);
        Rotate(_calfR, right, 38f * Mathf.Max(0f, Mathf.Cos(_phase)) * _walkWeight);

        // Spine: breathing at idle, forward lean while walking.
        if (_spine != null)
            Rotate(_spine, right, -(2f * breathe + 7f * _walkWeight));

        // Bob with the stride.
        if (_glbRoot != null)
            _glbRoot.localPosition = _glbRestPos +
                Vector3.up * (Mathf.Abs(Mathf.Sin(_phase)) * 0.07f * _walkWeight);

        if (_chopT >= 0f) PoseChop(fwd, right);
    }

    private void PoseChop(Vector3 fwd, Vector3 right)
    {
        // Windup 0..0.35: right arm up overhead and back, spine twists.
        // Strike 0.35..0.60: fast arc down in front. Recover to rest.
        float raise;
        if (_chopT < 0.35f)
        {
            float u = _chopT / 0.35f;
            raise = Mathf.SmoothStep(0f, 1f, u);
        }
        else if (_chopT < 0.60f)
        {
            float u = (_chopT - 0.35f) / 0.25f;
            raise = 1f - (u * u) * 1.45f; // overshoot below neutral at impact
        }
        else
        {
            float u = (_chopT - 0.60f) / 0.40f;
            raise = Mathf.Lerp(-0.45f, 0f, Mathf.SmoothStep(0f, 1f, u));
        }
        // Positive around right axis swings the hanging arm backward,
        // so raise>0 lifts it overhead behind; strike drives it down front.
        Rotate(_upperArmR, right, 135f * raise);
        Rotate(_lowerArmR, right, -35f * Mathf.Max(0f, raise));
        if (_spine != null)
        {
            Rotate(_spine, Vector3.up, -14f * raise);
            Rotate(_spine, right, 16f * Mathf.Max(0f, -raise));
        }
        // Left arm counterbalances slightly.
        Rotate(_upperArmL, fwd, _armDownSignL * 10f * Mathf.Max(0f, raise));
    }

    private void PosePrimitive()
    {
        foreach (KeyValuePair<Transform, Quaternion> kv in _primRest)
            if (kv.Key != null) kv.Key.localRotation = kv.Value;
        float swing = Mathf.Sin(_phase) * _walkWeight;
        if (_primLegL != null) _primLegL.Rotate(Vector3.right, -34f * swing, Space.Self);
        if (_primLegR != null) _primLegR.Rotate(Vector3.right, 34f * swing, Space.Self);
        if (_primArmL != null) _primArmL.Rotate(Vector3.right, 28f * swing, Space.Self);
        if (_primArmR != null)
        {
            float chop = 0f;
            if (_chopT >= 0f)
                chop = _chopT < 0.35f
                    ? Mathf.SmoothStep(0f, 1f, _chopT / 0.35f)
                    : 1f - Mathf.Clamp01((_chopT - 0.35f) / 0.4f) * 1.45f;
            _primArmR.Rotate(Vector3.right, -28f * swing + 120f * chop, Space.Self);
        }
    }

    private static void Rotate(Transform bone, Vector3 worldAxis, float degrees)
    {
        if (bone != null && Mathf.Abs(degrees) > 0.001f)
            bone.Rotate(worldAxis, degrees, Space.World);
    }
}
