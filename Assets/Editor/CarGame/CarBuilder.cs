using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Builds the Car prefab (physics root + Visual child) and adds the jump animation to Car.controller.
/// </summary>
public static class CarBuilder
{
    public const string CarPrefabPath = "Assets/Prefabs/Car.prefab";
    private const string ControllerPath = EditorAssets.ArtFolder + "/Car.controller";
    private const string JumpClipPath = EditorAssets.ArtFolder + "/CarJump.anim";
    private const string JumpStripPath = EditorAssets.ArtFolder + "/Machine_jumping.png";
    private const string DriveStripPath = EditorAssets.ArtFolder + "/machine_drive.png";
    private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";

    private const string JumpStateName = "CarJump";
    private const string JumpTrigger = "Jump";
    private const string GroundedBool = "Grounded";

    // Jump strip frames used: 3–4 launch, 5–8 airborne. Frame 8 is held until landing.
    private const int FirstJumpFrame = 3;
    private const int LastJumpFrame = 8;
    private const float FrameRate = 12f;

    // Collider layout in units at 16 PPU, measured from the 64×64 car sprite (pivot at its centre).
    private const float WheelRadius = 0.3125f;                      // 5 px
    private static readonly Vector2 RearWheel = new Vector2(-1.3125f, -0.9375f);
    private static readonly Vector2 FrontWheel = new Vector2(1.25f, -0.9375f);
    private static readonly Vector2 BodyOffset = new Vector2(0f, -0.1f);
    private static readonly Vector2 BodySize = new Vector2(3.7f, 1.6f);  // bottom sits ~1.5 px above the drawn body

    public static void BuildJumpAnimation()
    {
        Sprite[] frames = Enumerable.Range(FirstJumpFrame, LastJumpFrame - FirstJumpFrame + 1)
            .Select(i => EditorAssets.LoadSprite(JumpStripPath, $"Machine_jumping_{i}"))
            .ToArray();
        if (frames.Any(f => f == null)) return;

        AnimationClip clip = EditorAssets.LoadOrCreate(JumpClipPath, () => new AnimationClip());
        clip.frameRate = FrameRate;

        // One key per frame, plus a final key so the last frame is shown for a full frame before the clip ends.
        var keys = new ObjectReferenceKeyframe[frames.Length + 1];
        for (int i = 0; i < frames.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / FrameRate, value = frames[i] };
        keys[frames.Length] = new ObjectReferenceKeyframe { time = frames.Length / FrameRate, value = frames[frames.Length - 1] };

        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings clipSettings = AnimationUtility.GetAnimationClipSettings(clip);
        clipSettings.loopTime = false; // Holds the last (airborne) frame until the car lands.
        AnimationUtility.SetAnimationClipSettings(clip, clipSettings);
        EditorUtility.SetDirty(clip);

        AddJumpToController(clip);
        AssetDatabase.SaveAssets();
    }

