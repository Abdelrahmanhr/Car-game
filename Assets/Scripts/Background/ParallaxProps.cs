using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Puts street lamps and trees in front of the near buildings, only where a building stands behind them.
/// Each prop is a child of its building, so it moves with it and is recycled with it, and it always stays within the
/// building's width. The gaps between buildings stay clear, so a car hopping through a gap never passes through a prop.
/// </summary>
[RequireComponent(typeof(ParallaxScatter))]
public class ParallaxProps : MonoBehaviour
{
    [SerializeField] private Sprite lampSprite;

    [SerializeField] private Sprite[] treeSprites;

    [Tooltip("Chance of a street lamp in front of each building.")]
    [SerializeField, Range(0f, 1f)] private float lampChance = 0.6f;

    [Tooltip("Chance of a tree in front of each building.")]
    [SerializeField, Range(0f, 1f)] private float treeChance = 0.5f;

    [Tooltip("Props keep at least this far from the building's edges (units).")]
    [SerializeField, Min(0f)] private float edgeMargin = 0.5f;

    [Tooltip("A lamp and a tree in front of the same building keep at least this far apart (units).")]
    [SerializeField, Min(0f)] private float minSpacing = 2f;

    [Tooltip("How far props sink below the buildings' base line (units), so their base hides behind the curb.")]
    [SerializeField, Min(0f)] private float sink = 0.0625f;

    [Tooltip("Sorting order. In front of the buildings, behind the road (0 and -1) so the sunk base is hidden.")]
    [SerializeField] private int sortingOrder = -2;

    [Tooltip("Random seed. 0 = different every run.")]
    [SerializeField] private int seed;

    // The prop renderers each building owns, reused whenever the building is.
    private readonly Dictionary<SpriteRenderer, List<SpriteRenderer>> propsByBuilding = new Dictionary<SpriteRenderer, List<SpriteRenderer>>();
    private ParallaxScatter scatter;
    private System.Random random;

    private void Awake()
    {
        scatter = GetComponent<ParallaxScatter>();
        random = seed == 0 ? new System.Random() : new System.Random(seed);
    }

    private void OnEnable() => scatter.Spawned += OnBuildingSpawned;

    private void OnDisable() => scatter.Spawned -= OnBuildingSpawned;

    private void OnBuildingSpawned(SpriteRenderer building)
    {
        if (!propsByBuilding.TryGetValue(building, out List<SpriteRenderer> props))
        {
            props = new List<SpriteRenderer>();
            propsByBuilding[building] = props;
        }
        foreach (SpriteRenderer prop in props) prop.gameObject.SetActive(false);

        Bounds bounds = building.bounds;
        float left = bounds.min.x + edgeMargin;
        float right = bounds.max.x - edgeMargin;
        int used = 0;
        float lampX = float.NaN;

        if (lampSprite != null && random.NextDouble() < lampChance)
            lampX = TryPlace(building, props, ref used, lampSprite, left, right, float.NaN, false);

        if (treeSprites != null && treeSprites.Length > 0 && random.NextDouble() < treeChance)
            TryPlace(building, props, ref used, treeSprites[random.Next(treeSprites.Length)], left, right, lampX, random.NextDouble() < 0.5);
    }

    /// <summary>Place a prop at a random spot that fits in front of the building; returns its centre X, or NaN if none fits.</summary>
    private float TryPlace(SpriteRenderer building, List<SpriteRenderer> props, ref int used, Sprite sprite,
                           float left, float right, float avoidX, bool flip)
    {
        Bounds spriteBounds = sprite.bounds;
        float halfWidth = spriteBounds.extents.x;
        float min = left + halfWidth;
        float max = right - halfWidth;
        if (min > max) return float.NaN;

        // A few tries to keep clear of the other prop on this building.
        for (int attempt = 0; attempt < 4; attempt++)
        {
            float x = Mathf.Lerp(min, max, (float)random.NextDouble());
            if (!float.IsNaN(avoidX) && Mathf.Abs(x - avoidX) < minSpacing) continue;

            if (used == props.Count) props.Add(CreateProp(building.transform));
            SpriteRenderer prop = props[used++];
            prop.sprite = sprite;
            prop.flipX = flip;
            prop.sortingOrder = sortingOrder;
            prop.gameObject.SetActive(true);

            // Centred on x, base on the layer's origin line minus the sink, at normal size whatever the building's scale.
            Vector3 buildingScale = building.transform.localScale;
            prop.transform.localScale = new Vector3(1f / buildingScale.x, 1f / buildingScale.y, 1f);
            prop.transform.position = new Vector3(x - spriteBounds.center.x, transform.position.y - sink - spriteBounds.min.y, 0f);
            return x;
        }
        return float.NaN;
    }

    private static SpriteRenderer CreateProp(Transform building)
    {
        var prop = new GameObject("Prop").AddComponent<SpriteRenderer>();
        prop.transform.SetParent(building, false);
        return prop;
    }
}
