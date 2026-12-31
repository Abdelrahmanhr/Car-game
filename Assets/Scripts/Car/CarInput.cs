using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Turns raw input into car commands, once per frame, before anything reads them.
/// Keyboard/gamepad use the Jump action, and the Move action for tricks (A/D: spin left/right) and switching roads
/// (W: to the back road, S: back to the front), and the Wheelie action (Shift) for wheelies. A pointer (touch on mobile, mouse in the editor) works as
/// hold-to-charge/release-to-jump; swiping instead cancels the jump and acts as the matching Move direction
/// (keep the finger down after a sideways swipe to keep spinning).
/// </summary>
[DefaultExecutionOrder(-200)]
public class CarInput : MonoBehaviour
{
    [Tooltip("Player/Jump: hold to charge, release to jump.")]
    [SerializeField] private InputActionReference jumpAction;

    [Tooltip("Player/Move: left/right (A/D) spins in the air, up/down (W/S) switches between the front and back road.")]
    [SerializeField] private InputActionReference moveAction;

    [Tooltip("Player/Wheelie: hold for a wheelie (Shift).")]
    [SerializeField] private InputActionReference wheelieAction;

    [Tooltip("How far a stick must be pushed to count as a Move direction (0..1).")]
    [SerializeField, Range(0.1f, 0.9f)] private float stickThreshold = 0.5f;

    [Tooltip("Use touch (and the mouse in the editor) for tap/hold = jump, swipe = spin or switch road.")]
    [SerializeField] private bool pointerInput = true;

    [Tooltip("How far a touch must move to count as a swipe, as a fraction of the screen height.")]
    [SerializeField, Range(0.01f, 0.5f)] private float swipeThreshold = 0.06f;

    /// <summary>The jump button or a (non-swipe) touch is held down.</summary>
    public bool JumpHeld { get; private set; }

    /// <summary>Jump was pressed this frame.</summary>
    public bool JumpPressed { get; private set; }

    /// <summary>Jump was released this frame (this is when the car jumps).</summary>
    public bool JumpReleased { get; private set; }

    /// <summary>The hold turned into a swipe this frame: drop the charge without jumping.</summary>
    public bool JumpCanceled { get; private set; }

    /// <summary>Spin direction pressed this frame: -1 = left (A), 1 = right (D), 0 = none.</summary>
    public int SpinPressed { get; private set; }

    /// <summary>Spin direction currently held: -1 = left (A), 1 = right (D), 0 = none.</summary>
    public int SpinHeld { get; private set; }

    /// <summary>The wheelie button is held down.</summary>
    public bool WheelieHeld { get; private set; }

    /// <summary>Road switch pressed this frame: 1 = toward the back road (W), -1 = toward the front (S), 0 = none.</summary>
    public int RoadSwitchPressed { get; private set; }

    private int lastMoveX;
    private int lastMoveY;
    private bool pointerDown;
    private bool pointerIsSwipe;
    private int pointerSpin;
    private Vector2 pointerStart;

    private void OnEnable()
    {
        // Not disabled in OnDisable: the asset's actions may be shared with other systems.
        if (jumpAction != null) jumpAction.action.Enable();
        if (moveAction != null) moveAction.action.Enable();
        if (wheelieAction != null) wheelieAction.action.Enable();
    }

    private void Update()
    {
        InputAction jump = jumpAction != null ? jumpAction.action : null;
        bool keyHeld = jump != null && jump.IsPressed();
        bool keyPressed = jump != null && jump.WasPressedThisFrame();
        bool keyReleased = jump != null && jump.WasReleasedThisFrame();

        Vector2 move = moveAction != null ? moveAction.action.ReadValue<Vector2>() : Vector2.zero;
        int moveX = Direction(move.x);
        int moveY = Direction(move.y);
        SpinPressed = moveX != lastMoveX ? moveX : 0;
        RoadSwitchPressed = moveY != lastMoveY ? moveY : 0;
        lastMoveX = moveX;
        lastMoveY = moveY;
        WheelieHeld = wheelieAction != null && wheelieAction.action.IsPressed();

        bool pointerPressed = false, pointerReleased = false, pointerSwiped = false;
        Pointer pointer = pointerInput ? Pointer.current : null;
        if (pointer != null)
        {
            if (pointer.press.wasPressedThisFrame)
            {
                pointerDown = true;
                pointerIsSwipe = false;
                pointerSpin = 0;
                pointerStart = pointer.position.ReadValue();
                pointerPressed = true;
            }

            if (pointerDown && !pointerIsSwipe)
            {
                Vector2 swipe = pointer.position.ReadValue() - pointerStart;
                if (swipe.magnitude >= swipeThreshold * Screen.height)
                {
                    pointerIsSwipe = true;
                    pointerSwiped = true;
                    if (Mathf.Abs(swipe.x) >= Mathf.Abs(swipe.y))
                    {
                        pointerSpin = swipe.x > 0f ? 1 : -1;
                        SpinPressed = pointerSpin;
                    }
                    else
                    {
                        RoadSwitchPressed = swipe.y > 0f ? 1 : -1;
                    }
                }
            }

            if (pointerDown && pointer.press.wasReleasedThisFrame)
            {
                pointerReleased = !pointerIsSwipe;
                pointerDown = false;
                pointerSpin = 0;
            }
        }

        SpinHeld = moveX != 0 ? moveX : pointerSpin;

        bool pointerHeld = pointerDown && !pointerIsSwipe;
        JumpHeld = keyHeld || pointerHeld;
        JumpPressed = keyPressed || pointerPressed;
        JumpReleased = (keyReleased && !pointerHeld) || (pointerReleased && !keyHeld);
        JumpCanceled = pointerSwiped && !keyHeld;
    }

    private int Direction(float axis) => axis >= stickThreshold ? 1 : axis <= -stickThreshold ? -1 : 0;
}
