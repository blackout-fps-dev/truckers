using UnityEngine;

// The three mirrors a truck driver actually uses: the interior mirror over the windscreen and
// the two mirror heads outside the A-pillars. Each one is a plate with a live camera behind it
// rendering into a small RenderTexture, because a mirror that shows a painted picture is worse
// than no mirror at all.
//
// The cameras only run in the cab view and only every third frame: three extra scene renders a
// frame is a real cost on a phone, and a mirror image that is 30 ms old is invisible at 60 fps.
public class TruckMirrors : MonoBehaviour
{
    public Transform eye;                 // the cockpit anchor
    public TruckCameraRig rig;
    public int everyFrames = 6;

    Camera interiorCam, leftCam, rightCam;
    Transform root;
    // a RenderTexture made in the editor is not an asset, so the material's texture reference is
    // lost on the device: the pair is kept here and re-bound at runtime
    Material[] plateMats = new Material[3];
    Camera[] plateCams = new Camera[3];
    int plateCount;

    void Start() { Build(); }

    public void Build()
    {
        if (root != null || eye == null) return;
        GameObject go = new GameObject("Mirrors");
        go.transform.SetParent(transform, false);
        root = go.transform;

        // ---- the two outside mirror heads, out on the doors and forward of the A-pillar ----
        // at 0.95 m out and 1.55 m forward they sit about 31 degrees off the line of sight, which
        // is inside a 68 degree lens: a mirror the driver cannot see in the cab view is no use.
        // There is no interior mirror: a tractor unit has no rear window, so it only ever
        // reflected the cab's own back wall and read as a black rectangle over the windscreen.
        Exterior("left", -1f, 22f);
        Exterior("right", 1f, 22f);

        // a primitive carries a collider, and a collider hanging in front of the cab shows up in
        // the ground raycast: nothing under the mirrors may collide with anything
        foreach (Collider c in root.GetComponentsInChildren<Collider>(true)) Kill(c);

        Debug.Log("TRUCKERS: mirrors built: the two door heads");
    }

    void Exterior(string side, float sign, float yawDeg)
    {
        // out past the door, level with the eye, well forward of the A-pillar
        Vector3 p = eye.position + eye.right * (sign * 0.95f) - eye.up * 0.05f + eye.forward * 1.55f;
        Quaternion facing = eye.rotation * Quaternion.Euler(0f, 180f - sign * yawDeg, 0f);
        Camera c = MirrorCamera(side + "MirrorCam", p + facing * new Vector3(0f, 0f, 0.010f), facing, 52f, 160, 224, 0.05f, 60f);
        Plate(side + "Mirror", p, facing, new Vector2(0.13f, 0.19f), 1.2f, c);
        if (side == "left") leftCam = c; else rightCam = c;
    }

    // the build script runs in the editor, where Destroy is refused and DestroyImmediate is right
    static void Kill(Object o)
    {
        if (o == null) return;
        if (Application.isPlaying) Object.Destroy(o); else Object.DestroyImmediate(o);
    }

    Camera MirrorCamera(string name, Vector3 pos, Quaternion rot, float fov, int w, int h, float near, float far)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(root, false);
        go.transform.SetPositionAndRotation(pos, rot);
        Camera c = go.AddComponent<Camera>();
        c.fieldOfView = fov;
        c.nearClipPlane = near;
        c.farClipPlane = far;
        RenderTexture rt = new RenderTexture(w, h, 16);
        rt.name = name + "RT";
        rt.filterMode = FilterMode.Bilinear;
        c.targetTexture = rt;
        c.enabled = true;          // the editor still pass renders it; Update manages it at runtime
        return c;
    }

    void Plate(string name, Vector3 pos, Quaternion rot, Vector2 size, float frame, Camera cam)
    {
        GameObject plate = GameObject.CreatePrimitive(PrimitiveType.Quad);
        plate.name = name;
        Kill(plate.GetComponent<Collider>());
        plate.transform.SetParent(root, false);
        plate.transform.SetPositionAndRotation(pos, rot);
        plate.transform.localScale = new Vector3(size.x, size.y, 1f);
        MeshRenderer mr = plate.GetComponent<MeshRenderer>();
        Material m = new Material(Shader.Find("Unlit/Texture"));
        m.name = name + "Mat";
        if (cam != null && cam.targetTexture != null && m.HasProperty("_MainTex")) m.SetTexture("_MainTex", cam.targetTexture);
        mr.sharedMaterial = m;
        if (plateCount < plateMats.Length) { plateMats[plateCount] = m; plateCams[plateCount] = cam; plateCount++; }
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;

        // the housing behind the glass, so it reads as a mirror and not a floating picture
        GameObject body = GameObject.CreatePrimitive(PrimitiveType.Cube);
        body.name = name + "Housing";
        Kill(body.GetComponent<Collider>());
        body.transform.SetParent(root, false);
        body.transform.SetPositionAndRotation(pos - rot * Vector3.forward * 0.012f, rot);
        body.transform.localScale = new Vector3(size.x * 1.06f, size.y * 1.06f, 0.014f * frame);
        MeshRenderer br = body.GetComponent<MeshRenderer>();
        Material bm = new Material(Shader.Find("Standard"));
        bm.name = name + "HousingMat";
        bm.color = new Color(0.05f, 0.05f, 0.055f);
        bm.SetFloat("_Glossiness", 0.2f);
        br.sharedMaterial = bm;
    }

    // A RenderTexture made in the editor is not an asset, so the camera's target and the plate's
    // texture are both null once the scene is saved and loaded again: the mirror came out as a
    // black rectangle. Rebuild the texture pair wherever it is needed, in the stills pass and on
    // the device alike.
    void EnsureTextures()
    {
        for (int i = 0; i < plateCount; i++)
        {
            Camera c = plateCams[i];
            if (c == null) continue;
            if (c.targetTexture == null)
            {
                RenderTexture rt = new RenderTexture(160, 224, 16);
                rt.name = c.name + "RT";
                rt.filterMode = FilterMode.Bilinear;
                c.targetTexture = rt;
            }
            Material m = plateMats[i];
            if (m != null && m.mainTexture != c.targetTexture) m.SetTexture("_MainTex", c.targetTexture);
        }
    }

    // the stills pass never runs Update, so it asks for one render per camera before it captures
    public void RenderOnce()
    {
        EnsureTextures();
        if (leftCam != null) leftCam.Render();
        if (rightCam != null) rightCam.Render();
    }

    void Update()
    {
        if (leftCam == null) return;
        EnsureTextures();
        bool cab = rig == null || rig.inCockpit;
        bool frame = cab && (Time.frameCount % Mathf.Max(1, everyFrames) == 0);
        leftCam.enabled = frame;
        if (rightCam != null) rightCam.enabled = frame;

    }
}
