using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A screen button that reports being held down, used for throttle, brake and steering.
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool held { get; private set; }
    public float value = 1f;
    public Image image;
    public Color normalColor = Color.white;
    public Color pressedColor = new Color(1.35f, 1.4f, 1.5f, 1f);

    void Awake()
    {
        if (image == null) image = GetComponent<Image>();
        if (image != null) image.color = normalColor;
    }

    void Press(bool down)
    {
        held = down;
        if (image != null) image.color = down ? pressedColor : normalColor;
        // the colour tint did not survive to the device once, so the button also moves: a
        // press you can see whatever the shader does
        transform.localScale = down ? new Vector3(0.94f, 0.94f, 1f) : Vector3.one;
    }

    public void OnPointerDown(PointerEventData e) { Press(true); }
    public void OnPointerUp(PointerEventData e) { Press(false); }
    public void OnPointerExit(PointerEventData e) { Press(false); }
}
