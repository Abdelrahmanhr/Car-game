using UnityEngine;

/// <summary>
/// Keeps the exhaust particle emitter at the car's tailpipe, which swaps sides when the car faces backward,
/// follows the car onto the back road, and puffs extra smoke when the car jumps.
/// </summary>
[RequireComponent(typeof(CarTricks), typeof(CarJump))]
public class CarExhaust : MonoBehaviour
{
    [Tooltip("The exhaust Particle System (a child of the car).")]
    [SerializeField] private ParticleSystem exhaust;

    [Tooltip("Tailpipe position in the car's local space while facing forward (units). Mirrored when facing backward.")]
    [SerializeField] private Vector2 tailpipeOffset = new Vector2(-1.85f, -0.95f);

    [Tooltip("Extra particles emitted at once when the car jumps.")]
    [SerializeField, Min(0)] private int jumpPuffCount = 10;

    private CarTricks carTricks;
    private CarJump carJump;
    private CarRoadSwitch roadSwitch;

    private void Awake()
    {
        carTricks = GetComponent<CarTricks>();
        carJump = GetComponent<CarJump>();
        TryGetComponent(out roadSwitch);
    }

    private void OnEnable() => carJump.Jumped += OnJumped;

    private void OnDisable() => carJump.Jumped -= OnJumped;

    private void LateUpdate()
    {
        bool backward = carTricks.IsFacingBackward;
        Transform emitter = exhaust.transform;
        var tailpipe = new Vector3(backward ? -tailpipeOffset.x : tailpipeOffset.x, tailpipeOffset.y, 0f);
        emitter.localPosition = roadSwitch != null ? roadSwitch.ToVisual(tailpipe) : tailpipe;
        // The emitter's cone points along its local +Z; turn it to blow out of the back of the car.
        emitter.localRotation = Quaternion.Euler(0f, backward ? 90f : -90f, 0f);
    }

    private void OnJumped() => exhaust.Emit(jumpPuffCount);
}
