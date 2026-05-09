using UnityEngine;
using TMPro;

public class SpeedometerUI : MonoBehaviour
{
    public static SpeedometerUI Instance { get; private set; }

    [Header("References")]
    private WheeledTankController tankController;
    private Rigidbody tankRigidbody;
    public TextMeshProUGUI speedText;

    [Header("Settings")]
    [Range(0, 2)]
    public int decimalPlaces = 0;

    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    
    public void SetTarget(GameObject tank)
    {
        tankController = tank.GetComponentInChildren<WheeledTankController>();

        if (tankController != null)
        {
            tankRigidbody = tankController.GetComponent<Rigidbody>();
            Debug.Log($"Speedometer successfully linked to: {tank.name}");
        }
        else
        {
            Debug.LogError("Speedometer failed: The provided object has no WheeledTankController!");
        }
    }

    void Update()
    {
        // 4. Guard clause: Only run if we have a tank connected
        if (tankRigidbody == null || speedText == null) return;

        float speedMps = tankRigidbody.linearVelocity.magnitude;
        float speedKmh = speedMps * 3.6f;

        speedText.text = $"SPD : {speedKmh.ToString("F" + decimalPlaces)} km/h";
    }
}