using UnityEngine;

// The instrument cluster as real geometry, shaped like the opening it lives in rather than a
// rectangle stuck on the dash: a rounded binnacle sunk into a dark recess, a flared housing that
// leans forward over its edges, a metal bezel ring round each dial, printed dial faces with
// numbers and ticks, needles that turn, and a glass face with a reflection streak on it.
//
// No Canvas anywhere. A world-space canvas never rendered in this project at all.
public class TruckCluster3D : MonoBehaviour
{
    public TruckVehicle truck;
    public Transform eye;

    public float reach = 0.565f;      // metres in front of the driver's eye
    public float drop = 0.196f;      // metres below the eye: seen through the top of the wheel
    public float width = 0.345f;      // real cluster width
    public float height = 0.20f;

    public Texture2D speedFace;      // printed dial faces, made by the build script
    public Texture2D rpmFace;
    public Texture2D glassTex;

    // layers, in metres toward the driver from the panel face
    const float FaceZ = 0.002f;
    const float BezelZ = 0.004f;
    const float TickZ = 0.005f;
    const float NeedleZ = 0.007f;
    const float GlassZ = 0.012f;

    Transform root, speedNeedle, rpmNeedle;
    Material panelMat, faceSpeedMat, faceRpmMat, bezelMat, needleMat, rpmNeedleMat, glassMat;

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

        panelMat = Mat("ClusterPanel", new Color(0.035f, 0.036f, 0.04f));
        bezelMat = Mat("ClusterBezel", new Color(0.46f, 0.47f, 0.49f));
        needleMat = Mat("ClusterSpeedNeedle", new Color(1f, 0.80f, 0.15f));
        rpmNeedleMat = Mat("ClusterRpmNeedle", new Color(1f, 0.22f, 0.14f));
        faceSpeedMat = TexMat("ClusterSpeedFace", speedFace);
        faceRpmMat = TexMat("ClusterRpmFace", rpmFace);
        glassMat = GlassMat("ClusterGlass", glassTex);

        // ---- the recess the binnacle sits in, then the binnacle itself ----
        Shell("recess", new Vector2(width * 0.545f, height * 0.575f), -0.012f, 0.008f, Mat("ClusterRecess", new Color(0.008f, 0.008f, 0.01f)));
        Shell("panel", new Vector2(width * 0.5f, height * 0.5f), 0f, 0.022f, panelMat);
        Housing();

        // ---- the dials ----
        float r = height * 0.385f;
        // the cluster's +X is the driver's left, so the speedo goes at +X
        speedNeedle = Dial("speed", new Vector2(width * 0.225f, -height * 0.03f), r, faceSpeedMat, needleMat);
        rpmNeedle = Dial("rpm", new Vector2(-width * 0.225f, -height * 0.03f), r, faceRpmMat, rpmNeedleMat);

        // ---- the glass ----
        if (glassMat != null) Plate("glass", new Vector2(width * 0.455f, height * 0.45f), glassMat, GlassZ);

