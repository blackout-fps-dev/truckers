using UnityEngine;

// Logs what the build is actually drawing and what the physics is doing, so the CI
// emulator run can report real numbers instead of guesses.
public class TruckStats : MonoBehaviour
{
    public Transform root;
    public Transform trailer;
    public TruckVehicle vehicle;

    float acc;
    int frames;
    float clock;
    float fastAcc;
    int logged;

    void Start()
    {
        int tris = 0, meshes = 0, mats = 0;
        MeshRenderer[] rs = Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None);
        foreach (MeshRenderer r in rs)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Mesh m = mf.sharedMesh;
            tris += m.triangles.Length / 3;
            meshes++;
            mats += r.sharedMaterials.Length;
        }
        int truckTris = 0, truckMeshes = 0;
        if (root != null)
        {
            foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
            {
                MeshFilter mf = r.GetComponent<MeshFilter>();
                if (mf == null || mf.sharedMesh == null) continue;
                truckTris += mf.sharedMesh.triangles.Length / 3;
                truckMeshes++;
            }
        }
        Debug.Log("TRUCKERS: scene triangles " + tris + " meshes " + meshes + " material slots " + mats
            + " | truck triangles " + truckTris + " meshes " + truckMeshes + " | fps target " + Application.targetFrameRate
            + " | screen " + Screen.width + "x" + Screen.height);

        // is there anything under the truck at all?
        Vector3 from = root != null ? root.position + Vector3.up * 20f : Vector3.up * 20f;
        RaycastHit hit;
        bool ok = Physics.Raycast(from, Vector3.down, out hit, 60f);
        Debug.Log("TRUCKERS: ground under the truck " + (ok ? hit.collider.name + " at y " + hit.point.y.ToString("0.000") : "NOTHING")
            + " | truck y " + (root != null ? root.position.y.ToString("0.000") : "?")
            + " | gravity " + Physics.gravity.y);
    }

    void Update()
    {
        acc += Time.unscaledDeltaTime;
        frames++;
        clock += Time.unscaledDeltaTime;
        if (acc >= 5f)
        {
            float fps = frames / acc;
            Rigidbody rb = root != null ? root.GetComponent<Rigidbody>() : null;
            string speed = rb != null ? (rb.velocity.magnitude * 3.6f).ToString("0.0") : "?";
            Debug.Log("TRUCKERS: fps " + fps.ToString("0.0") + " | truck y " + (root != null ? root.position.y.ToString("0.00") : "?")
                + " | trailer y " + (trailer != null ? trailer.position.y.ToString("0.00") : "?")
                + " | speed kmh " + speed + " | t " + clock.ToString("0.0") + Drive());
            acc = 0f;
            frames = 0;
            logged++;
        }

        // a short press has to show up too: log every half second while a pedal is down
        fastAcc += Time.unscaledDeltaTime;
        if (vehicle != null && fastAcc >= 0.5f && (vehicle.throttle > 0.01f || vehicle.brake > 0.01f || vehicle.handbrake))
        {
            Debug.Log("TRUCKERS: drive speed kmh " + vehicle.speedKmh.ToString("0.0") + Drive() + " | t " + clock.ToString("0.0"));
            fastAcc = 0f;
        }
    }

    string Drive()
    {
        if (vehicle == null) return " | vehicle ?";
        return " | thr " + vehicle.throttle.ToString("0.00")
            + " brk " + vehicle.brake.ToString("0.00")
            + " hbk " + (vehicle.handbrake ? "1" : "0")
            + " gear " + vehicle.gear
            + " eng " + (vehicle.engineOn ? "1" : "0")
            + " rpm " + vehicle.engineRpm.ToString("0")
            + " | " + vehicle.BodyState();
    }
}
