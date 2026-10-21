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
    [Tooltip("Flat road. Used for the start, between slopes, and whenever no other chunk satisfies the rules.")]
    [SerializeField] private RoadChunk flatChunk;

    [Tooltip("All chunks the generator may pick from, with weights. Include the flat chunk here too; a high flat weight keeps the road mostly straight.")]
    [SerializeField] private WeightedChunk[] chunks = Array.Empty<WeightedChunk>();

    [Header("Start")]
    [Tooltip("Number of flat chunks at the start of a run.")]
    [SerializeField, Min(0)] private int startFlatChunks = 12;

    [Header("Slopes")]
    [Tooltip("Minimum flat chunks between any two slopes. At least 1, which also rules out up-into-down crests and dips.")]
    [SerializeField, Min(1)] private int minFlatsBetweenSlopes = 4;

    [Tooltip("Minimum flat chunks after an up slope, so a launch off it lands on straight road.")]
    [SerializeField, Min(1)] private int minFlatsAfterUpSlope = 6;

    [Tooltip("Up slopes only spawn while the car is at least this fast (units/second), so it can launch off them. " +
             "Chunks spawn about 2 seconds ahead of the car, so this is the speed then.")]
    [SerializeField, Min(0f)] private float minSpeedForUpSlopes = 18f;

    [Header("Height band (units, relative to the start height)")]
    [Tooltip("The road never goes below this.")]
    [SerializeField] private float minHeight = -6f;

    [Tooltip("The road never goes above this.")]
    [SerializeField] private float maxHeight = 6f;

    [Tooltip("Within this distance of a limit, chunks that move further toward it are not allowed.")]
    [SerializeField, Min(0f)] private float edgeMargin = 1.5f;

    [Tooltip("Within the edge margin, chunks that move back toward the middle get their weight multiplied by this.")]
    [SerializeField, Min(1f)] private float towardMiddleWeightMultiplier = 3f;

    [Header("Randomness")]
    [Tooltip("Random seed. 0 = different every run.")]
    [SerializeField] private int seed;

    public RoadChunk FlatChunk => flatChunk;
    public WeightedChunk[] Chunks => chunks;
    public int StartFlatChunks => startFlatChunks;
    public int MinFlatsBetweenSlopes => minFlatsBetweenSlopes;
    public int MinFlatsAfterUpSlope => minFlatsAfterUpSlope;
    public float MinSpeedForUpSlopes => minSpeedForUpSlopes;
    public float MinHeight => minHeight;
    public float MaxHeight => maxHeight;
    public float EdgeMargin => edgeMargin;
    public float TowardMiddleWeightMultiplier => towardMiddleWeightMultiplier;
    public int Seed => seed;
}
