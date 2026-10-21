using System.Collections.Generic;

/// <summary>
/// Picks the next chunk with weighted randomness while enforcing the rules in LevelGenSettings:
/// mostly straight road, single slopes separated by flat road, and up slopes only at launch speed.
/// Plain C# so it can be unit-tested without a scene.
/// </summary>
public class ChunkSelector
{
    private readonly LevelGenSettings settings;
    private readonly System.Random random;
    private readonly List<RoadChunk> candidates = new List<RoadChunk>();
    private readonly List<float> candidateWeights = new List<float>();

    private int chunksPlaced;
    private int flatsSinceSlope = int.MaxValue / 2;
    private bool lastSlopeWentUp;

    /// <summary>Road height at the current end of the level, relative to the start (units).</summary>
    public float CurrentHeight { get; private set; }

    public ChunkSelector(LevelGenSettings settings)
    {
        this.settings = settings;
        random = settings.Seed == 0 ? new System.Random() : new System.Random(settings.Seed);
    }

    /// <param name="carSpeed">The car's current horizontal speed, which gates up slopes.</param>
    public RoadChunk Next(float carSpeed)
    {
        if (chunksPlaced < settings.StartFlatChunks) return Accept(settings.FlatChunk);

        candidates.Clear();
        candidateWeights.Clear();
        float totalWeight = 0f;

        foreach (LevelGenSettings.WeightedChunk option in settings.Chunks)
        {
            if (option.prefab == null || option.weight <= 0f || !IsAllowed(option.prefab, carSpeed)) continue;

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

    private bool IsAllowed(RoadChunk chunk, float carSpeed)
    {
        if (chunk.IsFlat) return true;

        float delta = chunk.HeightDelta;
        float newHeight = CurrentHeight + delta;

        // Height band, and no further drift once close to a limit.
        if (newHeight > settings.MaxHeight || newHeight < settings.MinHeight) return false;
        if (CurrentHeight >= settings.MaxHeight - settings.EdgeMargin && delta > 0f) return false;
        if (CurrentHeight <= settings.MinHeight + settings.EdgeMargin && delta < 0f) return false;

        // Straight road between slopes; extra landing room after a launch ramp.
        if (flatsSinceSlope < settings.MinFlatsBetweenSlopes) return false;
        if (lastSlopeWentUp && flatsSinceSlope < settings.MinFlatsAfterUpSlope) return false;

        // Up slopes are launch ramps: only when the car is fast enough to fly off them.
        if (delta > 0f && carSpeed < settings.MinSpeedForUpSlopes) return false;

        return true;
    }

    private bool MovesTowardMiddleNearEdge(RoadChunk chunk)
    {
        float delta = chunk.HeightDelta;
        bool nearTop = CurrentHeight >= settings.MaxHeight - settings.EdgeMargin;
        bool nearBottom = CurrentHeight <= settings.MinHeight + settings.EdgeMargin;
        return (nearTop && delta < 0f) || (nearBottom && delta > 0f);
    }

    private RoadChunk Accept(RoadChunk chunk)
    {
        chunksPlaced++;
        if (chunk.IsFlat)
        {
            flatsSinceSlope++;
        }
        else
        {
            flatsSinceSlope = 0;
            lastSlopeWentUp = chunk.HeightDelta > 0f;
        }
        CurrentHeight += chunk.HeightDelta;
        return chunk;
    }
}
