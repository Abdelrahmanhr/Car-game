using UnityEngine;

/// <summary>
/// Drives the car's Animator (on the Visual child) from gameplay state and mirrors the sprite when the car faces backward.
/// The Animator only swaps sprites; it never moves the Rigidbody's GameObject.
/// </summary>
[RequireComponent(typeof(GroundSensor), typeof(CarJump), typeof(CarTricks))]
public class CarAnimator : MonoBehaviour
{
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");
    private static readonly int ChargingHash = Animator.StringToHash("Charging");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int TurnaroundHash = Animator.StringToHash("Turnaround");
    private static readonly int SpinningHash = Animator.StringToHash("Spinning");
    private static readonly int TurnaroundSpeedHash = Animator.StringToHash("TurnaroundSpeed");

    [Tooltip("Animator on the Visual child.")]
    [SerializeField] private Animator animator;

    [Tooltip("SpriteRenderer on the Visual child. Mirrored while the car faces backward.")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Tooltip("The turnaround clip, used to match its playback speed to CarTricks' Turnaround Duration.")]
    [SerializeField] private AnimationClip turnaroundClip;

    [Tooltip("After a jump, ignore ground contact for this long (seconds) so the take-off frames don't count as a landing.")]
    [SerializeField, Min(0f)] private float minAirTime = 0.15f;

    [Tooltip("The car must be off the ground this long (seconds) before the air pose shows, so small bumps don't flicker it.")]
    [SerializeField, Min(0f)] private float airPoseDelay = 0.08f;

    private GroundSensor groundSensor;
    private CarJump carJump;
    private CarTricks carTricks;

    private void Awake()
    {
        groundSensor = GetComponent<GroundSensor>();
        carJump = GetComponent<CarJump>();
        carTricks = GetComponent<CarTricks>();
    }

    private void OnEnable()
    {
        carJump.Jumped += OnJumped;
        carTricks.TrickStarted += OnTrickStarted;
    }

    private void OnDisable()
    {
        carJump.Jumped -= OnJumped;
        carTricks.TrickStarted -= OnTrickStarted;
    }

    private void Update()
    {
        bool recentlyGrounded = Time.time - groundSensor.LastGroundedTime <= airPoseDelay;
        bool grounded = recentlyGrounded && Time.time - carJump.LastJumpTime >= minAirTime;

        animator.SetBool(GroundedHash, grounded);
        animator.SetBool(ChargingHash, carJump.IsCharging);
        animator.SetBool(SpinningHash, carTricks.IsSpinning);
        if (turnaroundClip != null)
            animator.SetFloat(TurnaroundSpeedHash, turnaroundClip.length / carTricks.TurnaroundDuration);

        spriteRenderer.flipX = carTricks.IsFacingBackward;
    }

    private void OnJumped()
    {
        animator.SetBool(GroundedHash, false);
        animator.SetTrigger(JumpHash);
    }

    private void OnTrickStarted() => animator.SetTrigger(TurnaroundHash);
}
