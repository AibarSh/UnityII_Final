using UnityEngine;

public class FlagCapture : MonoBehaviour
{
    [Header("Flag Motion Settings")]
    public float travelLength = 2f;
    public float travelSpeed = 1f;
    public float actionTime = 1.5f;

    [Header("Materials")]
    public Material uncapturedMaterial;
    public Material capturedMaterial;
    public Material neutralMaterial;

    [Header("Detection Settings")]
    public string playerTag = "Player";
    public string enemyTag = "Enemy";
    public float triggerDistance = 5f;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip ambienceClip;

    private Renderer flagRenderer;
    private Vector3 raisedPosition;
    private Vector3 loweredPosition;

    private bool isMoving;
    private bool isCaptured;
    private bool isCapturing;
    private bool isUncapturing;

    private Coroutine currentRoutine;
    private GameObject player;
    private GameObject enemy;
    private GameObject currentInteractor;

    void Start()
    {
        flagRenderer = GetComponentInChildren<Renderer>();
        raisedPosition = transform.position;
        loweredPosition = raisedPosition - Vector3.up * travelLength;

        player = GameObject.FindGameObjectWithTag(playerTag);
        enemy = GameObject.FindGameObjectWithTag(enemyTag);

        if (flagRenderer && uncapturedMaterial)
            flagRenderer.sharedMaterial = uncapturedMaterial;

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

        // Capture by player
        if (!isCaptured && playerDist <= triggerDistance && !isCapturing && !isUncapturing)
        {
            RestartRoutine(CaptureSequence(player));
        }

        // Uncapture by enemy
        if (isCaptured && enemyDist <= triggerDistance && !isUncapturing && !isCapturing)
        {
            RestartRoutine(UncaptureSequence(enemy));
        }

        // If interactor left or got destroyed
        if (currentInteractor && (isCapturing || isUncapturing))
        {
            bool left = currentInteractor == null ||
                        Vector3.Distance(currentInteractor.transform.position, transform.position) > triggerDistance;
            if (left)
            {
                RestartRoutine(Neutralize());
            }
        }
    }

    private void RestartRoutine(System.Collections.IEnumerator newRoutine)
    {
        if (currentRoutine != null)
            StopCoroutine(currentRoutine);
        currentRoutine = StartCoroutine(newRoutine);
    }

    private System.Collections.IEnumerator CaptureSequence(GameObject interactor)
    {
        isCapturing = true;
        isMoving = true;
        currentInteractor = interactor;

        yield return MoveFlag(transform.position, loweredPosition);
        yield return CrossfadeMaterial(neutralMaterial, 0.4f);

        yield return new WaitForSeconds(actionTime);

        if (interactor && Vector3.Distance(interactor.transform.position, transform.position) <= triggerDistance)
        {
            yield return CrossfadeMaterial(capturedMaterial, 0.6f);
            isCaptured = true;
            yield return MoveFlag(transform.position, raisedPosition);
        }
        else
        {
            yield return StartCoroutine(Neutralize());
        }

        ResetFlags();
    }

    private System.Collections.IEnumerator UncaptureSequence(GameObject interactor)
    {
        isUncapturing = true;
        isMoving = true;
        currentInteractor = interactor;

        yield return MoveFlag(transform.position, loweredPosition);
        yield return CrossfadeMaterial(neutralMaterial, 0.4f);

        yield return new WaitForSeconds(actionTime);

        if (interactor && Vector3.Distance(interactor.transform.position, transform.position) <= triggerDistance)
        {
            yield return CrossfadeMaterial(uncapturedMaterial, 0.6f);
            isCaptured = false;
            yield return MoveFlag(transform.position, raisedPosition);
        }
        else
        {
            yield return StartCoroutine(Neutralize());
        }

        ResetFlags();
    }

    private System.Collections.IEnumerator Neutralize()
    {
        isMoving = true;
        isCapturing = false;
        isUncapturing = false;

        if (Vector3.Distance(transform.position, loweredPosition) > 0.001f)
            yield return MoveFlag(transform.position, loweredPosition);

        yield return CrossfadeMaterial(neutralMaterial, 0.5f);

        isCaptured = false;
        currentInteractor = null;
        isMoving = false;
    }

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

    private System.Collections.IEnumerator CrossfadeMaterial(Material target, float duration)
    {
        if (!flagRenderer || target == null) yield break;
        Material start = flagRenderer.material;
        Material end = new Material(target);

        float t = 0f;
        while (t < 3f)
        {
            t += Time.deltaTime / duration;
            flagRenderer.material.Lerp(start, end, t);
            yield return null;
        }
        flagRenderer.material = end;
    }

    private void ResetFlags()
    {
        isMoving = false;
        isCapturing = false;
        isUncapturing = false;
        currentInteractor = null;
    }

    [ContextMenu("Reset Flag")]
    public void ResetFlag()
    {
        if (currentRoutine != null) StopCoroutine(currentRoutine);
        transform.position = raisedPosition;
        isCaptured = false;
        isCapturing = false;
        isUncapturing = false;
        isMoving = false;
        currentInteractor = null;

        if (flagRenderer && uncapturedMaterial)
            flagRenderer.sharedMaterial = uncapturedMaterial;
    }
}
