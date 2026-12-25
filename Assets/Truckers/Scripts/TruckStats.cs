using UnityEngine;

// Logs what the build is actually drawing, so the CI emulator run can report it.
public class TruckStats : MonoBehaviour
{
    public Transform root;

    void Start()
    {
        int tris = 0, meshes = 0, mats = 0;
        Transform t = root != null ? root : transform;
        MeshRenderer[] rs = t.GetComponentsInChildren<MeshRenderer>(true);
        foreach (MeshRenderer r in rs)
        {
            MeshFilter mf = r.GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) continue;
            Mesh m = mf.sharedMesh;
            tris += m.triangles.Length / 3;
            meshes++;
            mats += r.sharedMaterials.Length;
        }
        Debug.Log("TRUCKERS: scene triangles " + tris + " meshes " + meshes + " material slots " + mats + " fps target " + Application.targetFrameRate);
    }
}
