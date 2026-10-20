using UnityEngine;

/// <summary>
/// Drives the car's Animator (on the Visual child) from gameplay state.
/// The Animator only swaps sprites; it never moves the Rigidbody's GameObject.
/// </summary>
[RequireComponent(typeof(GroundSensor), typeof(CarJump))]
public class CarAnimator : MonoBehaviour
{
    private static readonly int JumpHash = Animator.StringToHash("Jump");
    private static readonly int GroundedHash = Animator.StringToHash("Grounded");

    [Tooltip("Animator on the Visual child. Needs a 'Jump' trigger and a 'Grounded' bool.")]
    [SerializeField] private Animator animator;

    [Tooltip("After a jump, ignore ground contact for this long (seconds) so the take-off frames don't count as a landing.")]
    [SerializeField, Min(0f)] private float minAirTime = 0.15f;

    private GroundSensor groundSensor;
    private CarJump carJump;

    private void Awake()
    {
        groundSensor = GetComponent<GroundSensor>();
        carJump = GetComponent<CarJump>();
    }

    private void OnEnable() => carJump.Jumped += OnJumped;

    private void OnDisable() => carJump.Jumped -= OnJumped;

    private void Update()
    {
        bool grounded = groundSensor.IsGrounded && Time.time - carJump.LastJumpTime >= minAirTime;
        animator.SetBool(GroundedHash, grounded);
    }

    private void OnJumped()
    {
        animator.SetBool(GroundedHash, false);
        animator.SetTrigger(JumpHash);
    }
}
