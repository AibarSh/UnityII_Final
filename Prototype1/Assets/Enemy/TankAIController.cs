using UnityEngine;
using System.Collections.Generic;

[RequireComponent(typeof(WheeledTankController))]
[RequireComponent(typeof(TankGearbox))]
[RequireComponent(typeof(Rigidbody))]
public class TankAIHullController : MonoBehaviour
{
    [Header("Tags")]
    public string navPointTag = "NavPoint";
    public string playerTag = "Player";

    [Header("Patrol / Chase")]
    public float waypointThreshold = 5f;
    [Range(0f, 1f)] public float patrolSpeed = 0.5f;     // throttle (0..1)
    [Range(0f, 1f)] public float chaseSpeed = 1f;        // throttle (0..1)

    [Header("Stopping")]
    public float stoppingDistance = 8f;
    public float brakingBuffer = 2f;

    [Header("Obstacle avoidance (raycast system)")]
    [Tooltip("Number of rays per side (left/right). Total rays = 2*raysPerSide + 1 (center).")]
    public int raysPerSide = 3;
    [Tooltip("Degrees spread from forward for the outermost rays. Inner rays are interpolated.")]
    public float raySpreadAngle = 15f;
    [Tooltip("Min degrees spread from forward for the outermost rays when at max speed")]
    public float raySpreadMinAngleMultiplier = 0.1f;
    [Tooltip("Base length for obstacle rays in meters.")]
    public float baseObstacleRayLength = 8f;
    [Tooltip("Multiplier on ray length proportional to forward speed (m/s).")]
    public float obstacleRaySpeedMultiplier = 0.5f;
    [Tooltip("Half-width (m) across which ray origins are distributed (left-right).")]
    public float rayOriginHalfWidth = 1.2f;
    [Tooltip("Height above hull origin to start rays.")]
    public float rayOriginHeight = 1.0f;
    [Tooltip("Layers considered obstacles.")]
    public LayerMask obstacleLayers = ~0; // default to all layers
    [Range(0f, 5f)] public float avoidanceStrength = 0.8f; // how strongly avoidance steers

    [Header("Stuck / Reverse")]
    public float stuckForwardSpeedThreshold = 0.5f; // m/s forward speed considered stuck (legacy)
    public float stuckTimeToReverse = 1.2f;         // seconds of being stuck before initiating reverse-turn
    public float reverseThrottle = 0.6f;            // throttle while reversing (positive value)
    [Tooltip("How long to keep reversing once auto-reverse engages (seconds).")]
    public float autoReverseDuration = 1.6f;

    [Header("Auto-reverse threshold")]
    [Tooltip("If trying to go forward and speed is below this (km/h) AI will initiate reverse instead.")]
    public float reverseIfBelowSpeedKmh = 5f;

    [Header("Target obstruction behaviour")]
    [Tooltip("How many seconds the player/target can remain obstructed before AI gives up chase and resumes patrol.")]
    public float targetObstructedLoseTime = 3f;

    [Header("Debug")]
    public bool debugRays = true;

    [Header("Turret AI Controller")]
    public EnemyAIFiringSystem turretController;

    // internals
    private WheeledTankController tankController;
    private TankGearbox gearbox;
    private Rigidbody rb;

    private List<Transform> patrolPoints = new List<Transform>();
    private int patrolIndex = 0;

    private Transform playerTransform;
    private Transform currentTarget;

    private enum State { Idle, Patrolling, Chasing }
    private State state = State.Idle;

    // auto-reverse / stuck detection internals
    private float stuckTimer = 0f;               // time spent stuck
    private bool isAutoReversing = false;       // currently performing an auto-reverse
    private float autoReverseTimer = 0f;        // remaining time reversing
    private float lastNonBlockedTime = 0f;      // last time we saw no blocking ahead

    public float stopTimer = 20f;

    void Awake()
    {
        tankController = GetComponent<WheeledTankController>();
        gearbox = GetComponent<TankGearbox>();
        rb = GetComponent<Rigidbody>();
    }

