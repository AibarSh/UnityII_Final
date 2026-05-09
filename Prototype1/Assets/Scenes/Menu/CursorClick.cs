using UnityEngine;
using UnityEngine.InputSystem; 

public class CursorClick : MonoBehaviour
{
    [Header("Cursor Settings")]
    public GameObject cursor;          
    public float cursorSize = 1f;      
    public float cursorClickSize = 0.8f; 
    public Color cursorColor = Color.green;

    [Header("Audio")]
    public AudioClip clickSound;
    public AudioSource audioSource;

    private SpriteRenderer spriteRenderer;
    private Vector3 defaultScale;

    void Start()
    {
        if (cursor == null)
        {
            Debug.LogError("Cursor object not assigned!");
            return;
        }

        defaultScale = cursor.transform.localScale;

        spriteRenderer = cursor.GetComponent<SpriteRenderer>();
        if (spriteRenderer != null)
        {
            spriteRenderer.color = cursorColor;
        }

        Cursor.visible = false;
        Cursor.lockState = CursorLockMode.Confined;
    }

    void Update()
    {
        if (cursor == null) return;

        if (Mouse.current.leftButton.wasPressedThisFrame)
        {
            cursor.transform.localScale = defaultScale * cursorClickSize;

            if (audioSource != null && clickSound != null)
            {
                audioSource.PlayOneShot(clickSound);
            }
        }
        else if (Mouse.current.leftButton.wasReleasedThisFrame)
        {
            cursor.transform.localScale = defaultScale * cursorSize;
        }
    }
}
