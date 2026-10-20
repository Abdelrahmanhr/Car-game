using UnityEngine;

/// <summary>
/// Applies the Rigidbody2D settings the car relies on: smooth rendering, no tunnelling at speed,
/// and an adjustable centre of mass for tuning how easily it tips.
/// </summary>
[RequireComponent(typeof(Rigidbody2D))]
public class CarBody : MonoBehaviour
{
    [Tooltip("Centre of mass in local space (units). Lower (more negative Y) makes the car harder to flip; moving it forward/back changes how it pitches in the air.")]
    [SerializeField] private Vector2 centerOfMass = new Vector2(0f, -0.4f);

    private Rigidbody2D rb;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        rb.interpolation = RigidbodyInterpolation2D.Interpolate;
        rb.collisionDetectionMode = CollisionDetectionMode2D.Continuous;
        ApplyCenterOfMass();
    }

    // Lets the centre of mass be tuned live in Play mode.
    private void OnValidate()
    {
        if (rb != null) ApplyCenterOfMass();
    }

    private void ApplyCenterOfMass()
    {
        // Applied after the colliders exist; call again if colliders are added or resized at runtime.
        rb.centerOfMass = centerOfMass;
    }

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(transform.TransformPoint(centerOfMass), 0.1f);
    }
}
