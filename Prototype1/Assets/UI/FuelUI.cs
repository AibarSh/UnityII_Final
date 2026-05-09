using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class FuelUI : MonoBehaviour
{
    public static FuelUI Instance { get; private set; }

    [Header("References")]
    private TankFuelSystem fuelSystem;
    public Image fuelBarFill;
    public TextMeshProUGUI fuelText;

    [Header("Colors")]
    public Color fullColor = Color.green;
    public Color midColor = Color.yellow;
    public Color lowColor = Color.red;
    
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
       fuelSystem = tank.GetComponentInChildren<TankFuelSystem>();

        if (fuelSystem != null)
        {
            Debug.Log($"FuelUI successfully linked to: {tank.name}");
        }
        else
        {
            Debug.LogError("FuelUI failed: The provided object has no TankFuelSystem!");
        }
    }
    void Update()
    {
        if (!fuelSystem || !fuelBarFill) return;

        float fuelPercent = fuelSystem.GetFuelPercent();

        // Update bar fill
        fuelBarFill.fillAmount = fuelPercent;

        // Color based on fuel %
        if (fuelPercent > 0.6f)
            fuelBarFill.color = fullColor;
        else if (fuelPercent > 0.3f)
            fuelBarFill.color = midColor;
        else
            //fuelBarFill.color = lowColor;
            if (fuelPercent < 0.1f)
                fuelBarFill.color = new Color(1, 0, 0, Mathf.PingPong(Time.time * 3f, 1f));


        // Optional text
        if (fuelText)
            fuelText.text = $"Fuel: {(fuelPercent * 100f):0}%";
    }
}
