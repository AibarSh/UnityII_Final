using UnityEngine;

/// <summary>
/// Handles fuel consumption and refueling logic for the tank.
/// Connects with WheeledTankController to disable engine when fuel is empty.
/// </summary>
[RequireComponent(typeof(WheeledTankController))]
public class TankFuelSystem : MonoBehaviour
{
    [Header("Fuel Settings")]
    public float maxFuel = 100f;
    public float idleConsumptionRate = 0.1f;   // fuel per second when engine on but idle
    public float driveConsumptionRate = 0.5f;  // fuel per second when accelerating
    public float turboConsumptionMultiplier = 2f;

    [Tooltip("If true, the tank cannot restart engine until refueled.")]
    public bool disableEngineOnEmpty = true;

    [Header("Visuals")]
    public Renderer fuelRenderer;
    private static readonly int FillAmountProp = Shader.PropertyToID("_FillAmount");

    [Header("Liquid Physics")]
    public float sloshSpeed = 5f;
    public float sloshAmount = 0.2f;

    private Vector3 lastVelocity;
    private Vector2 currentTilt;
    private Vector2 tiltVelocity; 

    [Header("Debug")]
    [SerializeField] private float currentFuel;
    [SerializeField] private bool outOfFuel = false;

    private WheeledTankController controller;

    private void Awake()
    {
        controller = GetComponent<WheeledTankController>();
        currentFuel = maxFuel;
    }

    private void Update()
    {
        if (controller == null) return;


        if (fuelRenderer != null)
        {
            if (Time.deltaTime > 0 && Time.deltaTime < 0.1f)
            {
                Vector3 currentVelocity = transform.InverseTransformDirection(controller.GetComponent<Rigidbody>().linearVelocity);
                Vector3 acceleration = (currentVelocity - lastVelocity) / Time.deltaTime;
                lastVelocity = currentVelocity;

                Vector2 targetTilt = new Vector2(
                    Mathf.Clamp(acceleration.x * sloshAmount, -1f, 1f),
                    Mathf.Clamp(acceleration.z * sloshAmount, -1f, 1f)
                );

                currentTilt = Vector2.SmoothDamp(currentTilt, targetTilt, ref tiltVelocity, 0.1f);
                
                    fuelRenderer.material.SetFloat("_FillAmount", GetFuelPercent());
                    fuelRenderer.material.SetFloat("_TiltX", currentTilt.x);
                    fuelRenderer.material.SetFloat("_TiltZ", currentTilt.y);
                
            }
            else {
                lastVelocity = transform.InverseTransformDirection(controller.GetComponent<Rigidbody>().linearVelocity);
            }
            fuelRenderer.material.SetFloat("_FillAmount", GetFuelPercent());

        }

        // Consume fuel only if engine is on
        if (controller.isEngineOn && !controller.isDestroyed)
        {
            float consumption = 0f;

            if (Mathf.Abs(controller.verticalInput) > 0.1f)
                consumption = driveConsumptionRate * Mathf.Abs(controller.verticalInput);
            else
                consumption = idleConsumptionRate;

            // Turbo consumes more
            if (controller.turbo)
                consumption *= turboConsumptionMultiplier;

            currentFuel -= consumption * Time.deltaTime;
            currentFuel = Mathf.Clamp(currentFuel, 0f, maxFuel);

            if (currentFuel <= 0f && !outOfFuel)
            {
                OnFuelDepleted();
            }
        }
    }

    private void OnFuelDepleted()
    {
        outOfFuel = true;
        currentFuel = 0f;
        Debug.Log($"{gameObject.name}: Out of fuel!");

        if (disableEngineOnEmpty)
        {
            if (controller.isEngineOn)
                controller.ToggleEngine(); // turns engine off
            controller.isOutOfFuel = true;
        }
    }
    public float Refuel(float amount)
    {
        if (amount <= 0f || currentFuel >= maxFuel) return 0f;

        float priorFuel = currentFuel;
        currentFuel += amount;
        currentFuel = Mathf.Clamp(currentFuel, 0f, maxFuel);
        float actualAmountAdded = currentFuel - priorFuel;

        if (currentFuel > 0f)
        {
            outOfFuel = false;
            controller.isOutOfFuel = false;
        }

        return actualAmountAdded; 
    }

    public void SetFuel(float amount)
    {
        currentFuel = Mathf.Clamp(amount, 0f, maxFuel);
        outOfFuel = (currentFuel <= 0f);
    }

    public float GetFuelPercent() => maxFuel > 0 ? currentFuel / maxFuel : 0f;
    public float GetCurrentFuel() => currentFuel;
}
