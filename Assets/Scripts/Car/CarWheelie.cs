using System;
using UnityEngine;

/// <summary>
/// Hold Wheelie (Shift) on the ground to pop the front wheels up and ride on the back ones for as long as it's held.
/// Visual only: CarAnimator plays the lift, the balancing loop and the drop; the Rigidbody is never tipped.
/// A jump, a charge, a road switch, a spin or leaving the ground ends it. Still holding when the car is back
/// on the road starts a new one.
/// </summary>
[RequireComponent(typeof(CarInput), typeof(GroundSensor), typeof(CarJump))]
public class CarWheelie : MonoBehaviour
{
    [Tooltip("The car may be off the ground this long (seconds) without the wheelie ending, so small bumps don't drop it.")]
    [SerializeField, Min(0f)] private float groundGrace = 0.1f;

    [Tooltip("After a jump, wait this long (seconds) before ground contact counts again, so the take-off frames don't start a wheelie.")]
    [SerializeField, Min(0f)] private float afterJumpDelay = 0.15f;

    /// <summary>Raised when a wheelie starts.</summary>
    public event Action WheelieStarted;

    /// <summary>Raised when a wheelie ends, with how long it lasted (seconds). Hook for scoring later.</summary>
    public event Action<float> WheelieEnded;

    public bool InWheelie { get; private set; }

    /// <summary>How long the current wheelie has lasted (seconds); 0 when not in one.</summary>
    public float WheelieDuration => InWheelie ? Time.time - startTime : 0f;

    private CarInput input;
    private GroundSensor groundSensor;
    private CarJump carJump;
    private CarTricks carTricks;
    private CarRoadSwitch roadSwitch;
    private float startTime;

    private void Awake()
    {
        input = GetComponent<CarInput>();
        groundSensor = GetComponent<GroundSensor>();
        carJump = GetComponent<CarJump>();
        TryGetComponent(out carTricks);
        TryGetComponent(out roadSwitch);
    }

    private void Update()
    {
        float now = Time.time;
        bool grounded = now - groundSensor.LastGroundedTime <= groundGrace && now - carJump.LastJumpTime >= afterJumpDelay;
        bool busy = carJump.IsCharging
                    || (carTricks != null && carTricks.IsSpinning)
                    || (roadSwitch != null && roadSwitch.IsHopping);
        bool wheelie = input.WheelieHeld && grounded && !busy;
        if (wheelie == InWheelie) return;

        InWheelie = wheelie;
        if (wheelie)
        {
            startTime = now;
            WheelieStarted?.Invoke();
        }
        else
        {
            WheelieEnded?.Invoke(now - startTime);
        }
    }
}
