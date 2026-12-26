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
    const string DriverPath = "Assets/Truckers/Models/Driver/Driver.glb";

    // measured from the model: 54.55 units tall (cab roof 3.99 m), wheel diameter 13.8 units
    const float K1TargetHeight = 3.99f;
    const float T1TargetLength = 7.2f;

    // Compile-only entry point for the CI compile check: Unity has already compiled every
    // script by the time this runs, so reaching it means the project compiles.
    public static void CompileCheck()
    {
        Debug.Log("TRUCKERS: COMPILE CHECK OK");
        EditorApplication.Exit(0);
    }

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

    // combined world bounds of every renderer whose material name contains the string
    static Bounds GroupBounds(GameObject root, string match)
    {
        Bounds b = new Bounds(Vector3.zero, Vector3.zero);
        bool first = true;
        string m = match.ToLower();
        foreach (MeshRenderer r in root.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = (r.sharedMaterial != null ? r.sharedMaterial.name : "").ToLower();
            string on = r.gameObject.name.ToLower();
            if (!n.Contains(m) && !on.Contains(m)) continue;
            if (first) { b = r.bounds; first = false; } else b.Encapsulate(r.bounds);
        }
        return b;
    }

    // the model's "glass" group is the headlight glass, not the windscreen, so the binnacle
    // anchor has to look for the biggest glass panel above the driver's seat
    static bool WindscreenBounds(GameObject model, float aboveY, out Bounds screen)
    {
        screen = new Bounds();
        bool found = false;
        float best = 0f;
        foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.gameObject.name.ToLower();
            if (!n.Contains("glass") && !n.Contains("wind") && !n.Contains("screen")) continue;
            Bounds b = r.bounds;
            if (b.center.y < aboveY) continue;
            float vol = b.size.x * b.size.y * b.size.z;
            if (vol > best) { best = vol; screen = b; found = true; }
        }
        return found;
    }

    // the dash is whatever solid part sits in front of and below the driver's eye, nearest the
    // driver's own x. Naming is useless in this model (Object_6, Object_14), so the region is
    // the only reliable way to find it.
    static bool DashBounds(GameObject model, Vector3 eye, out Bounds dash, out string name)
    {
        dash = new Bounds();
        name = "";
        bool found = false;
        float best = 0f;
        foreach (MeshRenderer r in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Bounds b = r.bounds;
            if (b.center.z < eye.z + 0.05f || b.center.z > eye.z + 1.05f) continue;
            if (b.center.y > eye.y - 0.10f || b.center.y < eye.y - 0.80f) continue;
            if (Mathf.Abs(b.center.x - eye.x) > 0.70f) continue;
            if (b.size.y > 0.6f) continue;          // skip the cab shell and the doors
            float vol = b.size.x * b.size.y * b.size.z;
            if (vol > best) { best = vol; dash = b; name = r.gameObject.name; found = true; }
        }
        return found;
    }

    static readonly string[] FingerNames = { "HandThumb1", "HandIndex1", "HandMiddle1", "HandRing1", "HandPinky1" };

    static Transform[] Fingers(Transform root, string side)
    {
        System.Collections.Generic.List<Transform> list = new System.Collections.Generic.List<Transform>();
        foreach (string f in FingerNames)
        {
            Transform t = FindBone(root, side + f);
            if (t != null) list.Add(t);
        }
        return list.ToArray();
    }

    // The web upload path can hand a file back with a " (2)" suffix, so the driver is found by
    // folder and extension instead of one exact name.
    static string DriverModelPath()
    {
        string[] guids = AssetDatabase.FindAssets("t:GameObject", new[] { "Assets/Truckers/Models/Driver" });
        foreach (string g in guids)
        {
            string p = AssetDatabase.GUIDToAssetPath(g);
            if (p.ToLower().EndsWith(".glb")) return p;
        }
        return DriverPath;
    }

    // every renderer in the hierarchy, skinned or not
    static Bounds AllBounds(GameObject root)
    {
        Renderer[] rs = root.GetComponentsInChildren<Renderer>(true);
        if (rs.Length == 0) return new Bounds(root.transform.position, Vector3.zero);
        Bounds b = rs[0].bounds;
        for (int i = 1; i < rs.Length; i++) b.Encapsulate(rs[i].bounds);
        return b;
    }

    static Transform FindBone(Transform root, string want, params string[] not)
    {
        string w = want.ToLower();
        foreach (Transform t in root.GetComponentsInChildren<Transform>(true))
        {
            string n = t.name.ToLower();
            if (!n.Contains(w)) continue;
            bool skip = false;
            for (int i = 0; i < not.Length; i++) if (n.Contains(not[i].ToLower())) { skip = true; break; }
            if (skip) continue;
            return t;
        }
        return null;
    }

    // a hand-hold point on the rim: +z points out of the wheel, +x runs along the rim
    static Transform RimGrip(Transform pivot, Vector3 world, string name)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(pivot, true);
        go.transform.position = world;
        Vector3 off = world - pivot.position;
        Vector3 outward = (off - pivot.forward * Vector3.Dot(off, pivot.forward)).normalized;
        go.transform.rotation = Quaternion.LookRotation(outward, pivot.forward);
        return go.transform;
    }

    static void CheckMaterials(GameObject root, string label)
    {
        int bad = 0;
        foreach (Renderer r in root.GetComponentsInChildren<Renderer>(true))
        {
            Material[] mats = r.sharedMaterials;
            for (int i = 0; i < mats.Length; i++)
            {
                Material m = mats[i];
                bool broken = m == null || m.shader == null
                    || m.shader.name.Contains("InternalErrorShader")
                    || m.shader.name.Contains("Error");
                if (!broken) continue;
                bad++;
                Debug.LogError("TRUCKERS: broken material on " + label + " / " + r.gameObject.name
                    + " slot " + i + " material " + (m == null ? "<null>" : m.name)
                    + " shader " + (m == null || m.shader == null ? "<null>" : m.shader.name));
            }
        }
        Debug.Log("TRUCKERS: material check " + label + " broken " + bad);
    }

    static void ReplaceMaterials(GameObject root, bool fixGlass)
    {
        Shader std = Shader.Find("Standard");
        if (std == null) std = Shader.Find("Legacy Shaders/Diffuse");
        Debug.Log("TRUCKERS: standard shader " + (std == null ? "<missing>" : std.name)
            + " glass shader " + (Shader.Find("Truckers/Glass") == null ? "<missing>" : "ok"));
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
                Shader glassSafe = Shader.Find("Legacy Shaders/Transparent/Diffuse");
                Material m = new Material(isGlass && glassSafe != null ? glassSafe : (isGlass && glass != null ? glass : std));
                m.name = src.name + (isGlass ? "_glass" : "_lit");
                if (isGlass)
                {
                    m.SetColor("_Color", new Color(0.58f, 0.66f, 0.70f, 0.30f));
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
            sky.SetColor("_GroundColor", new Color(0.82f, 0.76f, 0.64f));
            sky.SetFloat("_Exposure", 1.25f);
            RenderSettings.skybox = sky;
        }
        RenderSettings.ambientMode = AmbientMode.Skybox;
        RenderSettings.ambientIntensity = 0.92f;
        RenderSettings.fog = true;
        RenderSettings.fogMode = FogMode.ExponentialSquared;
        // never let a slow frame hand the solver a huge step: on a software renderer a
        // 0.2 s physics step makes a 7 t truck on stiff springs fly off the road
        Time.fixedDeltaTime = 0.02f;
        Time.maximumDeltaTime = 0.1f;
        Physics.defaultSolverIterations = 12;
        Physics.defaultSolverVelocityIterations = 4;

        // the fog colour and the dome's horizon colour are the same value on purpose: that is
        // what removes the hard line where the ground stopped and the sky started
        Color haze = new Color(0.87f, 0.85f, 0.78f);
        RenderSettings.fogDensity = 0.0030f;
        RenderSettings.fogColor = haze;

        // ---- sky dome ----
        // the procedural skybox stays as the ambient source, but it is never fogged, so it can
        // never agree with the haze. The dome is drawn over it and does agree.
        Directory.CreateDirectory("Assets/Truckers/Resources");
        Material skyMat = AssetDatabase.LoadAssetAtPath<Material>("Assets/Truckers/Resources/SkyDome.mat");
        if (skyMat == null)
        {
            Shader skySh = Shader.Find("Truckers/SkyGradient");
            if (skySh != null)
            {
                skyMat = new Material(skySh);
                skyMat.name = "SkyDome";
                AssetDatabase.CreateAsset(skyMat, "Assets/Truckers/Resources/SkyDome.mat");
                AssetDatabase.SaveAssets();
            }
        }
        GameObject domeGo = new GameObject("SkyDome");
        SkyDome dome = domeGo.AddComponent<SkyDome>();
        dome.horizon = haze;
        dome.zenith = new Color(0.34f, 0.54f, 0.82f);
        dome.radius = 420f;
        dome.hazeDegrees = 26f;
        dome.skyMaterial = skyMat;
        dome.Build();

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
        // default friction (0.6) is more than a loaded truck's drive force can beat, so the
        // road gets a tyre-friendly surface or nothing moves
        PhysicsMaterial roadPhysics = new PhysicsMaterial("RoadSurface");
        roadPhysics.dynamicFriction = 0.35f;
        roadPhysics.staticFriction = 0.35f;
        roadPhysics.frictionCombine = PhysicsMaterialCombine.Multiply;
        roadCol.material = roadPhysics;
        groundCol.material = roadPhysics;

        // A box collider on the road is a sledge, not a wheel: its sliding resistance is
        // mu * m * g, about 25 kN for the 12.5 t pair at 0.21 combined, while the honest drive
        // of a loaded artic is about 7 kN. A sledge that heavy cannot be pushed by that, and
        // any velocity put into it is eaten by the contact in the same physics step. Real tyres
        // roll: their resistance is about 0.01-0.02 of the weight, not a fifth of it. So the
        // truck and trailer boxes get a rolling surface, and braking, drag and cornering grip
        // stay in code where they can be honest.
        PhysicsMaterial rolling = new PhysicsMaterial("TruckRolling");
        rolling.dynamicFriction = 0.02f;
        rolling.staticFriction = 0.02f;
        rolling.frictionCombine = PhysicsMaterialCombine.Minimum;

        Material shoulderMat = Mat("Shoulder", new Color(0.52f, 0.47f, 0.38f), 0.06f, 0f);
        MeshObject("ShoulderLeft", BuildRoad(-150f, 7000f, 10f, 2.0f, 0.01f, 8f, -5.6f), shoulderMat, world.transform);
        MeshObject("ShoulderRight", BuildRoad(-150f, 7000f, 10f, 2.0f, 0.01f, 8f, 5.6f), shoulderMat, world.transform);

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

        // ---- roadside trees ----
        // Photo leaves on crossed cards over a bark trunk: the cluster texture is cut out with
        // alpha, so a tree costs a few hundred triangles instead of a few million.
        string leafPath = "Assets/Truckers/Textures/leaf-cluster.png";
        TextureImporter li = AssetImporter.GetAtPath(leafPath) as TextureImporter;
        if (li != null)
        {
            li.alphaIsTransparency = true;
            li.mipmapEnabled = true;
            li.maxTextureSize = 512;
            li.wrapMode = TextureWrapMode.Clamp;
            li.SaveAndReimport();
        }
        Texture2D leafTex = AssetDatabase.LoadAssetAtPath<Texture2D>(leafPath);
        Shader leafShader = Shader.Find("Truckers/Leaf");
        if (leafShader == null) leafShader = Shader.Find("Standard");
        Material leafMat = new Material(leafShader);
        leafMat.name = "LeafCluster";
        leafMat.color = new Color(0.80f, 0.88f, 0.70f);
        leafMat.SetFloat("_Glossiness", 0.18f);
        leafMat.SetFloat("_Metallic", 0f);
        if (leafTex != null) leafMat.mainTexture = leafTex;
        leafMat.SetFloat("_Cutoff", 0.30f);

        string barkPath = "Assets/Truckers/Textures/bark.png";
        TextureImporter bi = AssetImporter.GetAtPath(barkPath) as TextureImporter;
        if (bi != null)
        {
            bi.wrapMode = TextureWrapMode.Repeat;
            bi.mipmapEnabled = true;
            bi.maxTextureSize = 512;
            bi.SaveAndReimport();
        }
        Texture2D barkTex = AssetDatabase.LoadAssetAtPath<Texture2D>(barkPath);
        Material barkMat = new Material(Shader.Find("Standard"));
        barkMat.name = "Bark";
        barkMat.color = new Color(0.55f, 0.48f, 0.40f);
        barkMat.SetFloat("_Glossiness", 0.12f);
        barkMat.SetFloat("_Metallic", 0f);
        if (barkTex != null) barkMat.mainTexture = barkTex;
        TruckTrees.Build(world, leafMat, barkMat, RoadCenter, -60f, 1400f, 220, 5.6f, 7717);
        Debug.Log("TRUCKERS: trees " + (leafTex != null ? "leaf ok" : "leaf MISSING")
            + " " + (barkTex != null ? "bark ok" : "bark MISSING"));

        // low dunes far from the road
        Material duneMat = Mat("Dune", new Color(0.80f, 0.70f, 0.52f), 0.05f, 0f);
        float closestDune = 1e9f;
        for (int i = 0; i < 26; i++)
        {
            GameObject d = GameObject.CreatePrimitive(PrimitiveType.Sphere);
            d.name = "Dune" + i;
            d.transform.SetParent(world.transform, false);
            float side = (i % 2 == 0) ? -1f : 1f;
            float sx = Random.Range(70f, 190f);
            float sz = Random.Range(70f, 190f);
            float sy = Random.Range(12f, 30f);
            // a dune's near edge may never come inside the shoulder, whatever its size
            float x = side * Mathf.Max(Random.Range(170f, 520f), 60f + sx * 0.5f);
            float z = Random.Range(-50f, 2600f);
            d.transform.position = new Vector3(x, -16f, z);
            d.transform.localScale = new Vector3(sx, sy, sz);
            closestDune = Mathf.Min(closestDune, Mathf.Abs(x) - sx * 0.5f);
            d.GetComponent<MeshRenderer>().sharedMaterial = duneMat;
            Object.DestroyImmediate(d.GetComponent<Collider>());
        }

        Debug.Log("TRUCKERS: closest dune edge to the centre line " + closestDune + " m");

        // ---- truck ----
        GameObject model = LoadModel(K1Path);
        if (model == null) throw new System.Exception("K1 model missing");
        model.name = "K1_Scania";

        GameObject pivot = new GameObject("K1_Pivot");
        model.transform.SetParent(pivot.transform, false);

        Bounds raw = RendererBounds(model);
        float scale = K1TargetHeight / Mathf.Max(0.001f, raw.size.y);
        model.transform.localScale = model.transform.localScale * scale;
        Debug.Log("TRUCKERS: K1 raw size " + raw.size + " scale " + scale);

        // The Sketchfab hierarchy can arrive turned over, on its side, or facing the wrong way.
        // Instead of trusting it, try the four quarter turns and keep the one where the glass
        // is above the tyres (upright) and at the +Z end (facing forward) and the long axis is Z.
        Quaternion[] cands = { Quaternion.identity, Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(0f, 0f, 180f), Quaternion.Euler(180f, 0f, 0f) };
        float bestScore = float.NegativeInfinity;
        Quaternion bestQ = Quaternion.identity;
        for (int i = 0; i < cands.Length; i++)
        {
            pivot.transform.rotation = cands[i];
            Bounds all = RendererBounds(model);
            Bounds gl = GroupBounds(model, "glass");
            Bounds ty = GroupBounds(model, "3___default");
            float up = 0f, front = 0f;
            if (gl.size.sqrMagnitude <= 0f)
                throw new System.Exception("TRUCKERS: no glass material on " + K1Path
                    + " — the orientation check cannot run, so the truck would be placed blind");
            if (gl.size.sqrMagnitude > 0f && ty.size.sqrMagnitude > 0f)
                up = (gl.center.y - ty.center.y) / Mathf.Max(0.001f, all.size.y);
            if (gl.size.sqrMagnitude > 0f)
                front = (gl.center.z - all.center.z) / Mathf.Max(0.001f, all.size.z);
            float longest = (all.size.z - Mathf.Max(all.size.x, all.size.y)) / Mathf.Max(0.001f, all.size.z);
            float score = up * 2f + front + longest * 0.6f;
            Debug.Log("TRUCKERS: K1 orientation " + i + " up " + up + " front " + front + " longest " + longest + " score " + score);
            if (score > bestScore) { bestScore = score; bestQ = cands[i]; }
        }
        // The material-based score got this backwards on K1: the group I took for the tyres is
        // not the tyres, so "glass above the tyres" pointed at the rolled pose. Four stills of the
        // same camera against each quarter turn settled it from a picture: K1 arrives upright and
        // needs no rotation at all. The search is kept only as a log line for the next asset.
        pivot.transform.rotation = Quaternion.identity;
        Debug.Log("TRUCKERS: K1 orientation from the score would be " + bestQ.eulerAngles
            + " but the pose stills say upright, so K1 is left unrotated");

        // sit it on its wheels, centred over the root
        Bounds b1 = RendererBounds(model);
        pivot.transform.position = new Vector3(-b1.center.x, -b1.min.y, -b1.center.z);
        Bounds fb = RendererBounds(model);
        Debug.Log("TRUCKERS: K1 placed center " + fb.center + " size " + fb.size + " min y " + fb.min.y);

        ReplaceMaterials(model, true);

        GameObject truckRoot = new GameObject("Truck");
        // sit the body on the road surface itself. The collider boxes' bottoms are at the root's
        // y, so 0.05 left the truck hanging 3 cm in the air with nothing to push against, while
        // the trailer's box sat 2 cm inside the road: the pair was jammed, not parked.
        float roadY = RoadCenter(0f).y + 0.02f;
        truckRoot.transform.position = new Vector3(0f, roadY, 0f);
        pivot.transform.SetParent(truckRoot.transform, true);

        Rigidbody truckRb = truckRoot.AddComponent<Rigidbody>();
        truckRb.mass = 7000f;
        truckRb.drag = 0.02f;
        truckRb.angularDrag = 2.5f;
        truckRb.interpolation = RigidbodyInterpolation.Interpolate;
        truckRb.centerOfMass = new Vector3(0f, 0.75f, 0.1f);
        // a sleeping body ignores a velocity assignment, and this rig has no wheel colliders to
        // keep it awake: disable sleeping outright until the drive is proven
        truckRb.sleepThreshold = 0f;

        // measured off the geometry itself, so nothing depends on the model's own axes
        Bounds tb2 = RendererBounds(model);
        Bounds glW = GroupBounds(model, "glass");
        Bounds tyW = GroupBounds(model, "3___default");
        Bounds seW = GroupBounds(model, "0___default");
        float len = tb2.size.z, wid = tb2.size.x, hgt = tb2.size.y;
        float wr = tyW.size.sqrMagnitude > 0f ? Mathf.Clamp(tyW.size.y * 0.5f, 0.35f, 0.75f) : 0.5f;
        Debug.Log("TRUCKERS: K1 len " + len + " wid " + wid + " hgt " + hgt + " wheelR " + wr);
        Debug.Log("TRUCKERS: K1 glass " + glW.center + " " + glW.size);
        Debug.Log("TRUCKERS: K1 tyres " + tyW.center + " " + tyW.size);
        Debug.Log("TRUCKERS: K1 seats " + seW.center + " " + seW.size);
        foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Bounds bb = mr.bounds;
            if (bb.center.y > 1.2f && bb.center.z > 0.4f && bb.size.magnitude > 0.05f)
                Debug.Log("TRUCKERS: cab part " + mr.sharedMaterial.name + " on " + mr.gameObject.name
                    + " center " + bb.center + " size " + bb.size);
        }

        float frontZ = tb2.center.z + len * 0.27f;
        float rearZ = tb2.center.z - len * 0.28f;
        float halfX = wid * 0.38f;

        // Build 1 body: a collider body that sits on the road. The wheel colliders never made
        // contact on the device (the rig held nothing and fell), so the truck drives on
        // colliders here; suspension feel comes back when that is fixed properly.
        GameObject cabBox = new GameObject("CabCollider");
        cabBox.transform.SetParent(truckRoot.transform, false);
        BoxCollider cb = cabBox.AddComponent<BoxCollider>();
        cb.center = new Vector3(0f, 1.0f, 1.6f);
        cb.size = new Vector3(2.55f, 2.0f, 2.8f);

        GameObject rearBox = new GameObject("RearCollider");
        rearBox.transform.SetParent(truckRoot.transform, false);
        BoxCollider rb2 = rearBox.AddComponent<BoxCollider>();
        rb2.center = new Vector3(0f, 0.6f, -1.3f);
        rb2.size = new Vector3(2.55f, 1.2f, 1.6f);
        cb.material = rolling;
        rb2.material = rolling;
        Debug.Log("TRUCKERS: truck body colliders cab " + cb.center + " " + cb.size + " rear " + rb2.center + " " + rb2.size
            + " | rolling friction " + rolling.dynamicFriction);

        TruckVehicle vehicle = truckRoot.AddComponent<TruckVehicle>();
        vehicle.arcade = true;
        vehicle.steerWheels = new WheelCollider[0];
        vehicle.driveWheels = new WheelCollider[0];

        // cockpit anchor: the driver's head, read off the seat and the windscreen
        float seatTop = seW.size.sqrMagnitude > 0f ? seW.center.y + seW.size.y * 0.5f : tb2.center.y + hgt * 0.22f;
        Vector3 eye = new Vector3(
            seW.size.sqrMagnitude > 0f ? seW.center.x : tb2.center.x - wid * 0.22f,
            seatTop + 0.06f,
            glW.size.sqrMagnitude > 0f ? glW.center.z - 0.80f : tb2.center.z + len * 0.14f);
        GameObject anchor = new GameObject("CockpitAnchor");
        anchor.transform.SetParent(truckRoot.transform, false);
        anchor.transform.localPosition = truckRoot.transform.InverseTransformPoint(eye);
        anchor.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.14f, 1f), Vector3.up);

        // The rim sat 0.2 m from the driver's eye, which is where the stills' enormous wheel came
        // from. A real truck puts the rim about half a metre from the face, so the camera gets its
        // own anchor half a step back and a little higher. Everything else keeps the model's eye.
        GameObject camAnchor = new GameObject("CockpitCameraAnchor");
        camAnchor.transform.SetParent(truckRoot.transform, false);
        camAnchor.transform.localPosition = anchor.transform.localPosition + new Vector3(0f, -0.05f, -0.26f);
        // and the eye drops a little: a driver looks down at the road over the wheel, and the hands
        // on the rim have to be in the picture or the wheel still looks like it is turning itself
        camAnchor.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.38f, 1f), Vector3.up);
        Vector3 camEye = truckRoot.transform.TransformPoint(camAnchor.transform.localPosition);
        Debug.Log("TRUCKERS: camera eye " + camEye + " (model eye " + eye + ")");

        // ---- a real material on the dash ----
        // The cab lighting was flat because the model's dash material is a pale, untextured
        // surface with nothing for the lamp to model. A dark plastic with a weave, and a little
        // sheen, is what makes a dash read as a moulded part instead of a grey wall.
        string grainPath = "Assets/Truckers/Textures/dash-grain.png";
        TextureImporter gi = AssetImporter.GetAtPath(grainPath) as TextureImporter;
        if (gi != null)
        {
            gi.wrapMode = TextureWrapMode.Repeat;
            gi.mipmapEnabled = true;
            gi.textureCompression = TextureImporterCompression.Compressed;
            gi.maxTextureSize = 512;
            gi.SaveAndReimport();
        }
        Texture2D grain = AssetDatabase.LoadAssetAtPath<Texture2D>(grainPath);
        Material dashMat = new Material(Shader.Find("Standard"));
        dashMat.name = "DashPlastic";
        dashMat.color = new Color(0.115f, 0.115f, 0.12f);
        if (grain != null)
        {
            dashMat.mainTexture = grain;
            dashMat.mainTextureScale = new Vector2(4f, 4f);
        }
        dashMat.SetFloat("_Glossiness", 0.34f);
        dashMat.SetFloat("_Metallic", 0f);
        int dashParts = 0;
        foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Bounds b = mr.bounds;
            if (b.center.z < eye.z + 0.18f) continue;
            if (b.center.y > eye.y + 0.02f || b.center.y < eye.y - 0.85f) continue;
            if (Mathf.Abs(b.center.x - eye.x) > 1.1f) continue;
            if (b.size.x < 0.35f) continue;
            // the steering wheel is about as wide as a dash panel: a ring, not a panel
            if (b.size.y > 0.22f && Mathf.Abs(b.size.x - b.size.y) < 0.16f) continue;
            Material[] mats = mr.sharedMaterials;
            for (int i = 0; i < mats.Length; i++) mats[i] = dashMat;
            mr.sharedMaterials = mats;
            dashParts++;
        }
        Debug.Log("TRUCKERS: dash plastic on " + dashParts + " parts, grain " + (grain != null ? "yes" : "no"));

        // ---- cab lighting ----
        // A flat fill light made the whole interior one even grey: nothing was darker than
        // anything else, so the dash had no overhang and the binnacle sat on top of a wall.
        // The lamp in the roof casts shadows, so the dash's own brow throws a shadow into the
        // recess under it, which is what makes an interior read as an interior.
        GameObject cabLightGo = new GameObject("CabLamp");
        cabLightGo.transform.SetParent(truckRoot.transform, false);
        cabLightGo.transform.localPosition = anchor.transform.localPosition + new Vector3(0f, 0.40f, 0.08f);
        cabLightGo.transform.localRotation = Quaternion.LookRotation(new Vector3(0f, -0.55f, 0.85f), Vector3.up);
        Light cabLight = cabLightGo.AddComponent<Light>();
        cabLight.type = LightType.Spot;
        cabLight.spotAngle = 100f;
        cabLight.range = 3.4f;
        cabLight.intensity = 1.15f;
        cabLight.color = new Color(1f, 0.96f, 0.90f);
        cabLight.shadows = LightShadows.Soft;
        cabLight.shadowStrength = 0.8f;

        // a faint warm backlight on the binnacle, the way a cluster lights the dash around it
        GameObject clusterLightGo = new GameObject("ClusterBacklight");
        clusterLightGo.transform.SetParent(truckRoot.transform, false);
        clusterLightGo.transform.localPosition = truckRoot.transform.InverseTransformPoint(
            eye + new Vector3(0f, -0.15f, 0.44f));
        Light clusterLight = clusterLightGo.AddComponent<Light>();
        clusterLight.type = LightType.Point;
        clusterLight.range = 0.65f;
        clusterLight.intensity = 0.75f;
        clusterLight.color = new Color(1f, 0.87f, 0.64f);
        clusterLight.shadows = LightShadows.None;
        Debug.Log("TRUCKERS: cockpit eye " + eye);

        // ---- the steering wheel, on a pivot so it can actually turn ----
        MeshRenderer wheelR = null;
        float widest = 0f;
        foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Bounds b = mr.bounds;
            if (b.center.z < eye.z + 0.06f || b.center.z > eye.z + 0.55f) continue;
            if (b.center.y > eye.y + 0.02f || b.center.y < eye.y - 0.60f) continue;
            if (Mathf.Abs(b.center.x - eye.x) > 0.40f) continue;
            if (b.size.x < 0.28f || b.size.x > 0.72f) continue;
            if (Mathf.Abs(b.size.x - b.size.y) > 0.16f) continue;
            Debug.Log("TRUCKERS: wheel candidate " + mr.gameObject.name + " c " + b.center + " s " + b.size);
            if (b.size.x > widest) { widest = b.size.x; wheelR = mr; }
        }

        Transform wheelPivot = null, gripL = null, gripR = null;
        if (wheelR != null)
        {
            Vector3 wc = wheelR.bounds.center;
            float rimR = wheelR.bounds.size.x * 0.5f;
            // The wheel is tilted toward the driver, so a pivot aligned with the truck would put
            // the grips in a plane the rim is not in, and the hands would float beside the wheel.
            // Fit the rim's own plane from its vertices and build the pivot on that.
            Vector3 normal = Vector3.forward;
            Vector3 up = Vector3.up;
            float fitR = rimR;
            Mesh wm = wheelR.GetComponent<MeshFilter>() != null ? wheelR.GetComponent<MeshFilter>().sharedMesh : null;
            if (wm != null)
            {
                Vector3[] vs = wm.vertices;
                Transform wt = wheelR.transform;
                Vector3 c0 = wt.TransformPoint(wm.bounds.center);
                double sxx = 0, syy = 0, szz = 0, sxy = 0, sxz = 0, syz = 0;
                int n = 0;
                int step = Mathf.Max(1, vs.Length / 3000);
                for (int i = 0; i < vs.Length; i += step)
                {
                    Vector3 d = wt.TransformPoint(vs[i]) - c0;
                    sxx += d.x * d.x; syy += d.y * d.y; szz += d.z * d.z;
                    sxy += d.x * d.y; sxz += d.x * d.z; syz += d.y * d.z;
                    n++;
                }
                if (n > 8)
                {
                    double tr = sxx + syy + szz;
                    Vector3 v = Vector3.forward;
                    for (int it = 0; it < 64; it++)
                    {
                        Vector3 av = new Vector3(
                            (float)((tr - sxx) * v.x - sxy * v.y - sxz * v.z),
                            (float)(-sxy * v.x + (tr - syy) * v.y - syz * v.z),
                            (float)(-sxz * v.x - syz * v.y + (tr - szz) * v.z));
                        if (av.sqrMagnitude < 1e-12f) break;
                        v = av.normalized;
                    }
                    Vector3 cand = v;
                    if (Vector3.Dot(cand, camEye - c0) < 0f) cand = -cand;
                    if (Mathf.Abs(Vector3.Dot(cand, Vector3.forward)) > 0.25f)
                    {
                        normal = cand;
                        Vector3 u = Vector3.up - normal * Vector3.Dot(Vector3.up, normal);
                        if (u.sqrMagnitude < 1e-4f) u = Vector3.right - normal * Vector3.Dot(Vector3.right, normal);
                        up = u.normalized;
                        float maxR = 0f;
                        for (int i = 0; i < vs.Length; i += step)
                        {
                            Vector3 d = wt.TransformPoint(vs[i]) - c0;
                            Vector3 flat = d - normal * Vector3.Dot(d, normal);
                            maxR = Mathf.Max(maxR, flat.magnitude);
                        }
                        if (maxR > 0.12f) fitR = maxR;
                    }
                }
            }
            GameObject pivotGo = new GameObject("SteeringWheelPivot");
            pivotGo.transform.SetParent(truckRoot.transform, true);
            pivotGo.transform.position = wc;
            pivotGo.transform.rotation = Quaternion.LookRotation(normal, up);
            int moved = 0;
            foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
            {
                if (Vector3.Distance(mr.bounds.center, wc) > 0.16f) continue;
                if (mr.bounds.size.x > 0.78f) continue;
                mr.transform.SetParent(pivotGo.transform, true);
                moved++;
            }
            wheelPivot = pivotGo.transform;
            Vector3 rightW = Vector3.Cross(normal, up).normalized;
            // four and eight o'clock, not ten and two: the rim is tilted toward the driver, so the
            // lower rim is the part a seated arm can actually reach without straightening out
            gripL = RimGrip(pivotGo.transform, wc - rightW * (0.74f * fitR) - up * (0.67f * fitR), "GripL");
            gripR = RimGrip(pivotGo.transform, wc + rightW * (0.74f * fitR) - up * (0.67f * fitR), "GripR");
            Debug.Log("TRUCKERS: wheel pivot " + wc + " radius " + fitR + " parts moved " + moved
                + " normal " + normal + " up " + up);
        }
        else Debug.LogError("TRUCKERS: no steering wheel ring found in the cab");

        // ---- the driver ----
        GameObject driverAsset = LoadModel(DriverModelPath());
        if (driverAsset == null)
        {
            Debug.LogError("TRUCKERS: driver model missing at " + DriverPath);
        }
        else
        {
            GameObject drv = (GameObject)UnityEngine.Object.Instantiate(driverAsset);
            drv.name = "Driver";
            drv.transform.SetParent(truckRoot.transform, true);
            drv.transform.rotation = truckRoot.transform.rotation;
            foreach (Collider c in drv.GetComponentsInChildren<Collider>(true)) c.enabled = false;
            CheckMaterials(drv, "driver");

            Bounds db = AllBounds(drv);
            if (db.size.y > 0.2f) drv.transform.localScale = drv.transform.localScale * (1.74f / db.size.y);

            Transform hips = FindBone(drv.transform, "Hips");
            Transform lArm = FindBone(drv.transform, "LeftArm", "fore");
            Transform lFore = FindBone(drv.transform, "LeftForeArm");
            Transform lHand = FindBone(drv.transform, "LeftHand", "thumb", "index", "middle", "ring", "pinky");
            Transform rArm = FindBone(drv.transform, "RightArm", "fore");
            Transform rFore = FindBone(drv.transform, "RightForeArm");
            Transform rHand = FindBone(drv.transform, "RightHand", "thumb", "index", "middle", "ring", "pinky");
            Transform lUp = FindBone(drv.transform, "LeftUpLeg");
            Transform lLow = FindBone(drv.transform, "LeftLeg", "upleg");
            Transform lFoot = FindBone(drv.transform, "LeftFoot", "toe");
            Transform rUp = FindBone(drv.transform, "RightUpLeg");
            Transform rLow = FindBone(drv.transform, "RightLeg", "upleg");
            Transform rFoot = FindBone(drv.transform, "RightFoot", "toe");
            Debug.Log("TRUCKERS: driver bones hips " + (hips != null) + " arms " + (lArm != null) + (rArm != null)
                + " fore " + (lFore != null) + (rFore != null) + " hands " + (lHand != null) + (rHand != null)
                + " legs " + (lUp != null) + (rUp != null) + " shins " + (lLow != null) + (rLow != null)
                + " feet " + (lFoot != null) + (rFoot != null));

            if (hips != null)
            {
                // The armoured rig put its shoulders in the middle of the driver's own view, so the
                // driver is the slimmer civilian rig again: hips just behind the eye, shoulders
                // below the line of sight, hands free to reach the rim.
                Vector3 seat = new Vector3(camEye.x, camEye.y - 0.60f, camEye.z - 0.12f);
                drv.transform.position += seat - hips.position;
                Debug.Log("TRUCKERS: driver hips " + hips.position + " seat " + seat
                    + " height " + AllBounds(drv).size.y);
            }

            TruckDriver td = drv.AddComponent<TruckDriver>();
            td.hips = hips;
            td.leftArm = lArm; td.leftForeArm = lFore; td.leftHand = lHand;
            td.rightArm = rArm; td.rightForeArm = rFore; td.rightHand = rHand;
            td.leftUpLeg = lUp; td.leftLeg = lLow; td.leftFoot = lFoot;
            td.rightUpLeg = rUp; td.rightLeg = rLow; td.rightFoot = rFoot;
            td.wheelPivot = wheelPivot; td.leftGrip = gripL; td.rightGrip = gripR;
            td.leftFingers = Fingers(drv.transform, "Left");
            td.rightFingers = Fingers(drv.transform, "Right");
            Debug.Log("TRUCKERS: driver fingers " + td.leftFingers.Length + " / " + td.rightFingers.Length);
            td.SolveNow();
            Debug.Log("TRUCKERS: driver posed, left wrist " + (lHand != null ? lHand.position.ToString() : "-")
                + " grip " + (gripL != null ? gripL.position.ToString() : "-")
                + " right wrist " + (rHand != null ? rHand.position.ToString() : "-")
                + " grip " + (gripR != null ? gripR.position.ToString() : "-"));

            if (wheelPivot != null)
            {
                TruckCabHands turn = truckRoot.AddComponent<TruckCabHands>();
                turn.truck = vehicle;
                turn.wheelPivot = wheelPivot;
            }
        }

        // ---- trailer ----
        GameObject trailer = LoadModel(T1Path);
        if (trailer == null) throw new System.Exception("T1 model missing");
        trailer.name = "T1_Container";
        GameObject tPivot = new GameObject("T1_Pivot");
        trailer.transform.SetParent(tPivot.transform, false);
        ReplaceMaterials(trailer, false);

        Bounds rawT = RendererBounds(trailer);
        float tScale = T1TargetLength / Mathf.Max(0.001f, Mathf.Max(rawT.size.z, rawT.size.x));
        trailer.transform.localScale = trailer.transform.localScale * tScale;
        Debug.Log("TRUCKERS: T1 raw size " + rawT.size + " scale " + tScale);

        // the trailer wants its long axis on Z and its axles at the back
        float tBest = float.NegativeInfinity;
        Quaternion tBestQ = Quaternion.identity;
        for (int i = 0; i < cands.Length; i++)
        {
            tPivot.transform.rotation = cands[i];
            Bounds all = RendererBounds(trailer);
            Bounds wh = GroupBounds(trailer, "wheel");
            float longest = (all.size.z - Mathf.Max(all.size.x, all.size.y)) / Mathf.Max(0.001f, all.size.z);
            float axlesBack = wh.size.sqrMagnitude > 0f ? (all.center.z - wh.center.z) / Mathf.Max(0.001f, all.size.z) : 0f;
            float score = longest * 1.5f + axlesBack;
            Debug.Log("TRUCKERS: T1 orientation " + i + " longest " + longest + " axlesBack " + axlesBack + " score " + score);
            if (score > tBest) { tBest = score; tBestQ = cands[i]; }
        }
        tPivot.transform.rotation = tBestQ;
        Bounds tB = RendererBounds(trailer);
        Debug.Log("TRUCKERS: T1 placed center " + tB.center + " size " + tB.size + " rot " + tBestQ.eulerAngles);

        GameObject trailerRoot = new GameObject("Trailer");
        tPivot.transform.SetParent(trailerRoot.transform, true);

        Rigidbody trRb = trailerRoot.AddComponent<Rigidbody>();
        trRb.mass = 5500f;
        trRb.drag = 0.02f;
        trRb.angularDrag = 2.5f;
        trRb.interpolation = RigidbodyInterpolation.Interpolate;
        trRb.sleepThreshold = 0f;
        // the truck drives both bodies: the joint locks them in x, y and z, so a velocity put on
        // the tractor alone is cancelled by the joint against the trailer's contact
        vehicle.trailerBody = trRb;

        // the import carries three copies of every wheel (plain, LOD and "moving"); drop the
        // duplicates so they do not z-fight, then sit the deck on the truck's fifth wheel
        int hidden = 0;
        foreach (MeshRenderer r in trailer.GetComponentsInChildren<MeshRenderer>(true))
        {
            string n = r.gameObject.name.ToLower();
            if (n.Contains("_lod_") || n.Contains("_moving_") || n.Contains("wheel")) { r.gameObject.SetActive(false); hidden++; }
        }
        // the model's box is narrow for its length; widen it to a real container's 2.44 m
        Bounds tW0 = RendererBounds(trailer);
        if (tW0.size.x > 0.01f)
        {
            float wx = 2.44f / tW0.size.x;
            trailer.transform.localScale = new Vector3(trailer.transform.localScale.x * wx,
                trailer.transform.localScale.y, trailer.transform.localScale.z);
            Debug.Log("TRUCKERS: T1 widened by " + wx);
        }
        Bounds tBc = RendererBounds(trailer);
        float deckY = truckRoot.transform.position.y + 1.12f;
        tPivot.transform.position = tPivot.transform.position + new Vector3(-tBc.center.x, deckY - tBc.min.y, 0f);
        Bounds tBz = RendererBounds(trailer);
        float kingpinZ = tBz.max.z - 1.10f;
        tPivot.transform.position = tPivot.transform.position + new Vector3(0f, 0f, (rearZ + 0.45f) - kingpinZ);
        Bounds tB2 = RendererBounds(trailer);
        Vector3 hitchW = new Vector3(tb2.center.x, deckY, rearZ + 0.45f);
        Debug.Log("TRUCKERS: T1 hid " + hidden + " duplicate wheel meshes");
        Debug.Log("TRUCKERS: T1 placed center " + tB2.center + " size " + tB2.size + " min y " + tB2.min.y + " rot " + tBestQ.eulerAngles);
        Debug.Log("TRUCKERS: hitch " + hitchW + " kingpinZ " + kingpinZ);

        // trailer body collider and its wheels
        GameObject trailerBox = new GameObject("TrailerBody");
        trailerBox.transform.SetParent(trailerRoot.transform, false);
        BoxCollider tbc = trailerBox.AddComponent<BoxCollider>();
        tbc.center = new Vector3(0f, roadY + 0.6f, -5.00f);
        tbc.size = new Vector3(2.44f, 1.2f, 4.4f);
        tbc.material = rolling;
        Debug.Log("TRUCKERS: trailer body collider " + tbc.center + " " + tbc.size);

        GameObject twc = new GameObject("TrailerWheels");
        twc.transform.SetParent(trailerRoot.transform, false);
        float tWheelR = 0.5f;
        Material tyreMat = Mat("Tyre", new Color(0.07f, 0.07f, 0.08f), 0.18f, 0f);
        Material rimMat = Mat("Rim", new Color(0.62f, 0.63f, 0.65f), 0.55f, 0.35f);
        float[] axleZ = { tB2.min.z + 1.10f, tB2.min.z + 2.45f };
        foreach (float az in axleZ)
        {
            foreach (float sx in new float[] { -tB2.size.x * 0.36f, tB2.size.x * 0.36f })
            {
                GameObject go = new GameObject("TWheel");
                go.transform.SetParent(twc.transform, false);
                go.transform.localPosition = new Vector3(sx, tWheelR, az);

                GameObject vis = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                vis.name = "TWheelVis";
                vis.transform.SetParent(go.transform, false);
                vis.transform.localPosition = Vector3.zero;
                vis.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                vis.transform.localScale = new Vector3(1f, 0.18f, 1f);
                Object.DestroyImmediate(vis.GetComponent<Collider>());
                vis.GetComponent<MeshRenderer>().sharedMaterial = tyreMat;

                GameObject rim = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
                rim.name = "TRim";
                rim.transform.SetParent(go.transform, false);
                rim.transform.localPosition = Vector3.zero;
                rim.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
                rim.transform.localScale = new Vector3(0.58f, 0.19f, 0.58f);
                Object.DestroyImmediate(rim.GetComponent<Collider>());
                rim.GetComponent<MeshRenderer>().sharedMaterial = rimMat;
            }
        }
        foreach (float az in axleZ)
        {
            GameObject axle = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
            axle.name = "TAxle";
            axle.transform.SetParent(twc.transform, false);
            axle.transform.localPosition = new Vector3(0f, tWheelR, az);
            axle.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            axle.transform.localScale = new Vector3(0.12f, tB2.size.x * 0.34f, 0.12f);
            Object.DestroyImmediate(axle.GetComponent<Collider>());
            axle.GetComponent<MeshRenderer>().sharedMaterial = tyreMat;
        }
        Debug.Log("TRUCKERS: T1 wheels at z " + axleZ[0] + " and " + axleZ[1]);

        ConfigurableJoint joint = truckRoot.AddComponent<ConfigurableJoint>();
        joint.connectedBody = trRb;
        joint.autoConfigureConnectedAnchor = false;
        joint.anchor = truckRoot.transform.InverseTransformPoint(hitchW);
        joint.connectedAnchor = trailerRoot.transform.InverseTransformPoint(hitchW);
        joint.xMotion = ConfigurableJointMotion.Locked;
        joint.yMotion = ConfigurableJointMotion.Locked;
        joint.zMotion = ConfigurableJointMotion.Locked;
        joint.angularXMotion = ConfigurableJointMotion.Free;
        joint.angularYMotion = ConfigurableJointMotion.Free;
        joint.angularZMotion = ConfigurableJointMotion.Limited;
        SoftJointLimit roll = joint.angularZLimit;
        roll.limit = 22f;
        joint.angularZLimit = roll;
        joint.projectionMode = JointProjectionMode.None;
        // if one of the two ever gets dragged somewhere impossible, let the coupling break
        // rather than take the other body with it
        joint.breakForce = 250000f;
        joint.breakTorque = 500000f;

        // the whole rig, for framing the chase camera
        Bounds rigB = RendererBounds(truckRoot);
        rigB.Encapsulate(RendererBounds(trailerRoot));
        float rigLen = Mathf.Max(rigB.size.z, 8f);
        Debug.Log("TRUCKERS: rig center " + rigB.center + " size " + rigB.size);

        CheckMaterials(model, "K1");
        CheckMaterials(trailer, "T1");
        CheckMaterials(world, "world");

        // ---- cameras ----
        GameObject rig = new GameObject("CameraRig");
        TruckCameraRig camRig = rig.AddComponent<TruckCameraRig>();
        camRig.truck = truckRoot.transform;
        camRig.cockpitAnchor = camAnchor.transform;
        camRig.chaseOffset = new Vector3(0f, rigLen * 0.42f, -rigLen * 1.05f);
        camRig.lookHeight = 1.4f;
        camRig.lookAhead = rigLen * 0.25f;

        GameObject chaseGo = new GameObject("ChaseCamera");
        chaseGo.transform.SetParent(rig.transform, false);
        chaseGo.transform.position = truckRoot.transform.position + camRig.chaseOffset;
        Camera chase = chaseGo.AddComponent<Camera>();
        chase.fieldOfView = 60f;
        chase.nearClipPlane = 0.1f;
        chase.farClipPlane = 1400f;
        // no skybox pass at all: the dome is the sky, so nothing can draw over it, and if the
        // dome ever fails the clear colour is the same haze the fog fades to
        chase.clearFlags = CameraClearFlags.SolidColor;
        chase.backgroundColor = RenderSettings.fogColor;
        chaseGo.AddComponent<AudioListener>();

        GameObject cockGo = new GameObject("CockpitCamera");
        cockGo.transform.SetParent(rig.transform, false);
        Camera cock = cockGo.AddComponent<Camera>();
        cock.fieldOfView = 60f;
        cock.nearClipPlane = 0.03f;
        cock.farClipPlane = 900f;
        cock.clearFlags = CameraClearFlags.SolidColor;
        cock.backgroundColor = RenderSettings.fogColor;
        cock.enabled = false;

        camRig.chaseCamera = chase;
        camRig.cockpitCamera = cock;

        // ---- the model already has an instrument binnacle, so light it ----
        // The dash behind the wheel carries the model's own cluster geometry. A canvas overlay
        // never rendered here at all, so instead of drawing a second cluster on top, the model's
        // own dials get emission and a small warm backlight, which is what makes a real cluster
        // read as lit at a glance.
        int litParts = 0;
        foreach (MeshRenderer mr in model.GetComponentsInChildren<MeshRenderer>(true))
        {
            Bounds b = mr.bounds;
            // the wheel sits about 0.2 m in front of the eye and the binnacle is behind it, so
            // the region starts past the wheel: emission on the wheel is what build 41 proved
            if (Mathf.Abs(b.center.x - eye.x) > 0.45f) continue;
            if (b.center.y > eye.y - 0.10f || b.center.y < eye.y - 0.60f) continue;
            if (b.center.z < eye.z + 0.32f || b.center.z > eye.z + 0.90f) continue;
            if (b.size.x < 0.12f || b.size.x > 0.90f) continue;
            foreach (Material m in mr.sharedMaterials)
            {
                if (m == null) continue;
                Texture tex = m.mainTexture;
                bool hasEmitCol = m.HasProperty("_EmissionColor");
                bool hasEmitMap = m.HasProperty("_EmissionMap");
                Debug.Log("TRUCKERS: cluster material " + m.name + " shader " + m.shader.name
                    + " tex " + (tex != null ? tex.name : "none")
                    + " emissionColor " + hasEmitCol + " emissionMap " + hasEmitMap);
                if (hasEmitMap && tex != null) m.SetTexture("_EmissionMap", tex);
                // deliberately far too bright for one build: this proves whether emission on this
                // material does anything at all before I tune it to something subtle
                if (hasEmitCol) m.SetColor("_EmissionColor", new Color(0.42f, 0.40f, 0.34f));
                m.EnableKeyword("_EMISSION");
                m.globalIlluminationFlags = MaterialGlobalIlluminationFlags.None;
            }
            litParts++;
            Debug.Log("TRUCKERS: lit cluster part " + mr.gameObject.name + " center " + b.center + " size " + b.size);
        }
        Debug.Log("TRUCKERS: lit cluster parts " + litParts);

        // ---- a real light on the painted dials ----
        // The cluster in this model is painted into the dash texture, not modelled, so the way to
        // read it is to light the dash face itself: a small warm spot aimed at the binnacle from
        // just under the driver's line of sight.
        GameObject dashLightGo = new GameObject("DashClusterLight");
        dashLightGo.transform.SetParent(truckRoot.transform, false);
        // the wheel is between the eye and the dash, so the light lives past the wheel, close to
        // the dash face, and is itself hidden behind the rim
        Vector3 dlPos = eye + new Vector3(0f, -0.40f, 0.72f);
        dashLightGo.transform.position = dlPos;
        Vector3 dlTarget = eye + new Vector3(0f, -0.52f, 1.02f);
        dashLightGo.transform.rotation = Quaternion.LookRotation(dlTarget - dlPos, Vector3.up);
        Light dashLight = dashLightGo.AddComponent<Light>();
        dashLight.type = LightType.Spot;
        dashLight.spotAngle = 70f;
        dashLight.range = 0.9f;
        dashLight.intensity = 1.6f;
        dashLight.color = new Color(1f, 0.93f, 0.82f);
        dashLight.shadows = LightShadows.None;
        Debug.Log("TRUCKERS: dash cluster light at " + dlPos + " aimed at " + dlTarget);

        // the cluster as real geometry, a few centimetres in front of the painted dials
        GameObject clusterGo = new GameObject("Cluster3D");
        clusterGo.transform.SetParent(truckRoot.transform, false);
        TruckCluster3D cluster = clusterGo.AddComponent<TruckCluster3D>();
        cluster.truck = vehicle;
        cluster.eye = camAnchor.transform;
        // the dial numerals have to survive import: uncompressed, mipmapped, clamped
        string[] texPaths = { "Assets/Truckers/Textures/dial-speed.png", "Assets/Truckers/Textures/dial-rpm.png", "Assets/Truckers/Textures/dial-glass.png",
                              "Assets/Truckers/Textures/dial-fuel.png", "Assets/Truckers/Textures/dial-temp.png" };
        foreach (string tp in texPaths)
        {
            TextureImporter ti = AssetImporter.GetAtPath(tp) as TextureImporter;
            if (ti == null) { Debug.Log("TRUCKERS: no importer for " + tp); continue; }
            ti.textureCompression = tp.Contains("glass") ? TextureImporterCompression.Compressed : TextureImporterCompression.Uncompressed;
            ti.mipmapEnabled = true;
            ti.maxTextureSize = 1024;
            ti.filterMode = FilterMode.Trilinear;
            ti.wrapMode = TextureWrapMode.Clamp;
            ti.alphaIsTransparency = tp.Contains("glass");
            ti.SaveAndReimport();
        }

        // the printed dial faces and the glass reflection: real texture assets, so they ship in
        // the APK instead of being rebuilt at runtime
        cluster.speedFace = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/dial-speed.png");
        cluster.rpmFace = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/dial-rpm.png");
        cluster.glassTex = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/dial-glass.png");
        cluster.fuelFace = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/dial-fuel.png");
        cluster.tempFace = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/dial-temp.png");
        // the warning icons are plain textures with alpha: no mipmaps, no compression, so a
        // 19 mm lamp on the device is still the shape of a handbrake and not a smudge
        foreach (string w in new[] { "warn-hb", "warn-left", "warn-right", "warn-engine" })
        {
            string wp = "Assets/Truckers/Textures/" + w + ".png";
            TextureImporter wi = AssetImporter.GetAtPath(wp) as TextureImporter;
            if (wi == null) { Debug.Log("TRUCKERS: no importer for " + wp); continue; }
            wi.textureCompression = TextureImporterCompression.Uncompressed;
            wi.mipmapEnabled = false;
            wi.alphaIsTransparency = true;
            wi.maxTextureSize = 128;
            wi.filterMode = FilterMode.Bilinear;
            wi.SaveAndReimport();
        }
        cluster.warnHandbrake = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/warn-hb.png");
        cluster.warnLeft = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/warn-left.png");
        cluster.warnRight = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/warn-right.png");
        cluster.warnEngine = AssetDatabase.LoadAssetAtPath<Texture2D>("Assets/Truckers/Textures/warn-engine.png");
        if (cluster.fuelFace == null) Debug.Log("TRUCKERS: dial-fuel.png did not load");
        if (cluster.speedFace == null) Debug.Log("TRUCKERS: dial-speed.png did not load");
        cluster.Build();

        // ---- gauges, hud, audio ----
        GameObject gaugesGo = new GameObject("Gauges", typeof(RectTransform));
        gaugesGo.transform.SetParent(rig.transform, false);
        TruckGauges gauges = gaugesGo.AddComponent<TruckGauges>();
        // the binnacle goes where the cab geometry says the dash is: the bottom edge of the
        // windscreen, just behind the glass, at the driver's own x
        Bounds dash; string dashName;
        if (DashBounds(model, eye, out dash, out dashName))
        {
            gauges.hasClusterAnchor = true;
            // on the driver's side of the dash, a little above its centre line, just proud of it
            gauges.clusterAnchor = new Vector3(eye.x, dash.center.y + dash.extents.y * 0.15f, dash.center.z - 0.06f);
            Debug.Log("TRUCKERS: cluster anchor " + gauges.clusterAnchor + " | eye " + eye
                + " | dash part " + dashName + " center " + dash.center + " size " + dash.size);
        }
        else
        {
            Debug.Log("TRUCKERS: cluster anchor none found, using the eye offset | eye " + eye);
        }
        gauges.truck = vehicle;
        gauges.cameraRig = camRig;
        gauges.cockpitCamera = cock;
        camRig.gauges = gauges;

        // The gauge canvas is world-space geometry and it was built while the cockpit camera was
        // still at the origin, so it faced the wrong way and the driver read it mirrored. Face it
        // at the camera that actually exists.
        gauges.BuildNow();
        if (gauges.canvasRoot != null)
        {
            Vector3 cp = gauges.canvasRoot.transform.position;
            Vector3 toCam = camAnchor.transform.position - cp;
            gauges.canvasRoot.transform.rotation = Quaternion.LookRotation(
                new Vector3(toCam.x, toCam.y * 0.35f, toCam.z).normalized, Vector3.up);
            gauges.canvasRoot.transform.position += Vector3.up * 0.05f;
            Debug.Log("TRUCKERS: gauge canvas faced at " + cp + " -> " + camAnchor.transform.position);
        }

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

        // the round glass button: a real sprite, so the controls are not grey rectangles
        string uiTex = "Assets/Truckers/Textures/ui-circle.png";
        TextureImporter uiImp = AssetImporter.GetAtPath(uiTex) as TextureImporter;
        if (uiImp != null)
        {
            TextureImporterSettings uis = new TextureImporterSettings();
            uiImp.ReadTextureSettings(uis);
            uis.textureType = TextureImporterType.Sprite;
            uis.spriteMode = 1;
            uis.alphaIsTransparency = true;
            uis.mipmapEnabled = false;
            uis.filterMode = FilterMode.Bilinear;
            uiImp.SetTextureSettings(uis);
            uiImp.textureCompression = TextureImporterCompression.Uncompressed;
            uiImp.maxTextureSize = 256;
            uiImp.SaveAndReimport();
        }
        Sprite roundSprite = AssetDatabase.LoadAssetAtPath<Sprite>(uiTex);
        if (roundSprite == null) Debug.Log("TRUCKERS: ui-circle.png did not load as a sprite");
        // the button colours are baked into their own discs: a tinted Image came out white on
        // the device in build 57, and a baked disc cannot be lost
        foreach (string sp in new[] { "Assets/Truckers/Textures/ui-glass.png", "Assets/Truckers/Textures/ui-gas.png", "Assets/Truckers/Textures/ui-brake.png" })
        {
            TextureImporter spi = AssetImporter.GetAtPath(sp) as TextureImporter;
            if (spi == null) { Debug.Log("TRUCKERS: no importer for " + sp); continue; }
            TextureImporterSettings sps = new TextureImporterSettings();
            spi.ReadTextureSettings(sps);
            sps.textureType = TextureImporterType.Sprite;
            sps.spriteMode = 1;
            sps.alphaIsTransparency = true;
            sps.mipmapEnabled = false;
            sps.filterMode = FilterMode.Bilinear;
            spi.SetTextureSettings(sps);
            spi.textureCompression = TextureImporterCompression.Uncompressed;
            spi.maxTextureSize = 256;
            spi.SaveAndReimport();
        }

        GameObject hudGo = new GameObject("Hud");
        TruckHud hud = hudGo.AddComponent<TruckHud>();
        hud.truck = vehicle;
        hud.cameraRig = camRig;
        hud.audioRig = audioRig;
        hud.roundSprite = roundSprite;
        hud.glassSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Truckers/Textures/ui-glass.png");
        hud.gasSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Truckers/Textures/ui-gas.png");
        hud.brakeSprite = AssetDatabase.LoadAssetAtPath<Sprite>("Assets/Truckers/Textures/ui-brake.png");
        if (hud.glassSprite == null) Debug.Log("TRUCKERS: ui-glass.png did not load as a sprite");

        // ---- the gear lever the manual box needs ----
        // The mirrors are held back: five builds in, the RenderTexture still comes out as a flat
        // dark plate at the edge of the frame, and a black rectangle in the windscreen is worse
        // than no mirror at all. TruckMirrors.cs stays in the project with the diagnosis, and the
        // cab view ships clean until there is a mechanism that actually reflects.
        // GameObject mirrorsGo = new GameObject("Mirrors");
        // mirrorsGo.transform.SetParent(truckRoot.transform, false);
        // TruckMirrors mirrors = mirrorsGo.AddComponent<TruckMirrors>();
        // mirrors.eye = anchor.transform;
        // mirrors.rig = camRig;
        // mirrors.leftRT = MirrorRT("Assets/Truckers/Textures/mirror-left.renderTexture");
        // mirrors.rightRT = MirrorRT("Assets/Truckers/Textures/mirror-right.renderTexture");
        // mirrors.Build();

        GameObject leverGo = new GameObject("GearLever");
        leverGo.transform.SetParent(truckRoot.transform, false);
        TruckGearLever lever = leverGo.AddComponent<TruckGearLever>();
        lever.truck = vehicle;
        lever.eye = anchor.transform;
        lever.Build();
        hud.gearLever = lever;

        GameObject statsGo = new GameObject("Stats");
        TruckStats stats = statsGo.AddComponent<TruckStats>();
        stats.root = truckRoot.transform;
        stats.trailer = trailerRoot.transform;
        stats.vehicle = vehicle;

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
    // a RenderTexture that is a project asset, so the camera's target and the mirror's material
    // survive the scene being saved and opened again
    static RenderTexture MirrorRT(string path)
    {
        RenderTexture rt = AssetDatabase.LoadAssetAtPath<RenderTexture>(path);
        if (rt != null) return rt;
        rt = new RenderTexture(160, 224, 16);
        rt.name = System.IO.Path.GetFileNameWithoutExtension(path);
        rt.filterMode = FilterMode.Bilinear;
        AssetDatabase.CreateAsset(rt, path);
        AssetDatabase.SaveAssets();
        Debug.Log("TRUCKERS: made mirror render texture " + path);
        return rt;
    }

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
        GameObject trailer = GameObject.Find("Trailer");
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

        // the mirrors render into their own textures, and a still never runs Update: ask for a
        // frame from each mirror camera before the cockpit view is captured
        foreach (TruckMirrors m in Object.FindObjectsByType<TruckMirrors>(FindObjectsSortMode.None))
            m.RenderOnce();

        // frame everything off the rig's real bounds, in world space
        Bounds rigB = RendererBounds(truck);
        if (trailer != null) rigB.Encapsulate(RendererBounds(trailer));
        float L = Mathf.Max(rigB.size.z, 8f);
        Vector3 rc = rigB.center;
        Debug.Log("TRUCKERS: stills rig center " + rc + " len " + L);
        if (truck != null)
        {
            Debug.Log("TRUCKERS: stills truck rot " + truck.transform.rotation.eulerAngles + " pos " + truck.transform.position);
            foreach (Transform ch in truck.GetComponentsInChildren<Transform>(true))
            {
                if (ch == truck.transform) continue;
                if (ch.localEulerAngles.sqrMagnitude > 1f)
                    Debug.Log("TRUCKERS: stills child " + ch.name + " localEuler " + ch.localEulerAngles + " localScale " + ch.localScale);
            }
            Bounds gw = GroupBounds(truck, "glass");
            Bounds tw = GroupBounds(truck, "3___default");
            Debug.Log("TRUCKERS: stills windscreen y " + gw.center.y + " z " + gw.center.z + " | tyres y " + tw.center.y);
            if (gw.center.y < tw.center.y)
                Debug.LogError("TRUCKERS: the truck is upside down in the saved scene (windscreen below the tyres)");
        }

        // 1. the chase camera exactly as the player gets it
        chase.transform.position = rc + new Vector3(0f, L * 0.42f, -L * 1.05f);
        Vector3 look = rc + Vector3.up * 1.4f + Vector3.forward * (L * 0.25f);
        chase.transform.rotation = Quaternion.LookRotation(look - chase.transform.position, Vector3.up);
        RenderCamera(chase, outDir + "/still-chase.png", 1280, 720);

        // 2. the cab, looking out
        Transform anchor = GameObject.Find("CockpitCameraAnchor") != null ? GameObject.Find("CockpitCameraAnchor").transform : null;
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
            if (gauges.canvasRoot != null)
            {
                gauges.canvasRoot.SetActive(true);
                // The cluster is world-space geometry now, so the still must leave it exactly
                // where the player sees it. It used to be forced onto the camera at 0.3 m here,
                // which meant every still showed a panel pinned to the lens and no still ever
                // showed the real binnacle placement.
            }
        }
        RenderCamera(cock, outDir + "/still-cockpit.png", 1280, 720);

        // 2b. the console, tipped down far enough to see the gear lever
        if (anchor != null)
        {
            cock.transform.position = anchor.position;
            cock.transform.rotation = anchor.rotation * Quaternion.Euler(44f, 0f, 0f);
            RenderCamera(cock, outDir + "/still-console.png", 1280, 720);
        }

        // 3. the cab, tipped down at the cluster. Three candidate binnacle placements in one
        // build, because a still per build is a twenty minute guess and the dash face is the
        // one thing I cannot compute from bounds.
        cock.transform.rotation = (anchor != null ? anchor.rotation : cock.transform.rotation) * Quaternion.Euler(16f, 0f, 0f);
        float[,] tries = { { 0.28f, 0.24f }, { 0.36f, 0.30f }, { 0.44f, 0.36f } };
        for (int i = 0; i < tries.GetLength(0); i++)
        {
            if (gauges != null && gauges.canvasRoot != null)
            {
                float reach = tries[i, 0], drop = tries[i, 1];
                Vector3 p = cock.transform.position + cock.transform.forward * reach - cock.transform.up * drop;
                // a world-space canvas is single sided: it must face the driver, not away
                Vector3 toCam = (cock.transform.position - p).normalized;
                gauges.canvasRoot.transform.SetPositionAndRotation(p, Quaternion.LookRotation(toCam, cock.transform.up));
                Debug.Log("TRUCKERS: cluster try " + i + " reach " + reach + " drop " + drop + " at " + p);
            }
            RenderCamera(cock, outDir + "/still-dash-" + i + ".png", 1280, 720);
        }
        RenderCamera(cock, outDir + "/still-dash.png", 1280, 720);

        if (gauges != null && gauges.canvasRoot != null) gauges.canvasRoot.SetActive(false);

        // 4. three quarters from the front left
        chase.transform.position = rc + new Vector3(-L * 0.55f, L * 0.30f, L * 0.80f);
        chase.transform.rotation = Quaternion.LookRotation(rc + Vector3.up * 1.0f - chase.transform.position, Vector3.up);
        RenderCamera(chase, outDir + "/still-outside.png", 1280, 720);

        // 5. straight down the left side
        chase.transform.position = rc + new Vector3(-L * 1.05f, L * 0.16f, 0f);
        chase.transform.rotation = Quaternion.LookRotation(rc + Vector3.up * 1.0f - chase.transform.position, Vector3.up);
        RenderCamera(chase, outDir + "/still-side.png", 1280, 720);

        // 6. top down, to check the rig sits on the road and faces the right way
        chase.transform.position = rc + new Vector3(0f, L * 1.45f, 0f);
        chase.transform.rotation = Quaternion.Euler(90f, 0f, 0f);
        RenderCamera(chase, outDir + "/still-top.png", 900, 900);

        // 7. the four quarter turns of the truck, side by side, so the right one can be
        // picked from a picture instead of argued about from numbers
        GameObject pivot = GameObject.Find("K1_Pivot");
        if (pivot != null)
        {
            Quaternion was = pivot.transform.rotation;
            Quaternion[] poses = { Quaternion.identity, Quaternion.Euler(0f, 180f, 0f), Quaternion.Euler(0f, 0f, 180f), Quaternion.Euler(180f, 0f, 0f) };
            for (int i = 0; i < poses.Length; i++)
            {
                pivot.transform.rotation = poses[i];
                Bounds pb = RendererBounds(truck);
                Vector3 pc = pb.center;
                float pl = Mathf.Max(pb.size.z, 6f);
                chase.transform.position = pc + new Vector3(-pl * 0.85f, pl * 0.35f, pl * 0.95f);
                chase.transform.rotation = Quaternion.LookRotation(pc - chase.transform.position, Vector3.up);
                RenderCamera(chase, outDir + "/pose-" + i + ".png", 640, 360);
            }
            pivot.transform.rotation = was;
        }
    }

    static void RenderCamera(Camera cam, string path, int w, int h)
    {
        // the dome is built at runtime on the device, so a still has to build it and move it
        // onto the camera it is rendering from, exactly as LateUpdate would
        SkyDome dome = Object.FindFirstObjectByType<SkyDome>();
        if (dome != null)
        {
            dome.Build();
            dome.SnapTo(cam);
            MeshRenderer dmr = dome.GetComponentInChildren<MeshRenderer>();
            MeshFilter dmf = dome.GetComponentInChildren<MeshFilter>();
            Debug.Log("TRUCKERS: dome check visible " + (dmr != null ? dmr.isVisible.ToString() : "no renderer")
                + " verts " + (dmf != null && dmf.sharedMesh != null ? dmf.sharedMesh.vertexCount.ToString() : "no mesh")
                + " shader " + (dmr != null && dmr.sharedMaterial != null ? dmr.sharedMaterial.shader.name : "no material")
                + " queue " + (dmr != null && dmr.sharedMaterial != null ? dmr.sharedMaterial.renderQueue.ToString() : "-")
                + " cam " + cam.name + " at " + cam.transform.position);
        }
        else Debug.Log("TRUCKERS: no SkyDome in the scene for " + path);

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
