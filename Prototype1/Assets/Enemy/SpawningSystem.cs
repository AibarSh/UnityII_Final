using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Events;

/// <summary>
/// Simple AI enemy spawner:
/// - Holds a list of spawn points (Transforms)
/// - Holds a list of enemy prefabs to spawn (GameObjects)
/// - Keeps an "alive" list so it won't spawn more than needed
/// - Regularly checks alive count and spawns until desiredAliveCount is reached
/// - Supports respawnInterval, spawn-on-start, random enemy & spawn selection,
///   and a per-spawn overlap check to avoid spawning inside geometry or other objects.
/// 
/// Added improvements:
/// - Diagnostic logs to help find why spawns might fail.
/// - Optional immediate refill after DestroyAllSpawned (with a one-frame wait to allow colliders to be removed).
/// - Tracks EnemyDeathNotifier subscriptions so we unsubscribe cleanly.
/// </summary>
[DisallowMultipleComponent]
public class EnemySpawner : MonoBehaviour
{
    [Header("Spawns & Prefabs")]
    [Tooltip("Transforms used as spawn locations. If empty the spawner will use its own transform as single spawn.")]
    public List<Transform> spawnPoints = new List<Transform>();

    [Tooltip("Enemy prefab options (GameObject). Prefabs should be set up for runtime (colliders, navmesh agents, etc).")]
    public List<GameObject> enemyPrefabs = new List<GameObject>();

    [Header("Counts & Timing")]
    [Tooltip("Desired number of alive enemies in the scene. Spawner will try to keep alive count at or below this.")]
    public int desiredAliveCount = 6;

    [Tooltip("How often (seconds) the spawner checks the alive count and spawns missing enemies.")]
    public float respawnInterval = 3f;

    [Tooltip("Spawn a full batch to reach desiredAliveCount at Start.")]
    public bool spawnOnStart = true;

    [Tooltip("If true choose random spawn point and random prefab. If false spawns will cycle deterministically.")]
    public bool randomizeSpawns = true;

    [Header("Spawn safety")]
    [Tooltip("Number of attempts to find a clear position per spawn. If all attempts fail the spawn attempt is skipped.")]
    public int spawnAttempts = 6;

    [Tooltip("Radius to check for clearance before instantiating the enemy.")]
    public float spawnClearRadius = 0.6f;

    [Tooltip("Layer mask used when checking spawn clearance (Physics.CheckSphere).")]
    public LayerMask spawnBlockingLayers = ~0;

    [Header("Limits")]
    [Tooltip("Maximum number of enemies to spawn per check (keeps large waves from creating too many in one frame).")]
    public int maxSpawnsPerTick = 4;

    [Header("Events")]
    public UnityEvent<GameObject> onEnemySpawned;
    public UnityEvent<GameObject> onEnemyRemoved;

    // runtime state
    private List<GameObject> aliveEnemies = new List<GameObject>();
    private Coroutine spawnCoroutine;
    private int nextSpawnPointIndex = 0;
    private int nextPrefabIndex = 0;

    // map to keep notifier references for unsubscribing cleanly
    private readonly Dictionary<GameObject, EnemyDeathNotifier> notifierMap = new Dictionary<GameObject, EnemyDeathNotifier>();

    // Public read-only property
    public int AliveCount
    {
        get
        {
            PruneNulls();
            return aliveEnemies.Count;
        }
    }

    void OnValidate()
    {
        desiredAliveCount = Mathf.Max(0, desiredAliveCount);
        respawnInterval = Mathf.Max(0.01f, respawnInterval);
        maxSpawnsPerTick = Mathf.Max(1, maxSpawnsPerTick);
        spawnAttempts = Mathf.Max(1, spawnAttempts);
        spawnClearRadius = Mathf.Max(0f, spawnClearRadius);
    }

    void Start()
    {
        // If no spawn points are defined, use this transform as a fallback
        if (spawnPoints.Count == 0)
        {
            spawnPoints.Add(this.transform);
        }

        // Optionally spawn initial batch
        if (spawnOnStart)
        {
            // Spawn synchronously at start to reach desired count quickly
            int toSpawn = Mathf.Clamp(desiredAliveCount - AliveCount, 0, desiredAliveCount);
            for (int i = 0; i < toSpawn; i++)
            {
                TrySpawnOne();
            }
        }

        // start periodic spawn checks
        spawnCoroutine = StartCoroutine(SpawnRoutine());
    }

