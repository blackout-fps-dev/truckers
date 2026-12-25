using UnityEngine;
using UnityEngine.UI;

// On-screen controls: steering, throttle, brake, handbrake, gearbox, engine and the
// camera switch. Built in code so the scene only needs this component wired to the truck.
public class TruckHud : MonoBehaviour
{
    public TruckVehicle truck;
    public TruckCameraRig cameraRig;
    public TruckAudio audioRig;

    TouchButton leftBtn, rightBtn, gasBtn, brakeBtn, handbrakeBtn;
    Button cameraBtn, engineBtn, gearUpBtn, gearDownBtn, autoBtn;
    Text cameraLabel, gearLabel, autoLabel, speedLabel;

    static Font UIFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    RectTransform Panel(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Color col)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        img.color = col;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    Text Label(Transform parent, string name, string text, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize, TextAnchor align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UIFont();
        t.fontSize = fontSize;
        t.text = text;
        t.alignment = align;
        t.color = new Color(1f, 1f, 1f, 0.95f);
        t.raycastTarget = false;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = anchor;
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return t;
    }

    TouchButton Touch(Transform parent, string name, string caption, Vector2 anchor, Vector2 pos, Vector2 size)
    {
        RectTransform rt = Panel(parent, name, anchor, pos, size, new Color(1f, 1f, 1f, 0.28f));
        TouchButton b = rt.gameObject.AddComponent<TouchButton>();
        b.image = rt.GetComponent<Image>();
        b.image.raycastTarget = true;
        Label(rt, "caption", caption, new Vector2(0.5f, 0.5f), Vector2.zero, size, 30, TextAnchor.MiddleCenter);
        return b;
    }

    Button Click(Transform parent, string name, string caption, Vector2 anchor, Vector2 pos, Vector2 size, int fontSize)
    {
        RectTransform rt = Panel(parent, name, anchor, pos, size, new Color(0.1f, 0.12f, 0.16f, 0.75f));
        Button b = rt.gameObject.AddComponent<Button>();
        Image img = rt.GetComponent<Image>();
        img.raycastTarget = true;
        ColorBlock cb = b.colors;
        cb.pressedColor = new Color(0.3f, 0.55f, 0.85f, 0.95f);
        cb.highlightedColor = new Color(0.2f, 0.3f, 0.42f, 0.85f);
        b.colors = cb;
        Label(rt, "caption", caption, new Vector2(0.5f, 0.5f), Vector2.zero, size, fontSize, TextAnchor.MiddleCenter);
        return b;
    }

    bool built;
    Text fpsLabel;
    float fpsAccum;
    int fpsFrames;

    void Start()
    {
        BuildNow();
    }

    public void BuildNow()
    {
        if (built) return;
        built = true;
        GameObject canvasGo = new GameObject("HudCanvas");
        canvasGo.transform.SetParent(transform, false);
        Canvas c = canvasGo.AddComponent<Canvas>();
        c.renderMode = RenderMode.ScreenSpaceOverlay;
        c.sortingOrder = 10;
        CanvasScaler cs = canvasGo.AddComponent<CanvasScaler>();
        cs.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
        cs.referenceResolution = new Vector2(1280, 720);
        cs.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
        cs.matchWidthOrHeight = 0.5f;
        canvasGo.AddComponent<GraphicRaycaster>();
        Transform root = canvasGo.transform;

        // steering, bottom left
        leftBtn = Touch(root, "steerLeft", "<", new Vector2(0f, 0f), new Vector2(28, 26), new Vector2(120, 120));
        rightBtn = Touch(root, "steerRight", ">", new Vector2(0f, 0f), new Vector2(160, 26), new Vector2(120, 120));

        // throttle and brake, bottom right
        gasBtn = Touch(root, "gas", "GAS", new Vector2(1f, 0f), new Vector2(-28, 26), new Vector2(130, 130));
        brakeBtn = Touch(root, "brake", "BRK", new Vector2(1f, 0f), new Vector2(-172, 26), new Vector2(120, 120));
        handbrakeBtn = Touch(root, "handbrake", "P", new Vector2(1f, 0f), new Vector2(-172, 160), new Vector2(120, 70));

        // gearbox, right side
        gearUpBtn = Click(root, "gearUp", "G+", new Vector2(1f, 0.5f), new Vector2(-28, 90), new Vector2(96, 72), 28);
        gearDownBtn = Click(root, "gearDown", "G-", new Vector2(1f, 0.5f), new Vector2(-28, 10), new Vector2(96, 72), 28);
        autoBtn = Click(root, "auto", "AUTO", new Vector2(1f, 0.5f), new Vector2(-28, 170), new Vector2(96, 60), 22);
        engineBtn = Click(root, "engine", "ENGINE", new Vector2(1f, 0.5f), new Vector2(-28, -70), new Vector2(96, 60), 20);

        // camera switch, top right, always visible
        cameraBtn = Click(root, "camera", "CAMERA", new Vector2(1f, 1f), new Vector2(-28, -28), new Vector2(150, 64), 24);
        cameraLabel = cameraBtn.GetComponentInChildren<Text>();

        gearLabel = Label(root, "gearBig", "N", new Vector2(0.5f, 1f), new Vector2(0, -20), new Vector2(220, 70), 44, TextAnchor.MiddleCenter);
        speedLabel = Label(root, "speedHud", "0 km/h", new Vector2(0f, 1f), new Vector2(28, -28), new Vector2(260, 50), 30, TextAnchor.MiddleLeft);
        fpsLabel = Label(root, "fpsHud", "", new Vector2(0f, 1f), new Vector2(28, -78), new Vector2(260, 40), 22, TextAnchor.MiddleLeft);
        autoLabel = autoBtn.GetComponentInChildren<Text>();

        cameraBtn.onClick.AddListener(OnCamera);
        engineBtn.onClick.AddListener(OnEngine);
        gearUpBtn.onClick.AddListener(OnGearUp);
        gearDownBtn.onClick.AddListener(OnGearDown);
        autoBtn.onClick.AddListener(OnAuto);

        if (truck != null) truck.automatic = false;
        if (autoLabel != null) autoLabel.text = "MANUAL";
    }

