using System.Linq;
using UnityEngine;

public class TankHealth : MonoBehaviour
{
    public float maxHealth = 500f;
    private float currentHealth;
    public bool isPlayer = true;

    [Header("General")]
    public Animator tankAnimator;
    public MonoBehaviour[] controlScripts;
    public GameObject[] gameObjectsToDisable;
    public WheeledTankController controller;
    public GameObject tankUI;

    [Header("Wheel Damage")]
    public bool EnableWheelDamage = false;
    public float maxWheelHealth = 50f;


    [Header("Turret Toss")]
    public Transform turretMount;
    public Rigidbody tankRigidbody;
    public float tossForce = 2000f;
    public float tossTorque = 500f;
    public float tossChance = 0.1f; 
    public float turretMass = 1500f;

    [Header("Half health FX")]
    public GameObject halfHealthSmokePrefab;
    public AudioClip halfHealthClip;
    public float alarmVolume = 2f;


    [Header("Death FX")]
    public GameObject turretExplosionPrefab; // Spark/explosion FX prefab
    public float explosionDuration = 2f;
    public GameObject hullExplosionPrefab; // Spark/explosion FX prefab
    public GameObject hullSmokePrefab;
    public float smokeDuration = 2f;

    [Header("Destroyed Appearance")]
    public Material destroyedMaterial;
    public SkinnedMeshRenderer[] skinnedRenderers;
    public MeshRenderer[] meshRenderers;

    [Header("Death Sound FX")]
    public AudioClip deathClip;
    public float deathVolume = 1f;
    public AudioSource deathSource;

    private bool isDead = false;
    private EnemyDeathNotifier enemyDeathNotifier;
    private PlayerDeathNotifier playerDeathNotifier;

    void Awake()
    {
        currentHealth = maxHealth;

        if (EnableWheelDamage)
        {
            if (controller.AllWheels != null && controller.AllWheels.Count > 0)
            {
                for (int i = 0; i < controller.AllWheels.Count; ++i)
                {
                    controller.AllWheels[i].currentWheelHealth  = maxWheelHealth;                   
                }
            }
            else
            {
                // No wheels discovered, disable wheel damage
                EnableWheelDamage = false;
            }
        }

        if (!isPlayer)
        {
            enemyDeathNotifier = GetComponent<EnemyDeathNotifier>();
            if (enemyDeathNotifier == null)
            {
                enemyDeathNotifier = gameObject.AddComponent<EnemyDeathNotifier>();
            }
        }
        else
        {
            playerDeathNotifier = GetComponent<PlayerDeathNotifier>();
            if (playerDeathNotifier == null)
            {
                playerDeathNotifier = gameObject.AddComponent<PlayerDeathNotifier>();
            }
        }
    }


    public void ApplyDamage(float amount)
    {
        if (isDead) return;

        currentHealth -= amount;
        Debug.Log($"{gameObject.name} took {amount} damage. Remaining HP: {currentHealth}");

        if (currentHealth <= maxHealth / 2 && halfHealthSmokePrefab != null && !isDead)
        {
            // Spawn smoke at tank position
            GameObject fx = Instantiate(halfHealthSmokePrefab, transform.position, Quaternion.identity, transform);
            Destroy(fx, smokeDuration);
            halfHealthSmokePrefab = null; // Prevent multiple spawns
            if (halfHealthClip != null)
            {
                deathSource.PlayOneShot(halfHealthClip, alarmVolume);
            }

        }
        

        if (currentHealth <= 0f)
        {
            Die();
        }
    }

    public void ApplyWheelDamage(float amount, WheeledTankController.Wheel wheel)
    {
        if (wheel.wheelCollider == null || !EnableWheelDamage) return;

        wheel.currentWheelHealth -= amount;
        if (wheel.currentWheelHealth < 0f)
        {
            wheel.currentWheelHealth = 0f;
        }
        if (wheel.currentWheelHealth <= 0f)
        {
            wheel.isDestroyed = true;            
        }
    }

    public void ApplyWheelHeal(float amount, WheeledTankController.Wheel wheel)
    {
        if (isDead) return; 
        wheel.currentWheelHealth += amount;
        if (wheel.currentWheelHealth > maxHealth)
        {
            currentHealth = maxHealth;
        }
    }
    public void ApplyHullHeal(float amount)
    {
        if (isDead) return;
        currentHealth += amount;
        if (currentHealth > maxHealth)
        {
            currentHealth = maxHealth;
        }
    }

    void Die()
    {
        if (isDead) return;
        
        isDead = true;
        Debug.Log($"{gameObject.name} has been destroyed!");

        if (!isPlayer && enemyDeathNotifier != null)
        {
            enemyDeathNotifier.TriggerDeath();
        }

        if (isPlayer && playerDeathNotifier != null)
        {
            playerDeathNotifier.TriggerDeath();
        }

        if (tankAnimator != null)
        {
            tankAnimator.SetTrigger("Die");
        }

        foreach (var script in controlScripts)
        {
            if (script != null) script.enabled = false;
        }
        foreach (var gameObject in gameObjectsToDisable)
        {
            if (gameObject != null) gameObject.SetActive(false);
        }

        if (hullExplosionPrefab != null)
        {
            GameObject fx = Instantiate(hullExplosionPrefab, transform.position + Vector3.down * 0.2f, Quaternion.identity);
            Destroy(fx, explosionDuration);
        }

        if (hullSmokePrefab != null)
        {
            GameObject fx = Instantiate(hullSmokePrefab, transform.position, Quaternion.identity, transform);
            Destroy(fx, smokeDuration);
        }

        foreach (var smr in skinnedRenderers)
        {
            if (smr != null && destroyedMaterial != null)
            {
                smr.material = destroyedMaterial;
            }
        }
        foreach (var smr in meshRenderers)
        {
            if (smr != null && destroyedMaterial != null)
            {
                smr.material = destroyedMaterial;
            }
        }

        if (deathSource != null && deathClip != null)
        {
            deathSource.PlayOneShot(deathClip, deathVolume);
        }

        controller.isDestroyed = true;
        if (tankUI != null)
        {
            tankUI.SetActive(false);
        }
        TryTossTurret();
    }

    void TryTossTurret()
    {
        if (turretMount == null || tankRigidbody == null) return;

        float chance = Random.value;
        if (chance <= tossChance) // 10% chance
        {
            Debug.Log("Turret toss triggered!");

            // 💥 Spawn sparks/explosion at turret base
            if (turretExplosionPrefab != null)
            {
                
                GameObject fx = Instantiate(turretExplosionPrefab, turretMount.position + Vector3.down * 0.3f, Quaternion.identity, transform);
                Destroy(fx, explosionDuration);
            }

            // Detach and toss
            turretMount.SetParent(null);

            Rigidbody turretRb = turretMount.GetComponent<Rigidbody>();
            if (turretRb == null)
            {
                turretRb = turretMount.gameObject.AddComponent<Rigidbody>();
                turretRb.mass = turretMass;
            }

           

            Vector3 tossDirection = Vector3.up + tankRigidbody.transform.forward * 0.1f;
            turretRb.AddForce(tossDirection.normalized * tossForce, ForceMode.Impulse);
            turretRb.AddTorque(Random.onUnitSphere * tossTorque, ForceMode.Impulse);

            MonoBehaviour[] turretScripts = turretMount.GetComponentsInChildren<MonoBehaviour>(true); // true = include inactive
            foreach (var script in turretScripts)
            {
                if (script != null)
                    script.enabled = false;
            }

        }
    }
}
