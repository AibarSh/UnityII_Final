using TMPro;
using UnityEngine;

public class ShellCountUI : MonoBehaviour
{
    public static ShellCountUI Instance { get; private set; }

    [Header("References")]
    private TankFiringSystem firingSystem; 
    public TMP_Text countText;
    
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
        firingSystem = tank.GetComponentInChildren<TankFiringSystem>();

        if (firingSystem != null)
        {
            Debug.Log($"ShellCountUI successfully linked to: {tank.name}");
        }
        else
        {
            Debug.LogError("ShellCountUI failed: The provided object has no FiringSystem!");
        }
    }
    void Update()
    {
        if (countText == null || firingSystem == null) return;
        int count = firingSystem.ammoCount;
        countText.text = count.ToString();
    }
}
