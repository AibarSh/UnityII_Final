using UnityEngine;

[RequireComponent(typeof(AudioSource))]
public class TankEngineSound : MonoBehaviour
{
    [Header("Controller Reference")]
    public TankGearbox gearbox;    
    public WheeledTankController controller; 
    public Rigidbody tankBody;       

    [Header("Engine Sounds")]
    public AudioClip idleClip;
    public AudioClip[] gearClips;    // gearClips[0]=Reverse, [1]=Neutral, [2]=1st, [3]=2nd, etc.

    [Header("Shifting Sound")]
    public AudioClip shiftClip;
    public float shiftVolume = 1.0f;

    [Header("Ignition Sounds")]
    public AudioClip ignitionOnClip;
    public AudioClip ignitionOffClip;
    public float ignitionVolume = 1.0f;

    [Header("Pitch Settings")]
    public float idlePitch = 1.0f;
    public float maxPitch = 2.0f;
    public float pitchSpeedEffect = 0.5f;
    public float idleRevMaxPitch = 1.6f;

    [Header("Input")]
    [Range(0, 1)]
    public float throttleInput = 0f;

    [Header("Startup Delay")]
    public float startupDelay = 2f; // Match this with controller's delay
    public bool initializedWithEngineOff = false; // <- For engine-off start

    [Header("Audio Sources")]
    public AudioSource engineSource;
    public AudioSource shiftSource;
    public AudioSource ignitionSource;

    private int lastGear = -1;
    private float lastPitch = 1.0f;
    private float lerpTime = 0.15f;
    private float lerpTimer = 0f;
    private bool isBlendingPitch = false;
    private float blendStartPitch = 1.0f;
    private float blendTargetPitch = 1.0f;

    // Delay states
    private bool isEngineStarting = false;
    private float startupTimer = 0f;
    private bool isEngineActuallyOn = true;

    void Awake()
    {
        if (engineSource == null)
        {
            engineSource = GetComponent<AudioSource>();
            if (engineSource == null)
                engineSource = gameObject.AddComponent<AudioSource>();
            engineSource.loop = true;
            engineSource.playOnAwake = false;
        }

        if (shiftSource == null)
        {
            shiftSource = gameObject.GetComponent<AudioSource>();
            if (shiftSource == engineSource) shiftSource = null; // prevent duplicate
            if (shiftSource == null)
                shiftSource = gameObject.AddComponent<AudioSource>();

            shiftSource.loop = false;
            shiftSource.playOnAwake = false;
            shiftSource.volume = shiftVolume;
        }

        if (ignitionSource == null)
        {
            ignitionSource = gameObject.AddComponent<AudioSource>();
            ignitionSource.loop = false;
            ignitionSource.playOnAwake = false;
            ignitionSource.volume = ignitionVolume;
        }
    }


    void Start()
    {
        // Check the starting engine state and silence if off
        if (controller != null && !controller.isEngineOn)
        {
            isEngineActuallyOn = false;
            initializedWithEngineOff = true;
            if (engineSource.isPlaying)
                engineSource.Stop();
        }
        else
        {
            SetEngineClip();
            isEngineActuallyOn = true;
        }
    }

    void Update()
    {
        if (controller.isDestroyed && controller.isEngineOn) SetEngineOn(false);
            
        
        if (controller != null && controller.isEngineOn != isEngineActuallyOn && !isEngineStarting)
        {
            SetEngineOn(controller.isEngineOn);
        }
        // Handle engine startup delay
        if (isEngineStarting)
        {
            startupTimer -= Time.deltaTime;
            if (startupTimer <= 0f)
            {
                isEngineStarting = false;
                isEngineActuallyOn = true;
                if (!engineSource.isPlaying && engineSource.clip != null)
                    engineSource.Play();
            }
        }

        // Only update engine sounds if engine is truly on
        if (isEngineActuallyOn)
        {
            SetEngineClip();

            // Gear shift pitch blending
            if (gearbox.currentGear != lastGear)
            {
                PlayShiftSound();
                blendStartPitch = lastPitch;
                blendTargetPitch = CalculateTargetPitch(gearbox.currentGear);
                lerpTimer = 0f;
                isBlendingPitch = true;
                lastGear = gearbox.currentGear;
            }

            if (isBlendingPitch)
            {
                lerpTimer += Time.deltaTime;
                float t = Mathf.Clamp01(lerpTimer / lerpTime);
                engineSource.pitch = Mathf.Lerp(blendStartPitch, blendTargetPitch, t);
                if (t >= 1f)
                    isBlendingPitch = false;
                lastPitch = engineSource.pitch;
            }
            else
            {
                lastPitch = AdjustPitch();
            }
        }
        else
        {
            // If engine is not (yet) on, keep pitch to minimum and silence
            if (engineSource.isPlaying)
                engineSource.Stop();
        }
    }

