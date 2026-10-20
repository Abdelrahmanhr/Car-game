using System;
using UnityEngine;

/// <summary>All tuning for how the endless road is put together.</summary>
[CreateAssetMenu(fileName = "LevelGenSettings", menuName = "Car Game/Level Gen Settings")]
public class LevelGenSettings : ScriptableObject
{
    [Serializable]
    public struct WeightedChunk
    {
        [Tooltip("Chunk prefab with a RoadChunk component.")]
        public RoadChunk prefab;

        [Tooltip("Relative chance of being picked. 0 = never.")]
        [Min(0f)] public float weight;
    }

    [Header("Chunks")]
    [Tooltip("Flat road. Used for the start and whenever no other chunk satisfies the rules.")]
    [SerializeField] private RoadChunk flatChunk;

    [Tooltip("All chunks the generator may pick from, with weights. Include the flat chunk here too.")]
    [SerializeField] private WeightedChunk[] chunks = Array.Empty<WeightedChunk>();

    [Header("Start")]
    [Tooltip("Number of flat chunks at the start of a run, so the car can get up to speed.")]
    [SerializeField, Min(0)] private int startFlatChunks = 12;

    [Header("Height band (units, relative to the start height)")]
    [Tooltip("The road never goes below this.")]
    [SerializeField] private float minHeight = -6f;

    [Tooltip("The road never goes above this.")]
    [SerializeField] private float maxHeight = 6f;

    [Tooltip("Within this distance of a limit, chunks that move further toward it are not allowed.")]
    [SerializeField, Min(0f)] private float edgeMargin = 1.5f;

    [Tooltip("Within the edge margin, chunks that move back toward the middle get their weight multiplied by this.")]
    [SerializeField, Min(1f)] private float towardMiddleWeightMultiplier = 3f;

    [Header("Slope rules")]
    [Tooltip("Maximum number of slope chunks in a row before a flat chunk is forced.")]
    [SerializeField, Min(1)] private int maxConsecutiveSlopes = 2;

    [Tooltip("Require flat road between uphill and downhill. Without it you get crests the car's belly scrapes on and dips that bounce it.")]
    [SerializeField] private bool requireFlatBetweenReversals = true;

    [Tooltip("Allow a steep edge to be followed directly by another steep edge.")]
    [SerializeField] private bool allowSteepAfterSteep;

    [Header("Randomness")]
    [Tooltip("Random seed. 0 = different every run.")]
    [SerializeField] private int seed;

    public RoadChunk FlatChunk => flatChunk;
    public WeightedChunk[] Chunks => chunks;
    public int StartFlatChunks => startFlatChunks;
    public float MinHeight => minHeight;
    public float MaxHeight => maxHeight;
    public float EdgeMargin => edgeMargin;
    public float TowardMiddleWeightMultiplier => towardMiddleWeightMultiplier;
    public int MaxConsecutiveSlopes => maxConsecutiveSlopes;
    public bool RequireFlatBetweenReversals => requireFlatBetweenReversals;
    public bool AllowSteepAfterSteep => allowSteepAfterSteep;
    public int Seed => seed;
}
