
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using UnityEngine.XR.ARFoundation;

public sealed class ARPlaneVisibilityController : MonoBehaviour
{
    [Header("AR Components")]
    [SerializeField] private ARPlaneManager planeManager;

    [Header("UI Components")]
    [SerializeField] private Button toggleButton;
    [SerializeField] private TMP_Text buttonLabel;

    // Current visibility state of AR planes.
    private bool planesVisible = true;

    private void Awake()
    {
        if (planeManager == null)
            planeManager = GetComponent<ARPlaneManager>();

        if (planeManager == null)
            planeManager = FindAnyObjectByType<ARPlaneManager>();

        if (buttonLabel == null && toggleButton != null)
        {
            buttonLabel =
                toggleButton.GetComponentInChildren<TMP_Text>(true);
        }

        if (planeManager == null)
        {
            Debug.LogError(
                "ARPlaneManager was not found.",
                this);
        }

        if (toggleButton == null)
        {
            Debug.LogError(
                "Toggle Planes Button has not been assigned.",
                this);
        }
    }

    private void OnEnable()
    {
        // Subscribe to detected plane changes.
        if (planeManager != null)
        {
            planeManager.trackablesChanged.AddListener(OnPlanesChanged);

            ApplyVisibilityToAllPlanes();
        }

        // Connect the button.
        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(TogglePlanesVisibility);
            toggleButton.onClick.AddListener(TogglePlanesVisibility);
        }

        UpdateButtonLabel();

        Debug.Log("ARPlaneVisibilityController enabled.", this);
    }

    private void OnDisable()
    {
        if (planeManager != null)
        {
            planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
        }

        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(TogglePlanesVisibility);
        }
    }

    // --------------------------------------------------
    // BUTTON
    // --------------------------------------------------

    private void TogglePlanesVisibility()
    {
        if (planeManager == null)
        {
            Debug.LogError(
                "Cannot toggle planes: ARPlaneManager is missing.",
                this);

            return;
        }

        planesVisible = !planesVisible;

        ApplyVisibilityToAllPlanes();

        UpdateButtonLabel();

        Debug.Log(
            planesVisible
                ? "AR planes are now visible."
                : "AR planes are now hidden.",
            this);
    }

    // --------------------------------------------------
    // PLANE EVENTS
    // --------------------------------------------------

    private void OnPlanesChanged(
        ARTrackablesChangedEventArgs<ARPlane> eventArgs)
    {
        // Newly detected planes must also stay hidden
        // when visibility is turned off.
        if (planesVisible)
            return;

        foreach (ARPlane plane in eventArgs.added)
        {
            if (plane != null)
                plane.gameObject.SetActive(false);
        }
    }

    // --------------------------------------------------
    // VISIBILITY
    // --------------------------------------------------

    private void ApplyVisibilityToAllPlanes()
    {
        if (planeManager == null)
            return;

        // Activate or deactivate all tracked plane GameObjects.
        planeManager.SetTrackablesActive(planesVisible);
    }

    // --------------------------------------------------
    // BUTTON LABEL
    // --------------------------------------------------

    private void UpdateButtonLabel()
    {
        if (buttonLabel == null)
            return;

        buttonLabel.text = planesVisible
            ? "Приховати площини"
            : "Показати площини";
    }
}
