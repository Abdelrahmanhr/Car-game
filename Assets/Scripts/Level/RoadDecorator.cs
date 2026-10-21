using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Decorates the road with street lamps at a regular spacing and trees at random, on flat chunks only.
/// Decorations stand slightly sunk into the road (drawn behind it) and are pooled.
/// </summary>
public class RoadDecorator : MonoBehaviour
{
    [Tooltip("The level generator whose chunks get decorated.")]
    [SerializeField] private LevelGenerator level;

    [Tooltip("Camera used to recycle decorations behind the view. Defaults to the main camera.")]
    [SerializeField] private Camera viewCamera;

    [Header("Lamps")]
    [SerializeField] private Sprite lampSprite;

    [Tooltip("Distance between street lamps (units). Lamps that would land on a slope are skipped.")]
    [SerializeField, Min(1f)] private float lampSpacing = 12f;

    [Header("Trees")]
    [SerializeField] private Sprite[] treeSprites;

    [Tooltip("Chance of a tree on each flat chunk.")]
    [SerializeField, Range(0f, 1f)] private float treeChancePerChunk = 0.35f;

    [Tooltip("Trees keep at least this far from lamps (units).")]
    [SerializeField, Min(0f)] private float minDistanceFromLamp = 1.5f;

    [Header("Placement")]
    [Tooltip("Sorting order. Below the road's (0 and -1) so the sunk base is hidden; above the buildings.")]
    [SerializeField] private int sortingOrder = -2;

    [Tooltip("How far decorations sink into the road (units), so their base never shows a gap.")]
    [SerializeField, Min(0f)] private float sinkIntoRoad = 0.125f;

    [Tooltip("Recycle decorations this far behind the camera's left edge (units).")]
    [SerializeField, Min(0f)] private float recycleBehindDistance = 8f;

    [Tooltip("Random seed. 0 = different every run.")]
    [SerializeField] private int seed;

    private readonly Queue<SpriteRenderer> active = new Queue<SpriteRenderer>();
    private readonly Stack<SpriteRenderer> free = new Stack<SpriteRenderer>();
    private System.Random random;
    private float nextLampX = float.NaN;
    private float lastLampX = float.NegativeInfinity;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;
        random = seed == 0 ? new System.Random() : new System.Random(seed);
    }

    // OnEnable runs before the generator's Start, so the first chunks get decorated too.
    private void OnEnable() => level.ChunkSpawned += OnChunkSpawned;

    private void OnDisable() => level.ChunkSpawned -= OnChunkSpawned;

    private void Update()
    {
        float recycleBeforeX = viewCamera.transform.position.x - viewCamera.orthographicSize * viewCamera.aspect - recycleBehindDistance;
        while (active.Count > 0 && active.Peek().bounds.max.x < recycleBeforeX)
        {
            SpriteRenderer item = active.Dequeue();
            item.gameObject.SetActive(false);
            free.Push(item);
        }
    }

    private void OnChunkSpawned(RoadChunk chunk)
    {
        Vector3 entry = chunk.EntryPosition;
        Vector3 exit = chunk.ExitPosition;
        if (float.IsNaN(nextLampX)) nextLampX = entry.x + lampSpacing * 0.5f;

        bool flat = chunk.IsFlat;
        while (nextLampX < exit.x)
        {
            if (flat && lampSprite != null)
            {
                Place(lampSprite, nextLampX, entry.y, false);
                lastLampX = nextLampX;
            }
            nextLampX += lampSpacing;
        }

        if (flat && treeSprites != null && treeSprites.Length > 0 && random.NextDouble() < treeChancePerChunk)
        {
            float x = Mathf.Lerp(entry.x + 0.5f, exit.x - 0.5f, (float)random.NextDouble());
            bool clearOfLamps = Mathf.Abs(x - lastLampX) >= minDistanceFromLamp && Mathf.Abs(x - nextLampX) >= minDistanceFromLamp;
            if (clearOfLamps) Place(treeSprites[random.Next(treeSprites.Length)], x, entry.y, random.NextDouble() < 0.5);
        }
    }

    private void Place(Sprite sprite, float x, float roadY, bool flip)
    {
        SpriteRenderer item = free.Count > 0 ? free.Pop() : CreateRenderer();
        item.sprite = sprite;
        item.flipX = flip;
        item.sortingOrder = sortingOrder;

        // Centred on x, base sunk slightly into the road, whatever the sprite's pivot.
        Bounds bounds = sprite.bounds;
        item.transform.position = new Vector3(x - bounds.center.x, roadY - sinkIntoRoad - bounds.min.y, 0f);
        item.gameObject.SetActive(true);
        active.Enqueue(item);
    }

    private SpriteRenderer CreateRenderer()
    {
        var item = new GameObject("Decoration").AddComponent<SpriteRenderer>();
        item.transform.SetParent(transform, false);
        return item;
    }
}
