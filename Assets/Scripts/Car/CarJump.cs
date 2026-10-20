using System;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Makes the car jump with a single upward impulse when the Jump action is pressed.
/// Supports coyote time (jump shortly after leaving the ground) and a jump buffer (press shortly before landing).
/// </summary>
[RequireComponent(typeof(Rigidbody2D), typeof(GroundSensor))]
public class CarJump : MonoBehaviour
{
    [Tooltip("The Jump action (Player/Jump in InputSystem_Actions). Space, gamepad South and screen taps are bound to it.")]
    [SerializeField] private InputActionReference jumpAction;

    [Tooltip("Upward impulse applied on jump (N·s). The change in upward speed is Jump Impulse / Rigidbody mass.")]
    [SerializeField, Min(0f)] private float jumpImpulse = 10f;

    [Tooltip("How long after leaving the ground a jump is still allowed (seconds).")]
    [SerializeField, Min(0f)] private float coyoteTime = 0.1f;

    [Tooltip("How long a jump press is remembered while the car can't jump yet, e.g. just before landing (seconds).")]
    [SerializeField, Min(0f)] private float jumpBufferTime = 0.12f;

    [Tooltip("Minimum time between jumps (seconds). Stops one press from jumping twice while the wheels are still near the ground.")]
    [SerializeField, Min(0f)] private float jumpCooldown = 0.2f;

    [Tooltip("Cancel downward speed before jumping, so jumps on a downhill are as high as on flat road.")]
    [SerializeField] private bool cancelFallingVelocity = true;

    /// <summary>Raised on the physics step the jump impulse is applied.</summary>
    public event Action Jumped;

    public float LastJumpTime { get; private set; } = float.NegativeInfinity;

    private Rigidbody2D rb;
    private GroundSensor groundSensor;
    private bool jumpRequested;
    private float jumpRequestTime;

    private void Awake()
    {
        rb = GetComponent<Rigidbody2D>();
        groundSensor = GetComponent<GroundSensor>();
    }

    private void OnEnable()
    {
        // Not disabled in OnDisable: the asset's actions may be shared with other systems.
        if (jumpAction != null) jumpAction.action.Enable();
    }

    private void Update()
    {
        if (jumpAction != null && jumpAction.action.WasPressedThisFrame())
        {
            jumpRequested = true;
            jumpRequestTime = Time.time;
        }
    }

    private void FixedUpdate()
    {
        if (!jumpRequested) return;

        if (CanJump())
        {
            Jump();
            jumpRequested = false;
        }
        else if (Time.time - jumpRequestTime > jumpBufferTime)
        {
            jumpRequested = false;
        }
    }

    private bool CanJump()
    {
        float now = Time.time;
        bool cooledDown = now >= LastJumpTime + jumpCooldown;
        // Ground contact only counts if it happened after the cooldown of the previous jump,
        // otherwise the take-off frames themselves would grant a second (coyote) jump.
        float lastGrounded = groundSensor.LastGroundedTime;
        bool recentlyGrounded = now - lastGrounded <= coyoteTime && lastGrounded >= LastJumpTime + jumpCooldown;
        return cooledDown && recentlyGrounded;
    }

    private void Jump()
    {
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
