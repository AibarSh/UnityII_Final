using UnityEngine;
using System.Collections.Generic;

/// <summary>
/// Controls multiple drivetrain arms to follow their corresponding wheels,
/// with an adjustable vertical offset (Y-axis),
/// and optionally stretches springs along the Y-axis as the drivetrains move.
/// </summary>
public class DrivetrainFollowMultiple : MonoBehaviour
{
    [System.Serializable]
    public class DrivetrainPair
    {
        public Transform wheelModel;
        public Transform drivetrainModel;

        [Tooltip("Root (hull) of the tank. If left empty, will use this GameObject's transform.")]
        public Transform root;

        [Tooltip("How much higher (Y offset) the drivetrain should be relative to the wheel")]
        public float yOffset = 0f;

        [HideInInspector] public Vector3 localInitialPosition;
        [HideInInspector] public Quaternion localInitialRotation;
    }

    [System.Serializable]
    public class SpringPair
    {
        public Transform drivetrainModel;
        public Transform springModel;

        [Tooltip("Root (hull) of the tank. If left empty, will use this GameObject's transform.")]
        public Transform root;

        [Tooltip("How much higher (Y offset) the spring should be relative to the drivetrain")]
        public float yOffset = 0f;

        [Tooltip("How much spring will stretch (scale multiplier) per unit movement of drivetrain")]
        public float stretchMultiplier = 0.5f;

        [HideInInspector] public Vector3 localInitialPosition;
        [HideInInspector] public Quaternion localInitialRotation;
        [HideInInspector] public Vector3 initialScale;
    }

    public List<DrivetrainPair> drivetrains = new List<DrivetrainPair>();
    public List<SpringPair> springs = new List<SpringPair>();

    void Start()
    {
        foreach (var pair in drivetrains)
        {
            if (pair.root == null) pair.root = this.transform;

            pair.localInitialPosition = pair.root.InverseTransformPoint(pair.drivetrainModel.position);
            pair.localInitialRotation = Quaternion.Inverse(pair.root.rotation) * pair.drivetrainModel.rotation;
        }

        foreach (var pair in springs)
        {
            if (pair.root == null) pair.root = this.transform;

            pair.localInitialPosition = pair.root.InverseTransformPoint(pair.drivetrainModel.position);
            pair.localInitialRotation = Quaternion.Inverse(pair.root.rotation) * pair.drivetrainModel.rotation;

            pair.initialScale = pair.springModel.localScale;
        }
    }

    void Update()
    {
        // === UPDATE DRIVETRAINS ===
        foreach (var pair in drivetrains)
        {
            Vector3 wheelLocalPos = pair.root.InverseTransformPoint(pair.wheelModel.position);

            Vector3 newLocalPos = pair.localInitialPosition;
            newLocalPos.y = wheelLocalPos.y + pair.yOffset;

            pair.drivetrainModel.position = pair.root.TransformPoint(newLocalPos);
            pair.drivetrainModel.rotation = pair.root.rotation * pair.localInitialRotation;
        }

        // === UPDATE SPRINGS ===
        foreach (var pair in springs)
        {
            // Get drivetrain's local Y relative to its root
            Vector3 drivetrainLocalPos = pair.root.InverseTransformPoint(pair.drivetrainModel.position);

            // Compute vertical displacement from initial local position
            float deltaY = drivetrainLocalPos.y - pair.localInitialPosition.y;

            // Position spring slightly above drivetrain
            Vector3 newLocalPos = drivetrainLocalPos;
            newLocalPos.y += pair.yOffset;
            pair.springModel.position = pair.root.TransformPoint(newLocalPos);

            // Keep base rotation
            pair.springModel.rotation = pair.root.rotation * pair.localInitialRotation;

            // Stretch along Y based on how much drivetrain moved
            Vector3 scale = pair.initialScale;
            scale.y = pair.initialScale.y + deltaY * -pair.stretchMultiplier;
            scale.y = Mathf.Max(scale.y, 0.1f); // prevent inverting or collapsing
            pair.springModel.localScale = scale;
        }
    }
}
