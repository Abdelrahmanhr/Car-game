using System;
using UnityEngine;

/// <summary>
/// Hold jump to charge (the car squashes down), release to jump with a single upward impulse.
/// Supports coyote time (start a jump shortly after leaving the ground) and a jump buffer
/// (a tap shortly before landing jumps on landing; holding through the landing starts a charge).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(GroundSensor), typeof(CarInput))]
public class CarJump : MonoBehaviour
{
    [Tooltip("Upward impulse applied on release (N·s). The change in upward speed is Jump Impulse / Rigidbody mass.")]
    [SerializeField, Min(0f)] private float jumpImpulse = 11f;

    [Tooltip("Shortest charge before the car can leave the ground (seconds), so the squash is always visible on a quick tap.")]
    [SerializeField, Min(0f)] private float minChargeTime = 0.1f;

    [Tooltip("How long after leaving the ground a charge can still start or be released into a jump (seconds).")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.1f;

    [Tooltip("A tap this long before landing still jumps on landing (seconds).")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.15f;

    [Tooltip("Minimum time between jumps (seconds). Stops the take-off frames from counting as ground.")]
    [SerializeField, Min(0f)] private float jumpCooldown = 0.2f;

    [Tooltip("Cancel downward speed before jumping, so jumps on a downhill are as high as on flat road.")]
    [SerializeField] private bool cancelFallingVelocity = true;

    /// <summary>Raised when the car starts squashing down.</summary>
    public event Action ChargeStarted;

    /// <summary>Raised when a charge ends without a jump (swipe, or drove off an edge).</summary>
    public event Action ChargeCanceled;

    /// <summary>Raised on the physics step the jump impulse is applied.</summary>
    public event Action Jumped;

    public bool IsCharging { get; private set; }
    public float LastJumpTime { get; private set; } = float.NegativeInfinity;

    private Rigidbody2D rb;
    private GroundSensor groundSensor;
    private CarInput input;
    private float chargeStartTime;
    private bool releaseQueued;
    private float lastPressTime = float.NegativeInfinity;
    private bool bufferedTap;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        groundSensor = GetComponent<GroundSensor>();
        input = GetComponent<CarInput>();
    }

    // Input is sampled every frame; physics reacts in FixedUpdate.
    private void Update()
    {
        if (input.JumpPressed)
        {
            lastPressTime = Time.time;
            bufferedTap = false;
        }

        if (input.JumpReleased)
        {
            if (IsCharging) releaseQueued = true;
            else if (Time.time - lastPressTime <= jumpBufferTime) bufferedTap = true;
        }

        if (input.JumpCanceled)
        {
            bufferedTap = false;
            if (IsCharging) CancelCharge();
        }
    }

    private void FixedUpdate()
    {
        float now = Time.time;

        if (!IsCharging)
        {
            bool tapStillBuffered = bufferedTap && now - lastPressTime <= jumpBufferTime;
            if (!tapStillBuffered) bufferedTap = false;

            if ((input.JumpHeld || tapStillBuffered) && CanJump()) StartCharge(releaseImmediately: tapStillBuffered && !input.JumpHeld);
            return;
        }

        if (releaseQueued)
        {
            // On the ground, wait out the minimum squash; in coyote time, jump right away.
            if (!groundSensor.IsGrounded || now - chargeStartTime >= minChargeTime)
            {
                Jump();
                return;
            }
        }

        if (!CanJump()) CancelCharge();
    }

    private bool CanJump()
    {
        float now = Time.time;
        bool cooledDown = now >= LastJumpTime + jumpCooldown;
        // Ground contact only counts if it happened after the previous jump's cooldown,
        // otherwise the take-off frames themselves would allow a second (coyote) jump.
        float lastGrounded = groundSensor.LastGroundedTime;
        bool recentlyGrounded = now - lastGrounded <= coyoteTime && lastGrounded >= LastJumpTime + jumpCooldown;
        return cooledDown && recentlyGrounded;
    }

    private void StartCharge(bool releaseImmediately)
    {
        IsCharging = true;
        chargeStartTime = Time.time;
        releaseQueued = releaseImmediately;
        bufferedTap = false;
        ChargeStarted?.Invoke();
    }

    private void CancelCharge()
    {
        IsCharging = false;
        releaseQueued = false;
        ChargeCanceled?.Invoke();
    }

    private void Jump()
    {
        IsCharging = false;
        releaseQueued = false;
        bufferedTap = false;
        lastPressTime = float.NegativeInfinity;

        if (cancelFallingVelocity)
        {
            Vector2 velocity = rb.linearVelocity;
            if (velocity.y < 0f)
            {
                velocity.y = 0f;
                rb.linearVelocity = velocity;
            }
        }

        rb.AddForce(Vector2.up * jumpImpulse, ForceMode2D.Impulse);
        LastJumpTime = Time.time;
        Jumped?.Invoke();
    }
}