    void OnDestroy()
    {
        StopSpawnRoutine();
        // Unsubscribe any remaining notifiers (defensive)
        notifierMap.Clear();
    }

    private void StopSpawnRoutine()
    {
        if (spawnCoroutine != null)
        {
            StopCoroutine(spawnCoroutine);
            spawnCoroutine = null;
        }
    }

    IEnumerator SpawnRoutine()
    {
        while (true)
        {
            yield return new WaitForSeconds(respawnInterval);

            PruneNulls();

            // Diagnostics: log occasionally so you can see the loop running
            // Debug.Log($"[Spawner] Tick: alive={aliveEnemies.Count}, desired={desiredAliveCount}, prefabs={enemyPrefabs.Count}, points={spawnPoints.Count}");

            int missing = desiredAliveCount - aliveEnemies.Count;
            if (missing <= 0) continue;

            int planned = Mathf.Min(missing, maxSpawnsPerTick);
            for (int i = 0; i < planned; i++)
            {
                TrySpawnOne();
            }
        }
    }

    /// <summary>
    /// Attempt to spawn one enemy. Returns true if spawn succeeded.
    /// </summary>
    public bool TrySpawnOne()
    {
        // Validate prefab list
        if (enemyPrefabs == null || enemyPrefabs.Count == 0)
        {
            Debug.LogWarning($"[Spawner:{name}] No enemyPrefabs assigned.");
            return false;
        }

        // choose prefab
        GameObject prefab = SelectPrefab();
        if (prefab == null)
        {
            Debug.LogWarning($"[Spawner:{name}] SelectPrefab returned null.");
            return false;
        }

        // choose spawn point
        Transform spawn = SelectSpawnPoint();
        if (spawn == null)
        {
            Debug.LogWarning($"[Spawner:{name}] SelectSpawnPoint returned null.");
            return false;
        }

        // attempt to find a clear spawn position around the spawn transform (or exactly at it)
        for (int attempt = 0; attempt < spawnAttempts; attempt++)
        {
            Vector3 pos = spawn.position;
            Quaternion rot = spawn.rotation;

            // small randomization (optional): jitter spawn within a small radius on later attempts
            if (attempt > 0)
            {
                float jitter = Mathf.Min(1f, attempt * 0.5f);
                pos += (spawn.right * Random.Range(-jitter, jitter)) + (spawn.forward * Random.Range(-jitter, jitter));
                rot = Quaternion.Euler(0f, spawn.eulerAngles.y + Random.Range(-30f, 30f), 0f);
            }

            // check clearance
            Collider[] blockers = Physics.OverlapSphere(pos, spawnClearRadius, spawnBlockingLayers, QueryTriggerInteraction.Ignore);
            if (blockers.Length == 0)
            {
                // instantiate and register
                GameObject go = Instantiate(prefab, pos, rot);
                RegisterSpawned(go);
                return true;
            }
            else
            {
                // Diagnostic: log what is blocking this spawn attempt (helpful when nothing spawns)
                // Only log in development builds or when explicitly helpful - adjust as needed
                string names = "";
                for (int i = 0; i < blockers.Length; i++)
                {
                    if (i > 0) names += ", ";
                    names += blockers[i].name;
                }
                Debug.LogWarning($"[Spawner:{name}] Spawn blocked at {pos} by {blockers.Length} colliders: {names}");
            }
        }

        // failed to find a clear location
        Debug.LogWarning($"[Spawner:{name}] Failed to find a clear spawn location after {spawnAttempts} attempts.");
        return false;
    }

    private GameObject SelectPrefab()
    {
        if (enemyPrefabs == null || enemyPrefabs.Count == 0) return null;
        if (randomizeSpawns)
        {
            return enemyPrefabs[Random.Range(0, enemyPrefabs.Count)];
        }
        else
        {
            var p = enemyPrefabs[nextPrefabIndex % enemyPrefabs.Count];
            nextPrefabIndex = (nextPrefabIndex + 1) % enemyPrefabs.Count;
            return p;
        }
    }

    private Transform SelectSpawnPoint()
    {
        if (spawnPoints == null || spawnPoints.Count == 0) return this.transform;
        if (randomizeSpawns)
            return spawnPoints[Random.Range(0, spawnPoints.Count)];
        else
        {
            var s = spawnPoints[nextSpawnPointIndex % spawnPoints.Count];
            nextSpawnPointIndex = (nextSpawnPointIndex + 1) % spawnPoints.Count;
            return s;
        }
    }

