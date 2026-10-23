using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Fills a parallax layer with randomly picked sprites (e.g. buildings) standing on the layer's origin line,
/// spawning ahead of the view and recycling behind it.
/// </summary>
[DefaultExecutionOrder(110)]
[RequireComponent(typeof(ParallaxLayer))]
public class ParallaxScatter : MonoBehaviour
{
    [Tooltip("Sprites to pick from at random.")]
    [SerializeField] private Sprite[] sprites;

    [Tooltip("Random horizontal gap between neighbours (units). Negative values let them overlap.")]
    [SerializeField] private Vector2 gapRange = new Vector2(-0.5f, 1.5f);

    [Tooltip("Size of every sprite. Whole numbers (1, 2, 3) keep the pixel art crisp; in between, some pixels come out wider than others.")]
    [SerializeField, Min(0.1f)] private float scale = 1f;

    [Tooltip("Base sorting order. Neighbours alternate between this and +2 so overlaps draw consistently.")]
    [SerializeField] private int sortingOrder = -70;

    [Tooltip("Extra distance beyond the view to keep filled (units).")]
    [SerializeField, Min(0f)] private float margin = 4f;

    [Tooltip("Random seed. 0 = different every run.")]
    [SerializeField] private int seed;

    /// <summary>Raised after a sprite is placed (new or reused), e.g. to put props in front of it.</summary>
    public event Action<SpriteRenderer> Spawned;

    private readonly Queue<SpriteRenderer> active = new Queue<SpriteRenderer>();
    private readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
    private ParallaxLayer layer;
    private System.Random random;
    private bool started;
    private float nextX;
    private int spawnCount;

    private void Awake()
    {
        layer = GetComponent<ParallaxLayer>();
        random = seed == 0 ? new System.Random() : new System.Random(seed);
    }

    /// <summary>Fraction of the camera's horizontal movement this layer copies.</summary>
    public float HorizontalFollow => layer.HorizontalFollow;

    /// <summary>True if any sprite, where it stands right now, overlaps the world X range.</summary>
    public bool Overlaps(float worldLeft, float worldRight)
    {
        foreach (SpriteRenderer item in active)
        {
            Bounds bounds = item.bounds;
            if (bounds.max.x > worldLeft && bounds.min.x < worldRight) return true;
        }
        return false;
    }

    private void LateUpdate()
    {
        if (sprites == null || sprites.Length == 0) return;

        layer.GetVisibleLocalRange(out float left, out float right);
        if (!started)
        {
            nextX = left - margin;
            started = true;
        }

        while (nextX < right + margin) Spawn();

        while (active.Count > 0 && RightEdge(active.Peek()) < left - margin)
        {
            SpriteRenderer item = active.Dequeue();
            item.gameObject.SetActive(false);
            free.Push(item);
        }
    }

    private void Spawn()
    {
        Sprite sprite = sprites[random.Next(sprites.Length)];
        SpriteRenderer item = free.Count > 0 ? free.Pop() : CreateRenderer();
        item.sprite = sprite;
        item.sortingOrder = sortingOrder + spawnCount++ % 3;
        item.transform.localScale = new Vector3(scale, scale, 1f);

        // Left edge at nextX, bottom edge on the layer's origin line, whatever the sprite's pivot.
        Bounds bounds = sprite.bounds;
        item.transform.localPosition = new Vector3(nextX - bounds.min.x * scale, -bounds.min.y * scale, 0f);
        item.gameObject.SetActive(true);
        active.Enqueue(item);
        Spawned?.Invoke(item);

        float gap = Mathf.Lerp(gapRange.x, gapRange.y, (float)random.NextDouble());
        nextX += Mathf.Max(bounds.size.x * scale + gap, 0.5f);
    }

    private SpriteRenderer CreateRenderer()
    {
        var item = new GameObject("Item").AddComponent<SpriteRenderer>();
        item.transform.SetParent(transform, false);
        return item;
    }

    private static float RightEdge(SpriteRenderer item) =>
        item.transform.localPosition.x + item.sprite.bounds.max.x * item.transform.localScale.x;
}