    void Start()
    {
        // collect navpoints
        GameObject[] navObjs = GameObject.FindGameObjectsWithTag(navPointTag);
        patrolPoints.Clear();
        foreach (var o in navObjs) patrolPoints.Add(o.transform);

        if (patrolPoints.Count > 0)
        {
            patrolIndex = 0;
            currentTarget = patrolPoints[patrolIndex];
            state = State.Patrolling; // start patrolling
        }
        else
        {
            state = State.Idle;
            Debug.LogWarning($"TankAIHullController ({name}): No NavPoints found.");
        }

        // ensure engine ON (ToggleEngine toggles, so only call if currently off)
        if (tankController != null && !tankController.isEngineOn)
            tankController.ToggleEngine();
    }

    void Update()
    {
        playerTransform = turretController.playerCenterTransform;

        if (turretController.playerSpotted)
        {
            state = State.Chasing;
        }
        else
        {
            if (patrolPoints.Count > 0)
            {
                state = State.Patrolling;
            }
            else
            {
                state = State.Idle;
            }
        }

        // normal behaviour
        switch (state)
        {
            case State.Patrolling:
                if (patrolPoints.Count == 0) { state = State.Idle; currentTarget = null; break; }
                currentTarget = patrolPoints[patrolIndex];
                DriveTowards(currentTarget.position, patrolSpeed, waypointThreshold);
                if (Vector3.Distance(transform.position, currentTarget.position) <= waypointThreshold)
                {
                    // pick a different NavPoint (not the same one we just reached) if possible
                    PickDifferentPatrolPoint();
                }
                break;

            case State.Chasing:
                if (playerTransform != null)
                {
                    currentTarget = playerTransform;
                    DriveTowards(currentTarget.position, chaseSpeed, stoppingDistance);
                }
                else
                {
                    // lost player transform; go back to patrol
                    state = State.Patrolling;
                    FindClosestPatrolIndex();
                }
                break;

            case State.Idle:
                Idle();
                break;
        }
    }

