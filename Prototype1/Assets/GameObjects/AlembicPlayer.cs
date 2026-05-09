using UnityEngine;
using UnityEngine.Formats.Alembic.Importer;

[RequireComponent(typeof(AlembicStreamPlayer))]
public class AlembicSimpleLoop : MonoBehaviour
{
    [Tooltip("Playback speed multiplier (1 = normal, 0.5 = half, 2 = double).")]
    public float playbackSpeed = 1f;

    [Tooltip("Automatically play on start.")]
    public bool playOnStart = true;

    [Tooltip("If true, plays back and forth instead of restarting.")]
    public bool pingPong = false;

    private AlembicStreamPlayer player;
    private float startTime;
    private float endTime;
    private float duration;
    private float elapsed;
    private bool forward = true;
    private bool isPlaying;

    void Awake()
    {
        player = GetComponent<AlembicStreamPlayer>();
        startTime = (float)player.StartTime;
        endTime = (float)player.EndTime;
        duration = Mathf.Max(0.0001f, endTime - startTime);
    }

    void Start()
    {
        if (playOnStart) isPlaying = true;
    }

    void Update()
    {
        if (!isPlaying || player == null || duration <= 0.0001f)
            return;

        elapsed += Time.deltaTime * playbackSpeed * (forward ? 1f : -1f);

        if (pingPong)
        {
            if (elapsed > duration)
            {
                elapsed = duration;
                forward = false;
            }
            else if (elapsed < 0f)
            {
                elapsed = 0f;
                forward = true;
            }
        }
        else
        {
            elapsed = Mathf.Repeat(elapsed, duration);
        }

        player.CurrentTime = startTime + Mathf.Clamp(elapsed, 0f, duration);
    }

    // Optional minimal controls
    public void Play() => isPlaying = true;
    public void Pause() => isPlaying = false;
    public void Stop() { isPlaying = false; elapsed = 0f; player.CurrentTime = startTime; }
    public void SetSpeed(float speed) => playbackSpeed = speed;
}
