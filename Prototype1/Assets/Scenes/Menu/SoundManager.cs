using UnityEngine;

/// <summary>
/// Global sound manager for UI and game SFX.
/// Attach this to a persistent GameObject (e.g., "SoundManager").
/// </summary>
public class SoundManager : MonoBehaviour
{
    public static SoundManager Instance { get; private set; }

    [Header("Audio Sources")]
    public AudioSource uiAudioSource;   // For UI sounds
    public AudioSource sfxAudioSource;  // For general SFX (optional)

    [Header("UI Clips")]
    public AudioClip clickClip;
    public AudioClip hoverClip;
    public AudioClip sliderClip;

    void Awake()
    {
        if (Instance != null && Instance != this)
        {
            Destroy(gameObject);
            return;
        }
        Instance = this;
        DontDestroyOnLoad(gameObject);
    }

    public void PlayClick() => Play(uiAudioSource, clickClip);
    public void PlayHover() => Play(uiAudioSource, hoverClip);
    public void PlaySlider() => Play(uiAudioSource, sliderClip);

    private void Play(AudioSource source, AudioClip clip)
    {
        if (source != null && clip != null)
            source.PlayOneShot(clip);
    }
}
