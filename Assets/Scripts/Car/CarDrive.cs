using UnityEngine;

/// <summary>
/// Auto-drives the car forward by pushing it along the ground surface toward a target speed.
/// It only pushes, never brakes, so gravity still slows the car uphill and speeds it up downhill.
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(GroundSensor))]
public class CarDrive : MonoBehaviour
{
    [Header("Speed")]
    [Tooltip("Forward speed the car drives toward at the start of a run (units/second).")]
    [SerializeField, Min(0f)] private float startTargetSpeed = 16f;

    [Tooltip("Start the run already moving at Start Target Speed instead of accelerating from zero.")]
    [SerializeField] private bool launchAtStartSpeed = true;

    [Tooltip("How much the target speed rises per second of driving (units/second²). 0 = no ramp-up.")]
    [SerializeField, Min(0f)] private float targetSpeedRampPerSecond = 0.1f;

    [Tooltip("The ramp-up stops at this target speed (units/second).")]
    [SerializeField, Min(0f)] private float maxTargetSpeed = 24f;

    [Tooltip("Hard cap on horizontal speed, e.g. when rolling downhill (units/second). Keep it above Max Target Speed.")]
    [SerializeField, Min(0f)] private float maxSpeed = 32f;

    [Header("Drive")]
    [Tooltip("Largest acceleration the drive can add (units/second²). Holding speed on a slope of angle θ needs more than " +
             "g × gravityScale × sin(θ): with gravity 9.81 and Gravity Scale 2 that is ≈6.5 on the steep 19.5° slope " +
             "and ≈2.4 on the gentle 7° one. Above that, the car keeps its speed up launch ramps.")]
    [SerializeField, Min(0f)] private float acceleration = 8f;

    private Rigidbody2D rb;
    private GroundSensor groundSensor;
    private float driveTime;

    /// <summary>The speed the drive is currently aiming for, including ramp-up.</summary>
    public float CurrentTargetSpeed => Mathf.Min(startTargetSpeed + targetSpeedRampPerSecond * driveTime, maxTargetSpeed);

    /// <summary>Speed along the ground surface (or horizontal speed while airborne).</summary>
    public float ForwardSpeed => Vector2.Dot(rb.linearVelocity, groundSensor.GroundTangent);

    /// <summary>Horizontal speed (units/second), positive = moving right.</summary>
    public float Speed => rb.linearVelocity.x;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        groundSensor = GetComponent<GroundSensor>();
    }

    private void Start()
    {
        if (launchAtStartSpeed) rb.linearVelocity = new Vector2(startTargetSpeed, rb.linearVelocity.y);
    }

    private void FixedUpdate()
    {
        driveTime += Time.fixedDeltaTime;

        if (groundSensor.IsGrounded)
        {
            // Close the speed gap within one step, but never faster than `acceleration` and never backwards.
            float speedGap = CurrentTargetSpeed - ForwardSpeed;
            float accel = Mathf.Clamp(speedGap / Time.fixedDeltaTime, 0f, acceleration);
            rb.AddForce(groundSensor.GroundTangent * (accel * rb.mass), ForceMode2D.Force);
        }

        Vector2 velocity = rb.linearVelocity;
        if (velocity.x > maxSpeed)
        {
            velocity.x = maxSpeed;
            rb.linearVelocity = velocity;
        }
    }

    /// <summary>Restart the speed ramp, e.g. when a new run begins.</summary>
    public void ResetRamp() => driveTime = 0f;
}
