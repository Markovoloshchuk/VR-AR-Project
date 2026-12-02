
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

    // This version allows placing only one animal.
    private bool hasPlacedAnimal;

    private void Awake()
    {
        // Try to find ARRaycastManager on this GameObject
        // if it was not assigned in the Inspector.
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
        // Do not create more than one animal.
        if (hasPlacedAnimal)
        {
            return;
        }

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

        if (!hasHit)
        {
            return;
        }

        // Get the position and rotation of the detected point.
        Pose hitPose = raycastHits[0].pose;

        // Create the animal at the detected position.
        Instantiate(
            animalPrefab,
            hitPose.position,
            hitPose.rotation
        );

        hasPlacedAnimal = true;

        Debug.Log("Animal successfully placed on the plane.");
    }
}
