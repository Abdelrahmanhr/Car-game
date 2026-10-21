using System;
using UnityEngine;

/// <summary>
/// Mid-air turnaround trick. Each completed turnaround flips which way the car faces; the car keeps
/// moving forward either way (driving "in reverse" after an odd number of turnarounds).
/// Landing before a turnaround finishes is a sloppy landing: the car snaps to the nearest facing and loses speed.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(GroundSensor), typeof(CarInput))]
public class CarTricks : MonoBehaviour
{
    [Tooltip("How long one turnaround takes (seconds). The animation is sped up or slowed down to match.")]
    [SerializeField, Min(0.05f)] private float turnaroundDuration = 0.45f;

    [Tooltip("Earliest a trick can start after leaving the ground (seconds), so bumps don't count as air.")]
    [SerializeField, Min(0f)] private float minAirTimeForTrick = 0.08f;

    [Tooltip("Fraction of horizontal speed kept after a sloppy landing (landing mid-turnaround).")]
    [SerializeField, Range(0f, 1f)] private float sloppyLandingSpeedKept = 0.6f;

    /// <summary>Raised when a turnaround starts.</summary>
    public event Action TrickStarted;

    /// <summary>Raised when a turnaround finishes in the air. Hook for scoring later.</summary>
    public event Action TrickCompleted;

    /// <summary>Raised when the car lands mid-turnaround.</summary>
    public event Action SloppyLanding;

    /// <summary>True after an odd number of completed turnarounds: the car drives forward while facing backward.</summary>
    public bool IsFacingBackward { get; private set; }

    public bool IsSpinning { get; private set; }

    public float TurnaroundDuration => turnaroundDuration;

    private Rigidbody2D rb;
    private GroundSensor groundSensor;
    private CarInput input;
    private float spinStartTime;
    private float leftGroundTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        groundSensor = GetComponent<GroundSensor>();
        input = GetComponent<CarInput>();
    }

    private void OnEnable()
    {
        groundSensor.Landed += OnLanded;
        groundSensor.LeftGround += OnLeftGround;
    }

    private void OnDisable()
    {
        groundSensor.Landed -= OnLanded;
        groundSensor.LeftGround -= OnLeftGround;
    }

    private void Update()
    {
        if (IsSpinning && Time.time - spinStartTime >= turnaroundDuration)
        {
            IsSpinning = false;
            IsFacingBackward = !IsFacingBackward;
            TrickCompleted?.Invoke();
        }

        bool airborneLongEnough = !groundSensor.IsGrounded && Time.time - leftGroundTime >= minAirTimeForTrick;
        if (input.TrickPressed && airborneLongEnough && !IsSpinning)
        {
            IsSpinning = true;
            spinStartTime = Time.time;
            TrickStarted?.Invoke();
        }
    }

    private void OnLeftGround() => leftGroundTime = Time.time;

    private void OnLanded()
    {
        if (!IsSpinning) return;

        // Snap to whichever facing the spin was closer to.
        float progress = (Time.time - spinStartTime) / turnaroundDuration;
        if (progress >= 0.5f) IsFacingBackward = !IsFacingBackward;
        IsSpinning = false;

        Vector2 velocity = rb.linearVelocity;
        velocity.x *= sloppyLandingSpeedKept;
        rb.linearVelocity = velocity;
        SloppyLanding?.Invoke();
    }
}
