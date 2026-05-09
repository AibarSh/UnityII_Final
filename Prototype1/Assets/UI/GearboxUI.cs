using UnityEngine;
using UnityEngine.UI;
using TMPro;

public class GearboxUI : MonoBehaviour
{
    public static GearboxUI Instance { get; private set; }

    [Header("References")]
    private TankGearbox gearbox; 
    public TMP_Text gearText;   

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
        gearbox = tank.GetComponentInChildren<TankGearbox>();
        if (gearbox != null)        {
          
            Debug.Log($"Gearbox successfully linked to: {tank.name}");
        }
        else
        {
            Debug.LogError("Gearbox failed: The provided object has no Gearbox!");
        }
    }
    void Update()
    {
        if (gearbox == null || gearText == null) return;
        gearText.text = "Gear : " + gearbox.GetGearName();
    }

}