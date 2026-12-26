using UnityEngine;
using UnityEngine.UI;

// On-screen controls, laid out the way a truck game puts them: steering at the bottom left,
// throttle and brake at the bottom right, the gear readout in the middle, the ignition and the
// camera switch at the top right. Every control is a round glass button on a generated sprite,
// not a grey rectangle, and nothing here is a development readout: no frame counter and no
// camera name on screen.
public class TruckHud : MonoBehaviour
{
    public TruckVehicle truck;
    public TruckCameraRig cameraRig;
    public TruckAudio audioRig;
    public TruckGearLever gearLever;   // the manual box: the player shifts
    public Sprite roundSprite;   // plain white disc, kept for anything that wants a tint
    public Sprite glassSprite;   // the disc colours are baked in, because the Image tint did
    public Sprite gasSprite;     // not survive to the device in build 57 and every button came
    public Sprite brakeSprite;   // out white

    TouchButton leftBtn, rightBtn, gasBtn, brakeBtn, handbrakeBtn;
    Button cameraBtn, engineBtn;
    Text gearLabel, speedLabel, unitLabel;

    static Font UIFont()
    {
        Font f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (f == null) f = Resources.GetBuiltinResource<Font>("Arial.ttf");
        return f;
    }

    RectTransform Round(Transform parent, string name, Vector2 anchor, Vector2 pos, Vector2 size, Sprite sprite)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Image img = go.AddComponent<Image>();
        Sprite sp = sprite != null ? sprite : roundSprite;
        if (sp != null)
        {
            img.sprite = sp;
            img.type = Image.Type.Simple;
        }
        img.color = Color.white;
        RectTransform rt = go.GetComponent<RectTransform>();
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0.5f, 0.5f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        return rt;
    }

    Text Caption(Transform parent, string text, int fontSize, FontStyle style)
    {
        GameObject go = new GameObject("caption");
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UIFont();
        t.fontSize = fontSize;
        t.fontStyle = style;
        t.text = text;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = new Color(1f, 1f, 1f, 0.96f);
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        t.verticalOverflow = VerticalWrapMode.Overflow;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.55f);
        sh.effectDistance = new Vector2(0f, -2f);
        return t;
    }

    TouchButton Touch(Transform parent, string name, string caption, Vector2 anchor, Vector2 pos,
                      Vector2 size, Sprite sprite, int fontSize, Color pressed)
    {
        RectTransform rt = Round(parent, name, anchor, pos, size, sprite);
        TouchButton b = rt.gameObject.AddComponent<TouchButton>();
        b.image = rt.GetComponent<Image>();
        b.image.raycastTarget = true;
        b.normalColor = Color.white;
        b.pressedColor = pressed;
        Caption(rt, caption, fontSize, FontStyle.Bold);
        return b;
    }

    Button Click(Transform parent, string name, string caption, Vector2 anchor, Vector2 pos,
                 Vector2 size, Sprite sprite, int fontSize)
    {
        RectTransform rt = Round(parent, name, anchor, pos, size, sprite);
        Button b = rt.gameObject.AddComponent<Button>();
        Image img = rt.GetComponent<Image>();
        img.raycastTarget = true;
        ColorBlock cb = b.colors;
        cb.normalColor = Color.white;
        cb.pressedColor = new Color(0.72f, 0.78f, 0.9f, 1f);
        cb.highlightedColor = new Color(0.88f, 0.9f, 0.95f, 1f);
        b.colors = cb;
        Caption(rt, caption, fontSize, FontStyle.Bold);
        return b;
    }

    bool built;

    void Start() { BuildNow(); }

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

        Color glassPressed = new Color(1.35f, 1.4f, 1.5f, 1f);
        Color gasPressed = new Color(1.5f, 1.7f, 1.5f, 1f);
        Color brakePressed = new Color(1.6f, 1.3f, 1.3f, 1f);

        // steering, bottom left: two round buttons a thumb can hold
        leftBtn = Touch(root, "steerLeft", "\u25C0", new Vector2(0f, 0f), new Vector2(112f, 112f),
                        new Vector2(132f, 132f), glassSprite, 52, glassPressed);
        rightBtn = Touch(root, "steerRight", "\u25B6", new Vector2(0f, 0f), new Vector2(258f, 112f),
                         new Vector2(132f, 132f), glassSprite, 52, glassPressed);

        // throttle and brake, bottom right, the way a truck game puts them
        gasBtn = Touch(root, "gas", "GAS", new Vector2(1f, 0f), new Vector2(-118f, 122f),
                       new Vector2(168f, 168f), gasSprite, 40, gasPressed);
        brakeBtn = Touch(root, "brake", "BRAKE", new Vector2(1f, 0f), new Vector2(-300f, 106f),
                         new Vector2(132f, 132f), brakeSprite, 28, brakePressed);
        handbrakeBtn = Touch(root, "handbrake", "P", new Vector2(1f, 0f), new Vector2(-300f, 250f),
                             new Vector2(96f, 96f), glassSprite, 40, glassPressed);

        // the ignition and the camera switch, top right
        engineBtn = Click(root, "engine", "ENGINE", new Vector2(1f, 1f), new Vector2(-84f, -70f),
                          new Vector2(132f, 132f), glassSprite, 24);
        cameraBtn = Click(root, "camera", "CAM", new Vector2(1f, 1f), new Vector2(-224f, -70f),
                          new Vector2(104f, 104f), glassSprite, 26);

        // bottom centre: the gear lever's H gate, so the player shifts and the lever in the cab
        // follows. The badge only stays for a build that has no lever wired in.
        if (gearLever != null)
        {
            gearLever.padSprite = glassSprite;
            gearLever.BuildPad(root);
        }
        else
        {
            RectTransform gearRt = Round(root, "gear", new Vector2(0.5f, 0f), new Vector2(0f, 96f),
                                         new Vector2(104f, 104f), glassSprite);
            gearLabel = Caption(gearRt, "N", 46, FontStyle.Bold);
        }

        // speed, top left, no box: a number and its unit
        speedLabel = TextLabel(root, "speed", "0", new Vector2(0f, 1f), new Vector2(30f, -34f),
                          new Vector2(300f, 80), 62, TextAnchor.MiddleLeft);
        unitLabel = TextLabel(root, "unit", "km/h", new Vector2(0f, 1f), new Vector2(34f, -98f),
                         new Vector2(200f, 36), 24, TextAnchor.MiddleLeft);
        unitLabel.color = new Color(1f, 1f, 1f, 0.75f);

        cameraBtn.onClick.AddListener(OnCamera);
        engineBtn.onClick.AddListener(OnEngine);

        // he chose a manual box: the lever shifts, the game does not shift for the player
        if (truck != null) truck.automatic = false;
    }

    Text TextLabel(Transform parent, string name, string text, Vector2 anchor, Vector2 pos,
              Vector2 size, int fontSize, TextAnchor align)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        Text t = go.AddComponent<Text>();
        t.font = UIFont();
        t.fontSize = fontSize;
        t.fontStyle = FontStyle.Bold;
        t.text = text;
        t.alignment = align;
        t.color = new Color(1f, 1f, 1f, 0.97f);
        t.raycastTarget = false;
        t.horizontalOverflow = HorizontalWrapMode.Overflow;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = anchor;
        rt.pivot = new Vector2(0f, 1f);
        rt.anchoredPosition = pos;
        rt.sizeDelta = size;
        Shadow sh = go.AddComponent<Shadow>();
        sh.effectColor = new Color(0f, 0f, 0f, 0.6f);
        sh.effectDistance = new Vector2(1f, -2f);
        return t;
    }

    void OnCamera()
    {
        if (cameraRig != null) cameraRig.ToggleView();
    }

    void OnEngine() { if (truck != null) truck.ToggleEngine(); }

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
            gearLabel.text = !truck.engineOn ? "OFF" : (truck.gear == 0 ? "N" : (truck.gear < 0 ? "R" : "D"));
        if (speedLabel != null)
            speedLabel.text = Mathf.RoundToInt(truck.speedKmh).ToString();
    }
}
