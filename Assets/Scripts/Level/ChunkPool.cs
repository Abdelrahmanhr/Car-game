using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Reuses chunk instances instead of instantiating and destroying them, avoiding GC spikes on mobile.
/// </summary>
public class ChunkPool
{
    private readonly Transform parent;
    private readonly Dictionary<RoadChunk, Stack<RoadChunk>> free = new Dictionary<RoadChunk, Stack<RoadChunk>>();

    public ChunkPool(Transform parent) => this.parent = parent;

    /// <summary>Create inactive instances up front so the first minute of play doesn't instantiate anything.</summary>
    public void Prewarm(RoadChunk prefab, int count)
    {
        Stack<RoadChunk> stack = GetStack(prefab);
        for (int i = 0; i < count; i++)
        {
            RoadChunk chunk = Create(prefab);
            chunk.gameObject.SetActive(false);
            stack.Push(chunk);
        }
    }

    /// <summary>Returns an INACTIVE chunk. Position it, then activate it.</summary>
    public RoadChunk Get(RoadChunk prefab)
    {
        Stack<RoadChunk> stack = GetStack(prefab);
        if (stack.Count > 0) return stack.Pop();

        RoadChunk chunk = Create(prefab);
        chunk.gameObject.SetActive(false);
        return chunk;
    }

    public void Release(RoadChunk chunk)
    {
        chunk.gameObject.SetActive(false);
        GetStack(chunk.SourcePrefab).Push(chunk);
    }

    private RoadChunk Create(RoadChunk prefab)
    {
        RoadChunk chunk = Object.Instantiate(prefab, parent);
        chunk.SourcePrefab = prefab;
        return chunk;
    }

    private Stack<RoadChunk> GetStack(RoadChunk prefab)
    {
        if (!free.TryGetValue(prefab, out Stack<RoadChunk> stack))
        {
            stack = new Stack<RoadChunk>();
            free.Add(prefab, stack);
        }
        return stack;
    }
}
