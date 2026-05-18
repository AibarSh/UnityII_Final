using UnityEngine;
using UnityEngine.InputSystem;
using System.Collections;

public class TankFiringSystem : MonoBehaviour
{
    [Header("Input")]
    public InputActionReference fireAction; // Assign this to the "Fire" action in the Inspector

    [Header("Fire Components")]
    public Rigidbody tankRigidbody;
    public Transform firePoint;
    public GameObject projectilePrefab;
    public ParticleSystem muzzleFlash;
    public Light fireFlash;
    public AudioSource audioSource;
    public AudioClip fireSound;
    public Animator tankAnimator;

    [Header("Settings")]
    public float recoilForce = 5000f;
    public float projectileForce = 2500f;
    public float reloadSpeed = 0.2f; // Reduced cooldown for continuous firing
    public float flashDuration = 0.05f; // Duration for which the light stays on
    public int ammoCount = 10; // reserve ammo pool (used as reserve when clip-based enabled)
    public float MarkerMaxScale = 2f;
    public float MarkerReturnSpeed = 5f;

    [Header("Clip Settings")]
    public bool isClipBased = false;
    public int clipSize = 10;
    public float clipReloadTime = 8f;

    [Header("Runtime / Debug")]
    public float lastFireTime = -999f;
    private bool isFiringHeld = false; // New variable to track if fire button is held
    private Vector3 defaultScale;

    // Clip internals
    private int currentClipAmmo = 0;   // ammo currently in the barrel/clip
    private bool isReloading = false;

    [HideInInspector] public int maxReserveAmmo;
    private void OnEnable()
    {
        if (fireAction != null)
        {
            fireAction.action.Enable();
            fireAction.action.started += OnFireStarted;   // Listen for when the button is pressed
            fireAction.action.canceled += OnFireCanceled; // Listen for when the button is released
        }
    }

    private void OnDisable()
    {
        if (fireAction != null)
        {
            fireAction.action.started -= OnFireStarted;
            fireAction.action.canceled -= OnFireCanceled;
            fireAction.action.Disable();
        }
    }

    private void OnFireStarted(InputAction.CallbackContext ctx)
    {
        if (PauseState.IsPaused) return;
        isFiringHeld = true;
        // Immediately try to fire when the button is pressed, respecting cooldown and clip state
        if (Time.time >= lastFireTime + reloadSpeed)
        {
            TryFire();
        }
    }

    private void OnFireCanceled(InputAction.CallbackContext ctx)
    {
        isFiringHeld = false;
    }

    private void Start()
    {
        if (fireFlash != null)
        {
            fireFlash.enabled = false; // make sure light starts off
        }

        // Initialize clip if clip-based behaviour is enabled
        if (isClipBased)
        {
            // Load the first clip from reserve (ammoCount acts as reserve pool)
            int load = Mathf.Min(clipSize, ammoCount);
            currentClipAmmo = load;
            ammoCount -= load;
            isReloading = false;
        }
        maxReserveAmmo = ammoCount;

    }

    private void Update()
    {
        // If the fire button is held down and enough time has passed, fire again
        bool canFireThisFrame = Time.time >= lastFireTime + reloadSpeed && !isReloading;

        if (isFiringHeld && canFireThisFrame)
        {
            TryFire();
        }
        
    }

    /// <summary>
    /// Checks clip/reserve state and either fires, starts reload, or does nothing.
    /// </summary>
    private void TryFire()
    {
        if (isClipBased)
        {
            // If reloading, can't fire
            if (isReloading) return;

            // If clip has ammo -> fire
            if (currentClipAmmo > 0)
            {
                Fire();
                currentClipAmmo--;

                // If clip now empty and we still have reserve, start automatic reload
                if (currentClipAmmo <= 0 && ammoCount > 0)
                {
                    StartCoroutine(ReloadCoroutine());
                }
            }
            else
            {
                // No ammo in clip: if we have reserve start reload, otherwise nothing to do
                if (ammoCount > 0)
                {
                    StartCoroutine(ReloadCoroutine());
                }
                else
                {
                    // Out of ammo entirely
                    if (audioSource != null)
                    {
                        // optional: play empty click sound if you provide one
                    }
                }
            }
        }
        else
        {
            // non-clip based: ammoCount is decremented per shot
            if (ammoCount > 0)
            {
                Fire();
                ammoCount--;
            }
            else
            {
                // Out of ammo
            }
        }
    }

