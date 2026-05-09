using UnityEngine;

/// <summary>
/// Combines turret aiming, automatic player targeting (by tag), dynamic ballistic elevation, and firing for AI enemy tanks.
/// Attach this to the enemy tank. Assign all references except playerCenterTransform in the inspector.
/// </summary>
public class EnemyAIFiringSystem : MonoBehaviour
{
    [Header("References")]
    public Transform turretTransform;
    public Transform cannonTransform;
    public Transform firePoint;
    public GameObject projectilePrefab;
    public ParticleSystem muzzleFlash;
    public AudioSource audioSource;
    public AudioClip fireSound;
    public Animator tankAnimator;
    public Rigidbody tankRigidbody;
    [Header("Target Settings")]
    [Tooltip("Tag to search for player tanks (default: \"Player\")")]
    public string playerTag = "Player";
    [Tooltip("If true, always retarget nearest player")]
    public bool retargetNearest = false;
    public Transform playerCenterTransform; // Will be auto-assigned at runtime

    [Header("Turret Aiming")]
    public float turretYawSpeed = 120f;
    public float maxTurretYaw = 180f;
    public float minTurretYaw = -180f;

    [Header("Cannon Elevation")]
    public float cannonPitchSpeed = 80f;
    public float maxCannonPitch = 25f;
    public float minCannonPitch = -10f;

    [Header("Spotting")]
    public float spottingRange = 100f;
    public LayerMask spottingMask = ~0;
    [Tooltip("How many rays for spotting (odd number recommended: 5, 7, etc.)")]
    public int raysCount = 7;
    [Tooltip("Total angle in degrees of the ray fan.")]
    public float raysFanAngle = 20f;
    [Tooltip("Height offset for rays (meters above turret origin)")]
    public float rayOriginHeight = 1.0f;

    [Header("Detection Timing")]
    public float maxDetectionTime = 2.5f;
    public float minDetectionTime = 0.3f;
    public float undetectTime = 2f;

    [Header("Ballistics")]
    public float projectileSpeed = 2500f; // Match to your shell's speed (from firing script)
    public float gravity = 9.81f;         // Gravity used by shell physics

    [Header("Firing Settings")]
    public float recoilForce = 5000f;
    public float projectileForce = 2500f;
    public float fireCooldown = 1.5f;
    public int ammoCount = 10;
    public bool autoReload = true;
    public int maxAmmo = 10;
    public float reloadTime = 4f;
    public float fireAngleThreshold = 4f; // Only fire if aimed within X degrees
    public float fireRange = 90f;         // Max range to fire at target

    // Internal state
    private float currentTurretYaw = 0f;
    private float currentCannonPitch = 0f;
    private Quaternion turretStartRotation;
    private Quaternion cannonStartRotation;
    public bool playerSpotted = false;
    private float detectionTimer = 0f;
    private float undetectTimer = 0f;
    private float lastFireTime = -999f;
    private float reloadTimer = 0f;
    private bool canSeePlayer = false;

    void Start()
    {
        if (turretTransform != null)
        {
            turretStartRotation = turretTransform.localRotation;
            currentTurretYaw = 0f;
        }
        if (cannonTransform != null)
        {
            cannonStartRotation = cannonTransform.localRotation;
            currentCannonPitch = 0f;
        }
        ammoCount = Mathf.Clamp(ammoCount, 0, maxAmmo);

        AutoAssignPlayerTarget();
    }

    void Update()
    {
        if (retargetNearest)
            AutoAssignPlayerTarget();

        if (turretTransform == null || cannonTransform == null || playerCenterTransform == null)
            return;

        float playerDistance;
        canSeePlayer = IsPlayerSpottedMultiRay(out playerDistance);

        float detectionNeeded = Mathf.Lerp(minDetectionTime, maxDetectionTime, Mathf.Clamp01(playerDistance / spottingRange));

        if (canSeePlayer)
        {
            undetectTimer = 0f;
            detectionTimer += Time.deltaTime;
            if (detectionTimer >= detectionNeeded && !playerSpotted)
            {
                playerSpotted = true;
                detectionTimer = detectionNeeded;
            }
        }
        else
        {
            detectionTimer = Mathf.Max(0f, detectionTimer - Time.deltaTime * 2f);
            if (playerSpotted)
            {
                undetectTimer += Time.deltaTime;
                if (undetectTimer > undetectTime)
                {
                    playerSpotted = false;
                    undetectTimer = 0f;
                }
            }
        }

        if (playerSpotted)
        {
            AimTurretAtPlayer();
            AimCannonBallisticAtPlayerDynamic();
            TryAutoFire();
        }
        else
        {
            AimTurretNeutral();
            AimCannonNeutral();
        }

        if (autoReload && ammoCount <= 0)
        {
            reloadTimer += Time.deltaTime;
            if (reloadTimer >= reloadTime)
            {
                ammoCount = maxAmmo;
                reloadTimer = 0f;
            }
        }
    }

