using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// World-space menu camera with custom sprite cursor.
/// - System cursor is hidden, sprite cursor is shown.
/// - No camera rotation.
/// - Now reads GameSettings.Sensitivity to scale cursor follow speed and
///   GameSettings.InvertY to optionally invert parallax Y.
/// </summary>
[RequireComponent(typeof(Camera))]
public class MenuCameraController : MonoBehaviour
{
    [Header("Cursor Settings")]
    public Transform cursorSprite;        // Assign your cursor sprite here
    public float cursorDistance = 5f;     // Distance from camera where sprite is drawn

    [Tooltip("Base follow speed. Actual follow speed = baseFollowSpeed * GameSettings.Sensitivity")]
    public float baseCursorFollowSpeed = 15f;

    [Header("Parallax Settings")]
    public bool enableParallax = true;
    [Tooltip("Parallax strength in world units")]
    public float parallaxStrength = 0.5f;

    [Header("Options")]
    [Tooltip("If true, this camera will use GameSettings values at runtime. If false, it uses the fields above only.")]
    public bool useGameSettings = true;

    private Camera cam;
    private Vector3 basePosition;

    void Start()
    {
        cam = GetComponent<Camera>();
        basePosition = transform.position;
        // Hide system cursor
        Cursor.lockState = CursorLockMode.Confined;
        Cursor.visible = false;
    }

    void Update()
    {
        Vector2 mousePos = Mouse.current.position.ReadValue();

        // Determine effective follow speed (sensitivity multiplier applied)
        float sens = 1f;
        if (useGameSettings)
        {
            // GameSettings should be loaded by your SettingsManager at startup; fallback to 1
            sens = Mathf.Max(0.01f, GameSettings.Sensitivity);
        }
        float followSpeed = baseCursorFollowSpeed * sens;

        // --- Update Sprite Cursor ---
        if (cursorSprite != null)
        {
            Vector3 worldPos = cam.ScreenToWorldPoint(new Vector3(mousePos.x, mousePos.y, cursorDistance));
            cursorSprite.position = Vector3.Lerp(cursorSprite.position, worldPos, Time.deltaTime * followSpeed);
        }

        if (enableParallax)
        {
            Vector3 screenCenter = new Vector3(Screen.width / 2f, Screen.height / 2f, cursorDistance);
            Vector3 offset = (mousePos - (Vector2)screenCenter) / Screen.width; // normalize to -0.5..0.5

            // Apply invert Y if requested in settings
            float invertY = 1f;
            if (useGameSettings && GameSettings.InvertY)
                invertY = -1f;

            transform.position = basePosition + new Vector3(offset.x, offset.y * invertY, 0f) * parallaxStrength;
        }
    }
}