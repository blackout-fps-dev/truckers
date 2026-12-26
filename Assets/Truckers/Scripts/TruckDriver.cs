using UnityEngine;

// The driver in the seat.
//
// Until now the cab was an empty photograph: a wheel that never turned and nobody sitting behind
// it. This drives a real rigged body (Mixamo skeleton, imported from glTF) into a seated pose and
// keeps both hands on the rim, so the wheel turns under hands that belong to a person.
//
// Nothing here assumes a bone axis convention. Every joint is aimed at a point in world space,
// so the same code works whatever rig the model carries.
public class TruckDriver : MonoBehaviour
{
    [Header("Bones")]
    public Transform hips;
    public Transform leftArm, leftForeArm, leftHand;
    public Transform rightArm, rightForeArm, rightHand;
    public Transform leftUpLeg, leftLeg, leftFoot;
    public Transform rightUpLeg, rightLeg, rightFoot;

    [Header("Wheel")]
    public Transform wheelPivot;
    public Transform leftGrip, rightGrip;   // on the rim, children of the wheel pivot
    public Transform[] leftFingers = new Transform[0];
    public Transform[] rightFingers = new Transform[0];

    [Header("Seated pose, metres")]
    public float thigh = 0.44f;
    public float shin = 0.46f;
    public float foot = 0.22f;
    public float kneeApart = 0.11f;

    [Header("Arms")]
    public float elbowOut = 0.30f;
    public float elbowDown = 0.24f;

    bool posed;

    void Start() { Pose(); }

    public void Pose()
    {
        if (hips == null) return;
        Vector3 f = transform.forward;
        Vector3 u = Vector3.up;
        Vector3 r = transform.right;
        Vector3 hip = hips.position;

        // thighs forward, shins down, feet flat on the floor in front of the seat
        Aim(leftUpLeg, hip + f * thigh + r * kneeApart + u * 0.03f);
        Aim(rightUpLeg, hip + f * thigh - r * kneeApart + u * 0.03f);
        Vector3 ankle = hip + f * (thigh + 0.05f) - u * shin;
        Aim(leftLeg, ankle + r * (kneeApart + 0.02f));
        Aim(rightLeg, ankle - r * (kneeApart + 0.02f));
        Aim(leftFoot, ankle + r * (kneeApart + 0.02f) + f * foot - u * 0.02f);
        Aim(rightFoot, ankle - r * (kneeApart + 0.02f) + f * foot - u * 0.02f);
        posed = true;
    }

    // the build script calls this in the editor so the saved scene already carries the pose:
    // a still never runs Start, and a T-posed driver in the first frame is worse than none
    public void SolveNow()
    {
        Pose();
        Arms();
    }

    void LateUpdate()
    {
        if (!posed) Pose();
        Arms();
    }

    void Arms()
    {
        if (leftGrip != null) Reach(leftArm, leftForeArm, leftHand, leftGrip, transform.right);
        if (rightGrip != null) Reach(rightArm, rightForeArm, rightHand, rightGrip, -transform.right);
    }

    // two-bone IK: put the wrist on the grip, elbow pushed out to the side and down
    void Reach(Transform upper, Transform lower, Transform hand, Transform grip, Vector3 poleSide)
    {
        if (upper == null || lower == null || hand == null) return;
        Vector3 target = grip.position;
        Vector3 a = upper.position;
        float l1 = Vector3.Distance(upper.position, lower.position);
        float l2 = Vector3.Distance(lower.position, hand.position);
        if (l1 < 0.01f || l2 < 0.01f) return;

        Vector3 toT = target - a;
        float d = Mathf.Clamp(toT.magnitude, 0.06f, l1 + l2 - 0.005f);
        Vector3 dir = toT.normalized;
        float cosA = Mathf.Clamp((l1 * l1 + d * d - l2 * l2) / (2f * l1 * d), -1f, 1f);
        float sinA = Mathf.Sqrt(Mathf.Max(0f, 1f - cosA * cosA));

        Vector3 pole = (poleSide + Vector3.down * (elbowDown / Mathf.Max(0.01f, elbowOut))).normalized;
        Vector3 perp = pole - dir * Vector3.Dot(pole, dir);
        if (perp.sqrMagnitude < 1e-5f) perp = Vector3.down;
        perp.Normalize();

        Vector3 elbow = a + dir * (cosA * l1) + perp * (sinA * l1);
        Aim(upper, elbow);
        Aim(lower, target);
        // the hand lies over the rim with the fingers pointing down its face, then each finger
        // curls toward the wheel's centre so the grip closes instead of the hand lying flat
        // fingers run down the face of the rim in the wheel's own frame, so the grip stays a grip
        // when the wheel is turned
        // world down, flattened into the rim's plane: the pivot's own up can end up flipped by
        // the plane fit, and then the fingers point at the sky
        Vector3 down = Vector3.down - grip.forward * Vector3.Dot(Vector3.down, grip.forward);
        if (down.sqrMagnitude < 1e-4f) down = Vector3.down;
        Aim(hand, hand.position + down.normalized * 0.12f - grip.forward * 0.02f);
        // roll the wrist so the palm turns onto the wheel instead of lying open under it
        Vector3 hub = wheelPivot != null ? wheelPivot.position : grip.position;
        Vector3 fwd = hand.forward;
        Vector3 toHub = Vector3.ProjectOnPlane(hub - hand.position, fwd);
        if (toHub.sqrMagnitude > 1e-5f)
        {
            Vector3 cur = Vector3.ProjectOnPlane(hand.up, fwd);
            if (cur.sqrMagnitude > 1e-5f)
            {
                float ang = Vector3.SignedAngle(cur.normalized, toHub.normalized, fwd);
                hand.rotation = Quaternion.AngleAxis(ang, fwd) * hand.rotation;
            }
        }
        Transform[] fingers = grip == leftGrip ? leftFingers : rightFingers;
        Curl(fingers, grip);
    }

    // fingers close around the rim: each joint leans a little further toward the wheel's hub
    void Curl(Transform[] roots, Transform grip)
    {
        if (roots == null || roots.Length == 0) return;
        Vector3 hub = wheelPivot != null ? wheelPivot.position : grip.position;
        for (int r = 0; r < roots.Length; r++)
        {
            Transform b = roots[r];
            for (int j = 0; j < 3 && b != null; j++)
            {
                Vector3 inward = (hub - b.position).normalized;
                Aim(b, b.position + inward * 0.035f - Vector3.up * 0.02f);
                b = b.childCount > 0 ? b.GetChild(0) : null;
            }
        }
    }

    void Aim(Transform bone, Vector3 target)
    {
        if (bone == null) return;
        Transform child = bone.childCount > 0 ? bone.GetChild(0) : null;
        Vector3 cur = child != null ? (child.position - bone.position) : bone.forward;
        Vector3 want = target - bone.position;
        if (cur.sqrMagnitude < 1e-8f || want.sqrMagnitude < 1e-6f) return;
        bone.rotation = Quaternion.FromToRotation(cur.normalized, want.normalized) * bone.rotation;
    }
}
