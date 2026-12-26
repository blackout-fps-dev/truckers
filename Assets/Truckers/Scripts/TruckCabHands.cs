using UnityEngine;

// The driver's hands on the wheel.
//
// The cab was a photograph of a driver's seat: nothing in it moved except the needles. A wheel
// that turns under a pair of hands is the cheapest thing that makes the cab feel occupied, so
// the hands are built as geometry (the build script makes them) and this component only turns
// the wheel's pivot, with the hands riding on it.
public class TruckCabHands : MonoBehaviour
{
    public TruckVehicle truck;
    public Transform wheelPivot;
    public float maxAngle = 115f;      // a truck wheel turns further than this, but a still has
                                       // to read: past 115 degrees the hands cover the cluster

    float shown = 999f;

    void Update()
    {
        if (truck == null) return;
        SetPose(truck.steer);
    }

    // steer is -1..1: positive is a right turn, which is clockwise from the driver's seat
    public void SetPose(float steer)
    {
        if (wheelPivot == null) return;
        float s = Mathf.Clamp(steer, -1f, 1f);
        if (Mathf.Abs(s - shown) < 0.0005f) return;
        shown = s;
        wheelPivot.localRotation = Quaternion.AngleAxis(s * maxAngle, Vector3.forward);
    }
}
