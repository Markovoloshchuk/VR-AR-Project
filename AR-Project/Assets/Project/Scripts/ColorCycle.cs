
using UnityEngine;

/// <summary>
/// Smoothly cycles the color of an object's material over time.
/// </summary>
[RequireComponent(typeof(Renderer))]
public sealed class ColorCycle : MonoBehaviour
{
    private static readonly int BaseColorProperty =
        Shader.PropertyToID("_BaseColor");

    [Header("Color Cycle Settings")]

    [SerializeField, Min(0.01f)]
    private float cyclesPerSecond = 0.08f;

    [SerializeField, Range(0f, 1f)]
    private float saturation = 0.9f;

    [SerializeField, Range(0f, 1f)]
    private float brightness = 1f;

    private Material _runtimeMaterial;

    private void Awake()
    {
        // Get the Renderer component.
        Renderer targetRenderer = GetComponent<Renderer>();

        // Create a separate runtime material instance.
        _runtimeMaterial = targetRenderer.material;

        // Verify that the material supports the URP base color property.
        if (!_runtimeMaterial.HasProperty(BaseColorProperty))
        {
            Debug.LogError(
                "The material does not contain the _BaseColor property.",
                this
            );

            enabled = false;
        }
    }

    private void Update()
    {
        // Calculate the current hue value.
        float hue = Mathf.Repeat(
            Time.time * cyclesPerSecond,
            1f
        );

        // Convert HSV color values to RGB.
        Color currentColor = Color.HSVToRGB(
            hue,
            saturation,
            brightness
        );

        // Apply the new color to the material.
        _runtimeMaterial.SetColor(
            BaseColorProperty,
            currentColor
        );
    }

    private void OnDestroy()
    {
        // Release the material instance when the object is destroyed.
        if (_runtimeMaterial != null)
        {
            Destroy(_runtimeMaterial);
        }
    }
}
