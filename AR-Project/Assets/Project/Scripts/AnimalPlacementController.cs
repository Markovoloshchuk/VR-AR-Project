
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class AnimalPlacementController : MonoBehaviour
{
    [Header("AR Components")]

    [SerializeField]
    private ARRaycastManager raycastManager;

    [SerializeField]
    private Camera arCamera;


    [Header("Animal Prefab")]

    [SerializeField]
    private GameObject animalPrefab;


    [Header("Dragging Settings")]

    [SerializeField, Min(1f)]
    private float raycastDistance = 100f;


    [Header("Keyboard Settings")]

    [SerializeField, Min(0.01f)]
    private float keyboardMoveSpeed = 0.5f;


    // Stores AR raycast results.
    private readonly List<ARRaycastHit> raycastHits =
        new List<ARRaycastHit>();


    // Reference to the currently placed animal.
    private GameObject placedAnimal;


    // Dragging state.
    private bool isDragging;
    private bool dragStartedWithTouch;

    private int activeTouchId = -1;


    // Keeps the original position and rotation
    // relative to the AR plane while dragging.
    private Vector3 dragPositionOffset;

    private Quaternion dragRotationOffset =
        Quaternion.identity;


    // Normal of the currently detected AR plane.
    private Vector3 currentPlaneNormal = Vector3.up;


    private void Awake()
    {
        // Automatically find ARRaycastManager
        // if it was not assigned manually.
        if (raycastManager == null)
        {
            raycastManager = GetComponent<ARRaycastManager>();
        }


        // Automatically find the AR camera.
        if (arCamera == null)
        {
            arCamera = Camera.main;
        }


        if (raycastManager == null)
        {
            Debug.LogError(
                "ARRaycastManager was not found.",
                this
            );
        }


        if (arCamera == null)
        {
            Debug.LogError(
                "AR Camera was not found.",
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
        if (raycastManager == null ||
            arCamera == null ||
            animalPrefab == null)
        {
            return;
        }


        // Handle mobile touchscreen input.
        HandleTouchInput();


        // Handle mouse input in Unity Editor.
        HandleMouseInput();


        // Handle keyboard input in Unity Editor.
        HandleKeyboardInput();
    }


    private void HandleTouchInput()
    {
        if (Touchscreen.current == null)
        {
            return;
        }


        var touch = Touchscreen.current.primaryTouch;


        // Start interaction when the screen is touched.
        if (touch.press.wasPressedThisFrame)
        {
            BeginPointerInteraction(
                touch.position.ReadValue(),
                true,
                touch.touchId.ReadValue()
            );
        }


        // Move the animal while the finger is held.
        if (isDragging &&
            dragStartedWithTouch &&
            touch.press.isPressed &&
            touch.touchId.ReadValue() == activeTouchId)
        {
            MovePlacedAnimal(
                touch.position.ReadValue()
            );
        }


        // Stop dragging when the finger is released.
        if (isDragging &&
            dragStartedWithTouch &&
            touch.press.wasReleasedThisFrame)
        {
            EndDragging();
        }
    }


    private void HandleMouseInput()
    {
        if (Mouse.current == null)
        {
            return;
        }


        var mouse = Mouse.current;


        // Start interaction with the left mouse button.
        if (mouse.leftButton.wasPressedThisFrame)
        {
            BeginPointerInteraction(
                mouse.position.ReadValue(),
                false,
                -1
            );
        }


        // Move the animal while the mouse button is held.
        if (isDragging &&
            !dragStartedWithTouch &&
            mouse.leftButton.isPressed)
        {
            MovePlacedAnimal(
                mouse.position.ReadValue()
            );
        }


        // Stop dragging when the mouse button is released.
        if (isDragging &&
            !dragStartedWithTouch &&
            mouse.leftButton.wasReleasedThisFrame)
        {
            EndDragging();
        }
    }


    private void HandleKeyboardInput()
    {
        if (placedAnimal == null ||
            Keyboard.current == null ||
            isDragging)
        {
            return;
        }


        Vector2 movementInput = Vector2.zero;


        // Forward and backward movement.
        if (Keyboard.current.wKey.isPressed ||
            Keyboard.current.upArrowKey.isPressed)
        {
            movementInput.y += 1f;
        }

        if (Keyboard.current.sKey.isPressed ||
            Keyboard.current.downArrowKey.isPressed)
        {
            movementInput.y -= 1f;
        }


        // Left and right movement.
        if (Keyboard.current.aKey.isPressed ||
            Keyboard.current.leftArrowKey.isPressed)
        {
            movementInput.x -= 1f;
        }

        if (Keyboard.current.dKey.isPressed ||
            Keyboard.current.rightArrowKey.isPressed)
        {
            movementInput.x += 1f;
        }


        if (movementInput.sqrMagnitude < 0.01f)
        {
            return;
        }


        movementInput.Normalize();


        // Calculate movement relative to camera direction
        // and project it onto the detected AR plane.
        Vector3 cameraForward = Vector3.ProjectOnPlane(
            arCamera.transform.forward,
            currentPlaneNormal
        ).normalized;


        Vector3 cameraRight = Vector3.ProjectOnPlane(
            arCamera.transform.right,
            currentPlaneNormal
        ).normalized;


        Vector3 movementDirection =
            cameraRight * movementInput.x +
            cameraForward * movementInput.y;


        placedAnimal.transform.position +=
            movementDirection *
            keyboardMoveSpeed *
            Time.deltaTime;
    }


    private void BeginPointerInteraction(
        Vector2 screenPosition,
        bool isTouch,
        int touchId)
    {
        // Ignore interactions with UI elements.
        if (IsPointerOverUI(screenPosition, isTouch, touchId))
        {
            return;
        }


        // Check whether the user pressed the animal itself.
        if (placedAnimal != null &&
            IsPointerOverPlacedAnimal(screenPosition))
        {
            isDragging = true;
            dragStartedWithTouch = isTouch;
            activeTouchId = touchId;


            dragPositionOffset = Vector3.zero;
            dragRotationOffset = Quaternion.identity;


            // Preserve the original offset relative to the plane.
            if (TryGetPlanePose(
                screenPosition,
                out Pose startPose))
            {
                dragPositionOffset =
                    placedAnimal.transform.position -
                    startPose.position;

                dragRotationOffset =
                    Quaternion.Inverse(startPose.rotation) *
                    placedAnimal.transform.rotation;
            }


            Debug.Log("Animal dragging started.");

            return;
        }


        // Otherwise, try to find an AR plane.
        if (!TryGetPlanePose(screenPosition, out Pose hitPose))
        {
            return;
        }


        if (placedAnimal == null)
        {
            // Create the animal on the first plane tap.
            placedAnimal = Instantiate(
                animalPrefab,
                hitPose.position,
                hitPose.rotation
            );


            Debug.Log("Animal successfully placed.");
        }
        else
        {
            // Preserve the previous tap-to-move functionality.
            placedAnimal.transform.SetPositionAndRotation(
                hitPose.position,
                hitPose.rotation
            );


            Debug.Log("Animal moved to a new position.");
        }
    }


    private void MovePlacedAnimal(Vector2 screenPosition)
    {
        if (!isDragging || placedAnimal == null)
        {
            return;
        }


        // Find the AR plane under the current pointer position.
        if (!TryGetPlanePose(
            screenPosition,
            out Pose hitPose))
        {
            return;
        }


        // Update the animal position and rotation.
        placedAnimal.transform.SetPositionAndRotation(
            hitPose.position + dragPositionOffset,
            hitPose.rotation * dragRotationOffset
        );
    }


    private bool IsPointerOverPlacedAnimal(Vector2 screenPosition)
    {
        Ray ray = arCamera.ScreenPointToRay(screenPosition);


        if (!Physics.Raycast(
            ray,
            out RaycastHit hit,
            raycastDistance))
        {
            return false;
        }


        Transform hitTransform = hit.transform;


        // The collider can be attached either to the root
        // object or to one of its child objects.
        return hitTransform == placedAnimal.transform ||
               hitTransform.IsChildOf(placedAnimal.transform);
    }


    private bool IsPointerOverUI(
        Vector2 screenPosition,
        bool isTouch,
        int touchId)
    {
        if (EventSystem.current == null)
        {
            return false;
        }


        if (isTouch)
        {
            return EventSystem.current.IsPointerOverGameObject(
                touchId
            );
        }


        return EventSystem.current.IsPointerOverGameObject();
    }


    private bool TryGetPlanePose(
        Vector2 screenPosition,
        out Pose pose)
    {
        pose = default;


        bool hasHit = raycastManager.Raycast(
            screenPosition,
            raycastHits,
            TrackableType.PlaneWithinPolygon
        );


        if (!hasHit || raycastHits.Count == 0)
        {
            return false;
        }


        pose = raycastHits[0].pose;


        // Save the detected plane orientation
        // for keyboard movement.
        currentPlaneNormal =
            pose.rotation * Vector3.up;


        return true;
    }


    private void EndDragging()
    {
        isDragging = false;
        dragStartedWithTouch = false;
        activeTouchId = -1;


        Debug.Log("Animal dragging finished.");
    }


    private void OnDisable()
    {
        EndDragging();
    }
}
