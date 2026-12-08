
using UnityEngine;

/// <summary>
/// Allows an XR button to toggle a scene light.
/// </summary>
[RequireComponent(typeof(Light))]
public class ToggleSceneLight : MonoBehaviour
{
    private Light targetLight;

    private void Awake()
    {
        // Get the Light component attached to this object.
        targetLight = GetComponent<Light>();
    }

    /// <summary>
    /// Switches the light between enabled and disabled states.
    /// Called by an XR Simple Interactable event.
    /// </summary>
    public void ToggleLight()
    {
        if (targetLight == null)
        {
            Debug.LogWarning(
                "ToggleSceneLight: Light component not found.",
                this
            );

            return;
        }

        targetLight.enabled = !targetLight.enabled;
    }
}
