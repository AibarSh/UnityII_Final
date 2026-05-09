using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class TankRollingSound : MonoBehaviour
{
    [Header("Physics Reference")]
    public Rigidbody tankBody;

    [Header("Rolling Sound")]
    public AudioSource rollingSource;  // 👈 assign in Inspector!
    public AudioClip rollingClip;
    public float rollingMaxVolume = 0.6f;
    public float rollingMinVolume = 0.05f;
    public float rollingMaxPitch = 1.3f;
    public float rollingMinPitch = 0.9f;
    public float rollingVolumeSpeedThreshold = 3f;

    [Header("Wind Sound")]
    public AudioSource windSource;     // 👈 assign in Inspector!
    public AudioClip windClip;
    public float windMaxVolume = 0.5f;
    public float windMinVolume = 0.0f;
    public float windMaxPitch = 1.3f;
    public float windMinPitch = 1.0f;
    public float windVolumeSpeedThreshold = 10f;

    void Awake()
    {
        if (rollingSource != null)
        { 
            rollingSource.clip = rollingClip;
            rollingSource.loop = true;
            rollingSource.playOnAwake = false;
        }

        if (windSource != null)
        {
            windSource.clip = windClip;
            windSource.loop = true;
            windSource.playOnAwake = false;
        }
    }

    void Update()
    {
        float speed = tankBody.linearVelocity.magnitude;

        // Rolling sound logic
        if (speed > rollingVolumeSpeedThreshold)
        {
            if (!rollingSource.isPlaying && rollingClip != null)
                rollingSource.Play();
        }
        else
        {
            if (rollingSource.isPlaying)
                rollingSource.Stop();
        }

        float rollingT = Mathf.InverseLerp(rollingVolumeSpeedThreshold, 25f, speed);
        rollingSource.volume = Mathf.Lerp(rollingMinVolume, rollingMaxVolume, rollingT);
        rollingSource.pitch = Mathf.Lerp(rollingMinPitch, rollingMaxPitch, rollingT);

        // Wind sound logic
        if (speed > windVolumeSpeedThreshold)
        {
            if (!windSource.isPlaying && windClip != null)
                windSource.Play();
        }
        else
        {
            if (windSource.isPlaying)
                windSource.Stop();
        }

        float windT = Mathf.InverseLerp(windVolumeSpeedThreshold, 40f, speed);
        windSource.volume = Mathf.Lerp(windMinVolume, windMaxVolume, windT);
        windSource.pitch = Mathf.Lerp(windMinPitch, windMaxPitch, windT);
    }
}
