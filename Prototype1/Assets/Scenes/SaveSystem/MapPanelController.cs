using UnityEngine;

public class MapPanelController : MonoBehaviour
{
    [Header("Level Settings")]
    [Tooltip("Unique ID for this level, e.g., 'Level_01' or 'Tutorial'")]
    [SerializeField] private string levelID;

    [Header("UI References")]
    [Tooltip("Drag the 'Completion' GameObject from the hierarchy here")]
    [SerializeField] private GameObject completionIcon;

    private void OnEnable()
    {
        RefreshUI();
    }

    public void RefreshUI()
    {
        if (completionIcon != null)
        {
            bool levelFinished = SaveSystem.IsLevelCompleted(levelID);
            Debug.Log($"[SaveSystem] Checking status for '{levelID}'. Found: {levelFinished}");
            completionIcon.SetActive(levelFinished);
        }
        else
        {
            Debug.LogError($"[SaveSystem] Completion Icon reference is missing on {gameObject.name}!");
        }
    }
}