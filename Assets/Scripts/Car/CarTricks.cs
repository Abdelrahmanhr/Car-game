using System;
using UnityEngine;

/// <summary>
/// Mid-air spins around the car's vertical axis, either way round: A spins left, D spins right.
/// A tap does a half turn, so the car ends up facing the other way and keeps moving forward ("in reverse").
/// Holding the key keeps it spinning smoothly; on release it finishes the half turn it is in.
/// Landing mid-spin is a sloppy landing: the car snaps to the nearest facing and loses speed.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(GroundSensor), typeof(CarInput))]
public class CarTricks : MonoBehaviour
{
    [Tooltip("How long one half turn takes (seconds). Holding the spin keeps going at this speed.")]
    [SerializeField, Min(0.05f)] private float turnaroundDuration = 0.2f;

    [Tooltip("Earliest a trick can start after leaving the ground (seconds), so bumps don't count as air.")]
    [SerializeField, Min(0f)] private float minAirTimeForTrick = 0.08f;

    [Tooltip("Fraction of horizontal speed kept after a sloppy landing (landing mid-spin).")]
    [SerializeField, Range(0f, 1f)] private float sloppyLandingSpeedKept = 0.6f;

    /// <summary>Raised when a spin starts.</summary>
    public event Action TrickStarted;

    /// <summary>Raised when a spin finishes in the air, with the number of half turns it made. Hook for scoring later.</summary>
    public event Action<int> TrickCompleted;

    /// <summary>Raised when the car lands mid-spin.</summary>
    public event Action SloppyLanding;

    /// <summary>True after an odd number of half turns: the car drives forward while facing backward.</summary>
    public bool IsFacingBackward { get; private set; }

    public bool IsSpinning { get; private set; }

    /// <summary>1 = spinning (or last spun) right, -1 = left.</summary>
    public int SpinDirection { get; private set; } = 1;

    /// <summary>
    /// Which way the car faces around its vertical axis (degrees): 0 = forward, 180 = backward.
    /// Between those while spinning; it keeps counting past 360 during a long spin.
    /// </summary>
    public float SpinAngle { get; private set; }

    public float TurnaroundDuration => turnaroundDuration;

    private Rigidbody2D rb;
    private GroundSensor groundSensor;
    private CarInput input;
    private float startAngle;
    private float targetAngle;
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
        if (IsSpinning)
        {
            Spin();
            return;
        }

        // Held counts too, so holding A or D through the take-off spins as soon as the car is high enough.
        int direction = input.SpinPressed != 0 ? input.SpinPressed : input.SpinHeld;
        bool airborneLongEnough = !groundSensor.IsGrounded && Time.time - leftGroundTime >= minAirTimeForTrick;
        if (direction != 0 && airborneLongEnough)
        {
            IsSpinning = true;
            SpinDirection = direction;
            startAngle = SpinAngle;
            targetAngle = NextHalfTurn(SpinAngle, SpinDirection);
            TrickStarted?.Invoke();
        }
    }

    private void Spin()
    {
        SpinAngle += SpinDirection * (180f / turnaroundDuration) * Time.deltaTime;

        // Held: the stopping point keeps moving one half turn ahead, so the spin never ends.
        if (input.SpinHeld == SpinDirection)
        {
            targetAngle = NextHalfTurn(SpinAngle, SpinDirection);
            return;
        }

        if ((SpinAngle - targetAngle) * SpinDirection < 0f) return;

        int halfTurns = Mathf.RoundToInt(Mathf.Abs(targetAngle - startAngle) / 180f);
        StopAt(targetAngle);
        TrickCompleted?.Invoke(halfTurns);
    }

    private void OnLeftGround() => leftGroundTime = Time.time;

    private void OnLanded()
    {
        if (!IsSpinning) return;

        // Snap to whichever facing the spin was closer to.
        StopAt(Mathf.Round(SpinAngle / 180f) * 180f);

        Vector2 velocity = rb.linearVelocity;
        velocity.x *= sloppyLandingSpeedKept;
        rb.linearVelocity = velocity;
        SloppyLanding?.Invoke();
    }

    /// <summary>End the spin on a half turn (a multiple of 180°).</summary>
    private void StopAt(float angle)
    {
        IsSpinning = false;
        SpinAngle = Mathf.Repeat(angle, 360f);
        IsFacingBackward = SpinAngle > 90f && SpinAngle < 270f;
    }

    /// <summary>The next multiple of 180° strictly past the angle, in the given direction.</summary>
    private static float NextHalfTurn(float angle, int direction)
    {
        float halfTurns = angle / 180f;
        float next = direction > 0 ? Mathf.Floor(halfTurns) + 1f : Mathf.Ceil(halfTurns) - 1f;
        return next * 180f;
    }
}
