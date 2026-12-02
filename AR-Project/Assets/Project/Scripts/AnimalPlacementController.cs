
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


    [Header("Keyboard Movement Settings")]

    [SerializeField, Min(0.01f)]
    private float keyboardMoveSpeed = 0.5f;


    [Header("Scaling Settings")]

    [SerializeField, Min(0.01f)]
    private float minimumObjectScale = 0.05f;

    [SerializeField, Min(0.01f)]
    private float maximumObjectScale = 0.8f;

    [SerializeField, Min(0.01f)]
    private float keyboardScaleSpeed = 1f;

    [SerializeField, Min(0.0001f)]
    private float mouseScrollSensitivity = 0.001f;


    // Stores AR raycast results.
    private readonly List<ARRaycastHit> raycastHits =
        new List<ARRaycastHit>();


    // Reference to the currently placed animal.
    private GameObject placedAnimal;


    // Dragging state.
    private bool isDragging;
    private bool dragStartedWithTouch;

    private int activeTouchId = -1;


    // Pinch gesture state.
    private bool isPinching;

    private float initialPinchDistance;

    private Vector3 initialPinchScale;


    // Dragging offsets.
    private Vector3 dragPositionOffset;

    private Quaternion dragRotationOffset =
        Quaternion.identity;


    // Normal of the currently detected AR plane.
    private Vector3 currentPlaneNormal = Vector3.up;


    private void Awake()
    {
        // Find ARRaycastManager if not assigned manually.
        if (raycastManager == null)
        {
            raycastManager = GetComponent<ARRaycastManager>();
        }

        // Find the AR camera automatically.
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


    private void OnValidate()
    {
        // Keep maximum scale equal to or greater than minimum scale.
        maximumObjectScale = Mathf.Max(
            maximumObjectScale,
            minimumObjectScale
        );
    }


    private void Update()
    {
        if (raycastManager == null ||
            arCamera == null ||
            animalPrefab == null)
        {
            return;
        }

        // Pinch input has priority over single-finger input.
        bool pinchHandled = HandlePinchInput();

        if (!pinchHandled)
        {
            HandleTouchInput();
        }

        // Mouse controls.
        HandleMouseInput();
        HandleMouseScaleInput();

        // Keyboard controls.
        HandleKeyboardInput();
    }


    // --------------------------------------------------
    // TOUCH INPUT
    // --------------------------------------------------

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


    // --------------------------------------------------
    // PINCH TO ZOOM
    // --------------------------------------------------

    private bool HandlePinchInput()
    {
        if (Touchscreen.current == null)
        {
            isPinching = false;
            return false;
        }

        Vector2 firstTouchPosition = Vector2.zero;
        Vector2 secondTouchPosition = Vector2.zero;

        int firstTouchId = -1;
        int secondTouchId = -1;

        int activeTouchCount = 0;

        // Find the first two active touches.
        foreach (var touch in Touchscreen.current.touches)
        {
            if (!touch.press.isPressed)
            {
                continue;
            }

            if (activeTouchCount == 0)
            {
                firstTouchPosition = touch.position.ReadValue();
                firstTouchId = touch.touchId.ReadValue();
            }
            else if (activeTouchCount == 1)
            {
                secondTouchPosition = touch.position.ReadValue();
                secondTouchId = touch.touchId.ReadValue();
            }

            activeTouchCount++;
        }

        // Pinch requires exactly two or more active touches.
        if (activeTouchCount < 2)
        {
            if (isPinching)
            {
                isPinching = false;
                initialPinchDistance = 0f;

                Debug.Log("Pinch gesture finished.");
            }

            return false;
        }

        // Do not scale if no animal has been placed.
        if (placedAnimal == null)
        {
            isPinching = false;
            return true;
        }

        // Ignore gestures performed over UI elements.
        if (IsPointerOverUI(
                firstTouchPosition,
                true,
                firstTouchId) ||
            IsPointerOverUI(
                secondTouchPosition,
                true,
                secondTouchId))
        {
            isPinching = false;
            return true;
        }

        // Calculate the distance between two fingers.
        float currentDistance = Vector2.Distance(
            firstTouchPosition,
            secondTouchPosition
        );

        if (currentDistance < 0.001f)
        {
            return true;
        }

        // Initialize the gesture when it starts.
        if (!isPinching)
        {
            isPinching = true;

            // Stop dragging while using two fingers.
            isDragging = false;
            dragStartedWithTouch = false;
            activeTouchId = -1;

            initialPinchDistance = currentDistance;

            initialPinchScale =
                placedAnimal.transform.localScale;

            Debug.Log("Pinch gesture started.");

            return true;
        }

        if (initialPinchDistance <= 0f ||
            initialPinchScale.x <= 0f)
        {
            return true;
        }

        // Calculate how much the distance between fingers changed.
        float scaleMultiplier =
            currentDistance / initialPinchDistance;

        // Calculate the new scale using the original pinch scale.
        float targetScale =
            initialPinchScale.x * scaleMultiplier;

        // Limit the object size.
        targetScale = Mathf.Clamp(
            targetScale,
            minimumObjectScale,
            maximumObjectScale
        );

        // Preserve the original scale proportions.
        float finalMultiplier =
            targetScale / initialPinchScale.x;

        placedAnimal.transform.localScale =
            initialPinchScale * finalMultiplier;

        return true;
    }


    // --------------------------------------------------
    // MOUSE INPUT
    // --------------------------------------------------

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


    private void HandleMouseScaleInput()
    {
        if (Mouse.current == null ||
            placedAnimal == null ||
            isDragging)
        {
            return;
        }

        // Ignore scrolling over UI.
        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        float scrollDelta =
            Mouse.current.scroll.ReadValue().y;

        if (Mathf.Abs(scrollDelta) < 0.01f)
        {
            return;
        }

        // Convert mouse scroll movement into a scale multiplier.
        float scaleMultiplier = Mathf.Exp(
            scrollDelta * mouseScrollSensitivity
        );

        ApplyScaleMultiplier(scaleMultiplier);
    }


    // --------------------------------------------------
    // KEYBOARD INPUT
    // --------------------------------------------------

    private void HandleKeyboardInput()
    {
        if (placedAnimal == null ||
            Keyboard.current == null ||
            isDragging ||
            isPinching)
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

        // Move the animal relative to camera direction.
        if (movementInput.sqrMagnitude > 0.01f)
        {
            movementInput.Normalize();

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


        // Keyboard scaling.
        bool zoomIn =
            Keyboard.current.equalsKey.isPressed ||
            Keyboard.current.numpadPlusKey.isPressed;

        bool zoomOut =
            Keyboard.current.minusKey.isPressed ||
            Keyboard.current.numpadMinusKey.isPressed;

        // Prevent simultaneous zooming in both directions.
        if (zoomIn == zoomOut)
        {
            return;
        }

        float direction = zoomIn ? 1f : -1f;

        float scaleMultiplier = Mathf.Exp(
            direction *
            keyboardScaleSpeed *
            Time.deltaTime
        );

        ApplyScaleMultiplier(scaleMultiplier);
    }


    // --------------------------------------------------
    // SHARED SCALING LOGIC
    // --------------------------------------------------

    private void ApplyScaleMultiplier(float multiplier)
    {
        if (placedAnimal == null)
        {
            return;
        }

        Vector3 currentScale =
            placedAnimal.transform.localScale;

        if (currentScale.x <= 0.001f)
        {
            return;
        }

        float targetScale = Mathf.Clamp(
            currentScale.x * multiplier,
            minimumObjectScale,
            maximumObjectScale
        );

        float finalMultiplier =
            targetScale / currentScale.x;

        // Apply the same multiplier to every axis.
        placedAnimal.transform.localScale =
            currentScale * finalMultiplier;
    }


    // --------------------------------------------------
    // OBJECT INTERACTION
    // --------------------------------------------------

    private void BeginPointerInteraction(
        Vector2 screenPosition,
        bool isTouch,
        int touchId)
    {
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
        if (!TryGetPlanePose(
            screenPosition,
            out Pose hitPose))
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
            // Preserve tap-to-move functionality.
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

        if (!TryGetPlanePose(
            screenPosition,
            out Pose hitPose))
        {
            return;
        }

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
        isPinching = false;
    }
}
