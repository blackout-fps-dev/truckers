using UnityEngine;

// Truck physics for build 1: heavy tractor + trailer, manual or automatic gearbox,
// engine rpm driving the sound and the gauges.
[RequireComponent(typeof(Rigidbody))]
public class TruckVehicle : MonoBehaviour
{
    [Header("Wheels")]
    public WheelCollider[] steerWheels;
    public WheelCollider[] driveWheels;
    // build 1 drives on a collider body, not on wheel colliders: on the device the wheel
    // colliders never made contact and the whole rig fell through the road
    public bool arcade = false;
    public Transform[] wheelVisuals;      // optional, spun to match
    public Rigidbody trailerBody;         // locked to the tractor by the coupling joint

    [Header("Engine")]
    public float idleRpm = 550f;
    public float maxRpm = 2200f;
    public float maxTorque = 2300f;
    public float finalDrive = 3.08f;
    // six forward gears and reverse, which is what the lever in the cab has gates for. The
    // spread is a loaded artic's: a crawler first and a direct top, so 90 km/h sits near
    // 1900 rpm instead of pegging the needle.
    public float[] gearRatios = { 9.0f, 6.4f, 4.6f, 3.3f, 2.3f, 1.28f };
    public bool automatic = false;
    public float shiftTime = 0.55f;

    [Header("Brakes and limits")]
    public float maxBrakeTorque = 3000f;
    public float handbrakeTorque = 7000f;
    public float engineBrakeTorque = 260f;
    public float maxSpeedKmh = 90f;
    public float fuelCapacity = 400f;

    // ---- state read by the gauges, the sound and the HUD ----
    public bool engineOn { get; private set; }
    public float engineRpm { get; private set; }
    public int gear { get; private set; }          // -1 reverse, 0 neutral, 1..12 forward
    public int gearCount { get { return gearRatios.Length; } }
    public float speedKmh { get; private set; }
    public float fuel { get; private set; }
    public float throttle { get; set; }
    public float brake { get; set; }
    public float steer { get; set; }
    public bool handbrake { get; set; }
    public float wheelSpin { get; private set; }   // 0..1 slip, for tyre sound
    public float engineTemp { get; private set; }  // degrees C, for the temperature gauge
    public float tripKm { get; private set; }      // distance since the engine was started

    Rigidbody rb;
    float shiftTimer;
    float rpmSmooth;

    // what the rigidbody is actually doing, for the device log
    public string BodyState()
    {
        if (rb == null) return "rb ?";
        Vector3 v = rb.linearVelocity;
        return "vel " + v.x.ToString("0.00") + "," + v.y.ToString("0.00") + "," + v.z.ToString("0.00")
            + " sleep " + (rb.IsSleeping() ? "1" : "0")
            + " kin " + (rb.isKinematic ? "1" : "0")
            + " con " + (int)rb.constraints
            + " pos " + rb.position.x.ToString("0.00") + "," + rb.position.z.ToString("0.00");
    }

    void Awake()
    {
        rb = GetComponent<Rigidbody>();
        fuel = fuelCapacity;
        engineRpm = 0f;
        gear = 0;
    }

    public void StartEngine()
    {
        if (engineOn) return;
        engineOn = true;
        engineRpm = idleRpm * 0.4f;
    }

    public void StopEngine()
    {
        engineOn = false;
        throttle = 0f;
    }

    public void ToggleEngine()
    {
        if (engineOn) StopEngine(); else StartEngine();
    }

    public void ShiftUp()
    {
        if (shiftTimer > 0f || !engineOn) return;
        if (gear < gearCount)
        {
            gear++;
            shiftTimer = shiftTime;
        }
    }

    public void ShiftDown()
    {
        if (shiftTimer > 0f || !engineOn) return;
        if (gear > -1)
        {
            gear--;
            shiftTimer = shiftTime;
        }
    }

    // the lever in the cab names its gate, so it sets the gear instead of stepping it
    public void SetGear(int g)
    {
        g = Mathf.Clamp(g, -1, gearCount);
        if (g == gear) return;
        gear = g;
        shiftTimer = shiftTime;
    }

    public void SetNeutral()
    {
        if (shiftTimer > 0f) return;
        gear = 0;
        shiftTimer = shiftTime * 0.5f;
    }

    float Ratio()
    {
        if (gear > 0) return gearRatios[Mathf.Clamp(gear - 1, 0, gearRatios.Length - 1)];
        if (gear < 0) return -12.5f;
        return 0f;
    }

