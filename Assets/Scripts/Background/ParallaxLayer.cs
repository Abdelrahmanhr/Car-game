using UnityEngine;

/// <summary>
/// Moves one background layer for parallax. Horizontally it copies a fraction of the camera's movement
/// (1 = moves with the camera, i.e. infinitely far away; 0 = fixed to the world like the road).
/// Vertically it either follows the camera (sky) or the road height under the camera (buildings stand on the ground).
/// Runs after the camera has moved.
/// </summary>
[DefaultExecutionOrder(100)]
public class ParallaxLayer : MonoBehaviour
{
    public enum VerticalAnchor { Camera, Road }

    [Tooltip("Camera the layer is drawn behind. Defaults to the main camera.")]
    [SerializeField] private Camera viewCamera;

    [Tooltip("Fraction of the camera's horizontal movement this layer copies. Higher = further away (scrolls slower).")]
    [SerializeField, Range(0f, 1f)] private float horizontalFollow = 0.5f;

    [Tooltip("Camera: stays at a fixed height on screen (sky). Road: follows the road height under the camera, so buildings never float or sink when the car jumps.")]
    [SerializeField] private VerticalAnchor verticalAnchor = VerticalAnchor.Road;

    [Tooltip("Needed for the Road anchor.")]
    [SerializeField] private LevelGenerator level;

    [Tooltip("Height offset from the anchor (units). For buildings, keep it negative so their bases sit hidden below the road surface.")]
    [SerializeField] private float verticalOffset;

    [Tooltip("Road anchor only: time to catch up when the road height changes (seconds).")]
    [SerializeField, Min(0f)] private float verticalSmoothTime = 0.4f;

    private float anchorY;
    private float anchorVelocity;
    private bool hasAnchor;

    /// <summary>Fraction of the camera's horizontal movement this layer copies.</summary>
    public float HorizontalFollow => horizontalFollow;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
    }

    private void LateUpdate()
    {
        Vector3 cameraPosition = viewCamera.transform.position;
        float x = cameraPosition.x * horizontalFollow;
        float y = transform.position.y;

        if (verticalAnchor == VerticalAnchor.Camera)
        {
            y = cameraPosition.y + verticalOffset;
        }
        else if (level != null && level.TryGetSurfaceHeight(cameraPosition.x, out float roadHeight))
        {
            anchorY = hasAnchor ? Mathf.SmoothDamp(anchorY, roadHeight, ref anchorVelocity, verticalSmoothTime) : roadHeight;
            hasAnchor = true;
            y = anchorY + verticalOffset;
        }

        transform.position = new Vector3(x, y, transform.position.z);
    }

    /// <summary>The camera's visible X range in this layer's local space.</summary>
    public void GetVisibleLocalRange(out float left, out float right)
    {
        float halfWidth = viewCamera.orthographicSize * viewCamera.aspect;
        float center = viewCamera.transform.position.x - transform.position.x;
        left = center - halfWidth;
        right = center + halfWidth;
    }
}