        Debug.Log("TRUCKERS: cluster3d at " + pos + " size " + width + "x" + height
            + " faces " + (speedFace != null ? "speed" : "none") + "/" + (rpmFace != null ? "rpm" : "none")
            + " glass " + (glassMat != null ? "yes" : "no"));
    }

    Transform Dial(string name, Vector2 centre, float radius, Material faceMat, Material needleMat)
    {
        Disc(root, name + "Face", centre, radius, faceMat, FaceZ);
        Ring(root, name + "Bezel", centre, radius * 1.03f, radius * 1.16f, bezelMat, BezelZ);
        Disc(root, name + "Hub", centre, radius * 0.10f, Mat("ClusterHub", new Color(0.12f, 0.12f, 0.13f)), TickZ);

        GameObject pivot = new GameObject(name + "Pivot");
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = new Vector3(centre.x, centre.y, NeedleZ);
        // rest position at the left of the dial, so a still that never runs Update still shows
        // the needles where a parked truck puts them
        pivot.transform.localRotation = Quaternion.Euler(0f, 0f, -135f);
        GameObject n = Quad(pivot.transform, name + "Needle", Vector2.zero,
            new Vector2(radius * 0.055f, radius * 0.78f), needleMat, 0f, 0f);
        n.transform.localPosition = new Vector3(0f, radius * 0.30f, 0f);
        return pivot.transform;
    }

    // ---- pieces ----------------------------------------------------------

    // a rounded (superellipse) plate with a side wall, so it reads as a solid shell with depth
    void Shell(string name, Vector2 half, float z, float depth, Material mat)
    {
        Vector2[] o = Superellipse(half.x, half.y, 56, 2.4f);
        int n = o.Length;
        Vector3[] v = new Vector3[n + 1];
        Vector2[] uv = new Vector2[n + 1];
        v[0] = new Vector3(0f, 0f, z);
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < n; i++)
        {
            v[i + 1] = new Vector3(o[i].x, o[i].y, z);
            uv[i + 1] = new Vector2(0.5f + o[i].x / (half.x * 2f), 0.5f + o[i].y / (half.y * 2f));
        }
        int[] tris = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            int a = i + 1, b = (i + 1) % n + 1;
            tris[i * 6] = 0; tris[i * 6 + 1] = a; tris[i * 6 + 2] = b;
            tris[i * 6 + 3] = 0; tris[i * 6 + 4] = b; tris[i * 6 + 5] = a;
        }
        Mesh m = new Mesh();
        m.name = name;
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        MakeMesh(name, root, m, mat, z);

        // the side wall, so the shell has a thickness you can see at an angle
        Vector3[] w = new Vector3[n * 2];
        int[] wt = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            w[i] = new Vector3(o[i].x, o[i].y, z);
            w[i + n] = new Vector3(o[i].x, o[i].y, z - depth);
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            wt[i * 6] = i; wt[i * 6 + 1] = j; wt[i * 6 + 2] = j + n;
            wt[i * 6 + 3] = i; wt[i * 6 + 4] = j + n; wt[i * 6 + 5] = i + n;
        }
        Mesh wm = new Mesh();
        wm.name = name + "Wall";
        wm.vertices = w;
        wm.triangles = wt;
        wm.RecalculateNormals();
        MakeMesh(name + "Wall", root, wm, mat, z);
    }

    // a flat rounded plate with planar uv, used for the glass
    void Plate(string name, Vector2 half, Material mat, float z)
    {
        Vector2[] o = Superellipse(half.x, half.y, 56, 2.4f);
        int n = o.Length;
        Vector3[] v = new Vector3[n + 1];
        Vector2[] uv = new Vector2[n + 1];
        v[0] = new Vector3(0f, 0f, 0f);
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < n; i++)
        {
            v[i + 1] = new Vector3(o[i].x, o[i].y, 0f);
            uv[i + 1] = new Vector2(0.5f - o[i].x / (half.x * 2f), 0.5f + o[i].y / (half.y * 2f));
        }
        int[] tris = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            int a = i + 1, b = (i + 1) % n + 1;
            tris[i * 6] = 0; tris[i * 6 + 1] = a; tris[i * 6 + 2] = b;
            tris[i * 6 + 3] = 0; tris[i * 6 + 4] = b; tris[i * 6 + 5] = a;
        }
        Mesh m = new Mesh();
        m.name = name;
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        MakeMesh(name, root, m, mat, z);
    }

    // the flared housing: a band from the binnacle's edge leaning forward and outward, which
    // hides the flat edge of the panel and shades it the way a real hood does
    void Housing()
    {
        Vector2[] inner = Superellipse(width * 0.5f, height * 0.5f, 56, 2.4f);
        Vector2[] outer = Superellipse(width * 0.55f, height * 0.60f, 56, 2.4f);
        int n = inner.Length;
        Vector3[] v = new Vector3[n * 2];
        int[] tris = new int[n * 6];
        for (int i = 0; i < n; i++)
        {
            v[i] = new Vector3(inner[i].x, inner[i].y, 0.001f);
            v[i + n] = new Vector3(outer[i].x, outer[i].y + height * 0.02f, 0.045f);
        }
        for (int i = 0; i < n; i++)
        {
            int j = (i + 1) % n;
            tris[i * 6] = i; tris[i * 6 + 1] = j; tris[i * 6 + 2] = j + n;
            tris[i * 6 + 3] = i; tris[i * 6 + 4] = j + n; tris[i * 6 + 5] = i + n;
        }
        Mesh m = new Mesh();
        m.name = "housing";
        m.vertices = v;
        m.triangles = tris;
        m.RecalculateNormals();
        MakeMesh("housing", root, m, Mat("ClusterHousing", new Color(0.055f, 0.056f, 0.062f)), 0f);
    }

    void Disc(Transform parent, string name, Vector2 centre, float radius, Material mat, float z)
    {
        const int seg = 64;
        const float uvR = 0.5f / 0.94f;   // the painted face circle sits at 0.94 of the texture
        Vector3[] v = new Vector3[seg + 1];
        Vector2[] uv = new Vector2[seg + 1];
        v[0] = Vector3.zero;
        uv[0] = new Vector2(0.5f, 0.5f);
        for (int i = 0; i < seg; i++)
        {
            float a = (i / (float)seg) * Mathf.PI * 2f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            v[i + 1] = new Vector3(c * radius, s * radius, 0f);
            // the cluster faces the driver, so its local +X points to the driver's left: without
            // this the whole printed face reads mirrored, numbers and all
            uv[i + 1] = new Vector2(0.5f - c * uvR, 0.5f + s * uvR);
        }
        int[] tris = new int[seg * 6];
        for (int i = 0; i < seg; i++)
        {
            int a = i + 1, b = (i + 1) % seg + 1;
            tris[i * 6] = 0; tris[i * 6 + 1] = a; tris[i * 6 + 2] = b;
            tris[i * 6 + 3] = 0; tris[i * 6 + 4] = b; tris[i * 6 + 5] = a;
        }
        Mesh m = new Mesh();
        m.name = name;
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateNormals();
        GameObject g = MakeMesh(name, parent, m, mat, z);
        g.transform.localPosition = new Vector3(centre.x, centre.y, z);
    }

    void Ring(Transform parent, string name, Vector2 centre, float inner, float outer, Material mat, float z)
    {
        const int seg = 64;
        Vector3[] v = new Vector3[(seg + 1) * 2];
        int[] tris = new int[seg * 6];
        for (int i = 0; i <= seg; i++)
        {
            float a = (i / (float)seg) * Mathf.PI * 2f;
            float c = Mathf.Cos(a), s = Mathf.Sin(a);
            v[i * 2] = new Vector3(c * inner, s * inner, 0f);
            v[i * 2 + 1] = new Vector3(c * outer, s * outer, 0f);
        }
        for (int i = 0; i < seg; i++)
        {
            int a = i * 2, b = i * 2 + 1, c = i * 2 + 2, d = i * 2 + 3;
            tris[i * 6] = a; tris[i * 6 + 1] = c; tris[i * 6 + 2] = b;
            tris[i * 6 + 3] = b; tris[i * 6 + 4] = c; tris[i * 6 + 5] = d;
        }
        Mesh m = new Mesh();
        m.name = name;
        m.vertices = v;
        m.triangles = tris;
        m.RecalculateNormals();
        GameObject g = MakeMesh(name, parent, m, mat, z);
        g.transform.localPosition = new Vector3(centre.x, centre.y, z);
    }

    static Vector2[] Superellipse(float a, float b, int n, float p)
    {
        Vector2[] pts = new Vector2[n];
        for (int i = 0; i < n; i++)
        {
            float t = (i / (float)n) * Mathf.PI * 2f;
            float c = Mathf.Cos(t), s = Mathf.Sin(t);
            pts[i] = new Vector2(a * Mathf.Sign(c) * Mathf.Pow(Mathf.Abs(c), 2f / p),
                                 b * Mathf.Sign(s) * Mathf.Pow(Mathf.Abs(s), 2f / p));
        }
        return pts;
    }

    GameObject MakeMesh(string name, Transform parent, Mesh mesh, Material mat, float z)
    {
        GameObject g = new GameObject(name);
        g.transform.SetParent(parent, false);
        g.transform.localPosition = new Vector3(0f, 0f, z);
        g.AddComponent<MeshFilter>().sharedMesh = mesh;
        MeshRenderer mr = g.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return g;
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

    GameObject Quad(Transform parent, string name, Vector2 centre, Vector2 size, Material mat, float angleDeg, float z)
    {
        GameObject q = new GameObject(name);
        q.transform.SetParent(parent, false);
        q.transform.localPosition = new Vector3(centre.x, centre.y, z);
        q.transform.localRotation = Quaternion.Euler(0f, 0f, angleDeg);
        q.AddComponent<MeshFilter>().sharedMesh = QuadMesh(size.x, size.y);
        MeshRenderer mr = q.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        return q;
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

    static Material TexMat(string name, Texture2D tex)
    {
        Shader s = Shader.Find("Unlit/Texture");
        if (s == null) s = Shader.Find("Standard");
        Material m = new Material(s);
        m.name = name;
        m.color = Color.white;
        if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        return m;
    }

    static Material GlassMat(string name, Texture2D tex)
    {
        Shader s = Shader.Find("Unlit/Transparent");
        if (s == null) return null;
        Material m = new Material(s);
        m.name = name;
        m.color = Color.white;
        if (tex != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", tex);
        return m;
    }

    void Update()
    {
        if (truck == null || speedNeedle == null) return;
        // the ticks run from 135 degrees on the left of the dial round to 135 on the right; a
        // quad rotated by +a points at (-sin a, cos a), so the needle angle is the negative
        float speedA = Mathf.Lerp(-135f, 135f, Mathf.Clamp01(truck.speedKmh / 120f));
        float rpmA = Mathf.Lerp(-135f, 135f, Mathf.Clamp01(truck.engineRpm / 2400f));
        speedNeedle.localRotation = Quaternion.Euler(0f, 0f, speedA);
        rpmNeedle.localRotation = Quaternion.Euler(0f, 0f, rpmA);
    }
}