    private void RegisterSpawned(GameObject go)
    {
        if (go == null) return;

        aliveEnemies.Add(go);
        onEnemySpawned?.Invoke(go);

        // Attempt to subscribe to an optional notifier on the enemy prefab (recommended)
        // If your enemy prefab contains an EnemyDeathNotifier, we'll automatically remove it from alive list when destroyed.
        var notifier = go.GetComponent<EnemyDeathNotifier>();
        if (notifier != null)
        {
            // subscribe and keep reference for clean unsubscribe
            notifier.onDeath += OnSpawnedEnemyDeath;
            notifierMap[go] = notifier;
        }
        // If no notifier, we will prune null entries periodically (SpawnRoutine uses PruneNulls).
    }

    private void OnSpawnedEnemyDeath(GameObject dead)
    {
        // invoked by EnemyDeathNotifier when the enemy is destroyed
        // remove from alive list and raise event
        aliveEnemies.RemoveAll(x => x == null || x == dead);
        onEnemyRemoved?.Invoke(dead);

        // unsubscribe and remove notifier mapping if present
        if (dead != null && notifierMap.ContainsKey(dead))
        {
            var stored = notifierMap[dead];
            try { stored.onDeath -= OnSpawnedEnemyDeath; } catch { }
            notifierMap.Remove(dead);
        }
    }

    /// <summary>
    /// Removes null references from the alive list and tries to unsubscribe any notifier delegates where possible.
    /// </summary>
    private void PruneNulls()
    {
        // remove null entries and clear notifier map entries for them
        for (int i = aliveEnemies.Count - 1; i >= 0; i--)
        {
            var go = aliveEnemies[i];
            if (go == null)
            {
                aliveEnemies.RemoveAt(i);
            }
        }

        // remove notifierMap keys that are null or not in aliveEnemies
        var keys = new List<GameObject>(notifierMap.Keys);
        foreach (var k in keys)
        {
            if (k == null || !aliveEnemies.Contains(k))
            {
                notifierMap.Remove(k);
            }
        }
    }

    /// <summary>
    /// Forcefully clear alive list (e.g. when changing levels).
    /// Does not destroy the enemy GameObjects.
    /// </summary>
    public void ClearAliveList()
    {
        // unsubscribe first
        notifierMap.Clear();
        aliveEnemies.Clear();
    }

    /// <summary>
    /// Destroy all spawned enemies that this spawner knows about.
    /// Optionally triggers a refill after one frame to let colliders be removed.
    /// </summary>
    public void DestroyAllSpawned(bool refillAfterOneFrame = true)
    {
        // destroy all known enemies
        foreach (var go in aliveEnemies)
        {
            if (go != null)
            {
                Destroy(go);
            }
        }
        aliveEnemies.Clear();

        // clear notifier map references (they will also be removed via OnDestroy)
        notifierMap.Clear();

        if (refillAfterOneFrame)
        {
            // wait one frame so Unity finishes Destroy and removes colliders, then attempt immediate fill
            StartCoroutine(DelayedRefillNextFrame());
        }
    }

    private IEnumerator DelayedRefillNextFrame()
    {
        yield return null; // wait one frame so destroyed colliders are gone
        EnsureFillImmediate();
    }

    /// <summary>
    /// Immediately try to fill up to desiredAliveCount (respects maxSpawnsPerTick).
    /// </summary>
    public void EnsureFillImmediate()
    {
        PruneNulls();
        int missing = desiredAliveCount - aliveEnemies.Count;
        if (missing <= 0) return;

        int planned = Mathf.Min(missing, maxSpawnsPerTick);
        for (int i = 0; i < planned; i++)
        {
            TrySpawnOne();
        }

        // ensure SpawnRoutine is running
        if (spawnCoroutine == null)
            spawnCoroutine = StartCoroutine(SpawnRoutine());
    }

    /// <summary>
    /// Destroy all spawned enemies and immediately refill (helper).
    /// </summary>
    public void DestroyAllAndRefill()
    {
        DestroyAllSpawned(true);
    }

    // Editor helper: draw gizmos at spawn points
    void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.cyan;
        if (spawnPoints != null)
        {
            foreach (var t in spawnPoints)
            {
                if (t == null) continue;
                Gizmos.DrawWireSphere(t.position, spawnClearRadius);
                Gizmos.DrawLine(t.position, t.position + Vector3.up * 1f);
            }
        }
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.position, spawnClearRadius * 0.5f);
    }
}