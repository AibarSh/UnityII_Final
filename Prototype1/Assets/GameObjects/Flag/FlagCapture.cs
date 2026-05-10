using System;
using UnityEngine;

public class FlagCapture : MonoBehaviour
{
    [Header("Flag Motion Settings")]
    public float travelLength = 2f;
    public float travelSpeed = 1f;
    public float actionTime = 1.5f;
    [Header("Materials")]
    public Material enemyCapturedMaterial;
    public Material neutralMaterial;
    public Material playerCapturedMaterial;

    [Header("Detection Settings")]
    public string playerTag = "Player";
    public string enemyTag = "Enemy";
    public float triggerDistance = 5f;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip ambienceClip;

    // Events
    public event Action<FlagState> OnFlagStateChanged;

    private Renderer flagRenderer;
    private Vector3 raisedPosition;
    private Vector3 loweredPosition;

    private bool isMoving;
    private FlagState currentState = FlagState.EnemyCaptured;
    private bool isCapturing;
    private bool isUncapturing;

    private Coroutine currentRoutine;
    private GameObject player;
    private GameObject enemy;
    private GameObject currentInteractor;

    /// <summary>
    /// Public property to get the current flag state.
    /// </summary>
    public FlagState CurrentState => currentState;

    /// <summary>
    /// Returns true if flag is fully captured by player.
    /// </summary>
    public bool IsPlayerCaptured => currentState == FlagState.PlayerCaptured;

    void Start()
    {
        flagRenderer = GetComponentInChildren<Renderer>();
        raisedPosition = transform.position;
        loweredPosition = raisedPosition - Vector3.up * travelLength;

        player = GameObject.FindGameObjectWithTag(playerTag);
        enemy = GameObject.FindGameObjectWithTag(enemyTag);

        // Start as enemy captured
        SetFlagState(FlagState.EnemyCaptured);

        // Always play ambience
        if (audioSource && ambienceClip)
        {
            audioSource.clip = ambienceClip;
            audioSource.loop = true;
            audioSource.Play();
        }
    }

    void Update()
    {
        if (isMoving) return;
        if (!player && !enemy) return;

        float playerDist = player ? Vector3.Distance(player.transform.position, transform.position) : Mathf.Infinity;
        float enemyDist = enemy ? Vector3.Distance(enemy.transform.position, transform.position) : Mathf.Infinity;

        // Capture by player (from enemy captured or neutral state)
        if (currentState != FlagState.PlayerCaptured && playerDist <= triggerDistance && !isCapturing && !isUncapturing)
        {
            RestartRoutine(CaptureSequence(player));
        }

        // Uncapture by enemy (from player captured or neutral state)
        if (currentState != FlagState.EnemyCaptured && enemyDist <= triggerDistance && !isUncapturing && !isCapturing)
        {
            RestartRoutine(UncaptureSequence(enemy));
        }

        // If interactor left or got destroyed during capture/uncapture
        if (currentInteractor && (isCapturing || isUncapturing))
        {
            bool left = currentInteractor == null ||
                        Vector3.Distance(currentInteractor.transform.position, transform.position) > triggerDistance;
            if (left)
            {
                RestartRoutine(RevertToNeutral());
            }
        }
    }

    private void RestartRoutine(System.Collections.IEnumerator newRoutine)
    {
        if (currentRoutine != null)
            StopCoroutine(currentRoutine);
        currentRoutine = StartCoroutine(newRoutine);
    }

    /// <summary>
    /// Player attempts to capture the flag.
    /// </summary>
    private System.Collections.IEnumerator CaptureSequence(GameObject interactor)
    {
        isCapturing = true;
        isMoving = true;
        currentInteractor = interactor;

        // Move flag down
        yield return MoveFlag(transform.position, loweredPosition);

        // Show neutral state while capturing
        yield return CrossfadeMaterial(neutralMaterial, 0.4f);
        SetFlagState(FlagState.Neutral);

        // Wait for action time
        yield return new WaitForSeconds(actionTime);

        // Check if interactor is still in range
        if (interactor && Vector3.Distance(interactor.transform.position, transform.position) <= triggerDistance)
        {
            // Capture complete
            yield return CrossfadeMaterial(playerCapturedMaterial, 0.6f);
            SetFlagState(FlagState.PlayerCaptured);
            yield return MoveFlag(transform.position, raisedPosition);
        }
        else
        {
            // Player left - revert to previous state
            yield return StartCoroutine(RevertToNeutral());
        }

        ResetFlags();
    }

