using System;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Hops the car between the road it drives on and the back road behind the near row of buildings
/// (W / S, or swipe up / down). Only through a gap: the hop is refused if a near building would stand between the
/// two roads at the moment the car passes their row. Visual only: the physics stays on the front road, while the
/// car's look is lifted onto the back road, drawn smaller (further away) and behind the near buildings
/// (via the root's Sorting Group). During the hop the car rolls over using the flip sprite sheets, which draw the
/// shrink themselves; Back Road Scale should match the size of their small car so nothing jumps when the hop ends.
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

    [Tooltip("Size of the car on the back road, so it looks further away. 1 = same size as on the front road. " +
             "With flip frames set, match the small car in them (≈0.42: 25 px wide against the 60 px drive sprite).")]
    [SerializeField, Range(0.3f, 1f)] private float backRoadScale = 0.42f;

    [Tooltip("Distance from the car's centre down to where its tyres touch the road (units). Keeps the tyres on the road when the car is drawn smaller.")]
    [SerializeField, Min(0f)] private float tyreDepth = 1.25f;

    [Tooltip("Sorting order of the whole car on the back road: behind the near buildings, in front of the back road.")]
    [SerializeField] private int backRoadSortingOrder = -72;

    [Tooltip("How long a hop takes (seconds). The flip frames are spread over it.")]
    [SerializeField, Min(0.05f)] private float hopDuration = 0.45f;

    [Tooltip("Extra height at the middle of a hop (units).")]
    [SerializeField, Min(0f)] private float hopArc = 1f;

    [Tooltip("Hop toward the back road: the car flips over and shrinks, drawn at full scale (the frames do the shrinking). " +
             "Empty = no flip, just scale the drive sprite.")]
    [SerializeField] private Sprite[] toBackFrames;

    [Tooltip("Hop toward the front road: the small car flips over and grows back to full size.")]
    [SerializeField] private Sprite[] toFrontFrames;

    [Tooltip("How much higher the small car's tyres sit in the flip frames than the big car's (units). " +
             "Taken off the hop height so the tyres land on the back road.")]
    [SerializeField] private float flipArtLift = 9f / 16f;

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

    /// <summary>How big the car looks: 1 on the front road, Back Road Scale on the back road. For things attached to it.</summary>
    public float VisualScale { get; private set; } = 1f;

    /// <summary>Scale to draw the Visual child at. 1 during a flip, whose frames are drawn already shrunk.</summary>
    public float SpriteScale { get; private set; } = 1f;

    /// <summary>The flip frame to show this frame, or null when not hopping (or no flip frames are set).</summary>
    public Sprite FlipSprite { get; private set; }

    private Rigidbody2D rb;
    private CarInput input;
    private SortingGroup sortingGroup;
    private int frontSortingOrder;
    private float hopStartTime;
    private float depth;   // 0 = on the front road, 1 = on the back road
    private float arc;
    private float hopProgress;  // 0..1 through the hop, not eased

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
        Sprite[] frames = OnBackRoad ? toFrontFrames : toBackFrames;
        FlipSprite = IsHopping && frames != null && frames.Length > 0
            ? frames[Mathf.Min((int)(hopProgress * frames.Length), frames.Length - 1)]
            : null;

        float height;
        if (FlipSprite != null)
        {
            // The frames shrink the car themselves (around its tyres, which they lift by Flip Art Lift), so draw them
            // at full scale. At either end of the hop this lines up with the scaled drive sprite.
            SpriteScale = 1f;
            height = (backRoadHeight - flipArtLift) * depth + arc;
        }
        else
        {
            SpriteScale = VisualScale;
            // Shrinking around the centre lifts the tyres off the road; drop the car by the same amount.
            height = backRoadHeight * depth + arc - tyreDepth * (1f - VisualScale);
        }
        VisualOffset = new Vector3(0f, height, 0f);
    }

    // CarSpinEffects applies SpriteScale to the visual, together with its spin smear.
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
        hopProgress = 0f;
        HopStarted?.Invoke(!OnBackRoad);
    }

    private void UpdateHop()
    {
        float t = Mathf.Clamp01((Time.time - hopStartTime) / hopDuration);
        hopProgress = t;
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