    private void Fire()
    {
        // common guard (for safety) - if reloading or out of ammo, do not fire
        if (isReloading) return;
        if (isClipBased && currentClipAmmo <= 0) return;
        if (!isClipBased && ammoCount <= 0) return;

        lastFireTime = Time.time;

        // 1. Play recoil animation
        if (tankAnimator != null)
        {
            tankAnimator.SetTrigger("Fire");
        }

        // 2. Play sound
        if (audioSource != null && fireSound != null)
        {
            audioSource.PlayOneShot(fireSound);
        }

        // 3. Play muzzle flash
        if (muzzleFlash != null)
        {
            muzzleFlash.Play();
        }
        // 3.5. Flash the light
        if (fireFlash != null)
        {
            StartCoroutine(FlashLight());
        }

        // 4. Spawn and launch projectile
        if (projectilePrefab != null && firePoint != null && tankRigidbody != null)
        {
            GameObject shell = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);
            Rigidbody rb = shell.GetComponent<Rigidbody>();
            if (rb != null)
            {
                var tankLinVel = (tankRigidbody.GetType().GetProperty("linearVelocity") != null)
                    ? (Vector3)tankRigidbody.GetType().GetProperty("linearVelocity").GetValue(tankRigidbody, null)
                    : tankRigidbody.linearVelocity;
                rb.linearVelocity = tankLinVel + firePoint.forward * projectileForce;
            }
        }

        // 5. Apply recoil to tank
        if (tankRigidbody != null && firePoint != null)
        {
            Vector3 recoilDirection = -firePoint.forward;
            tankRigidbody.AddForceAtPosition(recoilDirection * recoilForce, firePoint.position, ForceMode.Impulse);
        }
    }

    private IEnumerator FlashLight()
    {
        fireFlash.enabled = true;
        yield return new WaitForSeconds(flashDuration);
        fireFlash.enabled = false;
    }

    /// <summary>
    /// Reloads the clip from reserve (ammoCount). During reload the system won't fire.
    /// </summary>
    private IEnumerator ReloadCoroutine()
    {
        if (!isClipBased) yield break;
        if (isReloading) yield break;
        if (ammoCount <= 0 && currentClipAmmo > 0) yield break; // nothing to reload

        isReloading = true;

        // Wait the reload time
        yield return new WaitForSeconds(clipReloadTime);

        // load from reserve
        int load = Mathf.Min(clipSize, ammoCount);
        currentClipAmmo = load;
        ammoCount -= load;

        isReloading = false;
    }

    // Optional external API for manual reload (callable from other scripts or Input action)
    public void StartReload()
    {
        if (!isClipBased) return;
        if (isReloading) return;
        if (ammoCount <= 0) return;
        StartCoroutine(ReloadCoroutine());
    }

    public int ReplenishAmmo(int amount)
    {
        if (amount <= 0 || ammoCount >= maxReserveAmmo) return 0;

        int priorAmmo = ammoCount;
        ammoCount += amount;

        // Clamp to ensure it doesn't cross your designated max reserve capacity
        ammoCount = Mathf.Clamp(ammoCount, 0, maxReserveAmmo);

        // Return the difference so the crate knows what was taken
        return ammoCount - priorAmmo;
    }

   
    public bool IsReserveFull() => ammoCount >= maxReserveAmmo;
    public int GetCurrentClipAmmo() => currentClipAmmo;
    public int GetReserveAmmo() => ammoCount;
    public bool GetIsReloading() => isReloading;
}