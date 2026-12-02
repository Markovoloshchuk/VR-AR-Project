
using System.Collections;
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
    [SerializeField] private Camera arCamera;

    [Header("Animal Prefab")]
    [SerializeField] private GameObject animalPrefab;

    [Header("Dragging Settings")]
    [SerializeField, Min(1f)] private float raycastDistance = 100f;

    [Header("Keyboard Movement Settings")]
    [SerializeField, Min(0.01f)] private float keyboardMoveSpeed = 0.5f;

    [Header("Scaling Settings")]
    [SerializeField, Min(0.01f)] private float minimumObjectScale = 0.05f;
    [SerializeField, Min(0.01f)] private float maximumObjectScale = 0.8f;
    [SerializeField, Min(0.01f)] private float keyboardScaleSpeed = 1f;
    [SerializeField, Min(0.0001f)] private float mouseScrollSensitivity = 0.001f;

    [Header("Rotation Settings")]
    [SerializeField, Min(0.01f)] private float pointerRotationSensitivity = 0.2f;
    [SerializeField, Min(1f)] private float keyboardRotationSpeed = 90f;

    [Header("Double Tap Settings")]
    [SerializeField, Min(0.1f)] private float doubleTapTime = 0.35f;
    [SerializeField, Min(1f)] private float doubleTapDistance = 80f;

    [Header("Appearance Settings")]
    [SerializeField] private Texture2D[] appearanceTextures = new Texture2D[3];

    [Header("Triple Tap Animation")]
    [SerializeField, Min(0.1f)] private float animationDuration = 1.2f;
    [SerializeField, Min(0f)] private float animationJumpHeight = 0.3f;
    [SerializeField, Min(0f)] private float animationSwayAngle = 8f;

    private readonly List<ARRaycastHit> raycastHits =
        new List<ARRaycastHit>();

    private readonly List<Material> runtimeAnimalMaterials =
        new List<Material>();

    private GameObject placedAnimal;

    public Transform PlacedAnimalTransform =>
        placedAnimal != null ? placedAnimal.transform : null;

    public Transform ARCameraTransform =>
        arCamera != null ? arCamera.transform : null;

    private bool isDragging;
    private bool dragStartedWithTouch;
    private int activeTouchId = -1;

    private bool isPinching;
    private float initialPinchDistance;
    private Vector3 initialPinchScale;
    private Vector2 previousPinchCenter;

    private Vector3 dragPositionOffset;
    private Quaternion dragRotationOffset = Quaternion.identity;
    private Vector3 currentPlaneNormal = Vector3.up;

    // Double/triple tap state.
    private int tapSequenceCount;
    private float lastTapTime = -1f;
    private Vector2 lastTapPosition;

    // Appearance state.
    private int currentAppearanceIndex = -1;

    // Animation state.
    private Transform animationTarget;
    private Vector3 animationTargetStartPosition;
    private Quaternion animationTargetStartRotation;
    private Coroutine animationCoroutine;

    private static readonly string[] MainTexturePropertyCandidates =
    {
        "_MainTex",
        "_BaseMap",
        "_BaseColorMap",
        "_BaseColorTexture",
        "_AlbedoMap",
        "_AlbedoTex",
        "_DiffuseMap",
        "_DiffuseTex",
        "_ColorMap",
        "_ColorTex",
        "_BaseColorTex",
        "_MainTexture"
    };

    private void Awake()
    {
        if (raycastManager == null)
            raycastManager = GetComponent<ARRaycastManager>();

        if (arCamera == null)
            arCamera = Camera.main;

        if (raycastManager == null)
            Debug.LogError("ARRaycastManager was not found.", this);

        if (arCamera == null)
            Debug.LogError("AR Camera was not found.", this);

        if (animalPrefab == null)
            Debug.LogError("Animal Prefab has not been assigned.", this);

        if (!HasAnyAppearanceTexture())
        {
            Debug.LogWarning(
                "No appearance textures have been assigned. " +
                "Fill the Appearance Textures array in the Inspector.",
                this);
        }
    }

    private void OnValidate()
    {
        maximumObjectScale = Mathf.Max(
            maximumObjectScale,
            minimumObjectScale);
    }

    private void Update()
    {
        if (raycastManager == null ||
            arCamera == null ||
            animalPrefab == null)
        {
            return;
        }

        ProcessPendingTapSequence();

        bool pinchHandled = HandlePinchInput();

        if (!pinchHandled)
            HandleTouchInput();

        HandleMouseInput();
        HandleMouseScaleInput();
        HandleKeyboardInput();
    }

    // --------------------------------------------------
    // TOUCH INPUT
    // --------------------------------------------------

    private void HandleTouchInput()
    {
        if (Touchscreen.current == null)
            return;

        var touch = Touchscreen.current.primaryTouch;

        if (touch.press.wasPressedThisFrame)
        {
            BeginPointerInteraction(
                touch.position.ReadValue(),
                true,
                touch.touchId.ReadValue());
        }

        if (isDragging &&
            dragStartedWithTouch &&
            touch.press.isPressed &&
            touch.touchId.ReadValue() == activeTouchId)
        {
            MovePlacedAnimal(touch.position.ReadValue());
        }

        if (isDragging &&
            dragStartedWithTouch &&
            touch.press.wasReleasedThisFrame)
        {
            EndDragging();
        }
    }

    // --------------------------------------------------
    // PINCH AND TWO-FINGER ROTATION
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
                Debug.Log("Two-finger gesture finished.");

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

        if (initialPinchDistance <= 0f ||
            initialPinchScale.x <= 0f)
        {
            return true;
        }

        // Scaling.
        float scaleMultiplier =
            currentDistance / initialPinchDistance;

        float targetScale =
            initialPinchScale.x * scaleMultiplier;

        targetScale = Mathf.Clamp(
            targetScale,
            minimumObjectScale,
            maximumObjectScale);

        float finalMultiplier =
            targetScale / initialPinchScale.x;

        placedAnimal.transform.localScale =
            initialPinchScale * finalMultiplier;

        // Rotation.
        Vector2 centerDelta =
            currentPinchCenter - previousPinchCenter;

        RotateFromPointerDelta(centerDelta);

        previousPinchCenter = currentPinchCenter;

        return true;
    }

    // --------------------------------------------------
    // MOUSE INPUT: LEFT-CLICK DRAGGING
    // --------------------------------------------------

    private void HandleMouseInput()
    {
        if (Mouse.current == null)
            return;

        var mouse = Mouse.current;

        if (mouse.leftButton.wasPressedThisFrame)
        {
            BeginPointerInteraction(
                mouse.position.ReadValue(),
                false,
                -1);
        }

        if (isDragging &&
            !dragStartedWithTouch &&
            mouse.leftButton.isPressed)
        {
            MovePlacedAnimal(mouse.position.ReadValue());
        }

        if (isDragging &&
            !dragStartedWithTouch &&
            mouse.leftButton.wasReleasedThisFrame)
        {
            EndDragging();
        }
    }

    // --------------------------------------------------
    // MOUSE SCALING
    // --------------------------------------------------

    private void HandleMouseScaleInput()
    {
        if (Mouse.current == null ||
            placedAnimal == null ||
            isDragging)
        {
            return;
        }

        if (EventSystem.current != null &&
            EventSystem.current.IsPointerOverGameObject())
        {
            return;
        }

        float scrollDelta =
            Mouse.current.scroll.ReadValue().y;

        if (Mathf.Abs(scrollDelta) < 0.01f)
            return;

        float scaleMultiplier = Mathf.Exp(
            scrollDelta * mouseScrollSensitivity);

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

        // Movement.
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

        // Vertical-axis rotation: Z / X.
        float verticalRotationInput = 0f;

        if (Keyboard.current.zKey.isPressed)
            verticalRotationInput -= 1f;

        if (Keyboard.current.xKey.isPressed)
            verticalRotationInput += 1f;

        // Horizontal-axis rotation: R / F.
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

        // Scaling: + / -.
        bool zoomIn =
            Keyboard.current.equalsKey.isPressed ||
            Keyboard.current.numpadPlusKey.isPressed;

        bool zoomOut =
            Keyboard.current.minusKey.isPressed ||
            Keyboard.current.numpadMinusKey.isPressed;

        if (zoomIn == zoomOut)
            return;

        float direction = zoomIn ? 1f : -1f;

        float scaleMultiplier = Mathf.Exp(
            direction * keyboardScaleSpeed * Time.deltaTime);

        ApplyScaleMultiplier(scaleMultiplier);
    }

    // --------------------------------------------------
    // ROTATION HELPERS
    // --------------------------------------------------

    private void RotateFromPointerDelta(Vector2 pointerDelta)
    {
        if (placedAnimal == null ||
            pointerDelta.sqrMagnitude < 0.0001f)
        {
            return;
        }

        float verticalRotation =
            pointerDelta.x * pointerRotationSensitivity;

        float horizontalRotation =
            -pointerDelta.y * pointerRotationSensitivity;

        ApplyRotation(
            verticalRotation,
            horizontalRotation);
    }

    private void ApplyRotation(
        float verticalRotationDegrees,
        float horizontalRotationDegrees)
    {
        if (placedAnimal == null || arCamera == null)
            return;

        Vector3 verticalAxis = Vector3.up;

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

        placedAnimal.transform.Rotate(
            verticalAxis,
            verticalRotationDegrees,
            Space.World);

        placedAnimal.transform.Rotate(
            horizontalAxis,
            horizontalRotationDegrees,
            Space.World);
    }

    // --------------------------------------------------
    // SCALING HELPER
    // --------------------------------------------------

    private void ApplyScaleMultiplier(float multiplier)
    {
        if (placedAnimal == null)
            return;

        Vector3 currentScale =
            placedAnimal.transform.localScale;

        if (currentScale.x <= 0.001f)
            return;

        float targetScale = Mathf.Clamp(
            currentScale.x * multiplier,
            minimumObjectScale,
            maximumObjectScale);

        float finalMultiplier =
            targetScale / currentScale.x;

        placedAnimal.transform.localScale =
            currentScale * finalMultiplier;
    }

    // --------------------------------------------------
    // OBJECT PLACEMENT AND DRAGGING
    // --------------------------------------------------

    private void BeginPointerInteraction(
        Vector2 screenPosition,
        bool isTouch,
        int touchId)
    {
        if (IsPointerOverUI(screenPosition, isTouch, touchId))
            return;

        if (placedAnimal != null &&
            IsPointerOverPlacedAnimal(screenPosition))
        {
            RegisterObjectTap(screenPosition);

            isDragging = true;
            dragStartedWithTouch = isTouch;
            activeTouchId = touchId;

            dragPositionOffset = Vector3.zero;
            dragRotationOffset = Quaternion.identity;

            if (TryGetPlanePose(screenPosition, out Pose startPose))
            {
                dragPositionOffset =
                    placedAnimal.transform.position - startPose.position;

                dragRotationOffset =
                    Quaternion.Inverse(startPose.rotation) *
                    placedAnimal.transform.rotation;
            }

            Debug.Log("Animal dragging started.");
            return;
        }

        if (!TryGetPlanePose(screenPosition, out Pose hitPose))
            return;

        if (placedAnimal == null)
        {
            placedAnimal = Instantiate(
                animalPrefab,
                hitPose.position,
                hitPose.rotation);

            PrepareAnimalMaterials();
            PrepareAnimationTarget();

            Debug.Log("Animal successfully placed.");
        }
        else
        {
            placedAnimal.transform.SetPositionAndRotation(
                hitPose.position,
                hitPose.rotation);
        }

        ResetTapSequence();
    }

    private void MovePlacedAnimal(Vector2 screenPosition)
    {
        if (!isDragging || placedAnimal == null)
            return;

        if (!TryGetPlanePose(screenPosition, out Pose hitPose))
            return;

        placedAnimal.transform.SetPositionAndRotation(
            hitPose.position + dragPositionOffset,
            hitPose.rotation * dragRotationOffset);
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

    // --------------------------------------------------
    // DOUBLE AND TRIPLE TAP DETECTION
    // --------------------------------------------------

    private void RegisterObjectTap(Vector2 screenPosition)
    {
        float currentTime = Time.unscaledTime;

        bool continuesSequence =
            tapSequenceCount > 0 &&
            currentTime - lastTapTime <= doubleTapTime &&
            Vector2.Distance(
                screenPosition,
                lastTapPosition) <= doubleTapDistance;

        if (!continuesSequence)
            tapSequenceCount = 0;

        tapSequenceCount++;

        lastTapTime = currentTime;
        lastTapPosition = screenPosition;

        if (tapSequenceCount >= 3)
        {
            ResetTapSequence();

            Debug.Log("Triple tap detected. Starting animal animation.");

            StartAnimalAnimation();
        }
        else if (tapSequenceCount == 2)
        {
            Debug.Log(
                "Second tap detected. Waiting briefly for a possible third tap.");
        }
    }

    private void ProcessPendingTapSequence()
    {
        if (tapSequenceCount == 0)
            return;

        if (Time.unscaledTime - lastTapTime <= doubleTapTime)
            return;

        if (tapSequenceCount == 2)
        {
            ChangeAnimalAppearance();

            Debug.Log("Double tap confirmed. Appearance changed.");
        }

        ResetTapSequence();
    }

    private void ResetTapSequence()
    {
        tapSequenceCount = 0;
        lastTapTime = -1f;
        lastTapPosition = Vector2.zero;
    }

    // --------------------------------------------------
    // ANIMATION TARGET SETUP
    // --------------------------------------------------

    private void PrepareAnimationTarget()
    {
        if (placedAnimal == null)
            return;

        Renderer modelRenderer =
            placedAnimal.GetComponentInChildren<Renderer>(true);

        if (modelRenderer != null)
            animationTarget = modelRenderer.transform;
        else
            animationTarget = placedAnimal.transform;

        animationTargetStartPosition =
            animationTarget.localPosition;

        animationTargetStartRotation =
            animationTarget.localRotation;

        Debug.Log(
            "Animation target prepared: " +
            animationTarget.name + ".");
    }

    // --------------------------------------------------
    // TRIPLE TAP ANIMATION
    // --------------------------------------------------

    private void StartAnimalAnimation()
    {
        if (placedAnimal == null)
            return;

        if (animationTarget == null)
            PrepareAnimationTarget();

        if (animationTarget == null)
        {
            Debug.LogWarning(
                "Could not find a Transform for animal animation.",
                this);

            return;
        }

        StopAnimalAnimation();

        animationCoroutine = StartCoroutine(PlayAnimalAnimation());
    }

    private IEnumerator PlayAnimalAnimation()
    {
        if (animationTarget == null)
            yield break;

        float elapsedTime = 0f;

        while (elapsedTime < animationDuration)
        {
            if (animationTarget == null)
                break;

            float normalizedTime =
                Mathf.Clamp01(elapsedTime / animationDuration);

            // Two small jumps during the animation.
            float jumpAmount = Mathf.Abs(
                Mathf.Sin(normalizedTime * Mathf.PI * 2f));

            // One complete turn around the model's vertical axis.
            float rotationProgress =
                Mathf.SmoothStep(0f, 1f, normalizedTime);

            float yawAngle = 360f * rotationProgress;

            // A slight playful sway while jumping.
            float swayAngle =
                Mathf.Sin(normalizedTime * Mathf.PI * 4f) *
                animationSwayAngle;

            animationTarget.localPosition =
                animationTargetStartPosition +
                Vector3.up * (jumpAmount * animationJumpHeight);

            animationTarget.localRotation =
                animationTargetStartRotation *
                Quaternion.Euler(0f, yawAngle, swayAngle);

            elapsedTime += Time.deltaTime;

            yield return null;
        }

        RestoreAnimationTargetPose();

        animationCoroutine = null;

        Debug.Log("Animal animation finished.");
    }

    private void RestoreAnimationTargetPose()
    {
        if (animationTarget == null)
            return;

        animationTarget.localPosition =
            animationTargetStartPosition;

        animationTarget.localRotation =
            animationTargetStartRotation;
    }

    private void StopAnimalAnimation()
    {
        if (animationCoroutine != null)
        {
            StopCoroutine(animationCoroutine);
            animationCoroutine = null;
        }

        RestoreAnimationTargetPose();
    }

    // --------------------------------------------------
    // RUNTIME MATERIAL PREPARATION
    // --------------------------------------------------

    private void PrepareAnimalMaterials()
    {
        ReleaseRuntimeMaterials();

        if (placedAnimal == null)
            return;

        Renderer[] renderers =
            placedAnimal.GetComponentsInChildren<Renderer>(true);

        if (renderers.Length == 0)
        {
            Debug.LogWarning(
                "No Renderer components were found in the animal Prefab.",
                placedAnimal);

            return;
        }

        foreach (Renderer targetRenderer in renderers)
        {
            targetRenderer.SetPropertyBlock(null);

            Material[] materials = targetRenderer.materials;

            for (int i = 0; i < materials.Length; i++)
            {
                targetRenderer.SetPropertyBlock(null, i);

                Material targetMaterial = materials[i];

                if (targetMaterial == null)
                    continue;

                if (!runtimeAnimalMaterials.Contains(targetMaterial))
                {
                    runtimeAnimalMaterials.Add(targetMaterial);

                    Debug.Log(
                        "Found animal material: " +
                        targetMaterial.name +
                        ". Shader: " +
                        targetMaterial.shader.name,
                        targetMaterial);
                }
            }
        }

        Debug.Log(
            "Animal runtime materials prepared. Material count: " +
            runtimeAnimalMaterials.Count + ".");
    }

    // --------------------------------------------------
    // TEXTURE PROPERTY DETECTION
    // --------------------------------------------------

    private bool IsLikelyMainTextureProperty(string propertyName)
    {
        string lowerName = propertyName.ToLowerInvariant();

        if (lowerName.Contains("detail") ||
            lowerName.Contains("normal") ||
            lowerName.Contains("bump") ||
            lowerName.Contains("metallic") ||
            lowerName.Contains("roughness") ||
            lowerName.Contains("smoothness") ||
            lowerName.Contains("occlusion") ||
            lowerName.Contains("emission") ||
            lowerName.Contains("mask") ||
            lowerName.Contains("matcap") ||
            lowerName.Contains("ramp") ||
            lowerName.Contains("reflection"))
        {
            return false;
        }

        return lowerName.Contains("main") ||
               lowerName.Contains("base") ||
               lowerName.Contains("albedo") ||
               lowerName.Contains("diffuse") ||
               lowerName.Contains("color");
    }

    // --------------------------------------------------
    // TEXTURE SWITCHING
    // --------------------------------------------------

    private bool HasAnyAppearanceTexture()
    {
        if (appearanceTextures == null)
            return false;

        foreach (Texture2D texture in appearanceTextures)
        {
            if (texture != null)
                return true;
        }

        return false;
    }

    private int FindNextAppearanceIndex()
    {
        if (appearanceTextures == null ||
            appearanceTextures.Length == 0)
        {
            return -1;
        }

        for (int offset = 1;
             offset <= appearanceTextures.Length;
             offset++)
        {
            int candidateIndex =
                (currentAppearanceIndex + offset) %
                appearanceTextures.Length;

            if (appearanceTextures[candidateIndex] != null)
                return candidateIndex;
        }

        return -1;
    }

    private int ApplyTextureToMaterial(
        Material targetMaterial,
        Texture2D selectedTexture)
    {
        if (targetMaterial == null || selectedTexture == null)
            return 0;

        HashSet<string> propertiesToUpdate =
            new HashSet<string>();

        foreach (string propertyName in MainTexturePropertyCandidates)
        {
            if (targetMaterial.HasProperty(propertyName))
                propertiesToUpdate.Add(propertyName);
        }

        string[] allTextureProperties =
            targetMaterial.GetTexturePropertyNames();

        foreach (string propertyName in allTextureProperties)
        {
            if (IsLikelyMainTextureProperty(propertyName))
                propertiesToUpdate.Add(propertyName);
        }

        int updatedPropertyCount = 0;

        foreach (string propertyName in propertiesToUpdate)
        {
            if (!targetMaterial.HasProperty(propertyName))
                continue;

            targetMaterial.SetTexture(
                propertyName,
                selectedTexture);

            if (targetMaterial.GetTexture(propertyName) == selectedTexture)
                updatedPropertyCount++;
        }

        targetMaterial.mainTexture = selectedTexture;

        if (targetMaterial.mainTexture == selectedTexture &&
            !propertiesToUpdate.Contains("mainTexture"))
        {
            updatedPropertyCount++;
        }

        if (updatedPropertyCount == 0)
        {
            Debug.LogWarning(
                "Could not assign texture '" + selectedTexture.name +
                "' to material '" + targetMaterial.name +
                "'. Shader: " + targetMaterial.shader.name +
                ". Available texture properties: " +
                string.Join(", ", allTextureProperties),
                targetMaterial);

            return 0;
        }

        if (targetMaterial.HasProperty("_BaseColor"))
            targetMaterial.SetColor("_BaseColor", Color.white);

        if (targetMaterial.HasProperty("_Color"))
            targetMaterial.SetColor("_Color", Color.white);

        return updatedPropertyCount;
    }

    private void ChangeAnimalAppearance()
    {
        if (placedAnimal == null)
            return;

        if (appearanceTextures == null ||
            appearanceTextures.Length == 0)
        {
            Debug.LogWarning(
                "Assign appearance textures in the Inspector.",
                this);

            return;
        }

        if (runtimeAnimalMaterials.Count == 0)
        {
            Debug.LogWarning(
                "Animal materials were not prepared.",
                this);

            return;
        }

        int nextIndex = FindNextAppearanceIndex();

        if (nextIndex < 0)
        {
            Debug.LogWarning(
                "All appearance texture slots are empty.",
                this);

            return;
        }

        Texture2D selectedTexture =
            appearanceTextures[nextIndex];

        int updatedMaterialCount = 0;

        foreach (Material targetMaterial in runtimeAnimalMaterials)
        {
            int propertiesUpdated = ApplyTextureToMaterial(
                targetMaterial,
                selectedTexture);

            if (propertiesUpdated > 0)
                updatedMaterialCount++;
        }

        if (updatedMaterialCount == 0)
        {
            Debug.LogError(
                "Texture was not applied to any animal material.",
                this);

            return;
        }

        currentAppearanceIndex = nextIndex;

        Debug.Log(
            "Animal appearance changed to texture " +
            (currentAppearanceIndex + 1) +
            ": " + selectedTexture.name +
            ". Updated materials: " +
            updatedMaterialCount + ".");
    }

    // --------------------------------------------------
    // AR RAYCAST AND UI
    // --------------------------------------------------

    private bool IsPointerOverUI(
        Vector2 screenPosition,
        bool isTouch,
        int touchId)
    {
        if (EventSystem.current == null)
            return false;

        if (isTouch)
            return EventSystem.current.IsPointerOverGameObject(touchId);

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
            TrackableType.PlaneWithinPolygon);

        if (!hasHit || raycastHits.Count == 0)
            return false;

        pose = raycastHits[0].pose;

        currentPlaneNormal = pose.rotation * Vector3.up;

        return true;
    }

    // --------------------------------------------------
    // CLEANUP
    // --------------------------------------------------

    private void EndDragging()
    {
        isDragging = false;
        dragStartedWithTouch = false;
        activeTouchId = -1;

        Debug.Log("Animal dragging finished.");
    }

    private void ReleaseRuntimeMaterials()
    {
        foreach (Material targetMaterial in runtimeAnimalMaterials)
        {
            if (targetMaterial != null)
                Destroy(targetMaterial);
        }

        runtimeAnimalMaterials.Clear();
    }

    private void OnDisable()
    {
        EndDragging();
        StopAnimalAnimation();

        isPinching = false;
        previousPinchCenter = Vector2.zero;

        ResetTapSequence();
    }

    private void OnDestroy()
    {
        StopAnimalAnimation();
        ReleaseRuntimeMaterials();
    }
}
