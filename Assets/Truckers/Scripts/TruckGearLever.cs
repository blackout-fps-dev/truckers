using UnityEngine;
using UnityEngine.UI;
using UnityEngine.EventSystems;

// The gear lever in the cab, and the gate pad the thumb drives it with.
//
// He chose a manual box, so the player shifts: the pad at the bottom centre is an H gate
// (reverse at the far left, then 1-2, 3-4, 5-6 with a neutral channel across the middle), and
// the lever beside the seat follows the same gate in the cab, so what the thumb does is what
// the driver sees.
public class TruckGearLever : MonoBehaviour
{
    public TruckVehicle truck;
    public Transform eye;              // the cockpit anchor
    public Sprite padSprite;

    public float xOffset = 0.34f;      // toward the console, right of the driver
    public float drop = 0.66f;
    public float reach = 0.30f;

    Transform pivot;
    RectTransform pad, padKnob;
    Text padLabel;
    Vector2 gate;                      // -1..1 knob position inside the gate
    int shownGear = 99;

    void Start() { Build(); }

    public void Build()
    {
        if (pivot != null || eye == null) return;
        Vector3 pos = eye.position + eye.right * xOffset - eye.up * drop + eye.forward * reach;
        GameObject root = new GameObject("GearLever");
        root.transform.SetParent(transform, false);
        root.transform.SetPositionAndRotation(pos, eye.rotation);

        Material baseMat = Mat("LeverBase", new Color(0.055f, 0.055f, 0.062f), 0.25f);
        Material stickMat = Mat("LeverStick", new Color(0.09f, 0.09f, 0.10f), 0.35f);
        Material knobMat = Mat("LeverKnob", new Color(0.025f, 0.025f, 0.03f), 0.55f);

        Primitive(root.transform, PrimitiveType.Cube, "leverBase", Vector3.zero,
                  new Vector3(0.16f, 0.035f, 0.16f), Quaternion.identity, baseMat);
        // the rubber boot the stick comes out of
        Primitive(root.transform, PrimitiveType.Cylinder, "leverBoot", new Vector3(0f, 0.045f, 0f),
                  new Vector3(0.075f, 0.035f, 0.075f), Quaternion.identity, baseMat);

        GameObject pv = new GameObject("leverPivot");
        pv.transform.SetParent(root.transform, false);
        pv.transform.localPosition = new Vector3(0f, 0.055f, 0f);
        pivot = pv.transform;

        Primitive(pivot, PrimitiveType.Cylinder, "leverStick", new Vector3(0f, 0.13f, 0f),
                  new Vector3(0.022f, 0.13f, 0.022f), Quaternion.identity, stickMat);
        Primitive(pivot, PrimitiveType.Sphere, "leverKnob", new Vector3(0f, 0.275f, 0f),
                  new Vector3(0.062f, 0.062f, 0.062f), Quaternion.identity, knobMat);

        gate = GateOf(truck != null ? truck.gear : 0);
        Apply();
        Debug.Log("TRUCKERS: gear lever at " + pos + " (manual, six gears and reverse)");
    }

    // ---- the H gate ------------------------------------------------------

    public static int GearFor(float x, float y)
    {
        if (Mathf.Abs(y) < 0.22f) return 0;                       // the neutral channel
        int col = x < -0.45f ? -1 : (x < 0.05f ? 0 : (x < 0.55f ? 1 : 2));
        if (col < 0) return y > 0f ? -1 : 0;                      // reverse lives at the far left
        return col * 2 + (y > 0f ? 1 : 2);
    }

    public static Vector2 GateOf(int gear)
    {
        if (gear == 0) return Vector2.zero;
        if (gear < 0) return new Vector2(-0.85f, 0.55f);
        int idx = gear - 1;
        float x = idx / 2 == 0 ? -0.2f : (idx / 2 == 1 ? 0.3f : 0.85f);
        return new Vector2(x, (idx % 2 == 0) ? 0.55f : -0.55f);
    }

    void Apply()
    {
        if (pivot != null)
            pivot.localRotation = Quaternion.Euler(-gate.y * 15f, 0f, -gate.x * 15f);
        if (padKnob != null)
            padKnob.anchoredPosition = new Vector2(gate.x * 68f, gate.y * 68f);
    }

    // ---- the pad the thumb drags ----------------------------------------

