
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

    [Header("Rotation Settings")]
    [SerializeField, Min(0.01f)] private float pointerRotationSensitivity = 0.2f;
    [SerializeField, Min(1f)] private float keyboardRotationSpeed = 90f;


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
    private Vector2 previousPinchCenter;

    private bool isMouseRotating;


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
        if (raycastManager == null || arCamera == null || animalPrefab == null)
            return;

        bool pinchHandled = HandlePinchInput();
        if (!pinchHandled)
            HandleTouchInput();

        HandleMouseInput();
        HandleMouseRotationInput();
        HandleMouseScaleInput();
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
            previousPinchCenter = Vector2.zero;
            return false;
        }

        Vector2 firstTouchPosition = Vector2.zero;
        Vector2 secondTouchPosition = Vector2.zero;
        int firstTouchId = -1;
        int secondTouchId = -1;
        int activeTouchCount = 0;

        foreach (var touch in Touchscreen.current.touches)
        {
            if (!touch.press.isPressed)
                continue;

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

        if (activeTouchCount < 2)
        {
            if (isPinching)
            {
                Debug.Log("Two-finger gesture finished.");
            }

            isPinching = false;
            initialPinchDistance = 0f;
            previousPinchCenter = Vector2.zero;

            return false;
        }

        if (placedAnimal == null)
        {
            isPinching = false;
            return true;
        }

        if (IsPointerOverUI(firstTouchPosition, true, firstTouchId) ||
            IsPointerOverUI(secondTouchPosition, true, secondTouchId))
        {
            isPinching = false;
            return true;
        }

        float currentDistance = Vector2.Distance(
            firstTouchPosition,
            secondTouchPosition);

        if (currentDistance < 0.001f)
            return true;

        Vector2 currentPinchCenter =
            (firstTouchPosition + secondTouchPosition) * 0.5f;

        if (!isPinching)
        {
            isPinching = true;

            isDragging = false;
            dragStartedWithTouch = false;
            activeTouchId = -1;

            initialPinchDistance = currentDistance;
            initialPinchScale = placedAnimal.transform.localScale;
            previousPinchCenter = currentPinchCenter;

            Debug.Log("Two-finger gesture started.");

            return true;
        }

        if (initialPinchDistance <= 0f || initialPinchScale.x <= 0f)
            return true;

        // Масштабування залежно від відстані між пальцями.
        float scaleMultiplier = currentDistance / initialPinchDistance;

        float targetScale = initialPinchScale.x * scaleMultiplier;

        targetScale = Mathf.Clamp(
            targetScale,
            minimumObjectScale,
            maximumObjectScale);

        float finalMultiplier = targetScale / initialPinchScale.x;

        placedAnimal.transform.localScale =
            initialPinchScale * finalMultiplier;

        // Обертання залежно від переміщення центру між пальцями.
        Vector2 centerDelta = currentPinchCenter - previousPinchCenter;

        RotateFromPointerDelta(centerDelta);

        previousPinchCenter = currentPinchCenter;

        return true;
    }

    private void HandleMouseRotationInput()
    {
        if (Mouse.current == null)
        {
            isMouseRotating = false;
            return;
        }

        var mouse = Mouse.current;

        // Завершення обертання після відпускання правої кнопки.
        if (mouse.rightButton.wasReleasedThisFrame && isMouseRotating)
        {
            isMouseRotating = false;
            Debug.Log("Animal rotation finished.");
        }

        if (placedAnimal == null || isDragging || isPinching)
            return;

        // Початок обертання, якщо курсор знаходиться над конем.
        if (mouse.rightButton.wasPressedThisFrame)
        {
            Vector2 screenPosition = mouse.position.ReadValue();

            if (!IsPointerOverUI(screenPosition, false, -1) &&
                IsPointerOverPlacedAnimal(screenPosition))
            {
                isMouseRotating = true;
                Debug.Log("Animal rotation started.");
            }
        }

        // Обертання відповідно до переміщення миші.
        if (isMouseRotating && mouse.rightButton.isPressed)
        {
            Vector2 mouseDelta = mouse.delta.ReadValue();

            RotateFromPointerDelta(mouseDelta);
        }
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
            placedAnimal == null)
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
            isPinching ||
            isMouseRotating)
            return;

        Vector2 movementInput = Vector2.zero;

        // Переміщення об'єкта.
        if (Keyboard.current.wKey.isPressed ||
            Keyboard.current.upArrowKey.isPressed)
            movementInput.y += 1f;

        if (Keyboard.current.sKey.isPressed ||
            Keyboard.current.downArrowKey.isPressed)
            movementInput.y -= 1f;

        if (Keyboard.current.aKey.isPressed ||
            Keyboard.current.leftArrowKey.isPressed)
            movementInput.x -= 1f;

        if (Keyboard.current.dKey.isPressed ||
            Keyboard.current.rightArrowKey.isPressed)
            movementInput.x += 1f;

        if (movementInput.sqrMagnitude > 0.01f)
        {
            movementInput.Normalize();

            Vector3 cameraForward = Vector3.ProjectOnPlane(
                arCamera.transform.forward,
                currentPlaneNormal).normalized;

            Vector3 cameraRight = Vector3.ProjectOnPlane(
                arCamera.transform.right,
                currentPlaneNormal).normalized;

            Vector3 movementDirection =
                cameraRight * movementInput.x +
                cameraForward * movementInput.y;

            placedAnimal.transform.position +=
                movementDirection * keyboardMoveSpeed * Time.deltaTime;
        }

        // Обертання навколо вертикальної осі.
        float verticalRotationInput = 0f;

        if (Keyboard.current.zKey.isPressed)
            verticalRotationInput -= 1f;

        if (Keyboard.current.xKey.isPressed)
            verticalRotationInput += 1f;

        // Обертання навколо горизонтальної осі.
        float horizontalRotationInput = 0f;

        if (Keyboard.current.rKey.isPressed)
            horizontalRotationInput += 1f;

        if (Keyboard.current.fKey.isPressed)
            horizontalRotationInput -= 1f;

        if (verticalRotationInput != 0f ||
            horizontalRotationInput != 0f)
        {
            float rotationAmount =
                keyboardRotationSpeed * Time.deltaTime;

            ApplyRotation(
                verticalRotationInput * rotationAmount,
                horizontalRotationInput * rotationAmount);
        }

        // Масштабування клавіатурою.
        bool zoomIn = Keyboard.current.equalsKey.isPressed ||
                    Keyboard.current.numpadPlusKey.isPressed;

        bool zoomOut = Keyboard.current.minusKey.isPressed ||
                    Keyboard.current.numpadMinusKey.isPressed;

        if (zoomIn == zoomOut)
            return;

        float direction = zoomIn ? 1f : -1f;

        float scaleMultiplier = Mathf.Exp(
            direction * keyboardScaleSpeed * Time.deltaTime);

        ApplyScaleMultiplier(scaleMultiplier);
    }

    // --------------------------------------------------
    // SHARED SCALING LOGIC
    // --------------------------------------------------

    private void RotateFromPointerDelta(Vector2 pointerDelta)
    {
        if (placedAnimal == null)
            return;

        if (pointerDelta.sqrMagnitude < 0.0001f)
            return;

        float verticalRotation =
            pointerDelta.x * pointerRotationSensitivity;

        float horizontalRotation =
            -pointerDelta.y * pointerRotationSensitivity;

        ApplyRotation(verticalRotation, horizontalRotation);
    }

    private void ApplyRotation(
        float verticalRotationDegrees,
        float horizontalRotationDegrees)
    {
        if (placedAnimal == null || arCamera == null)
            return;

        // Вертикальна вісь світу Y.
        Vector3 verticalAxis = Vector3.up;

        // Горизонтальна вісь визначається напрямком камери,
        // спроєктованим на горизонтальну площину.
        Vector3 horizontalAxis = Vector3.ProjectOnPlane(
            arCamera.transform.right,
            Vector3.up);

        if (horizontalAxis.sqrMagnitude < 0.001f)
        {
            horizontalAxis = Vector3.ProjectOnPlane(
                arCamera.transform.forward,
                Vector3.up);
        }

        if (horizontalAxis.sqrMagnitude < 0.001f)
            horizontalAxis = Vector3.right;

        horizontalAxis.Normalize();

        // Обертання навколо вертикальної осі.
        placedAnimal.transform.Rotate(
            verticalAxis,
            verticalRotationDegrees,
            Space.World);

        // Обертання навколо горизонтальної осі.
        placedAnimal.transform.Rotate(
            horizontalAxis,
            horizontalRotationDegrees,
            Space.World);
    }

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
        isMouseRotating = false;

        previousPinchCenter = Vector2.zero;
    }
}