    private void SetEngineClip()
    {
        int gear = gearbox.currentGear;
        AudioClip targetClip = null;
        if (gear == 1)
            targetClip = idleClip;
        else if (gear >= 0 && gear < gearClips.Length)
            targetClip = gearClips[gear];
        else
            targetClip = idleClip;

        if (engineSource.clip != targetClip)
        {
            engineSource.clip = targetClip;
            if (isEngineActuallyOn && !isEngineStarting && engineSource.clip != null)
                engineSource.Play();
        }
    }

    private void PlayShiftSound()
    {
        if (shiftClip != null)
        {
            shiftSource.clip = shiftClip;
            shiftSource.Play();
        }
    }

    private float AdjustPitch()
    {
        if (gearbox.currentGear == 1)
        {
            float rev = Mathf.Clamp01(throttleInput);
            float revPitch = Mathf.Lerp(idlePitch, idleRevMaxPitch, rev);
            engineSource.pitch = revPitch;
            return revPitch;
        }

        float pitch = CalculateTargetPitch(gearbox.currentGear);
        engineSource.pitch = pitch;
        return pitch;
    }

    private float CalculateTargetPitch(int gear)
    {
        if (gear == 1)
        {
            float rev = Mathf.Clamp01(throttleInput);
            return Mathf.Lerp(idlePitch, idleRevMaxPitch, rev);
        }

        float speed = tankBody.linearVelocity.magnitude;
        float speedKmh = speed * 3.6f;

        float maxThisGear = 20f;
        if (gearbox.maxSpeeds != null && gear < gearbox.maxSpeeds.Length)
            maxThisGear = gearbox.maxSpeeds[gear];

        float t = Mathf.Clamp01(speedKmh / Mathf.Max(5f, maxThisGear));
        float targetPitch = Mathf.Lerp(idlePitch, maxPitch, t * pitchSpeedEffect);
        return targetPitch;
    }

    // --- IGNITION SYSTEM: Play sounds and stop/start engine, with startup delay
    public void SetEngineOn(bool on)
    {
        if (on)
        {
            // If already on or starting, do nothing
            if (isEngineActuallyOn || isEngineStarting)
                return;

            if (ignitionOnClip != null)
            {
                ignitionSource.clip = ignitionOnClip;
                ignitionSource.Play();
            }

            isEngineStarting = true;
            startupTimer = startupDelay;
            isEngineActuallyOn = false;

            if (engineSource.isPlaying)
                engineSource.Stop();
        }
        else
        {
            // ✅ Interrupt startup and shut down immediately
            if (!isEngineActuallyOn && !isEngineStarting)
                return; // Already off, don't shut down again

            // ⛔ Cancel startup process if it was still running
            if (isEngineStarting)
            {
                isEngineStarting = false;
                startupTimer = 0f;
            }

            // 🎵 Stop ignitionOn sound if still playing
            if (ignitionSource.isPlaying && ignitionSource.clip == ignitionOnClip)
            {
                ignitionSource.Stop();
            }

            // 🎵 Play shutdown sound
            if (ignitionOffClip != null)
            {
                ignitionSource.clip = ignitionOffClip;
                ignitionSource.Play();
            }

            isEngineActuallyOn = false;

            if (engineSource.isPlaying)
                engineSource.Stop();
        }
    }




}