    void AutoAssignPlayerTarget()
    {
        GameObject[] candidates = GameObject.FindGameObjectsWithTag(playerTag);
        Transform closest = null;
        float closestDist = Mathf.Infinity;
        Vector3 myPos = transform.position;

        foreach (GameObject obj in candidates)
        {
            if (obj == null) continue;
            float dist = Vector3.Distance(myPos, obj.transform.position);
            if (dist < closestDist)
            {
                closestDist = dist;
                closest = obj.transform;
            }
        }
        playerCenterTransform = closest;
    }

    public bool IsPlayerSpottedMultiRay(out float distanceToCenter)
    {
        Vector3 rayOrigin = turretTransform.position + Vector3.up * rayOriginHeight;
        Vector3 toCenter = (playerCenterTransform.position - rayOrigin);
        distanceToCenter = toCenter.magnitude;

        if (distanceToCenter > spottingRange)
            return false;

        Vector3 toCenterDir = toCenter.normalized;
        int rays = Mathf.Max(3, raysCount | 1);
        float halfAngle = raysFanAngle * 0.5f;
        bool spotted = false;

        for (int i = 0; i < rays; i++)
        {
            float t = (float)i / (rays - 1);
            float angle = Mathf.Lerp(-halfAngle, halfAngle, t);

            Vector3 dir = Quaternion.AngleAxis(angle, Vector3.up) * toCenterDir;
            bool hit = Physics.Raycast(rayOrigin, dir, out RaycastHit hitInfo, spottingRange, spottingMask);

            Color rayColor = Color.gray;
            if (hit)
            {
                if (hitInfo.transform == playerCenterTransform || hitInfo.transform.root == playerCenterTransform.root)
                {
                    rayColor = Color.green;
                    spotted = true;
                }
                else
                {
                    rayColor = Color.red;
                }
            }
            Debug.DrawRay(rayOrigin, dir * spottingRange, rayColor, 0f, true); // Draw rays for tweaking (duration 0 means single frame)

            if (spotted) break;
        }

        return spotted;
    }

    private void AimTurretAtPlayer()
    {
        Vector3 toPlayer = playerCenterTransform.position - turretTransform.position;
        toPlayer.y = 0f;
        if (toPlayer.sqrMagnitude < 0.001f)
            return;

        float worldDesiredYaw = Quaternion.LookRotation(toPlayer, Vector3.up).eulerAngles.y;
        float parentYaw = turretTransform.parent != null ? turretTransform.parent.eulerAngles.y : 0f;
        float localDesiredYaw = Mathf.DeltaAngle(parentYaw, worldDesiredYaw);

        localDesiredYaw = Mathf.Clamp(localDesiredYaw, minTurretYaw, maxTurretYaw);
        currentTurretYaw = Mathf.MoveTowardsAngle(currentTurretYaw, localDesiredYaw, turretYawSpeed * Time.deltaTime);

        turretTransform.localRotation = turretStartRotation * Quaternion.Euler(0f, currentTurretYaw, 0f);
        Debug.DrawRay(turretTransform.position, turretTransform.forward * 4f, Color.cyan);
    }

