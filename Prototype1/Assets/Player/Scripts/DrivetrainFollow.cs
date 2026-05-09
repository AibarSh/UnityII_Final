using UnityEngine;

public class DrivetrainFollow : MonoBehaviour
{
    public Transform wheelModel;        // Visual wheel model (wheel bone)
    public Transform drivetrainModel;   // Drivetrain (e.g., suspension arm)
    public Transform root;              // Hull or root object of the tank

    private Vector3 localInitialPosition;      // Initial local position of drivetrain relative to root
    private Quaternion localInitialRotation;   // Initial local rotation relative to root

    void Start()
    {
        // Cache drivetrain's initial local position and rotation
        localInitialPosition = root.InverseTransformPoint(drivetrainModel.position);
        localInitialRotation = Quaternion.Inverse(root.rotation) * drivetrainModel.rotation;
    }

    void Update()
    {
        // Get the wheel's local position relative to the root
        Vector3 wheelLocalPos = root.InverseTransformPoint(wheelModel.position);

        // Only modify the local Y, keep X and Z at initial values
        Vector3 newLocalPos = localInitialPosition;
        newLocalPos.y = wheelLocalPos.y;

        // Transform back to world position using root
        drivetrainModel.position = root.TransformPoint(newLocalPos);

        // Keep rotation relative to the root
        drivetrainModel.rotation = root.rotation * localInitialRotation;
    }
}