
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
        // Find ARPlaneManager on the same GameObject
        // if it was not assigned manually.
        if (planeManager == null)
        {
            planeManager = GetComponent<ARPlaneManager>();
        }

        // Find the TMP text inside the button if necessary.
        if (buttonLabel == null && toggleButton != null)
        {
            buttonLabel = toggleButton.GetComponentInChildren<TMP_Text>(true);
        }

        if (planeManager == null)
        {
            Debug.LogError(
                "ARPlaneManager was not found.",
                this
            );
        }

        if (toggleButton == null)
        {
            Debug.LogError(
                "Toggle Planes Button has not been assigned.",
                this
            );
        }
    }

    private void OnEnable()
    {
        // Subscribe to changes in detected AR planes.
        if (planeManager != null)
        {
            planeManager.trackablesChanged.AddListener(OnPlanesChanged);

            // Apply the current visibility state to existing planes.
            ApplyVisibilityToAllPlanes();
        }

        // Connect the UI button to the visibility toggle method.
        if (toggleButton != null)
        {
            toggleButton.onClick.AddListener(TogglePlanesVisibility);
        }

        UpdateButtonLabel();
    }

    private void OnDisable()
    {
        // Unsubscribe from events.
        if (planeManager != null)
        {
            planeManager.trackablesChanged.RemoveListener(OnPlanesChanged);
        }

        if (toggleButton != null)
        {
            toggleButton.onClick.RemoveListener(TogglePlanesVisibility);
        }
    }

    private void TogglePlanesVisibility()
    {
        // Switch the current visibility state.
        planesVisible = !planesVisible;

        // Apply the new state to all detected planes.
        ApplyVisibilityToAllPlanes();

        // Update the button text.
        UpdateButtonLabel();

        Debug.Log(
            planesVisible
                ? "AR planes are now visible."
                : "AR planes are now hidden."
        );
    }

    private void OnPlanesChanged(
        ARTrackablesChangedEventArgs<ARPlane> eventArgs)
    {
        // Apply the current visibility state to newly detected planes.
        foreach (ARPlane plane in eventArgs.added)
        {
            ApplyVisibility(plane);
        }
    }

    private void ApplyVisibilityToAllPlanes()
    {
        if (planeManager == null)
        {
            return;
        }

        foreach (ARPlane plane in planeManager.trackables)
        {
            ApplyVisibility(plane);
        }
    }

    private void ApplyVisibility(ARPlane plane)
    {
        if (plane == null)
        {
            return;
        }

        // Toggle the plane surface.
        if (plane.TryGetComponent<MeshRenderer>(out var meshRenderer))
        {
            meshRenderer.enabled = planesVisible;
        }

        // Toggle the plane boundary.
        if (plane.TryGetComponent<LineRenderer>(out var lineRenderer))
        {
            lineRenderer.enabled = planesVisible;
        }
    }

    private void UpdateButtonLabel()
    {
        if (buttonLabel == null)
        {
            return;
        }

        buttonLabel.text = planesVisible
            ? "Приховати площини"
            : "Показати площини";
    }
}