    /// <summary>
    /// Dynamically updates cannon elevation to hit target at varying distance.
    /// Elevates more for longer shots, less for close shots.
    /// </summary>
    private void AimCannonBallisticAtPlayerDynamic()
    {
        Vector3 firePos = cannonTransform.position;
        Vector3 targetPos = playerCenterTransform.position;

        Vector3 toTarget = targetPos - firePos;
        Vector3 toTargetXZ = new Vector3(toTarget.x, 0, toTarget.z);
        float distance = toTargetXZ.magnitude;
        float yOffset = toTarget.y;

        float speed = Mathf.Max(1f, projectileSpeed);
        float g = Mathf.Abs(gravity);

        // Ballistic equation: theta = atan((v^2 ± sqrt(v^4 - g(gx^2 + 2yv^2))) / (g x))
        float discriminant = speed * speed * speed * speed - g * (g * distance * distance + 2 * yOffset * speed * speed);

        float angleDeg = 0f;
        if (discriminant >= 0.01f && distance > 0.5f)
        {
            // Use lower angle for direct shot, but clamp between min/max pitch
            float angleRad = Mathf.Atan((speed * speed - Mathf.Sqrt(discriminant)) / (g * distance));
            angleDeg = Mathf.Rad2Deg * angleRad;
        }
        else
        {
            // For very close targets, aim directly at target
            Vector3 targetLocal = cannonTransform.parent.InverseTransformDirection(toTarget);
            Vector3 projectedTarget = Vector3.ProjectOnPlane(targetLocal, Vector3.right);
            angleDeg = Vector3.SignedAngle(Vector3.forward, projectedTarget, Vector3.right);
        }

        // Clamp to gun's elevation limits
        angleDeg = Mathf.Clamp(angleDeg, minCannonPitch, maxCannonPitch); 
        currentCannonPitch = Mathf.MoveTowardsAngle(currentCannonPitch, -angleDeg, cannonPitchSpeed * Time.deltaTime);

        cannonTransform.localRotation = cannonStartRotation * Quaternion.Euler(currentCannonPitch, 0f, 0f);

        // Draw debug arc and elevation vector
        Debug.DrawRay(cannonTransform.position, cannonTransform.forward * 4f, Color.yellow);
        Debug.DrawLine(cannonTransform.position, playerCenterTransform.position, Color.green);
    }

    private void AimTurretNeutral()
    {
        float neutralYaw = 0f;
        currentTurretYaw = Mathf.MoveTowardsAngle(currentTurretYaw, neutralYaw, turretYawSpeed * Time.deltaTime);
        turretTransform.localRotation = turretStartRotation * Quaternion.Euler(0f, currentTurretYaw, 0f);
        Debug.DrawRay(turretTransform.position, turretTransform.forward * 4f, Color.cyan * 0.4f);
    }

    private void AimCannonNeutral()
    {
        float neutralPitch = 0f;
        currentCannonPitch = Mathf.MoveTowardsAngle(currentCannonPitch, neutralPitch, cannonPitchSpeed * Time.deltaTime);
        cannonTransform.localRotation = cannonStartRotation * Quaternion.Euler(currentCannonPitch, 0f, 0f);
        Debug.DrawRay(cannonTransform.position, cannonTransform.forward * 4f, Color.blue * 0.5f);
    }

    private void TryAutoFire()
    {
        if (ammoCount < 1 || playerCenterTransform == null || firePoint == null)
            return;

        float distanceToTarget = Vector3.Distance(playerCenterTransform.position, firePoint.position);
        if (distanceToTarget > fireRange)
            return;

        Vector3 fireDir = firePoint.forward;
        Vector3 toTarget = (playerCenterTransform.position - firePoint.position).normalized;
        float angle = Vector3.Angle(fireDir, toTarget);

        if (angle < fireAngleThreshold && Time.time >= lastFireTime + fireCooldown && canSeePlayer)
        {
            Fire();
        }
    }

    private void Fire()
    {
        lastFireTime = Time.time;
        ammoCount--;

        if (tankAnimator != null)
            tankAnimator.SetTrigger("Fire");

        if (audioSource != null && fireSound != null)
            audioSource.PlayOneShot(fireSound);

        if (muzzleFlash != null)
            muzzleFlash.Play();

        if (projectilePrefab != null && firePoint != null && tankRigidbody != null)
        {
            GameObject shell = Instantiate(projectilePrefab, firePoint.position, firePoint.rotation);
            Rigidbody rb = shell.GetComponent<Rigidbody>();
            if (rb != null)
            {
                rb.linearVelocity = tankRigidbody.linearVelocity + firePoint.forward * projectileForce;
            }
        }

        if (tankRigidbody != null && firePoint != null)
        {
            Vector3 recoilDirection = -firePoint.forward;
            tankRigidbody.AddForceAtPosition(recoilDirection * recoilForce, firePoint.position, ForceMode.Impulse);
        }
    }
}