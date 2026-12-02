
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.XR.ARFoundation;

[DisallowMultipleComponent]
public sealed class ARLightEstimationController : MonoBehaviour
{
    [Header("AR Components")]
    [SerializeField] private ARCameraManager cameraManager;

    [Header("Lighting")]
    [SerializeField] private Light sceneDirectionalLight;

    [Header("Brightness Settings")]
    [SerializeField, Min(0f)] private float brightnessMultiplier = 1f;
    [SerializeField, Min(0f)] private float lumensToIntensityMultiplier = 0.001f;
    [SerializeField, Min(0.01f)] private float minimumIntensity = 0.1f;
    [SerializeField, Min(0.01f)] private float maximumIntensity = 3f;

    [Header("Smoothing")]
    [SerializeField, Min(0.1f)] private float smoothingSpeed = 5f;

    [Header("Debug")]
    [SerializeField] private bool logEstimationData = true;
    [SerializeField, Min(0.5f)] private float logInterval = 2f;

    // Values received from AR Foundation.
    private float targetIntensity = 1f;
    private float targetAmbientIntensity = 1f;

    private Color targetLightColor = Color.white;
    private float targetColorTemperature = 6500f;
    private Quaternion targetLightRotation;

    private bool hasBrightness;
    private bool hasAmbientBrightness;
    private bool hasColor;
    private bool hasColorTemperature;
    private bool hasMainLightDirection;
    private bool hasAmbientSphericalHarmonics;

    private SphericalHarmonicsL2 targetAmbientProbe;

    private float nextLogTime;

    // Original scene lighting settings.
    private float originalLightIntensity;
    private Color originalLightColor;
    private float originalColorTemperature;
    private bool originalUseColorTemperature;
    private Quaternion originalLightRotation;

    private float originalAmbientIntensity;
    private AmbientMode originalAmbientMode;
    private SphericalHarmonicsL2 originalAmbientProbe;

    private bool originalSettingsSaved;

    private void Awake()
    {
        // Automatically find the AR Camera Manager
        // inside XR Origin if it was not assigned.
        if (cameraManager == null)
        {
            cameraManager =
                GetComponentInChildren<ARCameraManager>(true);
        }

        SaveOriginalLightingSettings();

        if (cameraManager == null)
        {
            Debug.LogError(
                "ARCameraManager was not found.",
                this);
        }

        if (sceneDirectionalLight == null)
        {
            Debug.LogError(
                "Scene Directional Light has not been assigned.",
                this);
        }
        else if (sceneDirectionalLight.type != LightType.Directional)
        {
            Debug.LogWarning(
                "The assigned light should be Directional.",
                sceneDirectionalLight);
        }
    }

    private void OnEnable()
    {
        if (cameraManager == null)
            return;

        // Request all available light estimation data.
        cameraManager.requestedLightEstimation =
            LightEstimation.AmbientIntensity |
            LightEstimation.AmbientColor |
            LightEstimation.AmbientSphericalHarmonics |
            LightEstimation.MainLightDirection |
            LightEstimation.MainLightIntensity;

        // Subscribe to incoming camera frames.
        cameraManager.frameReceived += OnCameraFrameReceived;

        Debug.Log("Light estimation enabled.", this);
    }

    private void OnDisable()
    {
        if (cameraManager != null)
        {
            cameraManager.frameReceived -= OnCameraFrameReceived;

            cameraManager.requestedLightEstimation =
                LightEstimation.None;
        }

        RestoreOriginalLightingSettings();
    }

    private void Update()
    {
        if (sceneDirectionalLight == null)
            return;

        float interpolation =
            smoothingSpeed * Time.deltaTime;

        // Apply estimated brightness.
        if (hasBrightness)
        {
            sceneDirectionalLight.intensity = Mathf.Lerp(
                sceneDirectionalLight.intensity,
                targetIntensity,
                interpolation);
        }

        if (hasAmbientBrightness)
        {
            RenderSettings.ambientIntensity = Mathf.Lerp(
                RenderSettings.ambientIntensity,
                targetAmbientIntensity,
                interpolation);
        }

        // Apply estimated color.
        if (hasColor)
        {
            sceneDirectionalLight.color = Color.Lerp(
                sceneDirectionalLight.color,
                targetLightColor,
                interpolation);
        }

        // Apply estimated color temperature.
        if (hasColorTemperature)
        {
            sceneDirectionalLight.useColorTemperature = true;

            sceneDirectionalLight.colorTemperature = Mathf.Lerp(
                sceneDirectionalLight.colorTemperature,
                targetColorTemperature,
                interpolation);
        }

        // Apply the estimated main light direction.
        if (hasMainLightDirection)
        {
            sceneDirectionalLight.transform.rotation =
                Quaternion.Slerp(
                    sceneDirectionalLight.transform.rotation,
                    targetLightRotation,
                    interpolation);
        }

        // Apply ambient spherical harmonics when available.
        if (hasAmbientSphericalHarmonics)
        {
            RenderSettings.ambientMode = AmbientMode.Custom;
            RenderSettings.ambientProbe = targetAmbientProbe;
        }
    }

