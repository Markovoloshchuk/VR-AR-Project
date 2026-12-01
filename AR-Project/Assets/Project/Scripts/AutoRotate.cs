
using UnityEngine;

/// <summary>
/// Automatically rotates a GameObject using its Rigidbody.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class AutoRotate : MonoBehaviour
{
    [Header("Rotation Settings")]

    [SerializeField]
    private Vector3 localTorque = new Vector3(0f, 1.5f, 0f);

    [SerializeField, Min(0.1f)]
    private float maxAngularSpeed = 2.5f;

    private Rigidbody _rigidbody;

    private void Awake()
    {
        // Get the Rigidbody component attached to this object.
        _rigidbody = GetComponent<Rigidbody>();

        // Limit the maximum angular velocity.
        _rigidbody.maxAngularVelocity = maxAngularSpeed;
    }

    private void FixedUpdate()
    {
        // Apply continuous torque in local coordinates.
        _rigidbody.AddRelativeTorque(localTorque, ForceMode.Force);
    }
}