    private void DriveTowards(Vector3 targetPosition, float throttle, float stopDist)
    {
        if (tankController == null || gearbox == null || rb == null) return;

        Vector3 toTarget = (targetPosition - transform.position);
        float dist = toTarget.magnitude;
        Vector3 dir = (dist > 0.001f) ? toTarget.normalized : transform.forward;

        float signedAngle = Vector3.SignedAngle(transform.forward, dir, Vector3.up); // ±180°
        float absAngle = Mathf.Abs(signedAngle);
        bool targetInFront = absAngle <= 90f;

        // steering direction: positive if target to the right, negative if to the left
        float steer = Mathf.Clamp(signedAngle / 90f, -1f, 1f);

        // obstacle avoidance (raycast-based)
        bool blocked;
        float avoidSteer = ComputeObstacleAvoidance(out blocked);
        steer = Mathf.Clamp(steer + avoidSteer, -1f, 1f);

        // --- STUCK / AUTO-REVERSE LOGIC ---
        // decide forward speed using the Rigidbody forward-component
        float forwardSpeed = Vector3.Dot(rb.linearVelocity, transform.forward); // m/s (can be negative)
        float thresholdMs = reverseIfBelowSpeedKmh / 3.6f;

        // if we're currently auto-reversing, keep doing it until timer expires or we detect clear path
        if (isAutoReversing)
        {
            autoReverseTimer -= Time.deltaTime;

            // while reversing we want reverse gear and positive reverseThrottle (this codebase uses positive input for reverse)
            if (gearbox.currentGear != 0 && !gearbox.isShifting)
            {
                gearbox.ShiftReverse();
            }

            tankController.verticalInput = reverseThrottle;
            tankController.isBrakingInput = false;

            // steer to help pivot away from obstacle: try steering towards side opposite the strongest obstacle avoidance
            // if avoidSteer is positive (means obstacles on the left pushing to right), steer right while reversing (-avoidSteer)
            float reverseSteer = Mathf.Clamp(-avoidSteer + -steer * 0.5f, -1f, 1f);
            tankController.horizontalInput = Mathf.Lerp(tankController.horizontalInput, reverseSteer, Time.deltaTime * 6f);

            // end reversing if timer expired or we have a clear forward path and are now moving
            bool nowClear = !blocked && forwardSpeed > stuckForwardSpeedThreshold * 0.9f;
            if (autoReverseTimer <= 0f || nowClear)
            {
                isAutoReversing = false;
                stuckTimer = 0f;
                autoReverseTimer = 0f;
            }

            // when reversing we are done - skip the normal forward/back decision below
            return;
        }

        // close enough → stop and brake
        if (dist <= stopDist + brakingBuffer)
        {
            gearbox.ShiftNeutral();
            tankController.verticalInput = -1f;
            return;
        }

        // Not currently auto-reversing: detect if we are blocked and not making forward progress
        // increment stuckTimer only when we are commanding forward motion toward a blocked obstacle and speed is low.
        bool commandingForward = throttle > 0f && targetInFront;
        if (blocked && commandingForward && forwardSpeed < stuckForwardSpeedThreshold)
        {
            stuckTimer += Time.deltaTime;
            lastNonBlockedTime = Time.time;
        }
        else
        {
            // decay stuck timer so brief stalls don't immediately trigger reverse
            stuckTimer = Mathf.Max(0f, stuckTimer - Time.deltaTime * 2f);
            if (!blocked) lastNonBlockedTime = Time.time;
        }

        // if stuck long enough, start an auto-reverse maneuver
        if (stuckTimer >= stuckTimeToReverse || (commandingForward && forwardSpeed < thresholdMs && blocked))
        {
            isAutoReversing = true;
            autoReverseTimer = autoReverseDuration;

            // engage reverse gear immediately
            if (gearbox.currentGear != 0 && !gearbox.isShifting)
            {
                gearbox.ShiftReverse();
            }

            // start reversing right away this frame (will be handled in next frame loop)
            tankController.verticalInput = reverseThrottle;
            tankController.isBrakingInput = false;

            // pick an initial reversal steer: prefer steering away from the closest obstacle direction
            float initialReverseSteer = Mathf.Clamp(-avoidSteer + -steer * 0.5f, -1f, 1f);
            tankController.horizontalInput = Mathf.Lerp(tankController.horizontalInput, initialReverseSteer, Time.deltaTime * 6f);

            // early return because reversing overrides normal forward behavior
            return;
        }

        // --- REVERSE / FORWARD DECISION & CONTROL (original behavior) ---
        if (!targetInFront)
        {
            // More than ~135° behind → reverse and steer normally
            if (absAngle > 135f)
            {
                if (forwardSpeed > 1f)
                {
                    tankController.verticalInput = -1f;
                }
                if (gearbox.currentGear != 0 && !gearbox.isShifting)
                {
                    gearbox.ShiftReverse();
                }
                tankController.verticalInput = reverseThrottle;
                tankController.isBrakingInput = false;

                // steer in normal direction when reversing (so it arcs toward target)
                tankController.horizontalInput = Mathf.Lerp(
                    tankController.horizontalInput,
                    -steer,
                    Time.deltaTime * 10f
                );
            }
            else
            {
                // Slightly behind → go forward and turn hard toward target
                if (gearbox.currentGear != 2 && !gearbox.isShifting)
                {
                    gearbox.ShiftToGear();
                }
                tankController.verticalInput = throttle; 
                tankController.isBrakingInput = false;

                // turn sharply to face the target
                float turnIntensity = Mathf.InverseLerp(90f, 135f, absAngle);
                float strongSteer = steer * Mathf.Lerp(1f, 1.5f, turnIntensity);

                tankController.horizontalInput = Mathf.Lerp(
                    tankController.horizontalInput,
                    strongSteer,
                    Time.deltaTime * 10f
                );
            }
        }
        else
        {
            // target in front → drive forward normally
            if (gearbox.currentGear < 2 && !gearbox.isShifting)
            {
                gearbox.ShiftToGear();
            }
            tankController.verticalInput = throttle;
            tankController.isBrakingInput = false;

            tankController.horizontalInput = Mathf.Lerp(
                tankController.horizontalInput,
                steer,
                Time.deltaTime * 10f
            );
        }
    }

