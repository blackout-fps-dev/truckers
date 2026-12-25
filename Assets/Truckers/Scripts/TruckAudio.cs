using UnityEngine;

// Engine, wind and tyre sound driven by the truck state, not by a looping clip:
// the engine layer follows rpm and shifts, the wind and tyre layers follow speed.
public class TruckAudio : MonoBehaviour
{
    public TruckVehicle truck;

    public AudioClip engineIdleLoop;   // recorded diesel idle, looped
    public AudioClip engineLoadLoop;   // recorded under-load loop, blended in with throttle
    public AudioClip engineStartClip;  // recorded start
    public AudioClip engineStopClip;   // recorded stop
    public AudioClip windLoop;
    public AudioClip tyreLoop;
    public AudioClip hornClip;

    AudioSource engineIdle, engineLoad, oneShot, wind, tyre;
    bool wasOn;

    void Awake()
    {
        engineIdle = Make("engineIdle", engineIdleLoop, true, 0f, 1f);
        engineLoad = Make("engineLoad", engineLoadLoop, true, 0f, 1f);
        oneShot = Make("oneShot", null, false, 0f, 1f);
        wind = Make("wind", windLoop, true, 0f, 1f);
        tyre = Make("tyre", tyreLoop, true, 0f, 1f);
    }

    AudioSource Make(string name, AudioClip clip, bool loop, float vol, float pitch)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        AudioSource s = go.AddComponent<AudioSource>();
        s.clip = clip;
        s.loop = loop;
        s.volume = vol;
        s.pitch = pitch;
        s.playOnAwake = false;
        s.spatialBlend = 0f;
        if (clip != null && loop) s.Play();
        return s;
    }

    void Update()
    {
        if (truck == null) return;
        float dt = Time.deltaTime;

        // start and stop are one-shots, the loop fades in after them
        if (truck.engineOn && !wasOn)
        {
            if (engineStartClip != null && oneShot != null) oneShot.PlayOneShot(engineStartClip, 0.9f);
        }
        else if (!truck.engineOn && wasOn)
        {
            if (engineStopClip != null && oneShot != null) oneShot.PlayOneShot(engineStopClip, 0.9f);
        }
        wasOn = truck.engineOn;

        float rpm01 = Mathf.InverseLerp(truck.idleRpm, truck.maxRpm, truck.engineRpm);
        float load = Mathf.Clamp01(truck.throttle);

        if (engineIdle != null && engineIdle.clip != null)
        {
            float target = truck.engineOn ? Mathf.Lerp(0.55f, 0.85f, rpm01) : 0f;
            engineIdle.volume = Mathf.Lerp(engineIdle.volume, target, 1f - Mathf.Exp(-6f * dt));
            engineIdle.pitch = Mathf.Lerp(0.72f, 1.35f, rpm01);
        }
        if (engineLoad != null && engineLoad.clip != null)
        {
            float target = truck.engineOn ? load * Mathf.Lerp(0.25f, 0.95f, rpm01) : 0f;
            engineLoad.volume = Mathf.Lerp(engineLoad.volume, target, 1f - Mathf.Exp(-5f * dt));
            engineLoad.pitch = Mathf.Lerp(0.8f, 1.45f, rpm01);
        }

        float speed01 = Mathf.Clamp01(truck.speedKmh / 90f);
        if (wind != null && wind.clip != null)
        {
            wind.volume = Mathf.Lerp(wind.volume, speed01 * speed01 * 0.65f, 1f - Mathf.Exp(-3f * dt));
            wind.pitch = Mathf.Lerp(0.85f, 1.25f, speed01);
        }
        if (tyre != null && tyre.clip != null)
        {
            float target = Mathf.Clamp01(speed01 * 0.8f + truck.wheelSpin * 0.6f) * 0.55f;
            tyre.volume = Mathf.Lerp(tyre.volume, target, 1f - Mathf.Exp(-4f * dt));
            tyre.pitch = Mathf.Lerp(0.9f, 1.2f, speed01);
        }
    }

    public void Horn()
    {
        if (hornClip != null && oneShot != null) oneShot.PlayOneShot(hornClip, 0.8f);
    }
}