    void FixedUpdate()
    {
        float dt = Time.fixedDeltaTime;
        Vector3 v = rb.linearVelocity;
        speedKmh = v.magnitude * 3.6f;

        if (shiftTimer > 0f) shiftTimer -= dt;

        // ---- engine rpm ----
        float wheelRpm = 0f;
        if (driveWheels != null && driveWheels.Length > 0 && driveWheels[0] != null)
            wheelRpm = Mathf.Abs(driveWheels[0].rpm);
        else
            // the collider body has no wheel colliders to read, so the engine revs off the road
            // speed: without this the rpm sat at 798 forever and the torque curve stayed at half
            wheelRpm = Mathf.Abs(speedKmh) / 3.6f / 0.5f * 9.5493f;

        float ratio = Ratio();
        float geared = Mathf.Abs(wheelRpm) * Mathf.Abs(ratio) * finalDrive;
        float target;
        if (!engineOn)
            target = 0f;
        else if (shiftTimer > 0f)
            target = idleRpm;
        else if (Mathf.Abs(ratio) < 0.01f)
            target = idleRpm + throttle * (maxRpm - idleRpm) * 0.85f;
        else
            target = Mathf.Max(idleRpm + throttle * (maxRpm - idleRpm) * 0.15f, geared);

        engineRpm = Mathf.MoveTowards(engineRpm, target, dt * 2600f);
        engineRpm = Mathf.Clamp(engineRpm, engineOn ? idleRpm * 0.75f : 0f, maxRpm * 1.06f);
        rpmSmooth = Mathf.Lerp(rpmSmooth, engineRpm, 1f - Mathf.Exp(-8f * dt));

        // ---- automatic gearbox ----
        if (engineOn && automatic && shiftTimer <= 0f)
        {
            // build 58 sat in neutral with the throttle down because this block only ran for
            // gear > 0: an automatic box has to pull away out of N on its own
            if (gear == 0 && throttle > 0.05f) { gear = 1; shiftTimer = shiftTime; }
            else if (gear > 0)
            {
                float shiftUpRpm = maxRpm * 0.86f, shiftDownRpm = maxRpm * 0.42f;
                if (rpmSmooth > shiftUpRpm && gear < gearCount) { gear++; shiftTimer = shiftTime; }
                else if (rpmSmooth < shiftDownRpm && gear > 1) { gear--; shiftTimer = shiftTime; }
            }
        }

        // ---- torque ----
        float t = Mathf.InverseLerp(idleRpm, maxRpm, rpmSmooth);
        float curve = Mathf.Clamp01(1.1f - Mathf.Abs(t - 0.55f) * 1.5f);
        float engineTorque = engineOn ? maxTorque * curve * throttle : 0f;
        float total = engineTorque * ratio * finalDrive * 0.92f;
        float perWheel = 0f;
        if (driveWheels != null && driveWheels.Length > 0)
            perWheel = Mathf.Clamp(total / driveWheels.Length, -9000f, 9000f);

        // speed clamp
        if (speedKmh > maxSpeedKmh && throttle > 0f) perWheel = 0f;

        if (driveWheels != null)
        {
            for (int i = 0; i < driveWheels.Length; i++)
            {
                if (driveWheels[i] == null) continue;
                driveWheels[i].motorTorque = perWheel;
            }
        }

        // ---- brakes ----
        float brakeT = brake * maxBrakeTorque;
        if (engineOn && throttle < 0.02f && gear != 0 && speedKmh > 3f)
            brakeT += engineBrakeTorque;

        if (driveWheels != null)
            for (int i = 0; i < driveWheels.Length; i++)
                if (driveWheels[i] != null)
                    driveWheels[i].brakeTorque = brakeT + (handbrake ? handbrakeTorque : 0f);

        if (steerWheels != null)
            for (int i = 0; i < steerWheels.Length; i++)
                if (steerWheels[i] != null)
                    steerWheels[i].brakeTorque = brakeT;

        // ---- steering, less lock the faster you go ----
        float lockDeg = Mathf.Lerp(34f, 9f, Mathf.Clamp01(speedKmh / 70f));
        if (steerWheels != null)
            for (int i = 0; i < steerWheels.Length; i++)
                if (steerWheels[i] != null)
                    steerWheels[i].steerAngle = steer * lockDeg;

        // ---- arcade drive on the collider body ----
        if (arcade)
        {
            float fwd = Vector3.Dot(v, transform.forward);
            float accel = 0f;
            if (engineOn && gear != 0 && shiftTimer <= 0f)
                // a loaded artic pulls about 1 m/s2: 0 to 50 km/h in roughly 13 seconds
                accel = throttle * (gear < 0 ? -1.0f : 1.15f) * Mathf.Clamp01(engineTorque / Mathf.Max(1f, maxTorque));
            // brakes only slow a rolling truck: at rest they must not push it backwards
            bool rollingEnough = Mathf.Abs(fwd) > 0.25f;
            if (brake > 0.05f) accel = rollingEnough ? -Mathf.Sign(fwd) * 3.5f * brake : 0f;
            if (handbrake) accel = rollingEnough ? -Mathf.Sign(fwd) * 2.0f : 0f;

            bool speeding = Mathf.Abs(fwd) > maxSpeedKmh / 3.6f && Mathf.Sign(accel) == Mathf.Sign(fwd);
            if (!speeding && Mathf.Abs(accel) > 0.001f)
            {
                // The body is a box sliding on the road physics material. Static friction there is
                // mu * g, about 2 m/s2 at the 0.21 combined value, which is more than an honest
                // loaded truck's 1.15 m/s2 drive, so a force push sits still forever. Drive the
                // velocity instead, at the same honest rate.
                // a body that has gone to sleep ignores a velocity assignment: wake it first
                if (rb.IsSleeping()) rb.WakeUp();
                float next = fwd + accel * dt;
                Vector3 push = transform.forward * (next - fwd);
                rb.linearVelocity += push;
                // the coupling joint locks x, y and z, so the trailer has to be moved with the
                // tractor; pushing one body only lets the joint cancel the drive
                if (trailerBody != null && !trailerBody.isKinematic)
                {
                    if (trailerBody.IsSleeping()) trailerBody.WakeUp();
                    trailerBody.linearVelocity += push;
                }
            }

            // grip: take the sideways slide out, so it tracks instead of drifting
            Vector3 lateral = Vector3.Dot(rb.linearVelocity, transform.right) * transform.right;
            rb.AddForce(-lateral * rb.mass * 3.0f, ForceMode.Force);

            // steering turns the body, scaled by how fast it is actually rolling
            float rolling = Mathf.Clamp01(Mathf.Abs(fwd) / 4f);
            float yaw = steer * lockDeg * 0.55f * rolling * Mathf.Sign(fwd >= 0f ? 1f : -1f) * dt;
            if (Mathf.Abs(fwd) > 0.3f)
                rb.MoveRotation(rb.rotation * Quaternion.Euler(0f, yaw, 0f));

            speedKmh = Mathf.Abs(fwd) * 3.6f;
            wheelSpin = Mathf.Clamp01(Mathf.Abs(throttle) * (1f - rolling) * 0.8f);
        }

        // ---- keep it from tipping ----
        Vector3 up = transform.up;
        if (Vector3.Dot(up, Vector3.up) < 0.92f)
        {
            rb.AddTorque(Vector3.up * 0f);
            Vector3 axis = Vector3.Cross(up, Vector3.up);
            rb.AddTorque(axis * 22000f * Mathf.Clamp01(1f - Vector3.Dot(up, Vector3.up)));
        }
        rb.angularDrag = 2.5f;

        // ---- fuel and slip ----
        if (engineOn)
        {
            // about 0.7 l/s at full load: a 400 l tank is roughly ten minutes of driving
            float burn = (0.08f + throttle * 0.6f) * dt;
            fuel = Mathf.Max(0f, fuel - burn);
            if (fuel <= 0f) StopEngine();
        }

        // ---- coolant temperature and the trip meter ----
        float load = maxTorque > 0f ? Mathf.Clamp01(engineTorque / maxTorque) : 0f;
        float warm = engineOn ? 78f + 24f * load + 8f * Mathf.Clamp01(speedKmh / Mathf.Max(1f, maxSpeedKmh)) : 30f;
        engineTemp = Mathf.MoveTowards(engineTemp, warm, dt * (engineOn ? 5f : 1.4f));
        tripKm += Mathf.Abs(speedKmh) * dt / 3600f;

        if (driveWheels != null && driveWheels.Length > 0 && driveWheels[0] != null)
        {
            float expected = speedKmh / 3.6f / Mathf.Max(0.1f, driveWheels[0].radius) * 9.5493f;
            float slip = Mathf.Abs(Mathf.Abs(driveWheels[0].rpm) - expected);
            wheelSpin = Mathf.Clamp01(slip / 60f);
        }

        // ---- wheel visuals ----
        if (wheelVisuals != null && driveWheels != null && driveWheels.Length > 0 && driveWheels[0] != null)
        {
            float deg = driveWheels[0].rpm * 6f * dt;
            for (int i = 0; i < wheelVisuals.Length; i++)
                if (wheelVisuals[i] != null)
                    wheelVisuals[i].Rotate(Vector3.right, -deg, Space.Self);
        }
    }
}
