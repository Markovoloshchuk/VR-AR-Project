
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class AnimalPlacementController : MonoBehaviour
{
    [Header("AR Components")]
    [SerializeField] private ARRaycastManager raycastManager;

    [Header("Animal Prefab")]
    [SerializeField] private GameObject animalPrefab;

    private readonly List<ARRaycastHit> raycastHits =
        new List<ARRaycastHit>();

    private GameObject placedAnimal;

    private void Awake()
    {
        if (raycastManager == null)
        {
            raycastManager = GetComponent<ARRaycastManager>();
        }

        if (raycastManager == null)
        {
            Debug.LogError("ARRaycastManager was not found.", this);
        }

        if (animalPrefab == null)
        {
            Debug.LogError("Animal Prefab has not been assigned.", this);
        }
    }

    private void Update()
    {
        if (raycastManager == null || animalPrefab == null)
            return;

        if (!TryGetPressPosition(out Vector2 screenPosition))
            return;

        bool hasHit = raycastManager.Raycast(
            screenPosition,
            raycastHits,
            TrackableType.PlaneWithinPolygon
        );

        if (!hasHit)
            return;

        Pose hitPose = raycastHits[0].pose;

        if (placedAnimal == null)
        {
            placedAnimal = Instantiate(
                animalPrefab,
                hitPose.position,
                hitPose.rotation
            );

            Debug.Log("Animal successfully placed on the plane.");
        }
        else
        {
            placedAnimal.transform.SetPositionAndRotation(
                hitPose.position,
                hitPose.rotation
            );

            Debug.Log("Animal successfully moved to a new position.");
        }
    }

    private bool TryGetPressPosition(out Vector2 position)
    {
        position = default;

        // Touchscreen input: Android and iOS.
        if (Touchscreen.current != null)
        {
            var touch = Touchscreen.current.primaryTouch;

            if (touch.press.wasPressedThisFrame)
            {
                int touchId = touch.touchId.ReadValue();

                if (EventSystem.current != null &&
                    EventSystem.current.IsPointerOverGameObject(touchId))
                {
                    return false;
                }

                position = touch.position.ReadValue();
                return true;
            }
        }

        // Mouse input: Unity Editor / XR Simulation.
        if (Mouse.current != null &&
            Mouse.current.leftButton.wasPressedThisFrame)
        {
            if (EventSystem.current != null &&
                EventSystem.current.IsPointerOverGameObject())
            {
                return false;
            }

            position = Mouse.current.position.ReadValue();
            return true;
        }

        return false;
    }
}