    public void BuildPad(Transform canvasRoot)
    {
        if (canvasRoot == null || pad != null) return;

        GameObject padGo = new GameObject("gearPad");
        padGo.transform.SetParent(canvasRoot, false);
        Image img = padGo.AddComponent<Image>();
        if (padSprite != null) { img.sprite = padSprite; img.type = Image.Type.Simple; }
        img.color = new Color(1f, 1f, 1f, 0.55f);
        img.raycastTarget = true;
        pad = padGo.GetComponent<RectTransform>();
        // it used to sit bottom centre, which put the gate and its numbers straight over the
        // instrument cluster: the digits landed on the speedometer and neither was readable.
        // Left side, above the steering buttons, is clear of the cluster and still in thumb reach.
        pad.anchorMin = pad.anchorMax = new Vector2(0f, 0f);
        pad.pivot = new Vector2(0.5f, 0.5f);
        pad.anchoredPosition = new Vector2(190f, 320f);
        pad.sizeDelta = new Vector2(208f, 208f);

        // the gate marks: what the pattern is, at a glance
        GateMark("R", -0.85f, 0.55f, new Color(0.85f, 0.35f, 0.3f, 0.9f));
        GateMark("1", -0.2f, 0.55f, new Color(1f, 1f, 1f, 0.55f));
        GateMark("2", -0.2f, -0.55f, new Color(1f, 1f, 1f, 0.55f));
        GateMark("3", 0.3f, 0.55f, new Color(1f, 1f, 1f, 0.55f));
        GateMark("4", 0.3f, -0.55f, new Color(1f, 1f, 1f, 0.55f));
        GateMark("5", 0.85f, 0.55f, new Color(1f, 1f, 1f, 0.55f));
        GateMark("6", 0.85f, -0.55f, new Color(1f, 1f, 1f, 0.55f));

        // the knob that follows the finger
        GameObject knobGo = new GameObject("gearPadKnob");
        knobGo.transform.SetParent(pad, false);
        Image ki = knobGo.AddComponent<Image>();
        if (padSprite != null) { ki.sprite = padSprite; ki.type = Image.Type.Simple; }
        ki.color = new Color(0.05f, 0.06f, 0.08f, 0.92f);
        ki.raycastTarget = false;
        padKnob = knobGo.GetComponent<RectTransform>();
        padKnob.anchorMin = padKnob.anchorMax = new Vector2(0.5f, 0.5f);
        padKnob.sizeDelta = new Vector2(52f, 52f);

        GameObject labelGo = new GameObject("gearPadLabel");
        labelGo.transform.SetParent(pad, false);
        padLabel = labelGo.AddComponent<Text>();
        padLabel.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (padLabel.font == null) padLabel.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        padLabel.fontSize = 34;
        padLabel.fontStyle = FontStyle.Bold;
        padLabel.alignment = TextAnchor.MiddleCenter;
        padLabel.color = new Color(0.06f, 0.07f, 0.09f, 0.95f);
        padLabel.raycastTarget = false;
        RectTransform lr = padLabel.rectTransform;
        lr.anchorMin = new Vector2(0f, 0f); lr.anchorMax = new Vector2(1f, 0f);
        lr.pivot = new Vector2(0.5f, 0f);
        lr.offsetMin = new Vector2(0f, 2f); lr.offsetMax = new Vector2(0f, 30f);

        GearPad input = padGo.AddComponent<GearPad>();
        input.lever = this;
        Apply();

        // the device pass needs to know where the gate really is on screen: a tap that misses
        // the rect silently leaves the box in neutral, and the log is the only way to see it
        Vector3[] corners = new Vector3[4];
        pad.GetWorldCorners(corners);
        Debug.Log("TRUCKERS: gear pad rect " + pad.rect + " screen " + corners[0] + " .. " + corners[2]);
    }

    void GateMark(string text, float x, float y, Color c)
    {
        GameObject go = new GameObject("gate" + text);
        go.transform.SetParent(pad, false);
        Text t = go.AddComponent<Text>();
        t.font = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf");
        if (t.font == null) t.font = Resources.GetBuiltinResource<Font>("Arial.ttf");
        t.text = text;
        t.fontSize = 20;
        t.fontStyle = FontStyle.Bold;
        t.alignment = TextAnchor.MiddleCenter;
        t.color = c;
        t.raycastTarget = false;
        RectTransform rt = t.rectTransform;
        rt.anchorMin = rt.anchorMax = new Vector2(0.5f, 0.5f);
        rt.sizeDelta = new Vector2(28f, 28f);
        rt.anchoredPosition = new Vector2(x * 68f, y * 68f);
    }

    // called by the pad while the thumb drags
    public void DragTo(Vector2 local, Vector2 size)
    {
        float nx = Mathf.Clamp(local.x / (size.x * 0.5f), -1f, 1f);
        float ny = Mathf.Clamp(local.y / (size.y * 0.5f), -1f, 1f);
        int g = GearFor(nx, ny);
        if (truck != null && g != truck.gear) truck.SetGear(g);
        gate = GateOf(g);
        Apply();
    }

    void Update()
    {
        if (truck == null) return;
        if (truck.gear != shownGear)
        {
            shownGear = truck.gear;
            gate = GateOf(truck.gear);
            Apply();
            if (padLabel != null)
                padLabel.text = !truck.engineOn ? "OFF" : (truck.gear == 0 ? "N" : (truck.gear < 0 ? "R" : truck.gear.ToString()));
        }
    }

    static Material Mat(string name, Color c, float smooth)
    {
        Material m = new Material(Shader.Find("Standard"));
        m.name = name;
        m.color = c;
        m.SetFloat("_Glossiness", smooth);
        m.SetFloat("_Metallic", 0f);
        return m;
    }

    static void Primitive(Transform parent, PrimitiveType type, string name, Vector3 localPos,
                          Vector3 scale, Quaternion rot, Material mat)
    {
        GameObject go = GameObject.CreatePrimitive(type);
        go.name = name;
        Collider col = go.GetComponent<Collider>();
        if (col != null) { if (Application.isPlaying) Object.Destroy(col); else Object.DestroyImmediate(col); }
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        go.transform.localRotation = rot;
        go.transform.localScale = scale;
        MeshRenderer mr = go.GetComponent<MeshRenderer>();
        mr.sharedMaterial = mat;
        mr.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }
}

// the touch surface: drag anywhere on the pad and the gate follows the thumb
public class GearPad : MonoBehaviour, IPointerDownHandler, IDragHandler
{
    public TruckGearLever lever;

    public void OnPointerDown(PointerEventData e) { Follow(e); }
    public void OnDrag(PointerEventData e) { Follow(e); }

    void Follow(PointerEventData e)
    {
        if (lever == null) { Debug.Log("TRUCKERS: gear pad tap with no lever"); return; }
        RectTransform rt = transform as RectTransform;
        Vector2 local;
        bool inside = RectTransformUtility.ScreenPointToLocalPointInRectangle(rt, e.position, e.pressEventCamera, out local);
        Debug.Log("TRUCKERS: gear pad tap at " + e.position + " local " + local + " inside " + inside + " size " + rt.rect.size);
        if (inside) lever.DragTo(local, rt.rect.size);
    }
}