    private float ComputeObstacleAvoidance(out bool blocked)
    {
        blocked = false;
        float steerAdjust = 0f;

        int layerMask = (obstacleLayers.value == 0) ? ~0 : obstacleLayers.value;
        Vector3 hullOrigin = transform.position + Vector3.up * rayOriginHeight;

        // compute effective detection distance scaled by forward speed
        float speed = Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, transform.forward));
        float detectDistance = baseObstacleRayLength + speed * obstacleRaySpeedMultiplier;

        int total = raysPerSide * 2 + 1;
        total = Mathf.Max(1, total);
        float halfSpread = raysPerSide * raySpreadAngle;

        // first do a center-forward ray to detect immediate blocking directly ahead
        Vector3 centerOrigin = hullOrigin;
        Vector3 centerDir = transform.forward;
        if (Physics.Raycast(centerOrigin, centerDir, out RaycastHit centerHit, detectDistance, layerMask))
        {
            if (!IsHitTargetCollider(centerHit))
            {
                // consider blocked if obstacle very close to front
                blocked = centerHit.distance < (detectDistance * 0.45f);
                if (debugRays) Debug.DrawLine(centerOrigin, centerHit.point, blocked ? Color.red : Color.yellow);
            }
            else
            {
                // hit is the current target -> don't treat as obstacle
                if (debugRays) Debug.DrawLine(centerOrigin, centerOrigin + centerDir * detectDistance, Color.green);
            }
        }
        else
        {
            if (debugRays) Debug.DrawRay(centerOrigin, centerDir * detectDistance, Color.green);
        }

        // distribute rays across lateral span and angle spread
        for (int i = 0; i < total; i++)
        {
            float t = (total == 1) ? 0.5f : (float)i / (total - 1);
            // lateral offset across hull width (-half .. +half)
            float lateral = Mathf.Lerp(-rayOriginHalfWidth, rayOriginHalfWidth, t);
            Vector3 origin = hullOrigin + transform.right * lateral;

            // angle interpolation (-halfSpread .. +halfSpread)
            float angle = Mathf.Lerp(-halfSpread, halfSpread, t);
            angle *= Mathf.Lerp(1f, raySpreadMinAngleMultiplier, speed / 20f); 
            Vector3 dir = Quaternion.Euler(0f, angle, 0f) * transform.forward;

            if (Physics.Raycast(origin, dir, out RaycastHit hit, detectDistance, layerMask))
            {
                if (IsHitTargetCollider(hit))
                {
                    // ignore hits on the current target (don't treat them as obstacles)
                    if (debugRays) Debug.DrawLine(origin, hit.point, Color.green);
                    continue;
                }

                float proximity = 1f - Mathf.Clamp01(hit.distance / detectDistance); // 0..1 stronger when closer
                // sideSign: negative when angle<0 (left), positive when angle>0 (right)
                float sideSign = Mathf.Sign(angle);
                // For left hits we want positive steering to the right and vice versa -> use -sideSign
                steerAdjust += -sideSign * proximity * avoidanceStrength;

                if (debugRays) Debug.DrawLine(origin, hit.point, Color.red);
            }
            else
            {
                if (debugRays) Debug.DrawRay(origin, dir * detectDistance, Color.white);
            }
        }

        // damping and clamp
        steerAdjust *= 0.8f;
        steerAdjust = Mathf.Clamp(steerAdjust, -1f, 1f);
        return steerAdjust;
    }

    /// <summary>
    /// Returns true if the RaycastHit hit collider belongs to the currentTarget (or root of it).
    /// This prevents the AI from treating the target it's chasing as a blocking obstacle.
    /// </summary>
    private bool IsHitTargetCollider(RaycastHit hit)
    {
        if (currentTarget == null) return false;
        Transform hitT = hit.collider.transform;

        // direct match or child relationship
        if (hitT == currentTarget) return true;
        if (hitT.IsChildOf(currentTarget)) return true;

        // compare roots (covers many prefab setups)
        if (hitT.root == currentTarget.root) return true;

        return false;
    }

    /// <summary>
    /// Uses a linecast from hull origin to the target center to determine if the target is currently obstructed.
    /// Ignores hits on the target itself (so being close doesn't count as obstruction).
    /// </summary>
    private bool IsTargetObstructed(Transform target)
    {
        if (target == null) return false;

        int layerMask = (obstacleLayers.value == 0) ? ~0 : obstacleLayers.value;
        Vector3 origin = transform.position + Vector3.up * rayOriginHeight;
        Vector3 dest = target.position;

        // Do a linecast. If it hits something and that something is not the target, it's obstructed.
        if (Physics.Linecast(origin, dest, out RaycastHit hit, layerMask))
        {
            if (IsHitTargetCollider(hit))
            {
                // hit the target itself => not obstructed
                if (debugRays) Debug.DrawLine(origin, dest, Color.green);
                return false;
            }
            else
            {
                if (debugRays) Debug.DrawLine(origin, hit.point, Color.red);
                return true;
            }
        }

        // no hit => clear line of sight
        if (debugRays) Debug.DrawLine(origin, dest, Color.green);
        return false;
    }

    private void Idle()
    {
        gearbox.currentGear = 1;
        tankController.verticalInput = 0f;
        tankController.horizontalInput = 0f;
        tankController.isBrakingInput = true;
    }

    /// <summary>
    /// Choose a different patrol point (randomly) than the one we are currently at.
    /// Falls back to next sequential if only two points.
    /// </summary>
    private void PickDifferentPatrolPoint()
    {
        if (patrolPoints.Count <= 1)
        {
            // nothing to change to; keep cycling
            patrolIndex = (patrolIndex + 1) % Mathf.Max(1, patrolPoints.Count);
            currentTarget = patrolPoints[patrolIndex];
            return;
        }

        int newIndex = patrolIndex;
        // try to pick a different index; limit attempts to avoid infinite loops
        int attempts = 0;
        while (newIndex == patrolIndex && attempts < 8)
        {
            newIndex = Random.Range(0, patrolPoints.Count);
            attempts++;
        }

        if (newIndex == patrolIndex)
        {
            // fallback: next sequential
            newIndex = (patrolIndex + 1) % patrolPoints.Count;
        }

        patrolIndex = newIndex;
        currentTarget = patrolPoints[patrolIndex];
        if (debugRays) Debug.Log($"{name}: picked different patrol point: {currentTarget.name} (index {patrolIndex})");
    }

    private void FindClosestPatrolIndex()
    {
        if (patrolPoints.Count == 0) return;
        float best = float.MaxValue;
        int bestIdx = 0;
        for (int i = 0; i < patrolPoints.Count; i++)
        {
            float d = Vector3.SqrMagnitude(transform.position - patrolPoints[i].position);
            if (d < best) { best = d; bestIdx = i; }
        }
        patrolIndex = bestIdx;
    }

    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        if (currentTarget != null)
        {
            Gizmos.color = Color.green;
            Gizmos.DrawLine(transform.position + Vector3.up, currentTarget.position);
            Gizmos.DrawSphere(currentTarget.position, 0.2f);
        }

        // draw ray origins span and a sample forward detect distance
        if (Application.isPlaying && rb != null)
        {
            float speed = rb != null ? Mathf.Max(0f, Vector3.Dot(rb.linearVelocity, transform.forward)) : 0f;
            float detectDistance = baseObstacleRayLength + speed * obstacleRaySpeedMultiplier;
            Gizmos.color = Color.cyan;
            Vector3 originBase = transform.position + Vector3.up * rayOriginHeight;
            int total = Mathf.Max(1, raysPerSide * 2 + 1);
            for (int i = 0; i < total; i++)
            {
                float t = (total == 1) ? 0.5f : (float)i / (total - 1);
                float lateral = Mathf.Lerp(-rayOriginHalfWidth, rayOriginHalfWidth, t);
                Vector3 origin = originBase + transform.right * lateral;
                float angle = Mathf.Lerp(-raysPerSide * raySpreadAngle, raysPerSide * raySpreadAngle, t);
                Vector3 dir = Quaternion.Euler(0f, angle, 0f) * transform.forward;
                Gizmos.DrawWireSphere(origin, 0.05f);
                Gizmos.DrawLine(origin, origin + dir * detectDistance);
            }
        }
    }
}