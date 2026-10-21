using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Turns raw input into car commands, once per frame, before anything reads them.
/// Keyboard/gamepad use the Jump and Trick actions. A pointer (touch on mobile, mouse in the editor)
/// works as hold-to-charge/release-to-jump, and a swipe triggers a trick instead (cancelling the jump).
/// </summary>
[DefaultExecutionOrder(-200)]
public class CarInput : MonoBehaviour
{
    [Tooltip("Player/Jump: hold to charge, release to jump.")]
    [SerializeField] private InputActionReference jumpAction;

    [Tooltip("Player/Trick: press in the air to do a turnaround.")]
    [SerializeField] private InputActionReference trickAction;

    [Tooltip("Use touch (and the mouse in the editor) for tap/hold = jump, swipe = trick.")]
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

    /// <summary>Trick key or swipe this frame.</summary>
    public bool TrickPressed { get; private set; }

    private bool pointerDown;
    private bool pointerIsSwipe;
    private Vector2 pointerStart;

    private void OnEnable()
    {
        // Not disabled in OnDisable: the asset's actions may be shared with other systems.
        if (jumpAction != null) jumpAction.action.Enable();
        if (trickAction != null) trickAction.action.Enable();
    }

    private void Update()
    {
        InputAction jump = jumpAction != null ? jumpAction.action : null;
        bool keyHeld = jump != null && jump.IsPressed();
        bool keyPressed = jump != null && jump.WasPressedThisFrame();
        bool keyReleased = jump != null && jump.WasReleasedThisFrame();
        TrickPressed = trickAction != null && trickAction.action.WasPressedThisFrame();

        bool pointerPressed = false, pointerReleased = false, pointerSwiped = false;
        Pointer pointer = pointerInput ? Pointer.current : null;
        if (pointer != null)
        {
            if (pointer.press.wasPressedThisFrame)
            {
                pointerDown = true;
                pointerIsSwipe = false;
                pointerStart = pointer.position.ReadValue();
                pointerPressed = true;
            }

            if (pointerDown && !pointerIsSwipe)
            {
                float distance = Vector2.Distance(pointer.position.ReadValue(), pointerStart);
                if (distance >= swipeThreshold * Screen.height)
                {
                    pointerIsSwipe = true;
                    pointerSwiped = true;
                    TrickPressed = true;
                }
            }

            if (pointerDown && pointer.press.wasReleasedThisFrame)
            {
                pointerReleased = !pointerIsSwipe;
                pointerDown = false;
            }
        }

        bool pointerHeld = pointerDown && !pointerIsSwipe;
        JumpHeld = keyHeld || pointerHeld;
        JumpPressed = keyPressed || pointerPressed;
        JumpReleased = (keyReleased && !pointerHeld) || (pointerReleased && !keyHeld);
        JumpCanceled = pointerSwiped && !keyHeld;
    }
}
