using UnityEngine;

// The instrument cluster as real geometry: a panel, two dial faces, tick marks and two needles.
// No Canvas anywhere, so it depth-tests against the cab, the wheel rim occludes it where the rim
// really is, and it cannot fail the way a world-space canvas did.
public class TruckCluster3D : MonoBehaviour
{
    public TruckVehicle truck;
    public Transform eye;

    public float reach = 0.55f;      // metres in front of the driver's eye
    public float drop = 0.17f;       // metres below the eye: seen through the top of the wheel
    public float width = 0.34f;      // real cluster width
    public float height = 0.19f;

    Transform root, speedNeedle, rpmNeedle;
    Material panelMat, faceMat, tickMat, speedMat, rpmMat;

    void Start() { Build(); }

    public void Build()
    {
        if (root != null) return;
        if (eye == null) return;

        Vector3 pos = eye.position + eye.forward * reach - eye.up * drop;
        Quaternion rot = Quaternion.LookRotation((eye.position - pos).normalized, Vector3.up);

        GameObject go = new GameObject("Cluster3D");
        go.transform.SetParent(transform, false);
        go.transform.SetPositionAndRotation(pos, rot);
        root = go.transform;

        panelMat = Mat("ClusterPanel", new Color(0.035f, 0.035f, 0.04f));
        faceMat = Mat("ClusterFace", new Color(0.02f, 0.02f, 0.025f));
        tickMat = Mat("ClusterTick", new Color(0.85f, 0.87f, 0.9f));
        speedMat = Mat("ClusterSpeedNeedle", new Color(1f, 0.82f, 0.2f));
        rpmMat = Mat("ClusterRpmNeedle", new Color(1f, 0.3f, 0.22f));

        Quad(root, "panel", Vector2.zero, new Vector2(width, height), panelMat, 0f);
        speedNeedle = Dial(new Vector2(-width * 0.23f, -height * 0.02f), height * 0.40f, speedMat);
        rpmNeedle = Dial(new Vector2(width * 0.23f, -height * 0.02f), height * 0.40f, rpmMat);
        Debug.Log("TRUCKERS: cluster3d at " + pos + " size " + width + "x" + height);
    }

    Transform Dial(Vector2 centre, float radius, Material needleMat)
    {
        Disc(root, "face", centre, radius, faceMat);
        for (int i = 0; i < 12; i++)
        {
            float a = Mathf.Lerp(135f, -135f, i / 11f) * Mathf.Deg2Rad;
            Vector2 p = centre + new Vector2(Mathf.Sin(a), Mathf.Cos(a)) * radius * 0.82f;
            Quad(root, "tick", p, new Vector2(radius * 0.05f, radius * 0.16f), tickMat, -a * Mathf.Rad2Deg);
        }
        GameObject n = Quad(root, "needle", centre, new Vector2(radius * 0.07f, radius * 0.78f), needleMat, 0f);
        n.transform.localPosition = new Vector3(centre.x, centre.y + radius * 0.32f, -0.002f);
        GameObject pivot = new GameObject("needlePivot");
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = new Vector3(centre.x, centre.y, -0.002f);
        n.transform.SetParent(pivot.transform, false);
        n.transform.localPosition = new Vector3(0f, radius * 0.32f, 0f);
        return pivot.transform;
    }

    // a two-sided quad: the winding cannot hide it, which is what happened to every canvas
    // attempt and would happen to a one-sided primitive too
    static Mesh QuadMesh(float w, float h)
    {
        Mesh m = new Mesh();
        float x = w * 0.5f, y = h * 0.5f;
        m.vertices = new Vector3[] { new Vector3(-x, -y, 0f), new Vector3(x, -y, 0f), new Vector3(x, y, 0f), new Vector3(-x, y, 0f) };
        m.uv = new Vector2[] { new Vector2(0f, 0f), new Vector2(1f, 0f), new Vector2(1f, 1f), new Vector2(0f, 1f) };
        m.triangles = new int[] { 0, 1, 2, 0, 2, 3, 0, 2, 1, 0, 3, 2 };
        m.RecalculateNormals();
        return m;
    }

    GameObject Quad(Transform parent, string name, Vector2 centre, Vector2 size, Material mat, float angleDeg)
    {
        GameObject q = new GameObject(name);
        q.transform.SetParent(parent, false);
        q.transform.localPosition = new Vector3(centre.x, centre.y, 0f);
        q.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        q.AddComponent<MeshFilter>().sharedMesh = QuadMesh(size.x, size.y);
        MeshRenderer mr = q.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return q;
    }

    void Disc(Transform parent, string name, Vector2 centre, float radius, Material mat)
    {
        const int seg = 32;
        Vector3[] v = new Vector3[seg + 1];
        int[] t = new int[seg * 3];
        // two-sided: the disc is visible from either side
        v[0] = Vector3.zero;
        for (int i = 0; i < seg; i++)
        {
            float a = (i / (float)seg) * Mathf.PI * 2f;
            v[i + 1] = new Vector3(Mathf.Cos(a) * radius, Mathf.Sin(a) * radius, 0f);
        }
        int[] tt = new int[seg * 6];
        for (int i = 0; i < seg; i++)
        {
            int a = i + 1, b = (i + 1) % seg + 1;
            t[i * 3] = 0; t[i * 3 + 1] = a; t[i * 3 + 2] = b;
            tt[i * 6] = 0; tt[i * 6 + 1] = b; tt[i * 6 + 2] = a;
        }
        int[] both = new int[t.Length + tt.Length];
        System.Array.Copy(t, both, t.Length);
        System.Array.Copy(tt, 0, both, t.Length, tt.Length);
        t = both;
        Mesh m = new Mesh();
        m.vertices = v;
        m.triangles = t;
        m.RecalculateNormals();
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(centre.x, centre.y, 0.001f);
        go.AddComponent<MeshFilter>().sharedMesh = m;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    static Material Mat(string name, Color c)
    {
        // unlit: a cab at night has no light to spare, and an unlit face reads like a backlit dial
        Shader s = Shader.Find("Unlit/Color");
        if (s == null) s = Shader.Find("Standard");
        if (s == null) s = Shader.Find("Legacy Shaders/Diffuse");
        Material m = new Material(s);
        m.name = name;
        m.color = c;
        if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", 0.15f);
        if (m.HasProperty("_Metallic")) m.SetFloat("_Metallic", 0f);
        return m;
    }

    void Update()
    {
        if (truck == null || speedNeedle == null) return;
        speedNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(135f, -135f, Mathf.Clamp01(truck.speedKmh / 120f)));
        rpmNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(135f, -135f, Mathf.Clamp01(truck.engineRpm / 2400f)));
    }
}
