using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hops the car between the road it drives on and the back road behind the near row of buildings
/// (W / S, or swipe up / down). Only through a gap: the hop is refused if a near building would stand between the
/// two roads at the moment the car passes their row. Visual only: the physics stays on the front road, while the
/// car's look is lifted onto the back road, drawn a little smaller (further away) and behind the near buildings
/// (via the root's Sorting Group).
/// </summary>
[DefaultExecutionOrder(40)]
[RequireComponent(typeof(Rigidbody2D), typeof(CarInput), typeof(SortingGroup))]
public class CarRoadSwitch : MonoBehaviour
{
    [Tooltip("The Visual child (sprite + Animator). Lifted onto the back road.")]
    [SerializeField] private Transform visual;

    [Tooltip("The near row of buildings, between the two roads. Set by the setup on the car in the scene.")]
    [SerializeField] private ParallaxScatter nearBuildings;

    [Tooltip("How much higher the back road is drawn than the front road (units).")]
    [SerializeField] private float backRoadHeight = 1.5f;

    [Tooltip("Size of the car on the back road, so it looks further away. 1 = same size as on the front road.")]
    [SerializeField, Range(0.5f, 1f)] private float backRoadScale = 0.85f;

    [Tooltip("Distance from the car's centre down to where its tyres touch the road (units). Keeps the tyres on the road when the car is drawn smaller.")]
    [SerializeField, Min(0f)] private float tyreDepth = 1.25f;

    [Tooltip("Sorting order of the whole car on the back road: behind the near buildings, in front of the back road.")]
    [SerializeField] private int backRoadSortingOrder = -72;

    [Tooltip("How long a hop takes (seconds).")]
    [SerializeField, Min(0.05f)] private float hopDuration = 0.3f;

    [Tooltip("Extra height at the middle of a hop (units).")]
    [SerializeField, Min(0f)] private float hopArc = 1f;

    [Tooltip("Half the car's width (units), for checking it fits through a gap between buildings.")]
    [SerializeField, Min(0f)] private float carHalfWidth = 1.9f;

    [Tooltip("Extra room the gap must have on each side of the car (units). Negative lets the car clip building edges.")]
    [SerializeField] private float clearance = 0.25f;

    /// <summary>Raised when a hop starts; true = toward the back road.</summary>
    public event Action<bool> HopStarted;

    /// <summary>Raised when W/S was pressed but a building is in the way. Hook for a bump sound or shake.</summary>
    public event Action Blocked;

    public bool OnBackRoad { get; private set; }

    public bool IsHopping { get; private set; }

    /// <summary>Offset of the car's look from its physics body.</summary>
    public Vector3 VisualOffset { get; private set; }

    /// <summary>Size of the car's look: 1 on the front road, Back Road Scale on the back road.</summary>
    public float VisualScale { get; private set; } = 1f;

    private Rigidbody2D rb;
    private CarInput input;
    private SortingGroup sortingGroup;
    private int frontSortingOrder;
    private float hopStartTime;
    private float depth;   // 0 = on the front road, 1 = on the back road
    private float arc;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        input = GetComponent<CarInput>();
        sortingGroup = GetComponent<SortingGroup>();
        frontSortingOrder = sortingGroup.sortingOrder;
    }

    private void Update()
    {
        if (IsHopping) UpdateHop();
        else if (input.RoadSwitchPressed > 0 && !OnBackRoad) TryHop();
        else if (input.RoadSwitchPressed < 0 && OnBackRoad) TryHop();

        // Every frame rather than only while hopping, so the settings can be tuned live.
        VisualScale = Mathf.Lerp(1f, backRoadScale, depth);
        // Shrinking around the centre lifts the tyres off the road; drop the car by the same amount.
        float height = backRoadHeight * depth + arc - tyreDepth * (1f - VisualScale);
        VisualOffset = new Vector3(0f, height, 0f);
    }

    // CarSpinEffects applies VisualScale to the visual, together with its spin smear.
    private void LateUpdate() => visual.localPosition = VisualOffset;

    /// <summary>Where a point on the car (in its local space, e.g. the tailpipe) is drawn, after the lift and shrink.</summary>
    public Vector3 ToVisual(Vector3 localPoint) => localPoint * VisualScale + VisualOffset;

    private void TryHop()
    {
        if (BuildingInTheWay())
        {
            Blocked?.Invoke();
            return;
        }

        IsHopping = true;
        hopStartTime = Time.time;
        HopStarted?.Invoke(!OnBackRoad);
    }

    private void UpdateHop()
    {
        float t = Mathf.Clamp01((Time.time - hopStartTime) / hopDuration);
        float eased = Mathf.SmoothStep(0f, 1f, t);
        depth = OnBackRoad ? 1f - eased : eased;
        arc = hopArc * 4f * t * (1f - t);

        // Halfway through, the car passes the row of near buildings and changes which side of them it is drawn on.
        bool goingBack = !OnBackRoad;
        sortingGroup.sortingOrder = goingBack == t >= 0.5f ? backRoadSortingOrder : frontSortingOrder;

        if (t < 1f) return;
        IsHopping = false;
        OnBackRoad = goingBack;
    }

    /// <summary>Would a near building overlap the car halfway through the hop, when it crosses their row?</summary>
    private bool BuildingInTheWay()
    {
        if (nearBuildings == null) return false;

        // The camera keeps up with the car, so the buildings move along at Follow × the car's speed:
        // relative to them the car moves at (1 - Follow) × its speed.
        float crossingTime = hopDuration * 0.5f;
        float ahead = (1f - nearBuildings.HorizontalFollow) * rb.linearVelocity.x * crossingTime;
        float x = rb.position.x + ahead;
        float halfWidth = carHalfWidth + clearance;
        return nearBuildings.Overlaps(x - halfWidth, x + halfWidth);
    }
}
