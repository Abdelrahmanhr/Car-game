using UnityEngine;

/// <summary>
/// Follows a target horizontally with a fixed lead (target sits left of centre so the road ahead is visible)
/// and vertically with smoothing, clamped so the target can never leave the screen.
/// </summary>
[RequireComponent(typeof(Camera))]
public class CameraFollow : MonoBehaviour
{
    [Tooltip("What to follow, normally the car's root (the Rigidbody2D object, which is interpolated).")]
    [SerializeField] private Transform target;

    [Tooltip("Where the target sits horizontally on screen: 0 = left edge, 0.5 = centre, 1 = right edge.")]
    [SerializeField, Range(0f, 1f)] private float targetScreenX = 0.3f;

    [Tooltip("Vertical offset of the camera centre from the target (units). Positive shows more sky.")]
    [SerializeField] private float verticalOffset = 5.5f;

    [Tooltip("Time to catch up vertically (seconds). Higher = smoother but laggier.")]
    [SerializeField, Min(0f)] private float verticalSmoothTime = 0.3f;

    [Tooltip("Maximum vertical lag as a fraction of half the screen height. The camera is hard-clamped beyond this, so the target always stays on screen.")]
    [SerializeField, Range(0f, 0.9f)] private float maxVerticalLag = 0.35f;

    private Camera cam;
    private float verticalVelocity;

    private void Awake() => cam = GetComponent<Camera>();

    private void Start() => SnapToTarget();

    // LateUpdate reads the target after Rigidbody2D interpolation has moved it this frame.
    private void LateUpdate()
    {
        if (target == null) return;

        float halfHeight = cam.orthographicSize;
        float halfWidth = halfHeight * cam.aspect;
        Vector3 position = transform.position;

        position.x = target.position.x + (0.5f - targetScreenX) * 2f * halfWidth;

        float desiredY = target.position.y + verticalOffset;
        position.y = Mathf.SmoothDamp(position.y, desiredY, ref verticalVelocity, verticalSmoothTime);
        float maxLag = halfHeight * maxVerticalLag;
        position.y = Mathf.Clamp(position.y, desiredY - maxLag, desiredY + maxLag);

        transform.position = position;
    }

    /// <summary>Jump straight to the target with no smoothing, e.g. at the start of a run.</summary>
    public void SnapToTarget()
    {
        if (target == null) return;

        Vector3 position = transform.position;
        position.x = target.position.x + (0.5f - targetScreenX) * 2f * cam.orthographicSize * cam.aspect;
        position.y = target.position.y + verticalOffset;
        transform.position = position;
        verticalVelocity = 0f;
    }
}
