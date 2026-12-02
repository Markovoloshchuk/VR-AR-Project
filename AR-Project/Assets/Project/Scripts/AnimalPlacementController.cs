
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class AnimalPlacementController : MonoBehaviour
{
    [Header("AR Components")]
    [SerializeField] private ARRaycastManager raycastManager;

    [Header("Animal Prefab")]
    [SerializeField] private GameObject animalPrefab;

    // Reusable collection for AR raycast results.
    private readonly List<ARRaycastHit> raycastHits =
        new List<ARRaycastHit>();

    // Reference to the animal already placed in the scene.
    private GameObject placedAnimal;

    private void Awake()
    {
        // Find ARRaycastManager automatically if it was not
        // assigned in the Inspector.
        if (raycastManager == null)
        {
            raycastManager = GetComponent<ARRaycastManager>();
        }

        if (raycastManager == null)
        {
            Debug.LogError(
                "ARRaycastManager was not found on XR Origin.",
                this
            );
        }

        if (animalPrefab == null)
        {
            Debug.LogError(
                "Animal Prefab has not been assigned.",
                this
            );
        }
    }

    private void Update()
    {
        // Make sure all required references are available.
        if (raycastManager == null || animalPrefab == null)
        {
            return;
        }

        // Check whether a touchscreen is available.
        if (Touchscreen.current == null)
        {
            return;
        }

        var primaryTouch = Touchscreen.current.primaryTouch;

        // React only to a new touch.
        if (!primaryTouch.press.wasPressedThisFrame)
        {
            return;
        }

        // Get the screen coordinates of the touch.
        Vector2 touchPosition =
            primaryTouch.position.ReadValue();

        // Check whether the touch hits a detected plane.
        bool hasHit = raycastManager.Raycast(
            touchPosition,
            raycastHits,
            TrackableType.PlaneWithinPolygon
        );

        // Ignore touches that do not hit a detected plane.
        if (!hasHit)
        {
            return;
        }

        // Get the position and rotation of the detected point.
        Pose hitPose = raycastHits[0].pose;

        if (placedAnimal == null)
        {
            // First placement: create the animal.
            placedAnimal = Instantiate(
                animalPrefab,
                hitPose.position,
                hitPose.rotation
            );

            Debug.Log("Animal successfully placed on the plane.");
        }
        else
        {
            // Subsequent placements: move the existing animal.
            placedAnimal.transform.SetPositionAndRotation(
                hitPose.position,
                hitPose.rotation
            );

            Debug.Log("Animal successfully moved to a new position.");
        }
    }
}
