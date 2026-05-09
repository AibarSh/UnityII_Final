using UnityEngine;
using UnityEngine.UI;
using TMPro;
public class TankFiringAndAimUI : MonoBehaviour
{
    public static TankFiringAndAimUI Instance { get; private set; }

    [Header("References")]

    private TankFiringSystem firingSystem;
    private TankCameraController cameraController;


    [Header("UI Elements")]

    public Slider reloadSlider;

    public TMP_Text reloadText;

    public RectTransform cannonAimMarker;

    public Image crosshair;

    public RawImage gunnerSight;

    [Header("Aim Marker Settings")]

    private Transform firePoint;

    private Camera thirdPersonCamera;

    private Camera gunnerCamera;

    public float maxAimDistance = 1000f;

    public LayerMask aimLayerMask = ~0;


    [Header("State")]

    public bool isGunnerSight = false;


    private void Awake()
    {
        if (Instance == null)
        {
            Instance = this;
        }
        else
        {
            Destroy(gameObject);
        }
    }

    public void SetTarget(GameObject tank)
    {
        firingSystem = tank.GetComponentInChildren<TankFiringSystem>();
        cameraController = tank.GetComponentInChildren<TankCameraController>();
        if (cameraController != null)
        {
            thirdPersonCamera = cameraController.thirdPersonCam;
            gunnerCamera = cameraController.gunnerCam;
        }

        if (firingSystem!= null)
        {
            Debug.Log($"FiringUI successfully linked to: {tank.name}");
            firePoint = firingSystem.firePoint;             
        }
        else
        {
            Debug.LogError("FiringUI failed: The provided object has no FiringSystem!");
        }
    }

    void Update()
    {
        if (isGunnerSight)
        { 
            gunnerSight.enabled = true;
        }
        else         {
            gunnerSight.enabled = false;
        }
        UpdateReloadUI();
        UpdateAimMarker();
    }


    void UpdateReloadUI()
    {

        if (firingSystem && reloadSlider)

        {

            float timeSinceLastFire = Time.time - firingSystem.lastFireTime;

            float cr = firingSystem.clipReloadTime;

            float clipProgress = Mathf.Clamp01(timeSinceLastFire / cr);

            float cd = firingSystem.reloadSpeed;

            float progress = Mathf.Clamp01(timeSinceLastFire / cd);


            reloadSlider.value = progress;


            if (firingSystem.ammoCount < 1)

                reloadSlider.value = 0;


            if (reloadText)

            {

                if (firingSystem.ammoCount > 0 && !firingSystem.isClipBased)

                {

                    if (progress < 1f)

                    {

                        reloadText.text = $"{(cd - timeSinceLastFire):F1}";

                    }

                    else reloadText.text = "";

                }

                else if (firingSystem.isClipBased)

                {

                    if (clipProgress < 1f && firingSystem.GetCurrentClipAmmo() < 1)

                    {

                        reloadSlider.value = clipProgress;

                        reloadText.text = $"Reload: {(cr - timeSinceLastFire):F1}s";

                    }

                    else

                    {

                        reloadText.text = $"{firingSystem.GetCurrentClipAmmo()}";

                    }

                }


                else reloadText.text = "Empty!";

            }

        }

    }


    void UpdateAimMarker()
    {
        if (cannonAimMarker == null || firingSystem == null) return;

        Camera cam = isGunnerSight && gunnerCamera != null ? gunnerCamera : thirdPersonCamera;

        if (cam == null) return;

        isGunnerSight = cameraController != null && cameraController.IsGunnerSight();

        Ray ray = new Ray(firePoint.position, firePoint.forward);

        Vector3 worldPoint;

        if (Physics.Raycast(ray, out RaycastHit hit, maxAimDistance, aimLayerMask))

            worldPoint = hit.point;

        else{ 

            worldPoint = ray.origin + ray.direction * maxAimDistance;
        }

        Vector3 viewport = cam.WorldToViewportPoint(worldPoint);

        if (viewport.z <= 0f)

        {

            cannonAimMarker.gameObject.SetActive(false);

            return;

        }

        float clampedX = Mathf.Clamp01(viewport.x);

        float clampedY = Mathf.Clamp01(viewport.y);

        bool pointOnScreen = (viewport.x >= 0f && viewport.x <= 1f && viewport.y >= 0f && viewport.y <= 1f);

        Vector3 screenPoint = new Vector3(clampedX * Screen.width, clampedY * Screen.height, viewport.z);

        RectTransform rt = cannonAimMarker as RectTransform;

        if (rt != null)

        {

            Canvas parentCanvas = rt.GetComponentInParent<Canvas>();

            if (parentCanvas != null)

            {


                if (parentCanvas.renderMode != RenderMode.WorldSpace)

                {


                    Vector2 localPoint;

                    Camera forRT = parentCanvas.renderMode == RenderMode.ScreenSpaceCamera ? cam : null;

                    RectTransform canvasRect = parentCanvas.transform as RectTransform;

                    RectTransformUtility.ScreenPointToLocalPointInRectangle(canvasRect, new Vector2(screenPoint.x, screenPoint.y), forRT, out localPoint);


                    rt.anchoredPosition = localPoint;

                    cannonAimMarker.gameObject.SetActive(true);

                    return;

                }

            }

        }

        Vector3 worldFromScreen = cam.ScreenToWorldPoint(new Vector3(screenPoint.x, screenPoint.y, screenPoint.z));

        cannonAimMarker.position = worldFromScreen;

        cannonAimMarker.gameObject.SetActive(true);

    }

}