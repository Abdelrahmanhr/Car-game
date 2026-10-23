using UnityEngine;

/// <summary>
/// A solid strip hanging below a parallax layer's origin line, across the whole view. Under a raised layer
/// (e.g. the far skyline) it fills the space down to the layers in front, so no sky shows below the buildings.
/// </summary>
[DefaultExecutionOrder(110)]
[RequireComponent(typeof(ParallaxLayer))]
public class ParallaxFill : MonoBehaviour
{
    [Tooltip("A plain white sprite, stretched and tinted.")]
    [SerializeField] private Sprite sprite;

    [Tooltip("Colour of the strip. Match the layer's buildings so they read as one mass.")]
    [SerializeField] private Color color = new Color32(28, 50, 61, 255);

    [Tooltip("How far the strip reaches below the origin line (units). Enough to tuck behind the layers in front.")]
    [SerializeField, Min(0f)] private float depth = 4f;

    [Tooltip("Sorting order. Just behind this layer's buildings.")]
    [SerializeField] private int sortingOrder = -91;

    private ParallaxLayer layer;
    private SpriteRenderer strip;

    private void Awake()
    {
        layer = GetComponent<ParallaxLayer>();
        strip = new GameObject("Fill").AddComponent<SpriteRenderer>();
        strip.transform.SetParent(transform, false);
        strip.sprite = sprite;
        strip.color = color;
        strip.sortingOrder = sortingOrder;
    }

    private void LateUpdate()
    {
        if (sprite == null) return;

        // A unit of overdraw on each side, so the camera's sub-pixel motion never shows an edge.
        layer.GetVisibleLocalRange(out float left, out float right);
        left -= 1f;
        right += 1f;

        // Stretch over (left..right, -depth..0) in local space, whatever the sprite's pivot and size.
        Bounds bounds = sprite.bounds;
        var scale = new Vector3((right - left) / bounds.size.x, depth / bounds.size.y, 1f);
        strip.transform.localScale = scale;
        strip.transform.localPosition = new Vector3(
            (left + right) * 0.5f - bounds.center.x * scale.x,
            -depth * 0.5f - bounds.center.y * scale.y,
            0f);
    }
}
