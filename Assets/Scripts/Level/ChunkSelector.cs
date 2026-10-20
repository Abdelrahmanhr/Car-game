using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Picks the next chunk with weighted randomness while enforcing the coherence rules in LevelGenSettings.
/// Plain C# so it can be unit-tested without a scene.
/// </summary>
public class ChunkSelector
{
    private readonly LevelGenSettings settings;
    private readonly System.Random random;
    private readonly List<RoadChunk> candidates = new List<RoadChunk>();
    private readonly List<float> candidateWeights = new List<float>();

    private int chunksPlaced;
    private int consecutiveSlopes;
    private RoadGrade lastExitGrade = RoadGrade.Flat;

    /// <summary>Road height at the current end of the level, relative to the start (units).</summary>
    public float CurrentHeight { get; private set; }

    public ChunkSelector(LevelGenSettings settings)
    {
        this.settings = settings;
        random = settings.Seed == 0 ? new System.Random() : new System.Random(settings.Seed);
    }

    public RoadChunk Next()
    {
        if (chunksPlaced < settings.StartFlatChunks) return Accept(settings.FlatChunk);

        candidates.Clear();
        candidateWeights.Clear();
        float totalWeight = 0f;

        foreach (LevelGenSettings.WeightedChunk option in settings.Chunks)
        {
            if (option.prefab == null || option.weight <= 0f || !IsAllowed(option.prefab)) continue;

            float weight = option.weight;
            if (MovesTowardMiddleNearEdge(option.prefab)) weight *= settings.TowardMiddleWeightMultiplier;

            candidates.Add(option.prefab);
            candidateWeights.Add(weight);
            totalWeight += weight;
        }

        if (candidates.Count == 0) return Accept(settings.FlatChunk);

        float roll = (float)random.NextDouble() * totalWeight;
        for (int i = 0; i < candidates.Count; i++)
        {
            roll -= candidateWeights[i];
            if (roll <= 0f) return Accept(candidates[i]);
        }
        return Accept(candidates[candidates.Count - 1]);
    }

    private bool IsAllowed(RoadChunk chunk)
    {
        float delta = chunk.HeightDelta;
        float newHeight = CurrentHeight + delta;

        // Height band, and no further drift once close to a limit.
        if (newHeight > settings.MaxHeight || newHeight < settings.MinHeight) return false;
        if (CurrentHeight >= settings.MaxHeight - settings.EdgeMargin && delta > 0f) return false;
        if (CurrentHeight <= settings.MinHeight + settings.EdgeMargin && delta < 0f) return false;

        // Up straight into down (or the reverse) makes crests and dips the car can't drive cleanly.
        int previousDirection = System.Math.Sign((int)lastExitGrade);
        int nextDirection = System.Math.Sign((int)chunk.EntryGrade);
        if (settings.RequireFlatBetweenReversals && previousDirection != 0 && nextDirection != 0 && previousDirection != nextDirection)
            return false;

        if (!settings.AllowSteepAfterSteep && IsSteep(lastExitGrade) && IsSteep(chunk.EntryGrade)) return false;

        if (chunk.IsSlope && consecutiveSlopes >= settings.MaxConsecutiveSlopes) return false;

        return true;
    }

    private bool MovesTowardMiddleNearEdge(RoadChunk chunk)
    {
        float delta = chunk.HeightDelta;
        bool nearTop = CurrentHeight >= settings.MaxHeight - settings.EdgeMargin;
        bool nearBottom = CurrentHeight <= settings.MinHeight + settings.EdgeMargin;
        return (nearTop && delta < 0f) || (nearBottom && delta > 0f);
    }

    private static bool IsSteep(RoadGrade grade) => grade == RoadGrade.SteepUp || grade == RoadGrade.SteepDown;

    private RoadChunk Accept(RoadChunk chunk)
    {
        chunksPlaced++;
        consecutiveSlopes = chunk.IsSlope ? consecutiveSlopes + 1 : 0;
        lastExitGrade = chunk.ExitGrade;
        CurrentHeight += chunk.HeightDelta;
        return chunk;
    }
}
