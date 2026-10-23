using UnityEngine;

/// <summary>
/// Holding jump on the ground (the charge squash) is a drift: the tyres pour out smoke that is left behind
/// on the road, with a burst when the slide starts. Follows the car onto the back road. Visual only.
/// </summary>
[RequireComponent(typeof(CarJump), typeof(GroundSensor))]
public class CarDriftSmoke : MonoBehaviour
{
    [Tooltip("Tyre smoke Particle Systems (children of the car, one per wheel). Emission is switched on while drifting.")]
    [SerializeField] private ParticleSystem[] tyreSmoke;

    [Tooltip("Particles each tyre emits at once when the drift starts.")]
    [SerializeField, Min(0)] private int startBurstCount = 8;

    private CarJump carJump;
    private GroundSensor groundSensor;
    private CarRoadSwitch roadSwitch;
    private Vector3[] tyrePositions;
    private bool wasDrifting;

    /// <summary>Jump is held while the car is on the ground.</summary>
    public bool IsDrifting => carJump.IsCharging && groundSensor.IsGrounded;

    private void Awake()
    {
        carJump = GetComponent<CarJump>();
        groundSensor = GetComponent<GroundSensor>();
        TryGetComponent(out roadSwitch);
        tyrePositions = new Vector3[tyreSmoke.Length];
        for (int i = 0; i < tyreSmoke.Length; i++) tyrePositions[i] = tyreSmoke[i].transform.localPosition;
        SetEmitting(false);
    }

    private void Update()
    {
        bool drifting = IsDrifting;
        if (drifting == wasDrifting) return;

        SetEmitting(drifting);
        if (drifting)
        {
            foreach (ParticleSystem smoke in tyreSmoke) smoke.Emit(startBurstCount);
        }
        wasDrifting = drifting;
    }

    private void LateUpdate()
    {
        if (roadSwitch == null) return;
        for (int i = 0; i < tyreSmoke.Length; i++) tyreSmoke[i].transform.localPosition = roadSwitch.ToVisual(tyrePositions[i]);
    }

    private void SetEmitting(bool emitting)
    {
        foreach (ParticleSystem smoke in tyreSmoke)
        {
            ParticleSystem.EmissionModule emission = smoke.emission;
            emission.enabled = emitting;
        }
    }
}