    private static void AddJumpToController(AnimationClip clip)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[Car Game] Animator Controller not found at {ControllerPath}");
            return;
        }

        if (controller.parameters.All(p => p.name != JumpTrigger))
            controller.AddParameter(JumpTrigger, AnimatorControllerParameterType.Trigger);
        if (controller.parameters.All(p => p.name != GroundedBool))
            controller.AddParameter(new AnimatorControllerParameter { name = GroundedBool, type = AnimatorControllerParameterType.Bool, defaultBool = true });

        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState drive = machine.defaultState;
        AnimatorState jump = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == JumpStateName)
                             ?? machine.AddState(JumpStateName, new Vector3(300f, 150f, 0f));
        jump.motion = clip;
        jump.writeDefaultValues = drive.writeDefaultValues;

        // Any State -> Jump, so a buffered jump right on landing restarts the jump instead of leaving the trigger pending.
        if (machine.anyStateTransitions.All(t => t.destinationState != jump))
        {
            AnimatorStateTransition toJump = machine.AddAnyStateTransition(jump);
            toJump.hasExitTime = false;
            toJump.duration = 0f;
            toJump.canTransitionToSelf = true;
            toJump.AddCondition(AnimatorConditionMode.If, 0f, JumpTrigger);
        }

        if (jump.transitions.All(t => t.destinationState != drive))
        {
            AnimatorStateTransition toDrive = jump.AddTransition(drive);
            toDrive.hasExitTime = false;
            toDrive.duration = 0f;
            toDrive.AddCondition(AnimatorConditionMode.If, 0f, GroundedBool);
        }

        EditorUtility.SetDirty(controller);
    }

    /// <summary>Builds the Car prefab. Existing prefabs are kept (so your tuning survives) unless overwrite is true.</summary>
    public static GameObject BuildCarPrefab(PhysicsMaterial2D wheelMaterial, bool overwrite)
    {
        var existing = AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath);
        if (existing != null && !overwrite) return existing;

        var root = new GameObject("Car");

        var body = root.AddComponent<Rigidbody2D>();
        body.mass = 1f;
        body.gravityScale = 2f;
        body.linearDamping = 0.05f;
        body.angularDamping = 0.5f;
        body.interpolation = RigidbodyInterpolation2D.Interpolate;
        body.collisionDetectionMode = CollisionDetectionMode2D.Continuous;

        CircleCollider2D rearWheel = AddWheel(root, RearWheel, wheelMaterial);
        CircleCollider2D frontWheel = AddWheel(root, FrontWheel, wheelMaterial);

        var hull = root.AddComponent<CapsuleCollider2D>();
        hull.direction = CapsuleDirection2D.Horizontal;
        hull.offset = BodyOffset;
        hull.size = BodySize;

        root.AddComponent<CarBody>();

        var sensor = new SerializedObject(root.AddComponent<GroundSensor>());
        SerializedProperty wheels = sensor.FindProperty("wheels");
        wheels.arraySize = 2;
        wheels.GetArrayElementAtIndex(0).objectReferenceValue = rearWheel;
        wheels.GetArrayElementAtIndex(1).objectReferenceValue = frontWheel;
        sensor.FindProperty("groundLayers").intValue = LayerMask.GetMask("Ground");
        sensor.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<CarDrive>();

        var jump = new SerializedObject(root.AddComponent<CarJump>());
        jump.FindProperty("jumpAction").objectReferenceValue = FindJumpAction();
        jump.ApplyModifiedPropertiesWithoutUndo();

        var visual = new GameObject("Visual");
        visual.transform.SetParent(root.transform, false);
        var spriteRenderer = visual.AddComponent<SpriteRenderer>();
        spriteRenderer.sprite = EditorAssets.LoadSprite(DriveStripPath, "Sprite3_strip16_0");
        spriteRenderer.sortingOrder = 10;
        var animator = visual.AddComponent<Animator>();
        animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(ControllerPath);
        animator.applyRootMotion = false;

        var carAnimator = new SerializedObject(root.AddComponent<CarAnimator>());
        carAnimator.FindProperty("animator").objectReferenceValue = animator;
        carAnimator.ApplyModifiedPropertiesWithoutUndo();

        EditorAssets.EnsureFolder("Assets/Prefabs");
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CarPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    private static CircleCollider2D AddWheel(GameObject root, Vector2 offset, PhysicsMaterial2D material)
    {
        var wheel = root.AddComponent<CircleCollider2D>();
        wheel.radius = WheelRadius;
        wheel.offset = offset;
        wheel.sharedMaterial = material;
        return wheel;
    }

    private static InputActionReference FindJumpAction()
    {
        InputActionReference reference = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == "Jump" && r.action.actionMap?.name == "Player");
        if (reference == null) Debug.LogError($"[Car Game] Player/Jump action not found in {InputActionsPath}");
        return reference;
    }
}
