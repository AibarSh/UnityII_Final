using UnityEngine;
using UnityEngine.InputSystem;

public class TankHeadlightController : MonoBehaviour
{
    public Light headlight;
    public MeshRenderer headlightMesh; // Assign your mesh renderer here!
    public InputActionReference toggleHeadlightAction;

    private bool headlightOn = false;

    void Start()
    {
        // Ensure the input action is enabled and subscribed to.
        if (toggleHeadlightAction?.action != null)
        {
            toggleHeadlightAction.action.Enable();
            toggleHeadlightAction.action.performed += OnToggleHeadlight;
        }
        // Initialize the headlight state to off.
        SetHeadlightState(false);
    }

    private void OnDestroy()
    {
        // Unsubscribe from the input action when the object is destroyed to prevent memory leaks.
        if (toggleHeadlightAction?.action != null)
            toggleHeadlightAction.action.performed -= OnToggleHeadlight;
    }

    private void OnToggleHeadlight(InputAction.CallbackContext ctx)
    {
        if (PauseState.IsPaused) return;
        // Toggle the headlight state when the action is performed.
        SetHeadlightState(!headlightOn);
    }

    private void SetHeadlightState(bool on)
    {
        headlightOn = on;

        // Enable or disable the Light component.
        if (headlight != null)
        {
            headlight.enabled = headlightOn;
        }

        // Enable or disable the MeshRenderer GameObject.
        // This will effectively hide/show the headlight mesh.
        if (headlightMesh != null)
        {
            headlightMesh.gameObject.SetActive(headlightOn);
        }
    }
}
