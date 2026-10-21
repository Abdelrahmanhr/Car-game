using UnityEngine;

/// <summary>Steepness and direction of the road at a chunk's entry or exit edge.</summary>
public enum RoadGrade
{
    SteepDown = -2,
    GentleDown = -1,
    Flat = 0,
    GentleUp = 1,
    SteepUp = 2,
}

/// <summary>
/// One piece of road. Its Entry point is snapped to the previous chunk's Exit point.
/// The surface collider is an EdgeCollider2D whose ghost (adjacent) points are linked to the neighbours,
/// so wheels roll across seams without snagging.
/// </summary>
[RequireComponent(typeof(EdgeCollider2D))]
public class RoadChunk : MonoBehaviour
{
    [Tooltip("Road surface at the left edge. The previous chunk's Exit is snapped here.")]
    [SerializeField] private Transform entry;

    [Tooltip("Road surface at the right edge. The next chunk's Entry is snapped here.")]
    [SerializeField] private Transform exit;

    [Tooltip("Grade of the road where it enters this chunk. Used by the level generator's coherence rules.")]
    [SerializeField] private RoadGrade entryGrade;

    [Tooltip("Grade of the road where it leaves this chunk.")]
    [SerializeField] private RoadGrade exitGrade;

    private EdgeCollider2D edge;
    private Vector2[] points;

    public RoadGrade EntryGrade => entryGrade;
    public RoadGrade ExitGrade => exitGrade;
    public Vector3 EntryPosition => entry.position;
    public Vector3 ExitPosition => exit.position;

    /// <summary>Exit height minus entry height (units). Negative goes downhill.</summary>
    public float HeightDelta => exit.localPosition.y - entry.localPosition.y;

    public bool IsSlope => Mathf.Abs(HeightDelta) > 0.001f || entryGrade != RoadGrade.Flat || exitGrade != RoadGrade.Flat;

    public bool IsFlat => !IsSlope;

    /// <summary>The prefab this instance was created from; set by the pool.</summary>
    public RoadChunk SourcePrefab { get; set; }

    private void Awake()
    {
        edge = GetComponent<EdgeCollider2D>();
        points = edge.points; // Cached once; the shape never changes at runtime.
    }

    /// <summary>Move the chunk so its Entry sits exactly on the given world position.</summary>
    public void PlaceEntryAt(Vector3 worldPosition)
    {
        Vector3 entryOffset = entry.position - transform.position;
        transform.position = worldPosition - entryOffset;
    }

    /// <summary>Link this chunk's collider to the chunk before it, so the seam is smooth for both.</summary>
    public void ConnectAfter(RoadChunk previous)
    {
        Vector2 previousSecondLast = previous.transform.TransformPoint(previous.points[previous.points.Length - 2]);
        Vector2 thisSecond = transform.TransformPoint(points[1]);

        edge.adjacentStartPoint = transform.InverseTransformPoint(previousSecondLast);
        edge.useAdjacentStartPoint = true;

        previous.edge.adjacentEndPoint = previous.transform.InverseTransformPoint(thisSecond);
        previous.edge.useAdjacentEndPoint = true;
    }

    /// <summary>Clear neighbour links, e.g. before reuse from the pool.</summary>
    public void Disconnect()
    {
        edge.useAdjacentStartPoint = false;
        edge.useAdjacentEndPoint = false;
    }
}