    private void OnCameraFrameReceived(
        ARCameraFrameEventArgs args)
    {
        ARLightEstimationData lightEstimation =
            args.lightEstimation;

        // Average scene brightness.
        if (lightEstimation.averageBrightness.HasValue)
        {
            float brightness =
                lightEstimation.averageBrightness.Value;

            targetIntensity = Mathf.Clamp(
                brightness * brightnessMultiplier,
                minimumIntensity,
                maximumIntensity);

            targetAmbientIntensity = Mathf.Clamp(
                brightness,
                0.1f,
                3f);

            hasBrightness = true;
            hasAmbientBrightness = true;
        }
        else if (lightEstimation.averageIntensityInLumens.HasValue)
        {
            float lumens =
                lightEstimation.averageIntensityInLumens.Value;

            targetIntensity = Mathf.Clamp(
                lumens * lumensToIntensityMultiplier,
                minimumIntensity,
                maximumIntensity);

            hasBrightness = true;
        }

        // Main light intensity, if provided.
        if (lightEstimation.mainLightIntensityLumens.HasValue)
        {
            float lumens =
                lightEstimation.mainLightIntensityLumens.Value;

            targetIntensity = Mathf.Clamp(
                lumens * lumensToIntensityMultiplier,
                minimumIntensity,
                maximumIntensity);

            hasBrightness = true;
        }
        else if (lightEstimation.averageMainLightBrightness.HasValue)
        {
            targetIntensity = Mathf.Clamp(
                lightEstimation.averageMainLightBrightness.Value *
                brightnessMultiplier,
                minimumIntensity,
                maximumIntensity);

            hasBrightness = true;
        }

        // Color correction / estimated main light color.
        if (lightEstimation.mainLightColor.HasValue)
        {
            targetLightColor =
                lightEstimation.mainLightColor.Value;

            hasColor = true;
        }
        else if (lightEstimation.colorCorrection.HasValue)
        {
            targetLightColor =
                lightEstimation.colorCorrection.Value;

            hasColor = true;
        }

        // Average color temperature.
        if (lightEstimation.averageColorTemperature.HasValue)
        {
            targetColorTemperature = Mathf.Clamp(
                lightEstimation.averageColorTemperature.Value,
                1000f,
                20000f);

            hasColorTemperature = true;
        }

        // Main light direction.
        if (lightEstimation.mainLightDirection.HasValue)
        {
            Vector3 direction =
                lightEstimation.mainLightDirection.Value;

            if (direction.sqrMagnitude > 0.001f)
            {
                targetLightRotation =
                    Quaternion.LookRotation(direction.normalized);

                hasMainLightDirection = true;
            }
        }

        // Ambient spherical harmonics.
        if (lightEstimation.ambientSphericalHarmonics.HasValue)
        {
            targetAmbientProbe =
                lightEstimation.ambientSphericalHarmonics.Value;

            hasAmbientSphericalHarmonics = true;
        }

        // Print received values periodically instead of every frame.
        if (logEstimationData &&
            Time.unscaledTime >= nextLogTime)
        {
            LogLightEstimationData(lightEstimation);
            nextLogTime =
                Time.unscaledTime + logInterval;
        }
    }

    private void LogLightEstimationData(
        ARLightEstimationData data)
    {
        string brightness = data.averageBrightness.HasValue
            ? data.averageBrightness.Value.ToString("F2")
            : "unavailable";

        string colorTemperature =
            data.averageColorTemperature.HasValue
                ? data.averageColorTemperature.Value.ToString("F0") + " K"
                : "unavailable";

        string colorCorrection = data.colorCorrection.HasValue
            ? data.colorCorrection.Value.ToString()
            : "unavailable";

        string mainLightDirection =
            data.mainLightDirection.HasValue
                ? data.mainLightDirection.Value.ToString()
                : "unavailable";

        string mainLightIntensity =
            data.mainLightIntensityLumens.HasValue
                ? data.mainLightIntensityLumens.Value.ToString("F2") + " lm"
                : "unavailable";

        Debug.Log(
            "=== AR LIGHT ESTIMATION ===\n" +
            "Average brightness: " + brightness + "\n" +
            "Average color temperature: " + colorTemperature + "\n" +
            "Color correction: " + colorCorrection + "\n" +
            "Main light direction: " + mainLightDirection + "\n" +
            "Main light intensity: " + mainLightIntensity + "\n" +
            "Ambient spherical harmonics: " +
            (data.ambientSphericalHarmonics.HasValue
                ? "Available"
                : "Unavailable"),
            this);
    }

    private void SaveOriginalLightingSettings()
    {
        originalAmbientIntensity =
            RenderSettings.ambientIntensity;

        originalAmbientMode =
            RenderSettings.ambientMode;

        originalAmbientProbe =
            RenderSettings.ambientProbe;

        if (sceneDirectionalLight == null)
            return;

        originalLightIntensity =
            sceneDirectionalLight.intensity;

        originalLightColor =
            sceneDirectionalLight.color;

        originalColorTemperature =
            sceneDirectionalLight.colorTemperature;

        originalUseColorTemperature =
            sceneDirectionalLight.useColorTemperature;

        originalLightRotation =
            sceneDirectionalLight.transform.rotation;

        originalSettingsSaved = true;
    }

    private void RestoreOriginalLightingSettings()
    {
        if (!originalSettingsSaved)
            return;

        if (sceneDirectionalLight != null)
        {
            sceneDirectionalLight.intensity =
                originalLightIntensity;

            sceneDirectionalLight.color =
                originalLightColor;

            sceneDirectionalLight.colorTemperature =
                originalColorTemperature;

            sceneDirectionalLight.useColorTemperature =
                originalUseColorTemperature;

            sceneDirectionalLight.transform.rotation =
                originalLightRotation;
        }

        RenderSettings.ambientIntensity =
            originalAmbientIntensity;

        RenderSettings.ambientMode =
            originalAmbientMode;

        RenderSettings.ambientProbe =
            originalAmbientProbe;
    }
}
