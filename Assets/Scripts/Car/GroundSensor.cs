using System;
using UnityEngine;

/// <summary>
/// Raycasts from each wheel toward the car's local down against the ground layer.
/// Runs before the other car components so they all read the same grounded state each physics step.
/// </summary>
[DefaultExecutionOrder(-100)]
public class GroundSensor : MonoBehaviour
{
    [Tooltip("Wheel colliders to probe from. Each ray starts at the wheel centre and points along the car's local down.")]
    [SerializeField] private CircleCollider2D[] wheels;

    [Tooltip("Layers that count as ground. The car's own colliders must NOT be on these layers.")]
    [SerializeField] private LayerMask groundLayers;

    [Tooltip("How far below the bottom of a wheel still counts as touching the ground (units). Small values avoid false positives; too small flickers on bumps.")]
    [SerializeField, Min(0f)] private float groundCheckDistance = 0.1f;

    /// <summary>Raised on the physics step the car touches ground after being airborne.</summary>
    public event Action Landed;

    /// <summary>Raised on the physics step the car loses contact with the ground.</summary>
    public event Action LeftGround;

    public bool IsGrounded { get; private set; }

    /// <summary>Average surface normal under the grounded wheels (Vector2.up while airborne).</summary>
    public Vector2 GroundNormal { get; private set; } = Vector2.up;

    /// <summary>Unit vector along the ground surface, pointing forward (+X side).</summary>
    public Vector2 GroundTangent => new Vector2(GroundNormal.y, -GroundNormal.x);

    /// <summary>Time.fixedTime of the last step the car was grounded. Used for coyote time.</summary>
    public float LastGroundedTime { get; private set; } = float.NegativeInfinity;

    private void FixedUpdate()
    {
        bool wasGrounded = IsGrounded;
        Vector2 down = -transform.up;
        Vector2 normalSum = Vector2.zero;
        int hits = 0;

        foreach (CircleCollider2D wheel in wheels)
        {
            if (wheel == null) continue;

            Vector2 origin = wheel.transform.TransformPoint(wheel.offset);
            float radius = wheel.radius * wheel.transform.lossyScale.y;
            RaycastHit2D hit = Physics2D.Raycast(origin, down, radius + groundCheckDistance, groundLayers);
            if (hit.collider == null) continue;

            normalSum += hit.normal;
            hits++;
        }

        IsGrounded = hits > 0;
        GroundNormal = IsGrounded ? normalSum.normalized : Vector2.up;
        if (IsGrounded) LastGroundedTime = Time.fixedTime;

        if (IsGrounded && !wasGrounded) Landed?.Invoke();
        else if (!IsGrounded && wasGrounded) LeftGround?.Invoke();
    }

    private void OnDrawGizmosSelected()
    {
        if (wheels == null) return;

        Vector3 down = -transform.up;
        foreach (CircleCollider2D wheel in wheels)
        {
            if (wheel == null) continue;

            Vector3 origin = wheel.transform.TransformPoint(wheel.offset);
            float radius = wheel.radius * wheel.transform.lossyScale.y;
            Gizmos.color = Application.isPlaying && IsGrounded ? Color.green : Color.red;
            Gizmos.DrawLine(origin, origin + down * (radius + groundCheckDistance));
        }
    }
}
