using UnityEngine;
using UnityEngine.UI;

// Instrument cluster built into the cab: speed, rpm, gear and fuel, reading live
// from the truck. Built in code so the scene needs nothing but this component.
public class TruckGauges : MonoBehaviour
{
    public TruckVehicle truck;
    public TruckCameraRig cameraRig;
    public float widthMeters = 0.86f;
    public float heightMeters = 0.44f;
    public GameObject canvasRoot;
    // set by the scene builder from the cab geometry: where the dash actually is
    public bool hasClusterAnchor;
    public Vector3 clusterAnchor;
    public Camera cockpitCamera;
    bool built;

    RectTransform speedNeedle, rpmNeedle;
    Text gearText, speedText, fuelText;
    RectTransform fuelFill;
    Image fuelFillImage;

    const float SpeedMax = 120f;
    const float RpmMax = 2400f;

    void Start()
    {
        BuildNow();
    }

    // builds the cluster; safe to call again from the editor when rendering a still
    public void BuildNow()
    {
        // canvasRoot survives in the saved scene, so a second call in the stills process must
        // not build a second canvas on top of the one that is already there
        if (built || canvasRoot != null) return;
        built = true;
        Build();
    }

    static Font UIFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    static Texture2D DialTexture(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        Color clear = new Color(0, 0, 0, 0);
        Color face = new Color(0.06f, 0.07f, 0.08f, 0.96f);
        Color tick = new Color(0.92f, 0.93f, 0.95f, 1f);
        Color red = new Color(0.85f, 0.16f, 0.12f, 1f);
        float c = size * 0.5f, rOuter = size * 0.48f, rInner = size * 0.40f;
        for (int y = 0; y < size; y++)
        {
            for (int x = 0; x < size; x++)
            {
                float dx = x - c, dy = y - c;
                float d = Mathf.Sqrt(dx * dx + dy * dy);
                Color col = clear;
                if (d < rOuter) col = face;
                if (d < rOuter && d > rOuter - 3f) col = new Color(0.55f, 0.58f, 0.62f, 1f);
                // ticks around the dial, from 135 degrees to 45 degrees
                if (d < rOuter && d > rInner)
                {
                    float ang = Mathf.Atan2(dy, dx) * Mathf.Rad2Deg;
                    float sweep = Mathf.Repeat(135f - ang, 360f); // 0 at bottom-left
                    float step = 360f / 9f;
                    float m = Mathf.Repeat(sweep + step * 0.5f, step) - step * 0.5f;
                    if (sweep < 270f && Mathf.Abs(m) < 1.6f) col = (sweep > 225f) ? red : tick;
                }
                t.SetPixel(x, y, col);
            }
        }
        t.Apply();
        return t;
    }

