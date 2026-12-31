using UnityEngine;

/// <summary>
/// Drives the car's Animator (on the Visual child) from gameplay state and mirrors the sprite when the car faces backward.
/// While the car spins, the frame of the 360° spin sheet matching its angle replaces whatever the Animator showed,
/// so spins can go either way and last as long as they're held. During a road switch the flip frame from CarRoadSwitch
/// replaces both. The Animator only swaps sprites; it never moves the Rigidbody's GameObject.
/// Runs after CarJump/CarTricks so it always sees this frame's state.
/// </summary>
[DefaultExecutionOrder(50)]
[RequireComponent(typeof(GroundSensor), typeof(CarJump), typeof(CarTricks))]
public class CarAnimator : MonoBehaviour
{
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");
    private static readonly int ChargingHash = Animator.StringToHash("Charging");
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int DriveSpeedHash = Animator.StringToHash("DriveSpeed");
    private static readonly int WheelieHash = Animator.StringToHash("Wheelie");

    [Tooltip("Animator on the Visual child.")]
    [SerializeField] private Animator animator;

    [Tooltip("SpriteRenderer on the Visual child. Mirrored while the car faces backward.")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Tooltip("A full 360° spin in equal steps, in order. Element 0 must face forward (the drive pose); " +
             "the spin to the right plays them forward, the spin to the left backward.")]
    [SerializeField] private Sprite[] spinFrames;

    [Tooltip("After a jump, ignore ground contact for this long (seconds) so the take-off frames don't count as a landing.")]
    [SerializeField, Min(0f)] private float minAirTime = 0.15f;

    [Tooltip("The car must be off the ground this long (seconds) before the air pose shows, so small bumps don't flicker it.")]
    [SerializeField, Min(0f)] private float airPoseDelay = 0.08f;

    private GroundSensor groundSensor;
    private CarJump carJump;
    private CarTricks carTricks;
    private CarWheelie carWheelie;
    private CarRoadSwitch roadSwitch;

    private void Awake()
    {
        groundSensor = GetComponent<GroundSensor>();
        carJump = GetComponent<CarJump>();
        carTricks = GetComponent<CarTricks>();
        TryGetComponent(out carWheelie);
        TryGetComponent(out roadSwitch);
    }

    private void OnEnable() => carJump.Jumped += OnJumped;

    private void OnDisable() => carJump.Jumped -= OnJumped;

    // Start, not Awake: the Animator on the Visual child must be initialised before its parameters can be read.
    private void Start()
    {
        bool hasDriveSpeed = false, hasWheelie = false;
        foreach (AnimatorControllerParameter parameter in animator.parameters)
        {
            hasDriveSpeed |= parameter.nameHash == DriveSpeedHash;
            hasWheelie |= parameter.nameHash == WheelieHash;
        }
        if (hasDriveSpeed && hasWheelie) return;
        Debug.LogWarning("[Car Game] Car.controller is out of date (missing the 'DriveSpeed' or 'Wheelie' parameter), so " +
                         "reverse wheels or wheelies won't animate. Run Tools > Car Game > Build Everything.", this);
    }

    private void Update()
    {
        bool recentlyGrounded = Time.time - groundSensor.LastGroundedTime <= airPoseDelay;
        bool grounded = recentlyGrounded && Time.time - carJump.LastJumpTime >= minAirTime;

        animator.SetBool(GroundedHash, grounded);
        animator.SetBool(ChargingHash, carJump.IsCharging);
        // Facing backward the sprite is mirrored but the car still moves right, so the wheels must turn the other way.
        animator.SetFloat(DriveSpeedHash, carTricks.IsFacingBackward ? -1f : 1f);
        animator.SetBool(WheelieHash, carWheelie != null && carWheelie.InWheelie);
    }

    // After the Animator has written this frame's sprite.
    private void LateUpdate()
    {
        Sprite flip = roadSwitch != null ? roadSwitch.FlipSprite : null;
        bool spinning = flip == null && carTricks.IsSpinning && spinFrames != null && spinFrames.Length > 0;
        // The spin frames are drawn for every angle, so they are never mirrored.
        spriteRenderer.flipX = carTricks.IsFacingBackward && !spinning;
        if (flip != null)
        {
            spriteRenderer.sprite = flip;
            return;
        }
        if (!spinning) return;

        int frame = Mathf.RoundToInt(carTricks.SpinAngle / 360f * spinFrames.Length);
        spriteRenderer.sprite = spinFrames[(frame % spinFrames.Length + spinFrames.Length) % spinFrames.Length];
    }

    private void OnJumped()
    {
        animator.SetBool(GroundedHash, false);
        animator.SetTrigger(JumpHash);
    }
}
