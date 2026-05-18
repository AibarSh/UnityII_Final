using UnityEngine;

public class FuelBarrel : MonoBehaviour
{
    [Header("Barrel Settings")]
    public float fuelAmount = 50f;
    public float collectionRadius = 5f;
    public float collectionDelay = 2f;
    public float collectionSpeed = 2f;
    public AudioClip collectionAudioClip = null;
    public AudioSource collectionAudioSource = null;

    [Header("Visuals")]
    public Renderer fuelRenderer;
    private static readonly int FillAmountProp = Shader.PropertyToID("_FillAmount");

    private bool isEmpty = false;
    private TankFuelSystem fuelSystem;
    private Transform playerTransform;
    private float currentDelayTimer = 0f;
    private float maxBarrelFuel;

    void Start()
    {
        maxBarrelFuel = fuelAmount;
        fuelSystem = FindAnyObjectByType<TankFuelSystem>();
        if (fuelSystem != null)
        {
            playerTransform = fuelSystem.transform;
        }
        if (collectionAudioSource != null && collectionAudioClip != null)
        {
            collectionAudioSource.clip = collectionAudioClip;
            collectionAudioSource.loop = true;
        }
        UpdateVisuals();
    }

    void Update()
    {
        if (isEmpty || playerTransform == null || fuelSystem == null) return;

        bool tankNeedsFuel = fuelSystem.GetCurrentFuel() < fuelSystem.maxFuel;

        float distance = Vector3.Distance(transform.position, playerTransform.position);

        if (distance <= collectionRadius && tankNeedsFuel)
        {
            currentDelayTimer += Time.deltaTime;

            if (currentDelayTimer >= collectionDelay)
            {
                CollectFuel();
            }
        }
        else
        {
            ResetRefuelingState();
        }
    }

    private void CollectFuel()
    {
        float targetTransfer = collectionSpeed * Time.deltaTime;
        if (targetTransfer > fuelAmount) targetTransfer = fuelAmount;
        float actualTransferred = 0f;

        if (fuelSystem != null)
        {
            actualTransferred = fuelSystem.Refuel(targetTransfer);
        }

        fuelAmount -= actualTransferred;
        UpdateVisuals();

        if (actualTransferred > 0f)
        {
            if (collectionAudioSource != null && !collectionAudioSource.isPlaying)
            {
                collectionAudioSource.Play();
            }
        }
        else ResetRefuelingState();
       
        if (fuelAmount <= 0f)
        {
            if (collectionAudioSource != null) collectionAudioSource.Stop();
            isEmpty = true;
        }
    }

    private void ResetRefuelingState()
    {
        currentDelayTimer = 0f;
        if (collectionAudioSource != null && collectionAudioSource.isPlaying)
        {
            collectionAudioSource.Stop();
        }
    }

    public float GetFuelPercent() => maxBarrelFuel > 0 ? fuelAmount / maxBarrelFuel : 0f;

    private void UpdateVisuals()
    {
        if (fuelRenderer != null && maxBarrelFuel > 0f)
        {
            fuelRenderer.material.SetFloat(FillAmountProp, GetFuelPercent());
        }
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, collectionRadius);
    }
}