    static Sprite DialSprite(int size)
    {
        Texture2D t = DialTexture(size);
        return Sprite.Create(t, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    RectTransform MakeImage(Transform parent, string name, Sprite sprite, Vector2 pos, Vector2 size)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.sprite = sprite;
        img.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    RectTransform MakeNeedle(Transform parent, Vector2 pos, float length, float thick, Color col)
    {
        GameObject go = new GameObject("needle");
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = col;
        img.raycastTarget = false;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.06f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(thick, length);
        return rt;
    }

    Text MakeText(Transform parent, string name, Vector2 pos, int size, TextAnchor anchor)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UIFont();
        t.fontSize = size;
        t.color = new Color(0.95f, 0.96f, 0.98f, 1f);
        t.alignment = anchor;
        t.raycastTarget = false;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = new Vector2(200, 40);
        return t;
    }


    void DialNumbers(Transform parent, Vector2 center, float radius, int steps, float maxValue, int divisor)
    {
        for (int i = 0; i <= steps; i++)
        {
            float ang = Mathf.Lerp(135f, -135f, (float)i / steps) * Mathf.Deg2Rad;
            Vector2 pos = center + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * radius;
            Text t = MakeText(parent, "num", pos, 16, TextAnchor.MiddleCenter);
            t.text = Mathf.RoundToInt(maxValue * i / steps / divisor).ToString();
            t.color = new Color(0.82f, 0.85f, 0.88f, 1f);
            t.rectTransform.sizeDelta = new Vector2(46, 20);
        }
    }

    void Build()
    {
        GameObject canvasGo = new GameObject("GaugeCanvas");
        canvasRoot = canvasGo;
        canvasGo.transform.SetParent(transform, false);
        Canvas canvas = canvasGo.AddComponent<Canvas>();
        // The cluster is part of the cab, not a picture laid over the frame. An overlay canvas
        // is composited after everything, so it can never be occluded by the wheel rim and
        // reads as a floating panel. In world space it is geometry in the cab: the rim passes
        // in front of it where the rim really is.
        canvas.renderMode = RenderMode.WorldSpace;
        canvas.worldCamera = cockpitCamera;
        CanvasGroup cg = canvasGo.AddComponent<CanvasGroup>();
        cg.blocksRaycasts = false;
        cg.interactable = false;
        RectTransform crt = canvasGo.GetComponent<RectTransform>();
        crt.anchorMin = new Vector2(0.5f, 0.5f);
        crt.anchorMax = new Vector2(0.5f, 0.5f);
        crt.pivot = new Vector2(0.5f, 0.5f);
        crt.sizeDelta = new Vector2(512f, 262f);
        crt.anchoredPosition = Vector2.zero;
        // 512 x 262 canvas units at 0.0008 m per unit is 0.41 m by 0.21 m: a real cluster
        canvasGo.transform.localScale = Vector3.one * 0.0005f;

        // sit it down at the binnacle, not up in the glass: 0.68 m ahead of the eye and 0.39 m
        // below it, facing the driver
        Transform eye = cockpitCamera != null ? cockpitCamera.transform : transform;
        Vector3 clusterPos;
        Quaternion clusterRot;
        if (hasClusterAnchor)
        {
            // placed from the cab geometry, but clamped: the region search can land on the wheel
            // hub, and a cluster 20 cm from the driver's face is not a cluster
            clusterPos = clusterAnchor;
            Vector3 fromEye = clusterPos - eye.position;
            float reach = Vector3.Dot(fromEye, eye.forward);
            if (reach < 0.45f || reach > 0.85f)
                clusterPos = eye.position + eye.forward * 0.50f - eye.up * 0.40f;
            Vector3 toEye = eye.position - clusterPos;
            clusterRot = Quaternion.LookRotation(new Vector3(toEye.x, toEye.y * 0.35f, toEye.z).normalized, Vector3.up);
        }
        else
        {
            clusterPos = eye.position + eye.forward * 0.68f - eye.up * 0.39f;
            clusterRot = Quaternion.LookRotation(eye.forward, eye.up);
        }
        canvasGo.transform.SetPositionAndRotation(clusterPos, clusterRot);

        GameObject clusterGo = new GameObject("ClusterRoot", typeof(RectTransform));
        RectTransform clusterT = clusterGo.GetComponent<RectTransform>();
        clusterT.SetParent(canvasGo.transform, false);
        clusterT.anchorMin = new Vector2(0.5f, 0.5f);
        clusterT.anchorMax = new Vector2(0.5f, 0.5f);
        clusterT.pivot = new Vector2(0.5f, 0.5f);
        clusterT.anchoredPosition = Vector2.zero;
        clusterT.sizeDelta = new Vector2(512f, 262f);
        clusterT.localScale = Vector3.one;

        RectTransform bg = MakeImage(clusterT, "panel", null, Vector2.zero, new Vector2(500, 250));
        // opaque dash plastic, not a translucent grey sheet: the alpha is what made it read as
        // an overlay laid over the frame
        bg.GetComponent<Image>().color = new Color(0.055f, 0.055f, 0.06f, 1f);

        // a binnacle around it: a bezel frame plus a hood standing proud over the top, so the
        // panel reads as recessed into the dash rather than pasted onto it
        Color bezel = new Color(0.03f, 0.03f, 0.035f, 1f);
        MakeImage(clusterT, "bezelTop", null, new Vector2(0f, 131f), new Vector2(536f, 16f)).GetComponent<Image>().color = bezel;
        MakeImage(clusterT, "bezelBottom", null, new Vector2(0f, -131f), new Vector2(536f, 16f)).GetComponent<Image>().color = bezel;
        MakeImage(clusterT, "bezelLeft", null, new Vector2(-262f, 0f), new Vector2(16f, 262f)).GetComponent<Image>().color = bezel;
        MakeImage(clusterT, "bezelRight", null, new Vector2(262f, 0f), new Vector2(16f, 262f)).GetComponent<Image>().color = bezel;
        MakeImage(clusterT, "hood", null, new Vector2(0f, 152f), new Vector2(566f, 40f)).GetComponent<Image>().color = new Color(0.02f, 0.02f, 0.025f, 1f);

        Sprite dial = DialSprite(128);
        MakeImage(clusterT, "speedDial", dial, new Vector2(-118, 8), new Vector2(220, 220));
        MakeImage(clusterT, "rpmDial", dial, new Vector2(118, 8), new Vector2(220, 220));

        DialNumbers(clusterT, new Vector2(-118, 8), 82, 6, SpeedMax, 1);
        DialNumbers(clusterT, new Vector2(118, 8), 82, 6, RpmMax, 100);

        speedNeedle = MakeNeedle(clusterT, new Vector2(-118, 8), 96, 4, new Color(1f, 0.85f, 0.2f, 1f));
        rpmNeedle = MakeNeedle(clusterT, new Vector2(118, 8), 96, 4, new Color(1f, 0.35f, 0.25f, 1f));

        speedText = MakeText(clusterT, "speed", new Vector2(-118, -58), 30, TextAnchor.MiddleCenter);
        speedText.text = "0";
        MakeText(clusterT, "speedUnit", new Vector2(-118, -88), 16, TextAnchor.MiddleCenter).text = "km/h";
        fuelText = MakeText(clusterT, "rpmText", new Vector2(118, -58), 22, TextAnchor.MiddleCenter);
        fuelText.text = "0 rpm";

        gearText = MakeText(clusterT, "gear", new Vector2(0, 78), 54, TextAnchor.MiddleCenter);
        gearText.text = "N";
        gearText.color = new Color(0.35f, 1f, 0.55f, 1f);

        RectTransform bar = MakeImage(clusterT, "fuelBar", null, new Vector2(0, -104), new Vector2(300, 12));
        bar.GetComponent<Image>().color = new Color(0.14f, 0.15f, 0.17f, 1f);
        fuelFill = MakeImage(bar, "fuelFill", null, Vector2.zero, new Vector2(300, 12));
        fuelFillImage = fuelFill.GetComponent<Image>();
        fuelFillImage.color = new Color(0.95f, 0.75f, 0.2f, 1f);
        fuelFill.anchorMin = new Vector2(0f, 0.5f);
        fuelFill.anchorMax = new Vector2(0f, 0.5f);
        fuelFill.pivot = new Vector2(0f, 0.5f);
        fuelFill.anchoredPosition = new Vector2(-150, 0);
    }

    static float NeedleAngle(float value, float max, bool rpm)
    {
        float t = Mathf.Clamp01(value / max);
        return Mathf.Lerp(135f, -135f, t);
    }

    void Update()
    {
        if (canvasRoot != null && cameraRig != null && canvasRoot.activeSelf != cameraRig.IsCockpit)
            canvasRoot.SetActive(cameraRig.IsCockpit);
        // one line so the device log says whether the world-space cluster is even on screen
        if (canvasRoot != null && Time.frameCount % 300 == 0)
        {
            Canvas cv = canvasRoot.GetComponent<Canvas>();
            Camera cam = cameraRig != null ? cameraRig.cockpitCamera : null;
            Vector3 sp = cam != null ? cam.WorldToScreenPoint(canvasRoot.transform.position) : Vector3.zero;
            Debug.Log("TRUCKERS: cluster canvas active " + canvasRoot.activeSelf + " mode " + (cv != null ? cv.renderMode.ToString() : "?")
                + " pos " + canvasRoot.transform.position.ToString("0.00") + " scale " + canvasRoot.transform.lossyScale.x.ToString("0.0000")
                + " screen " + sp.ToString("0") + " cam " + (cam != null ? cam.name : "none"));
        }
        if (truck == null || speedNeedle == null) return;
        speedNeedle.localRotation = Quaternion.Euler(0, 0, NeedleAngle(truck.speedKmh, SpeedMax, false));
        rpmNeedle.localRotation = Quaternion.Euler(0, 0, NeedleAngle(truck.engineRpm, RpmMax, true));

        if (speedText != null) speedText.text = Mathf.RoundToInt(truck.speedKmh).ToString();
        if (fuelText != null) fuelText.text = Mathf.RoundToInt(truck.engineRpm) + " rpm";

        if (gearText != null)
        {
            if (!truck.engineOn) gearText.text = "OFF";
            else if (truck.gear == 0) gearText.text = "N";
            else if (truck.gear < 0) gearText.text = "R";
            else gearText.text = truck.gear.ToString();
            gearText.color = truck.gear > 0 ? new Color(0.35f, 1f, 0.55f, 1f) : new Color(1f, 0.8f, 0.3f, 1f);
        }

        if (fuelFill != null && fuelFillImage != null)
        {
            float f = Mathf.Clamp01(truck.fuel / Mathf.Max(1f, truck.fuelCapacity));
            fuelFill.sizeDelta = new Vector2(300f * f, 12f);
            fuelFillImage.color = f < 0.15f ? new Color(0.95f, 0.25f, 0.2f, 1f) : new Color(0.95f, 0.75f, 0.2f, 1f);
        }
    }
}
