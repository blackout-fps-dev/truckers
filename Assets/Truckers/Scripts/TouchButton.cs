using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.UI;

// A screen button that reports being held down, used for throttle, brake and steering.
public class TouchButton : MonoBehaviour, IPointerDownHandler, IPointerUpHandler, IPointerExitHandler
{
    public bool held { get; private set; }
    public float value = 1f;
    public Image image;
    public Color normalColor = new Color(1f, 1f, 1f, 0.28f);
    public Color pressedColor = new Color(1f, 1f, 1f, 0.62f);

    void Awake()
    {
        if (image == null) image = GetComponent<Image>();
        if (image != null) image.color = normalColor;
    }

    public void OnPointerDown(PointerEventData e)
    {
        held = true;
        if (image != null) image.color = pressedColor;
    }

    public void OnPointerUp(PointerEventData e)
    {
        held = false;
        if (image != null) image.color = normalColor;
    }

    public void OnPointerExit(PointerEventData e)
    {
        held = false;
        if (image != null) image.color = normalColor;
    }
}
