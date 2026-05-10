using System;
using UnityEngine;

/// <summary>
/// Helper component to notify interested systems when an enemy dies.
/// TriggerDeath() can be called by your death logic (TankHealth.Die) to notify subscribers
/// immediately. OnDestroy will also notify once if TriggerDeath was not called.
/// The implementation guards against multiple notifications.
/// </summary>
public class PlayerDeathNotifier : MonoBehaviour
{
    public Action<GameObject> onDeath;
    private bool hasNotified = false;
    
    public void TriggerDeath()
    {
        if (hasNotified) return;
        hasNotified = true;
        try { onDeath?.Invoke(gameObject); } catch (Exception ex) { Debug.LogException(ex); }
    }

    void OnDestroy()
    {
        // If TriggerDeath wasn't called explicitly, notify now (once).
        if (!hasNotified)
        {
            hasNotified = true;
            try { onDeath?.Invoke(gameObject); } catch (Exception ex) { Debug.LogException(ex); }
        }
    }
}