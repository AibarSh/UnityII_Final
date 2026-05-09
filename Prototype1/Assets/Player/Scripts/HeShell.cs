using UnityEngine;

[RequireComponent(typeof(Rigidbody))]
public class HeShell : MonoBehaviour
{
    [Header("Explosion FX")]
    public GameObject explosionPrefab;
    public float explosionDuration = 2f;

    [Header("Sound FX")]
    public AudioClip explosionClip;
    public float explosionVolume = 1f;

    [Header("Despawn Settings")]
    public float maxLifetime = 5f;

    [Header("Damage Settings")]
    public float damageRadius = 5f;
    public float maxDamage = 100f;
    public AnimationCurve damageFalloff = AnimationCurve.Linear(0, 1, 1, 0);

    [Header("Collision / Damage Mask")]
    [Tooltip("LayerMask used to select colliders that can receive damage (e.g. tank hull, wheel colliders).")]
    public LayerMask damageLayerMask;
    public LayerMask wheelLayerMask;

    [Header("Wheel Damage Settings")]
    [Tooltip("Fraction of hull damage to also apply to a nearby wheel (0..1).")]
    [Range(0f, 1f)]
    public float wheelDamageFraction = 0.75f;

    private Rigidbody rb;
    private bool isDespawning = false;
    private static readonly Collider[] _hitBuffer = new Collider[16];

    void Awake() => rb = GetComponent<Rigidbody>();

    void Start() => Invoke(nameof(Detonate), maxLifetime);

    void OnCollisionEnter(Collision collision) => Detonate();

    void Detonate()
    {
        if (isDespawning) return;
        isDespawning = true;

        // 1) FX + sound
        if (explosionPrefab)
        {
            GameObject fx = Instantiate(explosionPrefab, transform.position, Quaternion.identity);

            // Check if prefab has an AudioSource; if not, use the fallback PlayClipAtPoint
            if (explosionClip != null)
            {
                if (fx.TryGetComponent<AudioSource>(out var source))
                {
                    source.clip = explosionClip;
                    source.volume = explosionVolume;
                    source.spatialBlend = 1f; // Ensure it's 3D
                    source.Play();
                }
                else
                {
                    // Fallback: This creates a temporary audio object that destroys itself
                    AudioSource.PlayClipAtPoint(explosionClip, transform.position, explosionVolume);
                }
            }

            Destroy(fx, explosionDuration);
        }

        // 2) Find all colliders inside damageRadius using damageLayerMask (collider-based logic only)
        int hitCount = Physics.OverlapSphereNonAlloc(transform.position, damageRadius, _hitBuffer, damageLayerMask, QueryTriggerInteraction.Ignore);

        if (hitCount == 0)
        {
            Destroy(gameObject);
            return;
        }

        TankHealth closestTank = null;
        float closestTankSqrDist = Mathf.Infinity;

        // 3) Find closest TankHealth (simple collider-based distance)
        for (int i = 0; i < hitCount; i++)
        {
            Collider col = _hitBuffer[i];
            if (!col) continue;
            TankHealth target = col.GetComponentInParent<TankHealth>();

            if (target != null)
            {
                float sqrDist = (transform.position - col.transform.position).sqrMagnitude;

                if (sqrDist < closestTankSqrDist)
                {
                    closestTankSqrDist = sqrDist;
                    closestTank = target;
                }
            }
        }

        if (closestTank != null)
        {
            ApplyOptimizedDamage(closestTank, closestTankSqrDist);
        }

        Destroy(gameObject);
    }


    private void ApplyOptimizedDamage(TankHealth tank, float sqrDist)
        {
        float dist = Mathf.Sqrt(sqrDist);
        float t = Mathf.Clamp01(dist / damageRadius);
        float damageToApply = maxDamage * damageFalloff.Evaluate(t);

        tank.ApplyDamage(damageToApply);

        // Wheel Damage Logic
        var controller = tank.controller;
        if (controller != null && controller.AllWheels != null)
        {
            WheeledTankController.Wheel closestWheel = null;
            float minWheelSqrDist = Mathf.Infinity;

            foreach (var w in controller.AllWheels)
            {
                if (w?.wheelCollider == null) continue;

                float sDist = (transform.position - w.wheelCollider.transform.position).sqrMagnitude;
                if (sDist < minWheelSqrDist)
                {
                    minWheelSqrDist = sDist;
                    closestWheel = w;
                }
            }

            if (closestWheel != null && minWheelSqrDist < (damageRadius * damageRadius))
            {
                float wDist = Mathf.Sqrt(minWheelSqrDist);
                float tWheel = Mathf.Clamp01(wDist / damageRadius);
                float wheelDamage = damageToApply * wheelDamageFraction * damageFalloff.Evaluate(tWheel);
                tank.ApplyWheelDamage(wheelDamage, closestWheel);
            }
        }
    }

#if UNITY_EDITOR
    void OnDrawGizmosSelected()
    {
        Gizmos.color = new Color(1f, 0.5f, 0f, 0.25f);
        Gizmos.DrawSphere(transform.position, damageRadius);
    }
#endif
}