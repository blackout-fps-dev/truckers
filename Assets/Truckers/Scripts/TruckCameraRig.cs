using UnityEngine;
using UnityEngine.UI;

// Build 1: one exterior chase camera and one in-cab cockpit camera, switched by an
// on-screen button. Adapted from the build order's TruckCameraRig with a drag look.
public class TruckCameraRig : MonoBehaviour
{
    [Header("Targets")]
    public Transform truck;
    public Transform cockpitAnchor;
    public Camera chaseCamera;
    public Camera cockpitCamera;
    public Button switchButton;
    public TruckGauges gauges;

    [Header("Chase camera")]
    public Vector3 chaseOffset = new Vector3(0f, 4.2f, -9.5f);
    public float chasePosLerp = 5f;
    public float chaseRotLerp = 7f;
    public float lookHeight = 1.6f;
    public float lookAhead = 8f;

    [Header("Cockpit camera")]
    public float cockpitFov = 68f;
    public float yawLimit = 75f;
    public float yawSpeed = 120f;

    [Header("Start")]
    public bool startInCockpit = false;

    bool cockpit;
    float yaw;
    float dragX;
    bool dragging;

    void Awake()
    {
        cockpit = startInCockpit;
        if (switchButton != null) switchButton.onClick.AddListener(ToggleView);
        Apply();
    }

    // the mirrors only need to render while the driver is looking at them
    public bool inCockpit { get { return cockpit; } }

    public void ToggleView()
    {
        cockpit = !cockpit;
        yaw = 0f;
        Apply();
    }

    public void SetCockpit(bool on)
    {
        cockpit = on;
        yaw = 0f;
        Apply();
    }

    void Apply()
    {
        if (chaseCamera != null)
        {
            chaseCamera.enabled = !cockpit;
            AudioListener l = chaseCamera.GetComponent<AudioListener>();
            if (l != null) l.enabled = !cockpit;
        }
        if (gauges != null && gauges.canvasRoot != null)
            gauges.canvasRoot.SetActive(cockpit);
        if (cockpitCamera != null)
        {
            cockpitCamera.enabled = cockpit;
            cockpitCamera.fieldOfView = cockpitFov;
            AudioListener l = cockpitCamera.GetComponent<AudioListener>();
            if (l != null) l.enabled = cockpit;
        }
    }

    void Update()
    {
        // a drag on the screen looks around while in the cab
        if (!cockpit) { dragging = false; return; }
        if (Input.GetMouseButtonDown(0) && Input.mousePosition.x > Screen.width * 0.35f
            && Input.mousePosition.y > Screen.height * 0.25f)
        {
            dragging = true;
            dragX = Input.mousePosition.x;
        }
        if (Input.GetMouseButtonUp(0)) dragging = false;
        if (dragging)
        {
            float dx = Input.mousePosition.x - dragX;
            dragX = Input.mousePosition.x;
            yaw = Mathf.Clamp(yaw + dx * yawSpeed * Time.deltaTime * 0.06f, -yawLimit, yawLimit);
        }
        if (Input.GetKeyDown(KeyCode.C)) ToggleView();
    }

    void LateUpdate()
    {
        if (truck == null) return;

        if (!cockpit && chaseCamera != null)
        {
            Vector3 wanted = truck.TransformPoint(chaseOffset);
            chaseCamera.transform.position = Vector3.Lerp(
                chaseCamera.transform.position, wanted, 1f - Mathf.Exp(-chasePosLerp * Time.deltaTime));

            Vector3 lookAt = truck.position + Vector3.up * lookHeight + truck.forward * lookAhead;
            Quaternion wantedRot = Quaternion.LookRotation(lookAt - chaseCamera.transform.position, Vector3.up);
            chaseCamera.transform.rotation = Quaternion.Slerp(
                chaseCamera.transform.rotation, wantedRot, 1f - Mathf.Exp(-chaseRotLerp * Time.deltaTime));
        }
        else if (cockpit && cockpitCamera != null && cockpitAnchor != null)
        {
            cockpitCamera.transform.position = cockpitAnchor.position;
            cockpitCamera.transform.rotation = cockpitAnchor.rotation * Quaternion.Euler(0f, yaw, 0f);
        }
    }

    public bool IsCockpit { get { return cockpit; } }
}
