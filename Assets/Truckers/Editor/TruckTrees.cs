using System.Collections.Generic;
using UnityEngine;

// Roadside trees, built at build time so the stills show them too.
//
// Poly Haven's tree models are 17 million triangles each, which no phone will carry, and their
// foliage is modelled needle by needle so there is no leaf card to borrow. What a tree reads as at
// arm's length is the texture, not the triangle count: a photo leaf cluster on crossed cards over a
// bark trunk is what a real roadside looks like from a moving cab.
public static class TruckTrees
{
    static readonly int[] TrunkSides = { 7, 6, 5 };

    public static void Build(GameObject root, Material leafMat, Material barkMat,
                             System.Func<float, Vector3> roadCentre, float fromZ, float toZ,
                             int count, float halfRoad, int seed)
    {
        Random.State prev = Random.state;
        Random.InitState(seed);

        GameObject group = new GameObject("Trees");
        group.transform.SetParent(root.transform, false);

        for (int i = 0; i < count; i++)
        {
            float t = (i + Random.Range(0.1f, 0.9f)) / count;
            float z = Mathf.Lerp(fromZ, toZ, t);
            int side = (i % 2 == 0) ? 1 : -1;
            Vector3 c = roadCentre(z);
            Vector3 ahead = roadCentre(z + 3f) - roadCentre(z - 3f);
            Vector3 right = Vector3.Cross(Vector3.up, ahead.normalized).normalized;

            float off = halfRoad + Random.Range(3.0f, 9.0f);
            float h = Random.Range(6.5f, 11.5f);
            Vector3 pos = c + right * off * side + Vector3.up * (h * 0.5f);

            GameObject tree = new GameObject("Tree");
            tree.transform.SetParent(group.transform, false);
            tree.transform.position = pos;
            tree.transform.rotation = Quaternion.Euler(0f, Random.Range(0f, 360f), 0f);
            tree.transform.localScale = Vector3.one * h;

            Trunk(tree.transform, barkMat, h);
            Canopy(tree.transform, leafMat, h);
        }
        Random.state = prev;
    }

    // unit-height trunk: a tapered tube with a slight lean, bark tiled up it
    static void Trunk(Transform parent, Material mat, float h)
    {
        int sides = TrunkSides[Mathf.Abs(h.GetHashCode()) % TrunkSides.Length];
        int rings = 5;
        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();
        float lean = Random.Range(-0.03f, 0.03f);

        for (int r = 0; r <= rings; r++)
        {
            float v = r / (float)rings;
            float rad = Mathf.Lerp(0.055f, 0.022f, v);
            float y = v * 0.52f;
            for (int s = 0; s <= sides; s++)
            {
                float a = s / (float)sides * Mathf.PI * 2f;
                Vector3 dir = new Vector3(Mathf.Cos(a), 0f, Mathf.Sin(a));
                verts.Add(new Vector3(dir.x * rad + lean * v, y, dir.z * rad));
                norms.Add(dir);
                uvs.Add(new Vector2(s / (float)sides * 2f, v * 3f));
            }
        }
        for (int r = 0; r < rings; r++)
        {
            for (int s = 0; s < sides; s++)
            {
                int a = r * (sides + 1) + s, b = a + 1, c = a + sides + 1, d = c + 1;
                tris.Add(a); tris.Add(c); tris.Add(b);
                tris.Add(b); tris.Add(c); tris.Add(d);
            }
        }
        Mesh m = new Mesh();
        m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        MeshObject("Trunk", m, mat, parent);
    }

    // the crown: crossed photo cards, each one doubled so it reads from both sides
    static void Canopy(Transform parent, Material mat, float h)
    {
        int cards = 7;
        List<Vector3> verts = new List<Vector3>();
        List<Vector3> norms = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();

        for (int i = 0; i < cards; i++)
        {
            float a = (i / (float)cards) * Mathf.PI * 2f + Random.Range(-0.2f, 0.2f);
            float tilt = Random.Range(-0.35f, 0.35f);
            float size = Random.Range(0.55f, 0.8f);
            Vector3 centre = new Vector3(Mathf.Cos(a) * 0.10f, 0.62f + Random.Range(-0.10f, 0.10f),
                                          Mathf.Sin(a) * 0.10f);
            Quaternion rot = Quaternion.Euler(tilt, -a * Mathf.Rad2Deg, 0f);
            Vector3 right = rot * Vector3.right * size;
            Vector3 up = rot * Vector3.up * size;
            Vector3 n = Vector3.Cross(right, up).normalized;
            int b = verts.Count;
            verts.Add(centre - right - up); verts.Add(centre + right - up);
            verts.Add(centre + right + up); verts.Add(centre - right + up);
            for (int k = 0; k < 4; k++) norms.Add(n);
            uvs.Add(new Vector2(0, 0)); uvs.Add(new Vector2(1, 0));
            uvs.Add(new Vector2(1, 1)); uvs.Add(new Vector2(0, 1));
            tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
            tris.Add(b); tris.Add(b + 3); tris.Add(b + 2);
            // the back face
            int b2 = verts.Count;
            verts.Add(centre - right - up); verts.Add(centre + right - up);
            verts.Add(centre + right + up); verts.Add(centre - right + up);
            for (int k = 0; k < 4; k++) norms.Add(-n);
            uvs.Add(new Vector2(1, 0)); uvs.Add(new Vector2(0, 0));
            uvs.Add(new Vector2(0, 1)); uvs.Add(new Vector2(1, 1));
            tris.Add(b2); tris.Add(b2 + 1); tris.Add(b2 + 2);
            tris.Add(b2); tris.Add(b2 + 2); tris.Add(b2 + 3);
        }
        Mesh m = new Mesh();
        m.SetVertices(verts); m.SetNormals(norms); m.SetUVs(0, uvs); m.SetTriangles(tris, 0);
        m.RecalculateBounds();
        MeshObject("Crown", m, mat, parent);
    }

    static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.On;
        return go;
    }
}
