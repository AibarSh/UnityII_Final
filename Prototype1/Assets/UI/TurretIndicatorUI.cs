using UnityEngine;
using UnityEngine.UI;

public class TurretIndicatorUI : MonoBehaviour
{
    public static TurretIndicatorUI Instance { get; private set; }   

    [Header("References")]
    public RectTransform hullImage;      
    public RectTransform turretImage;    
    public RawImage wheelIndicator;

    private TankTurretAimAdv turretAim;         
    private Transform hullTransform;      
    private Transform turretTransform;    
    private WheeledTankController tankController;
    private int wheelCount;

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
        turretAim = tank.GetComponentInChildren<TankTurretAimAdv>();

        if (turretAim != null)
        {
            Debug.Log($"TurretUI successfully linked to: {tank.name}");
            hullTransform = turretAim.hullTransform;
            turretTransform = turretAim.turretTransform;
        }
        else
        {
            Debug.LogError("TurretUI failed: The provided object has no TankTurretAimAdv!");
        }
    }
    void Start()
    {
        if (tankController == null || wheelIndicator == null)
        {
            return;
        }

        wheelCount = tankController.AllWheels.Count;
    }
    void Update()
    {
        if (hullTransform == null || turretTransform == null || hullImage == null || turretImage == null)
            return;

        for (int i = 0; i < wheelCount; i++)
        {
            if (tankController.AllWheels[i].currentWheelHealth <= 0)
            {
                wheelIndicator.color = Color.red;
            }
            else
            {
                wheelIndicator.color = Color.white;
            }
        }

        float hullYaw = hullTransform.eulerAngles.y;
        float turretYaw = turretTransform.eulerAngles.y;
        float relativeYaw = Mathf.DeltaAngle(hullYaw, turretYaw);
        hullImage.localRotation = Quaternion.identity;
        turretImage.localRotation = Quaternion.Euler(0f, 0f, -relativeYaw); 
    }
}