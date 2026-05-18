using UnityEngine;

public class AmmoCrate : MonoBehaviour
{
    [Header("Crate Settings")]
    public int ammoAmount = 5;
    public float collectionRadius = 5f;
    public float collectionDelay = 2f;
    [Tooltip("How many rounds transfer per second.")]
    public float collectionSpeed = 1f;

    [Header("Audio")]
    public AudioClip collectionAudioClip = null;
    public AudioSource collectionAudioSource = null;

    private bool isEmpty = false;
    private TankFiringSystem firingSystem;
    private Transform playerTransform;
    private float currentDelayTimer = 0f;
    private float maxCrateAmmo;

    // Used to accumulate fractional ammo over frames
    private float ammoDebt = 0f;

    void Start()
    {
        maxCrateAmmo = ammoAmount;
        firingSystem = FindAnyObjectByType<TankFiringSystem>();
        if (firingSystem != null)
        {
            playerTransform = firingSystem.transform;
        }

        if (collectionAudioSource != null && collectionAudioClip != null)
        {
            collectionAudioSource.clip = collectionAudioClip;
            collectionAudioSource.loop = true;
        }
    }

    void Update()
    {
        if (isEmpty || playerTransform == null || firingSystem == null) return;

        // Check if the tank actually has room in its reserves
        bool tankNeedsAmmo = !firingSystem.IsReserveFull();

        float distance = Vector3.Distance(transform.position, playerTransform.position);

        if (distance <= collectionRadius && tankNeedsAmmo)
        {
            currentDelayTimer += Time.deltaTime;

            if (currentDelayTimer >= collectionDelay)
            {
                CollectAmmo();
            }
        }
        else
        {
            ResetLoadingState();
        }
    }

    private void CollectAmmo()
    {
        // 1. Accumulate ammo transfer over time frames (since ammo are whole integers)
        ammoDebt += collectionSpeed * Time.deltaTime;

        // Turn accumulated debt into whole integers to pass to the tank
        int transferTarget = Mathf.FloorToInt(ammoDebt);

        if (transferTarget > ammoAmount) transferTarget = ammoAmount;

        int actualTransferred = 0;

        if (transferTarget > 0)
        {
            // Subtract the processed integer portion from our accumulation tracker
            ammoDebt -= transferTarget;

            // 2. Feed integers to the tank and check absorption rate
            actualTransferred = firingSystem.ReplenishAmmo(transferTarget);

            // 3. Deduct what the tank actually took from our crate stock
            ammoAmount -= actualTransferred;

        }

        // 4. Handle audio tracking based on successful transaction activity
        // If we are actively moving bullets or still waiting on debt fractions to form a full bullet
        if (actualTransferred > 0 || (!firingSystem.IsReserveFull() && ammoAmount > 0))
        {
            if (collectionAudioSource != null && !collectionAudioSource.isPlaying)
            {
                collectionAudioSource.Play();
            }
        }
        else
        {
            ResetLoadingState();
        }

        // 5. Clean up crate if depleted
        if (ammoAmount <= 0)
        {
            if (collectionAudioSource != null) collectionAudioSource.Stop();
            isEmpty = true;

        }
    }

    private void ResetLoadingState()
    {
        currentDelayTimer = 0f;
        ammoDebt = 0f; // Reset fractions so it doesn't give a free instant bullet on return
        if (collectionAudioSource != null && collectionAudioSource.isPlaying)
        {
            collectionAudioSource.Stop();
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.green; // Green for ammo radius visualization
        Gizmos.DrawWireSphere(transform.position, collectionRadius);
    }
}