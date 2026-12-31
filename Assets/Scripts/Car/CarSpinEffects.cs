using UnityEngine;

/// <summary>
/// Makes the turnaround read as a fast spin: fading afterimages of the sprite (motion blur)
/// and a horizontal smear-stretch of the Visual child that peaks whenever the car is side-on mid-spin. Visual only.
/// Runs in LateUpdate, after CarAnimator has set this frame's spin sprite.
/// </summary>
[DefaultExecutionOrder(60)]
[RequireComponent(typeof(CarTricks))]
public class CarSpinEffects : MonoBehaviour
{
    [Tooltip("The Visual child (sprite + Animator).")]
    [SerializeField] private Transform visual;

    [Tooltip("SpriteRenderer on the Visual child; afterimages copy its sprite.")]
    [SerializeField] private SpriteRenderer spriteRenderer;

    [Header("Afterimages")]
    [Tooltip("Seconds between afterimages while spinning.")]
    [SerializeField, Min(0.005f)] private float afterimageInterval = 0.01f;

    [Tooltip("How long each afterimage takes to fade out (seconds).")]
    [SerializeField, Min(0.01f)] private float afterimageLifetime = 0.2f;

    [Tooltip("Opacity of a fresh afterimage.")]
    [SerializeField, Range(0f, 1f)] private float afterimageAlpha = 0.75f;

    [Tooltip("Tint of the afterimages.")]
    [SerializeField] private Color afterimageTint = new Color(0.75f, 0.85f, 1f);

    [Tooltip("On: afterimages stay with the car (blurs the rotation). Off: they're left behind in the world (speed streak).")]
    [SerializeField] private bool afterimagesFollowCar = true;

    [Header("Smear")]
    [Tooltip("Extra horizontal stretch at the middle of each half turn (0.5 = 50% wider).")]
    [SerializeField, Range(0f, 1f)] private float smearStretch = 0.5f;

    [Tooltip("Vertical squash at the middle of each half turn (0.15 = 15% shorter).")]
    [SerializeField, Range(0f, 0.5f)] private float smearSquash = 0.15f;

    private const int MaxAfterimages = 32;

    private readonly SpriteRenderer[] afterimages = new SpriteRenderer[MaxAfterimages];
    private readonly float[] spawnTimes = new float[MaxAfterimages];
    private CarTricks carTricks;
    private CarRoadSwitch roadSwitch;
    private Transform afterimageRoot;
    private int nextAfterimage;
    private float lastSpawnTime = float.NegativeInfinity;

    private void Awake()
    {
        carTricks = GetComponent<CarTricks>();
        TryGetComponent(out roadSwitch);

        afterimageRoot = new GameObject("Afterimages").transform;
        if (afterimagesFollowCar) afterimageRoot.SetParent(transform, false);

        for (int i = 0; i < MaxAfterimages; i++)
        {
            var afterimage = new GameObject("Afterimage").AddComponent<SpriteRenderer>();
            afterimage.transform.SetParent(afterimageRoot, false);
            afterimage.sortingOrder = spriteRenderer.sortingOrder - 1;
            afterimage.enabled = false;
            afterimages[i] = afterimage;
            spawnTimes[i] = float.NegativeInfinity;
        }
    }

    private void OnDestroy()
    {
        // Not parented to the car when left in the world, so clean it up explicitly.
        if (afterimageRoot != null && !afterimagesFollowCar) Destroy(afterimageRoot.gameObject);
    }

    private void LateUpdate()
    {
        float now = Time.time;
        // A road switch flip replaces the spin frames (see CarAnimator), so no smear or afterimages then.
        bool spinning = carTricks.IsSpinning && (roadSwitch == null || roadSwitch.FlipSprite == null);

        // Smear: a sine bump over each half turn, so it is at normal size whenever the car faces forward or backward.
        float bump = spinning ? Mathf.Abs(Mathf.Sin(carTricks.SpinAngle * Mathf.Deg2Rad)) : 0f;
        // Times the road switch's size, which draws the car smaller on the back road.
        float size = roadSwitch != null ? roadSwitch.SpriteScale : 1f;
        visual.localScale = new Vector3((1f + smearStretch * bump) * size, (1f - smearSquash * bump) * size, 1f);

        if (spinning && now - lastSpawnTime >= afterimageInterval)
        {
            SpawnAfterimage(now);
            lastSpawnTime = now;
        }

        for (int i = 0; i < MaxAfterimages; i++)
        {
            SpriteRenderer afterimage = afterimages[i];
            if (!afterimage.enabled) continue;

            float age = (now - spawnTimes[i]) / afterimageLifetime;
            if (age >= 1f)
            {
                afterimage.enabled = false;
                continue;
            }
            Color color = afterimageTint;
            color.a = afterimageAlpha * (1f - age);
            afterimage.color = color;
        }
    }

    private void SpawnAfterimage(float now)
    {
        SpriteRenderer afterimage = afterimages[nextAfterimage];
        spawnTimes[nextAfterimage] = now;
        nextAfterimage = (nextAfterimage + 1) % MaxAfterimages;

        afterimage.sprite = spriteRenderer.sprite;
        afterimage.flipX = spriteRenderer.flipX;
        afterimage.transform.SetPositionAndRotation(visual.position, visual.rotation);
        afterimage.transform.localScale = afterimagesFollowCar ? visual.localScale : visual.lossyScale;
        afterimage.enabled = true;
    }
}