    /// <summary>
    /// Enemy attempts to uncapture the flag (capture it back).
    /// </summary>
    private System.Collections.IEnumerator UncaptureSequence(GameObject interactor)
    {
        isUncapturing = true;
        isMoving = true;
        currentInteractor = interactor;

        // Move flag down
        yield return MoveFlag(transform.position, loweredPosition);

        // Show neutral state while uncapturing
        yield return CrossfadeMaterial(neutralMaterial, 0.4f);
        SetFlagState(FlagState.Neutral);

        // Wait for action time
        yield return new WaitForSeconds(actionTime);

        // Check if interactor is still in range
        if (interactor && Vector3.Distance(interactor.transform.position, transform.position) <= triggerDistance)
        {
            // Uncapture complete - flag captured by enemy
            yield return CrossfadeMaterial(enemyCapturedMaterial, 0.6f);
            SetFlagState(FlagState.EnemyCaptured);
            yield return MoveFlag(transform.position, raisedPosition);
        }
        else
        {
            // Enemy left - revert to previous state (player captured or neutral)
            yield return StartCoroutine(RevertToNeutral());
        }

        ResetFlags();
    }

    /// <summary>
    /// Reverts flag to neutral when interactor leaves during capture/uncapture.
    /// </summary>
    private System.Collections.IEnumerator RevertToNeutral()
    {
        isMoving = true;
        isCapturing = false;
        isUncapturing = false;

        // Move flag down if not already there
        if (Vector3.Distance(transform.position, loweredPosition) > 0.001f)
            yield return MoveFlag(transform.position, loweredPosition);

        // Set to neutral
        yield return CrossfadeMaterial(neutralMaterial, 0.5f);
        SetFlagState(FlagState.Neutral);

        currentInteractor = null;
        isMoving = false;
    }

    /// <summary>
    /// Smoothly moves the flag from one position to another.
    /// </summary>
    private System.Collections.IEnumerator MoveFlag(Vector3 from, Vector3 to)
    {
        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime * travelSpeed;
            transform.position = Vector3.Lerp(from, to, t);
            yield return null;
        }
        transform.position = to;
    }

    /// <summary>
    /// Crossfades between two materials.
    /// </summary>
    private System.Collections.IEnumerator CrossfadeMaterial(Material target, float duration)
    {
        if (!flagRenderer || target == null) yield break;

        Material start = flagRenderer.material;
        Material end = new Material(target);

        float t = 0f;
        while (t < 1f)
        {
            t += Time.deltaTime / duration;
            flagRenderer.material.Lerp(start, end, Mathf.Clamp01(t));
            yield return null;
        }
        flagRenderer.material = end;
    }

    /// <summary>
    /// Sets the flag state and invokes state change event.
    /// </summary>
    private void SetFlagState(FlagState newState)
    {
        if (currentState != newState)
        {
            currentState = newState;
            OnFlagStateChanged?.Invoke(currentState);
        }
    }

    private void ResetFlags()
    {
        isMoving = false;
        isCapturing = false;
        isUncapturing = false;
        currentInteractor = null;
    }

    /// <summary>
    /// Context menu to reset flag to enemy captured state.
    /// </summary>
    [ContextMenu("Reset Flag")]
    public void ResetFlag()
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        transform.position = raisedPosition;
        SetFlagState(FlagState.EnemyCaptured);
        isCapturing = false;
        isUncapturing = false;
        isMoving = false;
        currentInteractor = null;

        if (flagRenderer && enemyCapturedMaterial)
            flagRenderer.sharedMaterial = enemyCapturedMaterial;
    }
}