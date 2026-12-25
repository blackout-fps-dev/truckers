using UnityEngine;

// Logs what the build is actually drawing, so the CI emulator run can report it.
public class TruckStats : MonoBehaviour
{
    public Transform root;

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
            + " | truck triangles " + truckTris + " meshes " + truckMeshes + " | fps target " + Application.targetFrameRate);
    }
}
