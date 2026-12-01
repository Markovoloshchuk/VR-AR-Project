
using UnityEngine;

/// <summary>
/// Automatically makes a sphere bounce after touching the ground.
/// </summary>
[RequireComponent(typeof(Rigidbody))]
public sealed class AutoBounce : MonoBehaviour
{
    [Header("Bounce Settings")]

    [SerializeField, Min(0.1f)]
    private float bounceInterval = 1.2f;

    [SerializeField, Min(0f)]
    private float bounceImpulse = 5.5f;

    private Rigidbody _rigidbody;

    private bool _isGrounded;

    private float _groundedTimer;

    private void Awake()
    {
        // Get the Rigidbody component.
        _rigidbody = GetComponent<Rigidbody>();
    }

    private void FixedUpdate()
    {
        // Do nothing while the sphere is in the air.
        if (!_isGrounded)
        {
            return;
        }

        // Count the time spent on the ground.
        _groundedTimer += Time.fixedDeltaTime;

        // Wait until the configured interval has passed.
        if (_groundedTimer < bounceInterval)
        {
            return;
        }

        // Apply an upward impulse.
        _rigidbody.AddForce(
            Vector3.up * bounceImpulse,
            ForceMode.Impulse
        );

        // Reset the state for the next bounce.
        _isGrounded = false;
        _groundedTimer = 0f;
    }

    private void OnCollisionEnter(Collision collision)
    {
        // React only to collisions with the Ground object.
        if (collision.gameObject.name != "Ground")
        {
            return;
        }

        // The sphere has landed.
        _isGrounded = true;
        _groundedTimer = 0f;
    }
}
