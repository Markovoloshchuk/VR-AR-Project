
using UnityEngine;

[DisallowMultipleComponent]
[RequireComponent(typeof(AnimalPlacementController))]
public sealed class CameraFollowController : MonoBehaviour
{
    [Header("Camera Following Settings")]
    [SerializeField] private bool followEnabled = false;

    [Tooltip("Position relative to the AR camera: X = right, Y = up, Z = forward.")]
    [SerializeField] private Vector3 cameraLocalOffset =
        new Vector3(0f, -0.5f, 2f);

    [Tooltip("If enabled, the animal will also copy the camera rotation.")]
    [SerializeField] private bool matchCameraRotation = false;

    private AnimalPlacementController placementController;

    private void Awake()
    {
        placementController =
            GetComponent<AnimalPlacementController>();

        if (placementController == null)
        {
            Debug.LogError(
                "AnimalPlacementController was not found.",
                this);

            enabled = false;
        }
    }

    private void LateUpdate()
    {
        if (!followEnabled || placementController == null)
            return;

        Transform arCamera =
            placementController.ARCameraTransform;

        Transform animal =
            placementController.PlacedAnimalTransform;

        if (arCamera == null || animal == null)
            return;

        // Keep the animal at a fixed offset from the AR camera.
        animal.position =
            arCamera.TransformPoint(cameraLocalOffset);

        // Optionally synchronize the animal rotation with the camera.
        if (matchCameraRotation)
            animal.rotation = arCamera.rotation;
    }

    public void ToggleFollowing()
    {
        followEnabled = !followEnabled;

        Debug.Log(
            "Camera following: " +
            (followEnabled ? "ENABLED" : "DISABLED"),
            this);
    }

    public void SetFollowing(bool enabledState)
    {
        followEnabled = enabledState;

        Debug.Log(
            "Camera following: " +
            (followEnabled ? "ENABLED" : "DISABLED"),
            this);
    }
}
