using UnityEngine;

// A gradient sky dome drawn behind everything, whose colour at the horizon is exactly the fog
// colour. The built-in procedural skybox is never fogged, so the ground used to stop on a hard
// line where the haze and the sky disagreed: the ground was fogged tan and the sky above it was
// pale yellow. Here the dome and the fog are the same colour at the horizon, so the ground fades
// into the sky and the road dissolves into distance instead of ending in a straight line.
//
// The dome follows whichever camera is live. It writes no depth and sits in the Background
// queue, so it can never occlude the ground however large its radius is.
public class SkyDome : MonoBehaviour
{
    public Color horizon = new Color(0.87f, 0.85f, 0.78f);
    public Color zenith = new Color(0.34f, 0.54f, 0.82f);
    public float radius = 420f;
    public float hazeDegrees = 26f;      // how far above the horizon the haze reaches
    public Material skyMaterial;         // set by the build script when it can make the asset

    Transform dome;

    void Start() { Build(); }

    void LateUpdate()
    {
        Camera live = null;
        Camera[] all = Camera.allCameras;
        for (int i = 0; i < all.Length; i++)
            if (all[i] != null && all[i].isActiveAndEnabled) { live = all[i]; break; }
        SnapTo(live);
    }

    public void SnapTo(Camera cam)
    {
        if (cam == null) return;
        transform.position = cam.transform.position;
        transform.rotation = Quaternion.identity;
    }

    public void Build()
    {
        if (dome != null) return;

        Material m = skyMaterial;
        if (m == null) m = Resources.Load<Material>("SkyDome");
        if (m == null)
        {
            Shader s = Shader.Find("Truckers/SkyGradient");
            if (s == null) s = Shader.Find("Unlit/Texture");
            if (s == null) s = Shader.Find("Unlit/Color");
            if (s == null) { Debug.Log("TRUCKERS: no shader for the sky dome"); return; }
            m = new Material(s);
        }
        m.name = "SkyDome";
        if (m.HasProperty("_MainTex")) m.SetTexture("_MainTex", Gradient(horizon, zenith, hazeDegrees));
        else m.color = horizon;
        // belt and braces: the queue comes from the shader tag, but a material asset saved
        // before that tag changed keeps the old one
        m.renderQueue = 1990;

        // the scene saved by the build script already carries a dome; reuse it rather than
        // stacking a second one on top of it
        Transform existing = transform.Find("Dome");
        if (existing != null)
        {
            MeshFilter ef = existing.GetComponent<MeshFilter>();
            if (ef == null) ef = existing.gameObject.AddComponent<MeshFilter>();
            if (ef.sharedMesh == null) ef.sharedMesh = SphereMesh(48, 24);
            MeshRenderer er = existing.GetComponent<MeshRenderer>();
            if (er == null) er = existing.gameObject.AddComponent<MeshRenderer>();
            er.sharedMaterial = m;
            existing.localPosition = Vector3.zero;
            existing.localRotation = Quaternion.identity;
            existing.localScale = Vector3.one * radius;
            dome = existing;
            Debug.Log("TRUCKERS: skydome reused, radius " + radius + " verts " + ef.sharedMesh.vertexCount
                + " shader " + (er.sharedMaterial != null ? er.sharedMaterial.shader.name : "none")
                + " queue " + (er.sharedMaterial != null ? er.sharedMaterial.renderQueue : -1));
            return;
        }

        GameObject go = new GameObject("Dome");
        go.transform.SetParent(transform, false);
        go.transform.localPosition = Vector3.zero;
        go.transform.localRotation = Quaternion.identity;
        go.transform.localScale = Vector3.one * radius;
        go.AddComponent<MeshFilter>().sharedMesh = SphereMesh(48, 24);
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = m;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        mr.receiveShadows = false;
        dome = go.transform;
        Debug.Log("TRUCKERS: skydome built, radius " + radius + " horizon " + horizon + " zenith " + zenith
            + " verts " + SphereMesh(48, 24).vertexCount
            + " shader " + (m.shader != null ? m.shader.name : "none") + " queue " + m.renderQueue);
    }

    // v = 0 at the bottom pole, v = 1 at the top, so the texture reads straight up the sky
    static Mesh SphereMesh(int seg, int rings)
    {
        int cols = seg + 1, rows = rings + 1;
        Vector3[] v = new Vector3[cols * rows];
        Vector2[] uv = new Vector2[cols * rows];
        for (int r = 0; r < rows; r++)
        {
            float v01 = r / (float)rings;
            float phi = Mathf.PI * v01;
            float y = -Mathf.Cos(phi);
            float rad = Mathf.Sin(phi);
            for (int i = 0; i < cols; i++)
            {
                float th = (i / (float)seg) * Mathf.PI * 2f;
                int k = r * cols + i;
                v[k] = new Vector3(Mathf.Cos(th) * rad, y, Mathf.Sin(th) * rad);
                uv[k] = new Vector2(i / (float)seg, v01);
            }
        }
        int[] tris = new int[rings * seg * 6];
        int t = 0;
        for (int r = 0; r < rings; r++)
        {
            for (int i = 0; i < seg; i++)
            {
                int a = r * cols + i, b = a + 1, c = a + cols, d = c + 1;
                // wound so the faces point at the camera inside the sphere
                tris[t++] = a; tris[t++] = b; tris[t++] = c;
                tris[t++] = b; tris[t++] = d; tris[t++] = c;
            }
        }
        Mesh m = new Mesh();
        m.name = "SkyDomeMesh";
        m.vertices = v;
        m.uv = uv;
        m.triangles = tris;
        m.RecalculateBounds();
        return m;
    }

    static Texture2D Gradient(Color horizon, Color zenith, float hazeDegrees)
    {
        const int H = 128;
        Texture2D tex = new Texture2D(4, H, TextureFormat.RGBA32, false);
        tex.name = "SkyGradient";
        tex.wrapMode = TextureWrapMode.Clamp;
        tex.filterMode = FilterMode.Bilinear;
        for (int y = 0; y < H; y++)
        {
            float v01 = y / (H - 1f);
            float elevation = (v01 - 0.5f) * 180f;
            float t = Mathf.Clamp01(elevation / Mathf.Max(1f, hazeDegrees));
            t = t * t * (3f - 2f * t);
            Color c = Color.Lerp(horizon, zenith, t);
            for (int x = 0; x < 4; x++) tex.SetPixel(x, y, c);
        }
        tex.Apply();
        return tex;
    }
}
