
using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

[DisallowMultipleComponent]
public sealed class ARPlacementGuideController : MonoBehaviour
{
    [Header("AR Components")]
    [SerializeField] private ARPlaneManager planeManager;
    [SerializeField] private ARRaycastManager raycastManager;

    [Header("Plane Scanning Prompt")]
    [SerializeField] private GameObject scanPromptPanel;

    [Header("Placement Reticle")]
    [SerializeField] private TMP_Text reticleSymbol;
    [SerializeField] private TMP_Text reticleStatusText;

    [Header("Reticle Colors")]
    [SerializeField] private Color searchingColor =
        new Color(1f, 0.65f, 0.15f, 1f);

    [SerializeField] private Color validPlacementColor =
        new Color(0.2f, 0.9f, 0.45f, 1f);

    private readonly List<ARRaycastHit> raycastHits =
        new List<ARRaycastHit>();

    private Pose currentPlacementPose;
    private bool hasCurrentPlacementPose;

    private bool hasReticleVisualState;
    private bool previousHasPlacementPose;

    public bool HasCurrentPlacementPose =>
        hasCurrentPlacementPose;

    private void Awake()
    {
        if (planeManager == null)
            planeManager = GetComponent<ARPlaneManager>();

        if (raycastManager == null)
            raycastManager = GetComponent<ARRaycastManager>();

        if (planeManager == null)
        {
            Debug.LogError(
                "ARPlaneManager was not found.",
                this);
        }

        if (raycastManager == null)
        {
            Debug.LogError(
                "ARRaycastManager was not found.",
                this);
        }

        if (scanPromptPanel == null)
        {
            Debug.LogError(
                "Scan Prompt Panel has not been assigned.",
                this);
        }

        if (reticleSymbol == null)
        {
            Debug.LogWarning(
                "Placement Reticle has not been assigned.",
                this);
        }
    }

    private void OnEnable()
    {
        if (planeManager != null)
        {
            planeManager.trackablesChanged.AddListener(
                OnPlanesChanged);
        }

        RefreshScanPrompt();
    }

    private void OnDisable()
    {
        if (planeManager != null)
        {
            planeManager.trackablesChanged.RemoveListener(
                OnPlanesChanged);
        }

        hasCurrentPlacementPose = false;
    }

    private void Update()
    {
        UpdatePlacementReticle();
    }

    // --------------------------------------------------
    // PLANE SCANNING
    // --------------------------------------------------

    private void OnPlanesChanged(
        ARTrackablesChangedEventArgs<ARPlane> eventArgs)
    {
        RefreshScanPrompt();
    }

    private bool HasTrackedPlane()
    {
        if (planeManager == null)
            return false;

        foreach (ARPlane plane in planeManager.trackables)
        {
            if (plane != null &&
                plane.trackingState == TrackingState.Tracking)
            {
                return true;
            }
        }

        return false;
    }

    private void RefreshScanPrompt()
    {
        if (scanPromptPanel == null)
            return;

        bool hasTrackedPlane = HasTrackedPlane();

        scanPromptPanel.SetActive(!hasTrackedPlane);
    }

    // --------------------------------------------------
    // PLACEMENT RETICLE
    // --------------------------------------------------

    private void UpdatePlacementReticle()
    {
        hasCurrentPlacementPose = false;
        currentPlacementPose = default;

        if (raycastManager != null &&
            Screen.width > 0 &&
            Screen.height > 0)
        {
            Vector2 screenCenter = new Vector2(
                Screen.width * 0.5f,
                Screen.height * 0.5f);

            bool hitFound = raycastManager.Raycast(
                screenCenter,
                raycastHits,
                TrackableType.PlaneWithinPolygon);

            if (hitFound && raycastHits.Count > 0)
            {
                currentPlacementPose = raycastHits[0].pose;
                hasCurrentPlacementPose = true;
            }
        }

        UpdateReticleVisual();
    }

    private void UpdateReticleVisual()
    {
        if (hasReticleVisualState &&
            previousHasPlacementPose == hasCurrentPlacementPose)
        {
            return;
        }

        Color currentColor = hasCurrentPlacementPose
            ? validPlacementColor
            : searchingColor;

        if (reticleSymbol != null)
        {
            reticleSymbol.text = "+";
            reticleSymbol.color = currentColor;
        }

        if (reticleStatusText != null)
        {
            reticleStatusText.color = currentColor;

            reticleStatusText.text = hasCurrentPlacementPose
                ? "Поверхню знайдено — можна розміщувати"
                : "Наведіть на знайдену площину";
        }

        previousHasPlacementPose = hasCurrentPlacementPose;
        hasReticleVisualState = true;
    }

    // --------------------------------------------------
    // PLACEMENT POSE ACCESS
    // --------------------------------------------------

    public bool TryGetCurrentPlacementPose(out Pose pose)
    {
        pose = currentPlacementPose;
        return hasCurrentPlacementPose;
    }
}