    void OnCamera()
    {
        if (cameraRig == null) return;
        cameraRig.ToggleView();
        if (cameraLabel != null) cameraLabel.text = cameraRig.IsCockpit ? "CAMERA: CAB" : "CAMERA: OUT";
    }

    void OnEngine() { if (truck != null) truck.ToggleEngine(); }
    void OnGearUp() { if (truck != null) truck.ShiftUp(); }
    void OnGearDown() { if (truck != null) truck.ShiftDown(); }

    void OnAuto()
    {
        if (truck == null) return;
        truck.automatic = !truck.automatic;
        if (autoLabel != null) autoLabel.text = truck.automatic ? "AUTO" : "MANUAL";
    }

    void Update()
    {
        if (truck == null) return;
        float steer = 0f;
        if (leftBtn != null && leftBtn.held) steer -= 1f;
        if (rightBtn != null && rightBtn.held) steer += 1f;
        truck.steer = Mathf.MoveTowards(truck.steer, steer, Time.deltaTime * 3.5f);

        truck.throttle = (gasBtn != null && gasBtn.held) ? 1f : 0f;
        truck.brake = (brakeBtn != null && brakeBtn.held) ? 1f : 0f;
        truck.handbrake = handbrakeBtn != null && handbrakeBtn.held;

        // keyboard for testing on a machine with a keyboard
        if (Input.GetKey(KeyCode.W) || Input.GetKey(KeyCode.UpArrow)) truck.throttle = 1f;
        if (Input.GetKey(KeyCode.S) || Input.GetKey(KeyCode.DownArrow)) truck.brake = 1f;
        if (Input.GetKey(KeyCode.A) || Input.GetKey(KeyCode.LeftArrow)) truck.steer = Mathf.MoveTowards(truck.steer, -1f, Time.deltaTime * 3.5f);
        if (Input.GetKey(KeyCode.D) || Input.GetKey(KeyCode.RightArrow)) truck.steer = Mathf.MoveTowards(truck.steer, 1f, Time.deltaTime * 3.5f);

        if (gearLabel != null)
            gearLabel.text = !truck.engineOn ? "OFF" : (truck.gear == 0 ? "N" : (truck.gear < 0 ? "R" : truck.gear.ToString()));
        if (speedLabel != null)
            speedLabel.text = Mathf.RoundToInt(truck.speedKmh) + " km/h";

        fpsAccum += Time.unscaledDeltaTime;
        fpsFrames++;
        if (fpsAccum >= 0.5f && fpsLabel != null)
        {
            fpsLabel.text = Mathf.RoundToInt(fpsFrames / fpsAccum) + " fps";
            fpsAccum = 0f;
            fpsFrames = 0;
        }
    }
}
