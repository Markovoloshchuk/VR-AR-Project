
using TMPro;
using UnityEngine;
using UnityEngine.XR.ARFoundation;
using UnityEngine.XR.ARSubsystems;

public sealed class ARSessionStatusUI : MonoBehaviour
{
    [Header("UI References")]
    [SerializeField] private TMP_Text statusText;

    private void OnEnable()
    {
        // Subscribe to AR session state changes.
        ARSession.stateChanged += OnSessionStateChanged;

        // Display the current state immediately.
        UpdateStatus(ARSession.state);
    }

    private void OnDisable()
    {
        // Unsubscribe to avoid keeping an unnecessary event handler.
        ARSession.stateChanged -= OnSessionStateChanged;
    }

    private void OnSessionStateChanged(
        ARSessionStateChangedEventArgs eventArgs)
    {
        UpdateStatus(eventArgs.state);
    }

    private void UpdateStatus(ARSessionState state)
    {
        if (statusText == null)
        {
            Debug.LogError(
                "Session Status Text has not been assigned.",
                this
            );

            return;
        }

        string message;
        Color statusColor;

        switch (state)
        {
            case ARSessionState.None:
                message = "Стан AR: очікування ініціалізації...";
                statusColor = Color.white;
                break;

            case ARSessionState.Unsupported:
                message = "Стан AR: пристрій не підтримується";
                statusColor = Color.red;
                break;

            case ARSessionState.CheckingAvailability:
                message = "Стан AR: перевірка підтримки...";
                statusColor = Color.yellow;
                break;

            case ARSessionState.NeedsInstall:
                message = "Стан AR: потрібно встановити AR-сервіси";
                statusColor = Color.yellow;
                break;

            case ARSessionState.Installing:
                message = "Стан AR: встановлення AR-сервісів...";
                statusColor = Color.yellow;
                break;

            case ARSessionState.Ready:
                message = "Стан AR: готова до запуску";
                statusColor = Color.green;
                break;

            case ARSessionState.SessionInitializing:
                message = "Стан AR: ініціалізація відстеження...";
                statusColor = Color.yellow;
                break;

            case ARSessionState.SessionTracking:
                message = "Стан AR: відстеження працює";
                statusColor = Color.green;
                break;

            default:
                message = $"Стан AR: {state}";
                statusColor = Color.white;
                break;
        }

        statusText.text = message;
        statusText.color = statusColor;

        Debug.Log(message);
    }
}
