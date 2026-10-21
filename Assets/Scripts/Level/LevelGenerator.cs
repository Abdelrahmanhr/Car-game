using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Builds the endless road: spawns chunks ahead of the camera's right edge and recycles them
/// once they are well behind its left edge. The first chunk's Entry sits at this object's position.
/// </summary>
public class LevelGenerator : MonoBehaviour
{
    [Tooltip("Chunk list, weights and coherence rules.")]
    [SerializeField] private LevelGenSettings settings;

    [Tooltip("Camera whose view decides what to spawn and recycle. Defaults to the main camera.")]
    [SerializeField] private Camera viewCamera;

    [Tooltip("The car's Rigidbody2D. Its speed decides whether launch ramps (up slopes) can spawn.")]
    [SerializeField] private Rigidbody2D car;

    [Tooltip("Keep road built at least this far past the camera's right edge (units).")]
    [SerializeField, Min(0f)] private float spawnAheadDistance = 8f;

    [Tooltip("Recycle a chunk once its right end is this far behind the camera's left edge (units).")]
    [SerializeField, Min(0f)] private float recycleBehindDistance = 8f;

    [Tooltip("Inactive instances created per chunk type at startup.")]
    [SerializeField, Min(0)] private int prewarmPerChunk = 6;

    /// <summary>Raised after a chunk is placed and activated. Hook for obstacles or decorations later.</summary>
    public event Action<RoadChunk> ChunkSpawned;

    /// <summary>Raised just before a chunk is returned to the pool.</summary>
    public event Action<RoadChunk> ChunkRecycled;

    private readonly Queue<RoadChunk> activeChunks = new Queue<RoadChunk>();
    private ChunkPool pool;
    private ChunkSelector selector;
    private RoadChunk lastChunk;
    private Vector3 nextEntryPosition;

    private void Awake()
    {
        if (viewCamera == null) viewCamera = Camera.main;

        pool = new ChunkPool(transform);
        selector = new ChunkSelector(settings);
        nextEntryPosition = transform.position;

        pool.Prewarm(settings.FlatChunk, prewarmPerChunk);
        foreach (LevelGenSettings.WeightedChunk option in settings.Chunks)
        {
            if (option.prefab != null && option.prefab != settings.FlatChunk) pool.Prewarm(option.prefab, prewarmPerChunk);
        }
    }

    // Start runs before the first physics step, so the road exists before the car can fall.
    private void Start() => FillAhead();

    private void Update()
    {
        FillAhead();
        RecycleBehind();
    }

    private void FillAhead()
    {
        float spawnUntilX = CameraRightEdge() + spawnAheadDistance;
        // The guard stops a misconfigured zero-width chunk from freezing the editor.
        for (int guard = 0; nextEntryPosition.x < spawnUntilX && guard < 64; guard++)
        {
            SpawnNext();
        }
    }

    private void SpawnNext()
    {
        float carSpeed = car != null ? car.linearVelocity.x : 0f;
        RoadChunk chunk = pool.Get(selector.Next(carSpeed));
        chunk.Disconnect();
        chunk.PlaceEntryAt(nextEntryPosition);
        if (lastChunk != null) chunk.ConnectAfter(lastChunk);
        chunk.gameObject.SetActive(true);

        activeChunks.Enqueue(chunk);
        lastChunk = chunk;
        nextEntryPosition = chunk.ExitPosition;
        ChunkSpawned?.Invoke(chunk);
    }

    private void RecycleBehind()
    {
        float recycleBeforeX = CameraLeftEdge() - recycleBehindDistance;
        while (activeChunks.Count > 1 && activeChunks.Peek().ExitPosition.x < recycleBeforeX)
        {
            RoadChunk chunk = activeChunks.Dequeue();
            ChunkRecycled?.Invoke(chunk);
            pool.Release(chunk);
        }
    }

    /// <summary>Road surface height at a world X, if that part of the road currently exists.</summary>
    public bool TryGetSurfaceHeight(float x, out float height)
    {
        foreach (RoadChunk chunk in activeChunks)
        {
            Vector3 entry = chunk.EntryPosition;
            Vector3 exit = chunk.ExitPosition;
            if (x < entry.x || x > exit.x) continue;

            // Straight line between entry and exit: exact for single slopes, close enough for the long ones.
            height = Mathf.Lerp(entry.y, exit.y, Mathf.InverseLerp(entry.x, exit.x, x));
            return true;
        }

        height = 0f;
        return false;
    }

    private float CameraRightEdge() => viewCamera.transform.position.x + viewCamera.orthographicSize * viewCamera.aspect;

    private float CameraLeftEdge() => viewCamera.transform.position.x - viewCamera.orthographicSize * viewCamera.aspect;
}
