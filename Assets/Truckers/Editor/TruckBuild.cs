using System.IO;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

// Build 1 — "the road and the two cameras".
// Assembles the whole scene in code (road, ground, sky, K1 truck, T1 trailer, cameras,
// HUD, gauges, audio) and then builds the Android APK.
public static class TruckBuild
{
    const string ScenePath = "Assets/Truckers/Scenes/Main.unity";
    const string K1Path = "Assets/Truckers/Models/K1.glb";
    const string T1Path = "Assets/Truckers/Models/T1/scene.gltf";

    // measured from the model: 54.55 units tall (cab roof 3.99 m), wheel diameter 13.8 units
    const float K1TargetHeight = 3.99f;
    const float WheelRadiusModel = 6.9f;

    [MenuItem("Truckers/Build APK")]
    public static void BuildApk()
    {
        try
        {
            ConfigurePlayer();
            Scene scene = BuildScene();
            EditorSceneManager.MarkSceneDirty(scene);
            Directory.CreateDirectory("Assets/Truckers/Scenes");
            EditorSceneManager.SaveScene(scene, ScenePath);
            AssetDatabase.Refresh();
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(ScenePath, true) };

            Directory.CreateDirectory("Builds");
            BuildPlayerOptions opts = new BuildPlayerOptions();
            opts.scenes = new[] { ScenePath };
            opts.locationPathName = "Builds/Truckers.apk";
            opts.target = BuildTarget.Android;
            opts.options = BuildOptions.None;

            UnityEditor.Build.Reporting.BuildReport report = BuildPipeline.BuildPlayer(opts);
            Debug.Log("TRUCKERS: build result " + report.summary.result + " size " + report.summary.totalSize);
            if (report.summary.result != UnityEditor.Build.Reporting.BuildResult.Succeeded)
            {
                Debug.LogError("TRUCKERS: BUILD FAILED");
                EditorApplication.Exit(1);
            }
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogError("TRUCKERS: EXCEPTION " + e);
            EditorApplication.Exit(1);
        }
    }

    static void ConfigurePlayer()
    {
        PlayerSettings.companyName = "Sostawy";
        PlayerSettings.productName = "Truckers";
        PlayerSettings.SetApplicationIdentifier(UnityEditor.Build.NamedBuildTarget.Android, "com.sostawy.truckers");
        PlayerSettings.defaultInterfaceOrientation = UIOrientation.LandscapeLeft;
        PlayerSettings.allowedAutorotateToLandscapeLeft = true;
        PlayerSettings.allowedAutorotateToLandscapeRight = true;
        PlayerSettings.allowedAutorotateToPortrait = false;
        PlayerSettings.allowedAutorotateToPortraitUpsideDown = false;
        PlayerSettings.colorSpace = ColorSpace.Linear;
        // IL2CPP because x86_64 (the CI emulator) is not available on Mono; ARM64 for the phone
        PlayerSettings.SetScriptingBackend(UnityEditor.Build.NamedBuildTarget.Android, ScriptingImplementation.IL2CPP);
        PlayerSettings.Android.targetArchitectures = AndroidArchitecture.ARM64 | AndroidArchitecture.X86_64;
        PlayerSettings.Android.minSdkVersion = AndroidSdkVersions.AndroidApiLevel24;
        PlayerSettings.Android.targetSdkVersion = AndroidSdkVersions.AndroidApiLevelAuto;
        PlayerSettings.stripEngineCode = true;
        QualitySettings.shadowDistance = 180f;
        QualitySettings.antiAliasing = 2;
        QualitySettings.vSyncCount = 0;
        Application.targetFrameRate = 60;
        // a 7 t tractor dragging a 5.5 t trailer needs a stiffer solver than the default
        Physics.defaultSolverIterations = 12;
        Physics.defaultSolverVelocityIterations = 4;
    }

    // ---------------------------------------------------------------- scene

    static Material Mat(string name, Color c, float smoothness, float metallic)
    {
        Shader sh = Shader.Find("Standard");
        if (sh == null) sh = Shader.Find("Legacy Shaders/Diffuse");
        Material m = new Material(sh);
        m.name = name;
        m.color = c;
        m.SetFloat("_Glossiness", smoothness);
        m.SetFloat("_Metallic", metallic);
        return m;
    }

    static Vector3 RoadCenter(float z)
    {
        float x = 7f * Mathf.Sin(z / 850f) * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(z / 260f));
        float y = 0f;
        if (z > 700f) y += 9f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((z - 700f) / 900f));
        if (z > 2800f) y -= 7f * Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((z - 2800f) / 1300f));
        return new Vector3(x, y, z);
    }

    static Vector3 RoadTangent(float z)
    {
        Vector3 a = RoadCenter(z - 2f), b = RoadCenter(z + 2f);
        return (b - a).normalized;
    }

    static GameObject MeshObject(string name, Mesh mesh, Material mat, Transform parent)
    {
        GameObject go = new GameObject(name);
        if (parent != null) go.transform.SetParent(parent, false);
        MeshFilter mf = go.AddComponent<MeshFilter>();
        mf.sharedMesh = mesh;
        MeshRenderer mr = go.AddComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = ShadowCastingMode.Off;
        return go;
    }

    static Mesh BuildRoad(float from, float to, float step, float halfWidth, float yOffset, float vTiling, float lateralOffset = 0f)
    {
        List<Vector3> verts = new List<Vector3>();
        List<Vector2> uvs = new List<Vector2>();
        List<int> tris = new List<int>();
        int segs = Mathf.CeilToInt((to - from) / step);
        for (int i = 0; i <= segs; i++)
        {
            float z = from + i * step;
            Vector3 c = RoadCenter(z);
            Vector3 t = RoadTangent(z);
            Vector3 right = Vector3.Cross(Vector3.up, t).normalized;
            Vector3 mid = c + right * lateralOffset;
            verts.Add(mid - right * halfWidth + Vector3.up * yOffset);
            verts.Add(mid + right * halfWidth + Vector3.up * yOffset);
            float v = z / vTiling;
            uvs.Add(new Vector2(0f, v));
            uvs.Add(new Vector2(1f, v));
            if (i > 0)
            {
                int b = (i - 1) * 2;
                tris.Add(b); tris.Add(b + 2); tris.Add(b + 1);
                tris.Add(b + 1); tris.Add(b + 2); tris.Add(b + 3);
            }
        }
        Mesh m = new Mesh();
        m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        m.SetVertices(verts);
        m.SetUVs(0, uvs);
        m.SetTriangles(tris, 0);
        m.RecalculateNormals();
        m.RecalculateBounds();
        return m;
    }

    static void AddBox(List<Vector3> v, List<Vector3> n, List<int> t, Vector3 center, Vector3 size)
    {
        Vector3 h = size * 0.5f;
        Vector3[] c = new Vector3[8];
        for (int i = 0; i < 8; i++)
            c[i] = center + new Vector3((i & 1) == 0 ? -h.x : h.x, (i & 2) == 0 ? -h.y : h.y, (i & 4) == 0 ? -h.z : h.z);
        int[,] faces = new int[,] { {0,2,3,1},{4,5,7,6},{0,1,5,4},{2,6,7,3},{0,4,6,2},{1,3,7,5} };
        for (int f = 0; f < 6; f++)
        {
            int i0 = v.Count;
            for (int k = 0; k < 4; k++) v.Add(c[faces[f, k]]);
            Vector3 a = v[i0 + 1] - v[i0], b = v[i0 + 2] - v[i0];
            Vector3 nn = Vector3.Cross(a, b).normalized;
            for (int k = 0; k < 4; k++) n.Add(nn);
            t.Add(i0); t.Add(i0 + 1); t.Add(i0 + 2);
            t.Add(i0); t.Add(i0 + 2); t.Add(i0 + 3);
        }
    }

    static GameObject LoadModel(string path)
    {
        GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>(path);
        if (prefab == null)
        {
            // glTFast can put the imported hierarchy in a sub asset
            Object[] all = AssetDatabase.LoadAllAssetsAtPath(path);
            foreach (Object o in all)
            {
                GameObject g = o as GameObject;
                if (g != null && g.transform.parent == null) { prefab = g; break; }
            }
            if (prefab == null)
                foreach (Object o in all)
                    if (o is GameObject) { prefab = (GameObject)o; break; }
        }
        if (prefab == null)
        {
            Debug.LogError("TRUCKERS: model did not import: " + path);
            return null;
        }
        GameObject inst = (GameObject)PrefabUtility.InstantiatePrefab(prefab);
        return inst;
    }

    static Bounds RendererBounds(GameObject go)
    {
        Renderer[] rs = go.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static void ReplaceMaterials(GameObject root, bool fixGlass)
    {
        Shader std = Shader.Find("Standard");
        if (std == null) std = Shader.Find("Legacy Shaders/Diffuse");
        Shader glass = Shader.Find("Truckers/Glass");
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material src = mats[i];
                if (src == null) continue;
                Texture tex = src.mainTexture;
                if (tex == null)
                {
                    string[] props = src.GetTexturePropertyNames();
                    for (int k = 0; k < props.Length; k++)
                    {
                        Texture t2 = src.GetTexture(props[k]);
                        if (t2 != null) { tex = t2; break; }
                    }
                }
                Color col = Color.white;
                if (src.HasProperty("_BaseColor")) col = src.GetColor("_BaseColor");
                else if (src.HasProperty("_Color")) col = src.GetColor("_Color");
                else if (src.HasProperty("baseColorFactor")) col = src.GetColor("baseColorFactor");
                else col = src.color;
                Debug.Log("TRUCKERS: material " + src.name + " shader " + src.shader.name + " tex " + (tex != null ? tex.name : "none") + " col " + col);

                bool isGlass = fixGlass && (src.name.ToLower().Contains("glass"));
                Material m = new Material(isGlass && glass != null ? glass : std);
                m.name = src.name + (isGlass ? "_glass" : "_lit");
                if (isGlass)
                {
                    m.SetColor("_Color", new Color(0.62f, 0.70f, 0.74f, 0.22f));
                    m.renderQueue = 3000;
                }
                else
                {
                    m.color = new Color(col.r, col.g, col.b, 1f);
                    m.SetFloat("_Glossiness", 0.35f);
                    m.SetFloat("_Metallic", 0.05f);
                    if (tex != null) m.SetTexture("_MainTex", tex);
                }
                mats[i] = m;
            }
            r.sharedMaterials = mats;
        }
    }

    static Scene BuildScene()
    {
        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);

        // ---- sky and light ----
        Shader skyShader = Shader.Find("Skybox/Procedural");
        Material sky = skyShader != null ? new Material(skyShader) : null;
        if (sky != null)
        {
            sky.SetFloat("_SunSize", 0.045f);
            sky.SetFloat("_SunSizeConvergence", 6f);
            sky.SetFloat("_AtmosphereThickness", 1.1f);
            sky.SetColor("_SkyTint", new Color(0.46f, 0.58f, 0.78f));
            sky.SetColor("_GroundColor", new Color(0.62f, 0.55f, 0.42f));
            sky.SetFloat("_Exposure", 1.25f);
            RenderSettings.skybox = sky;
        }
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 1.05f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        RenderSettings.fogDensity = 0.00055f;
        RenderSettings.fogColor = new Color(0.80f, 0.74f, 0.62f);

        GameObject lightGo = new GameObject("Sun");
        Light sun = lightGo.AddComponent<Light>();
        sun.type = LightType.Directional;
        sun.intensity = 1.25f;
        sun.color = new Color(1f, 0.96f, 0.88f);
        sun.shadows = LightShadows.Soft;
        sun.shadowStrength = 0.85f;
        lightGo.transform.rotation = Quaternion.Euler(55f, 35f, 0f);

        // ---- ground, road, posts ----
        GameObject world = new GameObject("World");

        Material sandMat = Mat("Sand", new Color(0.76f, 0.66f, 0.49f), 0.08f, 0f);
        GameObject ground = GameObject.CreatePrimitive(PrimitiveType.Plane);
        ground.name = "Ground";
        ground.transform.SetParent(world.transform, false);
        ground.transform.localScale = new Vector3(900f, 1f, 1400f);
        ground.transform.position = new Vector3(0f, -0.06f, 3200f);
        ground.GetComponent<MeshRenderer>().sharedMaterial = sandMat;
        MeshCollider groundCol = ground.GetComponent<MeshCollider>();
        if (groundCol == null) groundCol = ground.AddComponent<MeshCollider>();

        Material roadMat = Mat("Asphalt", new Color(0.13f, 0.13f, 0.14f), 0.12f, 0f);
        GameObject road = MeshObject("Road", BuildRoad(-150f, 7000f, 10f, 4.5f, 0.02f, 8f), roadMat, world.transform);
        road.isStatic = true;
        MeshCollider roadCol = road.AddComponent<MeshCollider>();
        roadCol.sharedMesh = road.GetComponent<MeshFilter>().sharedMesh;

        Material paintMat = Mat("Paint", new Color(0.92f, 0.92f, 0.90f), 0.3f, 0f);
        MeshObject("EdgeLeft", BuildRoad(-150f, 7000f, 10f, 0.10f, 0.035f, 8f, -4.1f), paintMat, world.transform);
        MeshObject("EdgeRight", BuildRoad(-150f, 7000f, 10f, 0.10f, 0.035f, 8f, 4.1f), paintMat, world.transform);
        MeshObject("CentreLine", BuildRoad(-150f, 7000f, 10f, 0.09f, 0.035f, 8f, 0f), paintMat, world.transform);

        // guardrail posts every 50 m, one mesh
        List<Vector3> pv = new List<Vector3>();
        List<Vector3> pn = new List<Vector3>();
        List<int> pt = new List<int>();
        for (float z = 0f; z < 7000f; z += 50f)
        {
            Vector3 c = RoadCenter(z);
            Vector3 t = RoadTangent(z);
            Vector3 right = Vector3.Cross(Vector3.up, t).normalized;
            AddBox(pv, pn, pt, c - right * 5.6f + Vector3.up * 0.45f, new Vector3(0.14f, 0.9f, 0.14f));
            AddBox(pv, pn, pt, c + right * 5.6f + Vector3.up * 0.45f, new Vector3(0.14f, 0.9f, 0.14f));
        }
        Mesh postsMesh = new Mesh();
        postsMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
        postsMesh.SetVertices(pv);
        postsMesh.SetNormals(pn);
        postsMesh.SetTriangles(pt, 0);
        postsMesh.RecalculateBounds();
        MeshObject("GuardrailPosts", postsMesh, Mat("Post", new Color(0.72f, 0.72f, 0.70f), 0.4f, 0.6f), world.transform);

        // low dunes far from the road
        Material duneMat = Mat("Dune", new Color(0.80f, 0.70f, 0.52f), 0.05f, 0f);
        for (int i = 0; i < 26; i++)
        {
            GameObject d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            d.name = "Dune" + i;
            d.transform.SetParent(world.transform, false);
            float side = (i % 2 == 0) ? -1f : 1f;
            float x = side * Random.Range(70f, 420f);
            float z = Random.Range(-50f, 2600f);
            d.transform.position = new Vector3(x, -6f, z);
            d.transform.localScale = new Vector3(Random.Range(120f, 320f), Random.Range(18f, 42f), Random.Range(120f, 300f));
            d.GetComponent<MeshRenderer>().sharedMaterial = duneMat;
            Object.DestroyImmediate(d.GetComponent<Collider>());
        }

        // ---- truck ----
        GameObject truck = LoadModel(K1Path);
        if (truck == null) throw new System.Exception("K1 model missing");
        truck.name = "K1_Scania";
        Bounds raw = RendererBounds(truck);
        float scale = K1TargetHeight / Mathf.Max(0.001f, raw.size.y);
        truck.transform.localScale = Vector3.one * scale;
        truck.transform.position = new Vector3(0f, 0f, 0f);
        truck.transform.rotation = Quaternion.identity;

        // which end is the cab? the tallest geometry is the cab roof or the stacks behind it.
        float topY = -1e9f, topZ = 0f;
        foreach (MeshFilter mf in truck.GetComponentsInChildren<MeshFilter>(true))
        {
            Mesh m = mf.sharedMesh;
            if (m == null) continue;
            Vector3[] vs = m.vertices;
            for (int i = 0; i < vs.Length; i += 11)
            {
                Vector3 w = mf.transform.TransformPoint(vs[i]);
                if (w.y > topY) { topY = w.y; topZ = w.z; }
            }
        }
        Debug.Log("TRUCKERS: K1 tallest point at z " + topZ + " (y " + topY + ")");
        if (topZ < 0f)
        {
            truck.transform.rotation = Quaternion.Euler(0f, 180f, 0f);
            Debug.Log("TRUCKERS: K1 came in facing -Z, turned the root 180 degrees");
        }
        ReplaceMaterials(truck, true);
        Debug.Log("TRUCKERS: K1 raw size " + raw.size + " scale " + scale);

        // physics root, keeps the model as a child so scale stays on the visual
        GameObject truckRoot = new GameObject("Truck");
        truckRoot.transform.position = new Vector3(0f, 0.18f, 0f);
        truck.transform.SetParent(truckRoot.transform, true);
        truck.transform.localPosition = Vector3.zero;
        truck.transform.localRotation = Quaternion.identity;

        Rigidbody truckRb = truckRoot.AddComponent<Rigidbody>();
        truckRb.mass = 7000f;
        truckRb.drag = 0.02f;
        truckRb.angularDrag = 2.5f;
        truckRb.interpolation = RigidbodyInterpolation.Interpolate;
        truckRb.centerOfMass = new Vector3(0f, 0.72f, -0.25f);

        // model units -> truck root space, so the 180 degree turn and the scale are both handled
        System.Func<Vector3, Vector3> M = delegate(Vector3 p)
        {
            return truckRoot.transform.InverseTransformPoint(truck.transform.TransformPoint(p));
        };

        float wr = WheelRadiusModel * scale;
        Vector3 frontAxleL = M(new Vector3(-15.1f, 6.9f, 22f));
        Vector3 frontAxleR = M(new Vector3(15.1f, 6.9f, 22f));
        Vector3 rearAxleL = M(new Vector3(-12.1f, 6.9f, -28f));
        Vector3 rearAxleR = M(new Vector3(12.1f, 6.9f, -28f));
        float frontZ = frontAxleL.z;
        float rearZ = rearAxleL.z;

        GameObject wcRoot = new GameObject("WheelColliders");
        wcRoot.transform.SetParent(truckRoot.transform, false);

        List<WheelCollider> steer = new List<WheelCollider>();
        List<WheelCollider> drive = new List<WheelCollider>();

        WheelCollider MakeWheel(string name, Vector3 pos, bool isSteer, bool isDrive)
        {
            GameObject go = new GameObject(name);
            go.transform.SetParent(wcRoot.transform, false);
            go.transform.localPosition = new Vector3(pos.x, wr + 0.05f, pos.z);
            WheelCollider w = go.AddComponent<WheelCollider>();
            w.radius = wr;
            w.suspensionDistance = 0.15f;
            w.mass = 80f;
            JointSpring spring = w.suspensionSpring;
            spring.spring = 90000f;
            spring.damper = 9000f;
            spring.targetPosition = 0.45f;
            w.suspensionSpring = spring;
            WheelFrictionCurve fwd = w.forwardFriction;
            fwd.extremumSlip = 0.4f; fwd.extremumValue = 0.9f; fwd.asymptoteSlip = 0.9f; fwd.asymptoteValue = 0.75f; fwd.stiffness = 1.8f;
            w.forwardFriction = fwd;
            WheelFrictionCurve side = w.sidewaysFriction;
            side.extremumSlip = 0.28f; side.extremumValue = 0.85f; side.asymptoteSlip = 0.6f; side.asymptoteValue = 0.6f; side.stiffness = 1.5f;
            w.sidewaysFriction = side;
            if (isSteer) steer.Add(w);
            if (isDrive) drive.Add(w);
            return w;
        }

        MakeWheel("FL", frontAxleL, true, false);
        MakeWheel("FR", frontAxleR, true, false);
        MakeWheel("RLi", rearAxleL, false, true);
        MakeWheel("RLo", new Vector3(rearAxleL.x * 1.18f, rearAxleL.y, rearAxleL.z), false, true);
        MakeWheel("RRi", rearAxleR, false, true);
        MakeWheel("RRo", new Vector3(rearAxleR.x * 1.18f, rearAxleR.y, rearAxleR.z), false, true);

        TruckVehicle vehicle = truckRoot.AddComponent<TruckVehicle>();
        vehicle.steerWheels = steer.ToArray();
        vehicle.driveWheels = drive.ToArray();

        // cockpit anchor at the driver's head
        // driver's head in MODEL units: over the wheel (x +7.9), 30.4 up, 13 forward of centre
        Vector3 eyeModel = new Vector3(7.9f, 30.4f, 13f);
        Vector3 eyeWorld = truck.transform.TransformPoint(eyeModel);
        GameObject anchor = new GameObject("CockpitAnchor");
        anchor.transform.SetParent(truckRoot.transform, true);
        anchor.transform.position = eyeWorld;
        anchor.transform.rotation = truckRoot.transform.rotation * Quaternion.Euler(3f, 0f, 0f);

        // ---- trailer ----
        GameObject trailer = LoadModel(T1Path);
        if (trailer == null) throw new System.Exception("T1 model missing");
        trailer.name = "T1_Container";
        ReplaceMaterials(trailer, false);
        // T1 comes in at about a hundredth of a metre per unit: scale it by measurement
        Bounds rawT = RendererBounds(trailer);
        float tScale = rawT.size.z > 0.001f ? 10.5f / rawT.size.z : 1f;
        trailer.transform.localScale = Vector3.one * tScale;
        Debug.Log("TRUCKERS: T1 scale " + tScale);

        // a trailer's axles sit at one end, so the end without them is the front:
        // turn the model round if its wheels came in on the +Z side
        float wheelZ = 0f;
        int wheelN = 0;
        foreach (MeshRenderer mr in trailer.GetComponentsInChildren<MeshRenderer>(true))
        {
            if (mr.transform.name.ToLower().Contains("wheel") && !mr.transform.name.ToLower().Contains("lod"))
            {
                wheelZ += mr.bounds.center.z;
                wheelN++;
            }
        }
        if (wheelN > 0 && wheelZ / wheelN > 0f)
        {
            trailer.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            Debug.Log("TRUCKERS: trailer turned round, axles were at +Z (" + wheelN + " wheel meshes)");
        }
        Bounds tb = RendererBounds(trailer);
        Debug.Log("TRUCKERS: T1 raw size " + tb.size + " center " + tb.center);

        GameObject trailerRoot = new GameObject("Trailer");
        trailer.transform.SetParent(trailerRoot.transform, false);
        trailer.transform.localPosition = Vector3.zero;
        trailer.transform.localRotation = Quaternion.identity;

        Rigidbody trRb = trailerRoot.AddComponent<Rigidbody>();
        trRb.mass = 5500f;
        trRb.drag = 0.02f;
        trRb.angularDrag = 2.5f;
        trRb.interpolation = RigidbodyInterpolation.Interpolate;

        // trailer axles from its own wheel objects when they are named
        // the wheels sit at one end of a trailer, so the kingpin is at the far end
        float frontEdge = tb.max.z;
        float backEdge = tb.min.z;
        float kingpinZ = frontEdge - 1.0f;
        float deckY = tb.min.y + Mathf.Clamp(tb.size.y * 0.62f, 0.9f, 1.4f);
        Debug.Log("TRUCKERS: trailer front " + frontEdge + " back " + backEdge + " kingpinZ " + kingpinZ + " deckY " + deckY);

        Vector3 hitchLocal = M(new Vector3(0f, 16f, -36f));
        Vector3 hitchWorld = truckRoot.transform.TransformPoint(hitchLocal);
        trailerRoot.transform.rotation = truckRoot.transform.rotation;
        trailerRoot.transform.position = hitchWorld - trailerRoot.transform.TransformPoint(new Vector3(0f, deckY, kingpinZ)) + new Vector3(0f, 0f, 0f);
        // keep the deck at hitch height
        trailerRoot.transform.position = new Vector3(trailerRoot.transform.position.x,
            truckRoot.transform.position.y + 1.18f - deckY, trailerRoot.transform.position.z);

        // trailer wheels
        GameObject twc = new GameObject("TrailerWheels");
        twc.transform.SetParent(trailerRoot.transform, false);
        float tWheelR = 0.5f;
        float[] axleOffsets = { -1.6f, -2.9f };
        foreach (float az in axleOffsets)
        {
            foreach (float sx in new float[] { -1.02f, 1.02f })
            {
                GameObject go = new GameObject("TWheel");
                go.transform.SetParent(twc.transform, false);
                go.transform.localPosition = new Vector3(sx, tWheelR, az);
                WheelCollider w = go.AddComponent<WheelCollider>();
                w.radius = tWheelR;
                w.suspensionDistance = 0.12f;
                w.mass = 60f;
                JointSpring s = w.suspensionSpring;
                s.spring = 60000f; s.damper = 7000f; s.targetPosition = 0.5f;
                w.suspensionSpring = s;
            }
        }

        ConfigurableJoint joint = truckRoot.AddComponent<ConfigurableJoint>();
        joint.connectedBody = trRb;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = hitchLocal;
        joint.connectedAnchor = new Vector3(0f, deckY, kingpinZ);
        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = ConfigurableJointMotion.Free;
        joint.angularYMotion = ConfigurableJointMotion.Free;
        joint.angularZMotion = ConfigurableJointMotion.Limited;
        // Z is the roll axis here: ConfigurableJoint only has asymmetric limits on X,
        // the Y and Z axes take one symmetric limit each
        SoftJointLimit roll = joint.angularZLimit;
        roll.limit = 22f;
        joint.angularZLimit = roll;
        joint.projectionMode = JointProjectionMode.None;

        // ---- cameras ----
        GameObject rig = new GameObject("CameraRig");
        TruckCameraRig camRig = rig.AddComponent<TruckCameraRig>();
        camRig.truck = truckRoot.transform;
        camRig.cockpitAnchor = anchor.transform;
        camRig.chaseOffset = new Vector3(0f, 6.5f, -18f);
        camRig.lookHeight = 2.2f;
        camRig.lookAhead = 14f;

        GameObject chaseGo = new GameObject("ChaseCamera");
        chaseGo.transform.SetParent(rig.transform, false);
        chaseGo.transform.position = truckRoot.transform.position + new Vector3(0f, 4.2f, -9.5f);
        Camera chase = chaseGo.AddComponent<Camera>();
        chase.fieldOfView = 60f;
        chase.nearClipPlane = 0.1f;
        chase.farClipPlane = 1400f;
        chaseGo.AddComponent<AudioListener>();

        GameObject cockGo = new GameObject("CockpitCamera");
        cockGo.transform.SetParent(rig.transform, false);
        Camera cock = cockGo.AddComponent<Camera>();
        cock.fieldOfView = 68f;
        cock.nearClipPlane = 0.03f;
        cock.farClipPlane = 900f;
        cock.enabled = false;

        camRig.chaseCamera = chase;
        camRig.cockpitCamera = cock;

        // ---- gauges, hud, audio ----
        GameObject gaugesGo = new GameObject("Gauges", typeof(RectTransform));
        gaugesGo.transform.SetParent(rig.transform, false);
        TruckGauges gauges = gaugesGo.AddComponent<TruckGauges>();
        gauges.truck = vehicle;
        gauges.cameraRig = camRig;
        gauges.cockpitCamera = cock;

        GameObject audioGo = new GameObject("TruckAudio");
        audioGo.transform.SetParent(truckRoot.transform, false);
        TruckAudio audioRig = audioGo.AddComponent<TruckAudio>();
        audioRig.truck = vehicle;
        audioRig.engineIdleLoop = LoadClip("engine_idle");
        audioRig.engineLoadLoop = LoadClip("engine_load");
        audioRig.engineStartClip = LoadClip("engine_start");
        audioRig.engineStopClip = LoadClip("engine_stop");
        audioRig.windLoop = LoadClip("wind_loop");
        audioRig.tyreLoop = LoadClip("tyre_loop");
        audioRig.hornClip = LoadClip("horn");

        GameObject hudGo = new GameObject("Hud");
        TruckHud hud = hudGo.AddComponent<TruckHud>();
        hud.truck = vehicle;
        hud.cameraRig = camRig;
        hud.audioRig = audioRig;

        GameObject statsGo = new GameObject("Stats");
        TruckStats stats = statsGo.AddComponent<TruckStats>();
        stats.root = truckRoot.transform;

        // event system so the touch buttons work
        GameObject es = new GameObject("EventSystem");
        es.AddComponent<UnityEngine.EventSystems.EventSystem>();
        es.AddComponent<UnityEngine.EventSystems.StandaloneInputModule>();

        return scene;
    }


    // ---------------------------------------------------------------- stills
    // Renders both cameras to PNG inside the build run. This is the in-engine picture:
    // same scene, same cameras, same materials that go into the APK.

    // The container runs the editor under "bash -l", which resets the working directory to
    // the home folder, so relative paths land somewhere that never reaches the runner.
    static string OutDir()
    {
        string env = System.Environment.GetEnvironmentVariable("TRUCKERS_OUT");
        if (!string.IsNullOrEmpty(env)) { Directory.CreateDirectory(env); return env; }
        if (Directory.Exists("/ci"))
        {
            Directory.CreateDirectory("/ci/Builds");
            return "/ci/Builds";
        }
        Directory.CreateDirectory("Builds");
        return "Builds";
    }

    [MenuItem("Truckers/Render Stills")]
    public static void RenderStillsOnly()
    {
        try
        {
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            RenderStills();
            EditorApplication.Exit(0);
        }
        catch (System.Exception e)
        {
            Debug.LogError("TRUCKERS: stills exception " + e);
            EditorApplication.Exit(1);
        }
    }

    static void RenderStills()
    {
        string outDir = OutDir();
        GameObject truck = GameObject.Find("Truck");
        Camera chase = null, cock = null;
        foreach (Camera c in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (c.name == "ChaseCamera") chase = c;
            if (c.name == "CockpitCamera") cock = c;
        }
        if (truck == null || chase == null || cock == null)
        {
            Debug.LogError("TRUCKERS: could not find the cameras for the stills");
            return;
        }

        // chase camera, positioned the way the rig would put it
        chase.transform.position = truck.transform.TransformPoint(new Vector3(0f, 4.2f, -9.5f));
        Vector3 look = truck.transform.position + Vector3.up * 1.6f + truck.transform.forward * 8f;
        chase.transform.rotation = Quaternion.LookRotation(look - chase.transform.position, Vector3.up);
        RenderCamera(chase, outDir + "/still-chase.png", 1280, 720);

        // cockpit camera at the driver's head
        Transform anchor = GameObject.Find("CockpitAnchor") != null ? GameObject.Find("CockpitAnchor").transform : null;
        if (anchor != null)
        {
            cock.transform.position = anchor.position;
            cock.transform.rotation = anchor.rotation;
        }
        TruckGauges gauges = Object.FindFirstObjectByType<TruckGauges>();
        if (gauges != null)
        {
            gauges.cockpitCamera = cock;
            gauges.BuildNow();
            if (gauges.canvasRoot != null) gauges.canvasRoot.SetActive(true);
        }
        RenderCamera(cock, outDir + "/still-cockpit.png", 1280, 720);

        // a second cockpit frame looking slightly down at the cluster
        cock.transform.rotation = (anchor != null ? anchor.rotation : cock.transform.rotation) * Quaternion.Euler(16f, 0f, 0f);
        RenderCamera(cock, outDir + "/still-dash.png", 1280, 720);

        // a top view, to check the rig sits on the road and faces the right way
        chase.transform.position = truck.transform.position + new Vector3(0f, 42f, -6f);
        chase.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        RenderCamera(chase, outDir + "/still-top.png", 900, 900);

        // and one from outside, three quarters
        chase.transform.position = truck.transform.TransformPoint(new Vector3(7.5f, 3.2f, 6.5f));
        chase.transform.rotation = Quaternion.LookRotation(truck.transform.position + Vector3.up * 1.8f - chase.transform.position, Vector3.up);
        RenderCamera(chase, outDir + "/still-outside.png", 1280, 720);
    }

    static void RenderCamera(Camera cam, string path, int w, int h)
    {
        RenderTexture rt = new RenderTexture(w, h, 24, RenderTextureFormat.ARGB32);
        RenderTexture prevTarget = cam.targetTexture;
        bool prevEnabled = cam.enabled;
        cam.targetTexture = rt;
        cam.enabled = true;
        cam.Render();
        RenderTexture.active = rt;
        Texture2D tex = new Texture2D(w, h, TextureFormat.RGB24, false);
        tex.ReadPixels(new Rect(0, 0, w, h), 0, 0);
        tex.Apply();
        RenderTexture.active = null;
        cam.targetTexture = prevTarget;
        cam.enabled = prevEnabled;
        File.WriteAllBytes(path, tex.EncodeToPNG());
        Object.DestroyImmediate(tex);
        rt.Release();
        Object.DestroyImmediate(rt);
        Debug.Log("TRUCKERS: wrote " + path);
    }

    static AudioClip LoadClip(string name)
    {
        string[] exts = { ".wav", ".ogg", ".mp3" };
        foreach (string e in exts)
        {
            AudioClip c = AssetDatabase.LoadAssetAtPath<AudioClip>("Assets/Truckers/Audio/" + name + e);
            if (c != null) return c;
        }
        Debug.Log("TRUCKERS: no audio clip for " + name);
        return null;
    }
}
