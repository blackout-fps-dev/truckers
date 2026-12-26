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
    public float drop = 0.168f;      // metres below the eye: seen through the top of the wheel
    public float width = 0.36f;       // real cluster width
    public float height = 0.21f;

    public Texture2D speedFace;      // printed dial faces, made by the build script
    public Texture2D rpmFace;
    public Texture2D fuelFace;       // the two small dials a truck dash carries
    public Texture2D tempFace;
    public Texture2D glassTex;

    // warning lamps: white-on-transparent icons, tinted per lamp by their state
    public Texture2D warnHandbrake;
    public Texture2D warnLeft;
    public Texture2D warnRight;
    public Texture2D warnEngine;

    // layers, in metres toward the driver from the panel face
    const float FaceZ = 0.002f;
    const float BezelZ = 0.004f;
    const float TickZ = 0.005f;
    const float NeedleZ = 0.007f;
    const float GlassZ = 0.012f;

    Transform root, speedNeedle, rpmNeedle, fuelNeedle, tempNeedle;
    Material panelMat, faceSpeedMat, faceRpmMat, bezelMat, needleMat, rpmNeedleMat, glassMat;
    Material[] lampMats = new Material[4];
    Material tripMat;
    Texture2D tripTex;
    string tripShown = "";
    float blink;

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
        float r = height * 0.34f;
        // the cluster's +X is the driver's left, so the speedo goes at +X
        speedNeedle = Dial("speed", new Vector2(width * 0.21f, -height * 0.03f), r, faceSpeedMat, needleMat);
        rpmNeedle = Dial("rpm", new Vector2(-width * 0.21f, -height * 0.03f), r, faceRpmMat, rpmNeedleMat);

        // fuel and temperature. They used to sit either side of the binnacle, which put them
        // behind the wheel rim on one side and inside the dash on the other, so nobody could see
        // them. A pod on the dash to the driver's right is where a truck puts them anyway, and it
        // is clear of the rim: pushed forward of the dash face so it is not buried in it.
        float sr = height * 0.13f;
        float podZ = FaceZ + 0.045f;
        // side by side on the dash face to the driver's right of the binnacle: past the steering
        // rim, and below the dash top edge so they sit on the panel instead of floating over the
        // road. At -0.335 width they were behind the rim; stacked, the lower one was hidden.
        Vector2 podA = new Vector2(-width * 0.78f, -height * 0.18f);
        Vector2 podB = new Vector2(-width * 1.05f, -height * 0.18f);
        Disc(root, "auxPodBackA", podA, sr * 1.25f, panelMat, podZ - 0.004f);
        Disc(root, "auxPodBackB", podB, sr * 1.25f, panelMat, podZ - 0.004f);
        fuelNeedle = SmallDial("fuel", podA, sr, fuelFace, Mat("FuelNeedle", new Color(0.95f, 0.96f, 0.98f)), podZ);
        tempNeedle = SmallDial("temp", podB, sr, tempFace, Mat("TempNeedle", new Color(0.95f, 0.96f, 0.98f)), podZ);

        // ---- the top strip: the trip display on the left, the warning lamps on the right ----
        // they sit up here because the steering wheel's hub covers the bottom centre of the
        // binnacle, and a warning lamp nobody can see is not a warning lamp
        TripDisplay(new Vector2(-width * 0.125f, height * 0.395f), new Vector2(0.128f, 0.042f));
        Lamp(0, warnHandbrake, new Vector2(width * 0.135f, height * 0.395f), new Color(1f, 0.25f, 0.2f));
        Lamp(1, warnLeft, new Vector2(width * 0.195f, height * 0.395f), new Color(0.3f, 1f, 0.45f));
        Lamp(2, warnRight, new Vector2(width * 0.255f, height * 0.395f), new Color(0.3f, 1f, 0.45f));
        Lamp(3, warnEngine, new Vector2(width * 0.315f, height * 0.395f), new Color(1f, 0.72f, 0.15f));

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
        MakeMesh("housing", root, m, Mat("ClusterHousing", new Color(0.085f, 0.087f, 0.095f)), 0f);
    }

    Transform SmallDial(string name, Vector2 centre, float radius, Texture2D face, Material needleMat, float z = FaceZ)
    {
        float d = z - FaceZ;
        Disc(root, name + "Face", centre, radius, TexMat("Cluster" + name + "Face", face), z);
        Ring(root, name + "Bezel", centre, radius * 1.04f, radius * 1.18f, bezelMat, BezelZ + d);
        Disc(root, name + "Hub", centre, radius * 0.12f, Mat("ClusterHub", new Color(0.12f, 0.12f, 0.13f)), TickZ + d);
        GameObject pivot = new GameObject(name + "Pivot");
        pivot.transform.SetParent(root, false);
        pivot.transform.localPosition = new Vector3(centre.x, centre.y, NeedleZ + d);
        pivot.transform.localRotation = Quaternion.Euler(0f, 0f, -135f);
        GameObject n = Quad(pivot.transform, name + "Needle", Vector2.zero,
            new Vector2(radius * 0.09f, radius * 0.82f), needleMat, 0f, 0f);
        n.transform.localPosition = new Vector3(0f, radius * 0.32f, 0f);
        return pivot.transform;
    }

    void Lamp(int index, Texture2D icon, Vector2 centre, Color lit)
    {
        Material m = new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Unlit/Texture"));
        m.name = "ClusterLamp" + index;
        if (icon != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", icon);
        m.color = new Color(lit.r * 0.18f, lit.g * 0.18f, lit.b * 0.18f, 0.85f);
        lampMats[index] = m;
        Quad(root, "lamp" + index, centre, new Vector2(0.019f, 0.019f), m, 0f, NeedleZ + 0.001f);
    }

    void TripDisplay(Vector2 centre, Vector2 size)
    {
        // 112x32 was too coarse: on the device the LCD is about 50 px wide, so the two-pixel
        // notch between segments landed inside one screen pixel and every 0 came back as a
        // solid box. Double the grid and the notch survives the downscale.
        tripTex = new Texture2D(224, 64, TextureFormat.RGBA32, false);
        tripTex.filterMode = FilterMode.Point;
        tripTex.wrapMode = TextureWrapMode.Clamp;
        DrawTrip("0m");
        tripMat = new Material(Shader.Find("Unlit/Transparent") ?? Shader.Find("Unlit/Texture"));
        tripMat.name = "ClusterTrip";
        if (tripMat.HasProperty("_MainTex")) tripMat.SetTexture("_MainTex", tripTex);
        tripMat.color = Color.white;
        Quad(root, "trip", centre, size, tripMat, 0f, NeedleZ + 0.001f);
    }

    // 5x5 block glyphs for the two unit letters the trip display needs
    static readonly int[] UnitM = { 0x15, 0x1F, 0x15, 0x15, 0x15 };
    static readonly int[] UnitK = { 0x10, 0x14, 0x18, 0x14, 0x10 };

    // a seven-segment renderer, because a world-space canvas never rendered in this project
    static readonly int[] SegBits =
    {
        0x3F, 0x06, 0x5B, 0x4F, 0x66, 0x6D, 0x7D, 0x07, 0x7F, 0x6F
    };

    // the LCD's texture is made at run time, so it is not part of the serialised scene: the
    // editor pass makes it once, the device has to make its own before it can draw digits
    void EnsureTrip()
    {
        if (tripTex != null || tripMat == null) return;
        tripTex = new Texture2D(112, 32, TextureFormat.RGBA32, false);
        tripTex.filterMode = FilterMode.Point;
        tripTex.wrapMode = TextureWrapMode.Clamp;
        if (tripMat.HasProperty("_MainTex")) tripMat.SetTexture("_MainTex", tripTex);
        tripShown = "";
    }

    void DrawTrip(string text)
    {
        EnsureTrip();
        if (tripTex == null || text == tripShown) return;
        tripShown = text;
        int W = tripTex.width, H = tripTex.height;
        Color32[] px = new Color32[W * H];
        Color32 on = new Color32(255, 176, 70, 255);
        Color32 off = new Color32(26, 18, 10, 255);
        for (int i = 0; i < px.Length; i++) px[i] = off;
        int cell = 56, gap = 10, dotW = 10, unitW = 12;
        int total = gap * Mathf.Max(0, text.Length - 1);
        for (int c = 0; c < text.Length; c++)
            total += text[c] == '.' ? dotW : (text[c] == 'm' || text[c] == 'k' ? unitW : cell);
        int ox = (W - total) / 2;
        for (int c = 0; c < text.Length; c++)
        {
            char ch = text[c];
            if (ch == '.')
            {
                Fill(px, W, H, ox, H - 16, ox + dotW, H - 6, on);
                ox += dotW + gap;
                continue;
            }
            if (ch == 'm' || ch == 'k')
            {
                // the unit is a small block glyph on the baseline: a trip meter that says 840
                // with no unit is a guess, and this panel has no room for a printed legend
                int[] rows = ch == 'm' ? UnitM : UnitK;
                for (int r = 0; r < 5; r++)
                    for (int b = 0; b < 5; b++)
                        if ((rows[r] & (1 << (4 - b))) != 0)
                            Fill(px, W, H, ox + b * 2, H - 15 + r * 2, ox + b * 2 + 2, H - 15 + r * 2 + 2, on);
                ox += unitW + gap;
                continue;
            }
            if (ch < '0' || ch > '9') { ox += cell + gap; continue; }
            int bits = SegBits[ch - '0'];
            int t = 6;                                   // segment thickness
            int top = 4, bot = H - 5, mid = H / 2;
            // the corners stay open by the notch g: without it a 0 is a closed box and reads as
            // a square on the device, which is exactly what it did
            int g = 9;   // a real gap at every junction: at 6 the bars touch and a 0 reads as a box
            if ((bits & 0x01) != 0) Fill(px, W, H, ox + t, top, ox + cell - t, top + t, on);
            if ((bits & 0x02) != 0) Fill(px, W, H, ox + cell - t, top + g, ox + cell, mid - g, on);
            if ((bits & 0x04) != 0) Fill(px, W, H, ox + cell - t, mid + g, ox + cell, bot - g, on);
            if ((bits & 0x08) != 0) Fill(px, W, H, ox + t, bot - t, ox + cell - t, bot, on);
            if ((bits & 0x10) != 0) Fill(px, W, H, ox, mid + g, ox + t, bot - g, on);
            if ((bits & 0x20) != 0) Fill(px, W, H, ox, top + g, ox + t, mid - g, on);
            if ((bits & 0x40) != 0) Fill(px, W, H, ox + t, mid - t / 2, ox + cell - t, mid - t / 2 + t, on);
            ox += cell + gap;
        }
        tripTex.SetPixels32(px);
        tripTex.Apply(false);
    }

    // y runs top-down here (0 = the top of the glass) because that is how a display is laid out;
    // SetPixels32 counts rows from the bottom, so the row is flipped on the way in. Without the
    // flip every digit was mirrored upside down - a 0 hides it, a 4 does not.
    static void Fill(Color32[] px, int W, int H, int x0, int y0, int x1, int y1, Color32 c)
    {
        for (int y = y0; y < y1; y++)
        {
            if (y < 0 || y >= H) continue;
            int row = H - 1 - y;
            for (int x = x0; x < x1; x++)
            {
                if (x < 0 || x >= W) continue;
                px[row * W + x] = c;
            }
        }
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
        // u runs with local +X: the lamp icons come out the right way round on a plain quad, so a
        // texture that carries writing only has to worry about the row order, not the column one.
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

    void LampState(int index, bool on)
    {
        Material m = lampMats[index];
        if (m == null) return;
        m.color = on ? Color.white : new Color(0.06f, 0.06f, 0.07f, 0.75f);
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
        if (fuelNeedle != null)
            fuelNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-135f, 135f, Mathf.Clamp01(truck.fuel / Mathf.Max(1f, truck.fuelCapacity))));
        if (tempNeedle != null)
            tempNeedle.localRotation = Quaternion.Euler(0f, 0f, Mathf.Lerp(-135f, 135f, Mathf.Clamp01((truck.engineTemp - 40f) / 80f)));

        // warning lamps: only what the truck actually knows
        blink += Time.deltaTime;
        bool phase = (blink % 0.9f) < 0.45f;
        LampState(0, truck.handbrake);
        LampState(1, truck.steer < -0.25f && phase);
        LampState(2, truck.steer > 0.25f && phase);
        LampState(3, !truck.engineOn);
        // metres below a kilometre, so the display counts from the first metre instead of sitting
        // on 0.0 until the truck has covered a hundred
        // "12.3km" does not fit the glass, so past ten kilometres the decimal goes
        DrawTrip(truck.tripKm < 1f
            ? Mathf.RoundToInt(truck.tripKm * 1000f) + "m"
            : (truck.tripKm < 10f ? truck.tripKm.ToString("0.0") + "km" : Mathf.RoundToInt(truck.tripKm) + "km"));
    }
}
