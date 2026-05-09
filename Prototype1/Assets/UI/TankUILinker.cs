using UnityEngine;

public class TankUILinker : MonoBehaviour
{
    void Start()
    {
        // When the tank is spawned/starts, find the UI and register
        if (SpeedometerUI.Instance != null)
        {
            SpeedometerUI.Instance.SetTarget(this.gameObject);
        }
        else
        {
            Debug.LogWarning("TankUILinker: SpeedometerUI instance not found in scene!");
        }

        if (GearboxUI.Instance != null)
        {
            GearboxUI.Instance.SetTarget(this.gameObject);
        }
        else
        {
            Debug.LogWarning("TankUILinker: GearboxUI instance not found in scene!");
        }

        if (FuelUI.Instance != null)
        {
            FuelUI.Instance.SetTarget(this.gameObject);
        }
        else
        {
            Debug.LogWarning("TankUILinker: FuelUI instance not found in scene!");
        }

        if (TankFiringAndAimUI.Instance != null)
        {
            TankFiringAndAimUI.Instance.SetTarget(this.gameObject);
        }
        else
        {
            Debug.LogWarning("TankUILinker:TankFiringAndAimUI instance not found in scene!");
        }
        if (ShellCountUI.Instance != null)
        {
            ShellCountUI.Instance.SetTarget(this.gameObject);
        }
        else
        {
            Debug.LogWarning("TankUILinker:ShellCountUI instance not found in scene!");
        }
        if (TurretIndicatorUI.Instance != null)
        {
            TurretIndicatorUI.Instance.SetTarget(this.gameObject);
        }
        else
        {
            Debug.LogWarning("TankUILinker:TurretIndicatorUI instance not found in scene!");
        }
    }
}