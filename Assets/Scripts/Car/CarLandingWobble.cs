using UnityEngine;

/// <summary>
/// Shakes the car's Visual child after a sloppy landing. Visual only: the Rigidbody is never touched.
/// </summary>
[RequireComponent(typeof(CarTricks))]
public class CarLandingWobble : MonoBehaviour
{
    [Tooltip("The Visual child (sprite + Animator). Rotated, never the physics root.")]
    [SerializeField] private Transform visual;

    [Tooltip("Peak tilt of the wobble (degrees).")]
    [SerializeField, Min(0f)] private float amplitude = 10f;

    [Tooltip("Wobbles per second.")]
    [SerializeField, Min(0f)] private float frequency = 7f;

    [Tooltip("How long the wobble lasts (seconds).")]
    [SerializeField, Min(0.01f)] private float duration = 0.5f;

    private CarTricks carTricks;
    private float wobbleStartTime = float.NegativeInfinity;

    private void Awake() => carTricks = GetComponent<CarTricks>();

    private void OnEnable() => carTricks.SloppyLanding += OnSloppyLanding;

    private void OnDisable() => carTricks.SloppyLanding -= OnSloppyLanding;

    private void OnSloppyLanding() => wobbleStartTime = Time.time;

    private void LateUpdate()
    {
        float t = (Time.time - wobbleStartTime) / duration;
        float angle = 0f;
        if (t < 1f)
        {
            float decay = 1f - t;
            angle = amplitude * decay * Mathf.Sin(t * duration * frequency * 2f * Mathf.PI);
        }
        visual.localRotation = Quaternion.Euler(0f, 0f, angle);
    }
}
