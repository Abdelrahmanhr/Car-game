using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Builds the car's animation clips and Animator Controller states, and the Car prefab
/// (physics root + Visual child + exhaust particles).
/// </summary>
public static class CarBuilder
{
    public const string CarPrefabPath = "Assets/Prefabs/Car.prefab";
    private const string ControllerPath = EditorAssets.ArtFolder + "/Car.controller";
    private const string JumpStripPath = EditorAssets.ArtFolder + "/Machine_jumping3.png";
    private const string TurnaroundStripPath = EditorAssets.ArtFolder + "/Car_Turnaround_animation.png";
    private const string DriveStripPath = EditorAssets.ArtFolder + "/machine_drive.png";
    private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
    private const string ExhaustMaterialPath = EditorAssets.ArtFolder + "/Generated/ExhaustParticle.mat";

    private const string ChargeClipPath = EditorAssets.ArtFolder + "/CarJumpCharge.anim";
    private const string LaunchClipPath = EditorAssets.ArtFolder + "/CarJumpLaunch.anim";
    private const string AirClipPath = EditorAssets.ArtFolder + "/CarAir.anim";
    private const string LandClipPath = EditorAssets.ArtFolder + "/CarLand.anim";
    private const string TurnaroundClipPath = EditorAssets.ArtFolder + "/CarTurnaround.anim";

    // Machine_jumping3: 0–2 squash (while held), 3–11 push off and rise, 11 in the air, 12 landing.
    private static readonly int[] ChargeFrames = { 0, 1, 2 };
    private static readonly int[] LaunchFrames = { 3, 4, 5, 6, 7, 8, 9, 10, 11 };
    private static readonly int[] AirFrames = { 11 };
    private static readonly int[] LandFrames = { 12 };
    // Car_Turnaround_animation is a full 360° spin: 4 = facing right (the drive pose), 12 = facing left.
    private static readonly int[] TurnaroundFrames = { 4, 5, 6, 7, 8, 9, 10, 11, 12 };

    // Collider layout in units at 16 PPU, measured from the 64×64 car sprite (pivot at its centre).
    private const float WheelRadius = 0.3125f;                      // 5 px
    private static readonly Vector2 RearWheel = new Vector2(-1.3125f, -0.9375f);
    private static readonly Vector2 FrontWheel = new Vector2(1.25f, -0.9375f);
    private static readonly Vector2 BodyOffset = new Vector2(0f, -0.1f);
    private static readonly Vector2 BodySize = new Vector2(3.7f, 1.6f);  // bottom sits ~1.5 px above the drawn body
    private static readonly Vector2 TailpipeOffset = new Vector2(-1.85f, -0.95f);

    /// <summary>Builds every clip and rebuilds the controller's states and transitions from scratch.</summary>
    public static AnimationClip BuildAnimations()
    {
        AnimationClip charge = BuildClip(ChargeClipPath, JumpStripPath, "Machine_jumping3", ChargeFrames, 16f);
        AnimationClip launch = BuildClip(LaunchClipPath, JumpStripPath, "Machine_jumping3", LaunchFrames, 12f);
        AnimationClip air = BuildClip(AirClipPath, JumpStripPath, "Machine_jumping3", AirFrames, 12f);
        AnimationClip land = BuildClip(LandClipPath, JumpStripPath, "Machine_jumping3", LandFrames, 12f);
        AnimationClip turnaround = BuildClip(TurnaroundClipPath, TurnaroundStripPath, "Car_Turnaround_animation", TurnaroundFrames, 20f);
        if (charge == null || launch == null || air == null || land == null || turnaround == null) return null;

        RebuildController(charge, launch, air, land, turnaround);
        AssetDatabase.SaveAssets();
        return turnaround;
    }

    /// <summary>A non-looping sprite clip. The last frame gets a full frame of time and then holds.</summary>
    private static AnimationClip BuildClip(string clipPath, string texturePath, string spritePrefix, int[] frames, float frameRate)
    {
        Sprite[] sprites = frames.Select(i => EditorAssets.LoadSprite(texturePath, $"{spritePrefix}_{i}")).ToArray();
        if (sprites.Any(s => s == null)) return null;

        AnimationClip clip = EditorAssets.LoadOrCreate(clipPath, () => new AnimationClip());
        clip.frameRate = frameRate;

        var keys = new ObjectReferenceKeyframe[sprites.Length + 1];
        for (int i = 0; i < sprites.Length; i++) keys[i] = new ObjectReferenceKeyframe { time = i / frameRate, value = sprites[i] };
        keys[sprites.Length] = new ObjectReferenceKeyframe { time = sprites.Length / frameRate, value = sprites[sprites.Length - 1] };

        var binding = EditorCurveBinding.PPtrCurve("", typeof(SpriteRenderer), "m_Sprite");
        AnimationUtility.SetObjectReferenceCurve(clip, binding, keys);

        AnimationClipSettings settings = AnimationUtility.GetAnimationClipSettings(clip);
        settings.loopTime = false;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void RebuildController(AnimationClip charge, AnimationClip launch, AnimationClip air, AnimationClip land, AnimationClip turnaround)
    {
        var controller = AssetDatabase.LoadAssetAtPath<AnimatorController>(ControllerPath);
        if (controller == null)
        {
            Debug.LogError($"[Car Game] Animator Controller not found at {ControllerPath}");
            return;
        }

        foreach (AnimatorControllerParameter parameter in controller.parameters) controller.RemoveParameter(parameter);
        controller.AddParameter(new AnimatorControllerParameter { name = "Grounded", type = AnimatorControllerParameterType.Bool, defaultBool = true });
        controller.AddParameter("Charging", AnimatorControllerParameterType.Bool);
        controller.AddParameter("Jump", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Turnaround", AnimatorControllerParameterType.Trigger);
        controller.AddParameter("Spinning", AnimatorControllerParameterType.Bool);
        controller.AddParameter(new AnimatorControllerParameter { name = "TurnaroundSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });

        // Keep the drive state (and its clip); rebuild everything else.
        AnimatorStateMachine machine = controller.layers[0].stateMachine;
        AnimatorState drive = machine.states.Select(s => s.state).FirstOrDefault(s => s.name == "CarDrive") ?? machine.defaultState;
        foreach (ChildAnimatorState child in machine.states)
        {
            if (child.state != drive) machine.RemoveState(child.state);
        }
        foreach (AnimatorStateTransition transition in machine.anyStateTransitions) machine.RemoveAnyStateTransition(transition);
        foreach (AnimatorStateTransition transition in drive.transitions) drive.RemoveTransition(transition);
        machine.defaultState = drive;

        AnimatorState chargeState = AddState(machine, "CarJumpCharge", charge, drive, new Vector3(300f, -60f));
        AnimatorState launchState = AddState(machine, "CarJumpLaunch", launch, drive, new Vector3(550f, 40f));
        AnimatorState airState = AddState(machine, "CarAir", air, drive, new Vector3(550f, 180f));
        AnimatorState landState = AddState(machine, "CarLand", land, drive, new Vector3(300f, 260f));
        AnimatorState turnState = AddState(machine, "CarTurnaround", turnaround, drive, new Vector3(800f, 110f));
        turnState.speedParameterActive = true;
        turnState.speedParameter = "TurnaroundSpeed";

        Transition(drive, chargeState).AddCondition(AnimatorConditionMode.If, 0f, "Charging");
        Transition(drive, airState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        Transition(chargeState, drive).AddCondition(AnimatorConditionMode.IfNot, 0f, "Charging");
        Transition(launchState, landState).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        Transition(airState, landState).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        Transition(turnState, landState).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        Transition(turnState, airState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Spinning");
        Transition(landState, chargeState).AddCondition(AnimatorConditionMode.If, 0f, "Charging");
        AnimatorStateTransition landToDrive = Transition(landState, drive);
        landToDrive.hasExitTime = true;
        landToDrive.exitTime = 1f;

        // Any State transitions are checked first, so a jump or trick always wins.
        AnimatorStateTransition toLaunch = machine.AddAnyStateTransition(launchState);
        Configure(toLaunch);
        toLaunch.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

        AnimatorStateTransition toTurn = machine.AddAnyStateTransition(turnState);
        Configure(toTurn);
        toTurn.canTransitionToSelf = true; // back-to-back tricks restart the spin
        toTurn.AddCondition(AnimatorConditionMode.If, 0f, "Turnaround");

        EditorUtility.SetDirty(controller);
    }

    private static AnimatorState AddState(AnimatorStateMachine machine, string name, AnimationClip clip, AnimatorState template, Vector3 position)
    {
        AnimatorState state = machine.AddState(name, position);
        state.motion = clip;
        state.writeDefaultValues = template.writeDefaultValues;
        return state;
    }

    private static AnimatorStateTransition Transition(AnimatorState from, AnimatorState to)
    {
        AnimatorStateTransition transition = from.AddTransition(to);
        Configure(transition);
        return transition;
    }

    // Sprite animation: switch instantly, never wait for the clip to finish unless asked.
    private static void Configure(AnimatorStateTransition transition)
    {
        transition.hasExitTime = false;
        transition.duration = 0f;
        transition.canTransitionToSelf = false;
    }

    /// <summary>Builds the Car prefab. Existing prefabs are kept (so your tuning survives) unless overwrite is true.</summary>
    public static GameObject BuildCarPrefab(PhysicsMaterial2D wheelMaterial, AnimationClip turnaroundClip, bool overwrite)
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

        var input = new SerializedObject(root.AddComponent<CarInput>());
        input.FindProperty("jumpAction").objectReferenceValue = FindAction("Jump");
        input.FindProperty("trickAction").objectReferenceValue = FindAction("Trick");
        input.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<CarDrive>();
        root.AddComponent<CarJump>();
        root.AddComponent<CarTricks>();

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
        carAnimator.FindProperty("spriteRenderer").objectReferenceValue = spriteRenderer;
        carAnimator.FindProperty("turnaroundClip").objectReferenceValue = turnaroundClip;
        carAnimator.ApplyModifiedPropertiesWithoutUndo();

        var wobble = new SerializedObject(root.AddComponent<CarLandingWobble>());
        wobble.FindProperty("visual").objectReferenceValue = visual.transform;
        wobble.ApplyModifiedPropertiesWithoutUndo();

        ParticleSystem exhaust = BuildExhaust(root.transform);
        var exhaustComponent = new SerializedObject(root.AddComponent<CarExhaust>());
        exhaustComponent.FindProperty("exhaust").objectReferenceValue = exhaust;
        exhaustComponent.FindProperty("tailpipeOffset").vector2Value = TailpipeOffset;
        exhaustComponent.ApplyModifiedPropertiesWithoutUndo();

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

    /// <summary>Small grey pixel puffs that drift up and fade, left behind in world space.</summary>
    private static ParticleSystem BuildExhaust(Transform parent)
    {
        var go = new GameObject("Exhaust");
        go.transform.SetParent(parent, false);
        go.transform.localPosition = TailpipeOffset;
        go.transform.localRotation = Quaternion.Euler(0f, -90f, 0f); // cone (+Z) points out of the back

        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1f, 2.5f);
        main.startSize = new ParticleSystem.MinMaxCurve(2f / EditorAssets.PixelsPerUnit, 3f / EditorAssets.PixelsPerUnit);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.85f, 0.85f, 0.85f, 0.9f), new Color(0.6f, 0.6f, 0.6f, 0.8f));
        main.gravityModifier = -0.08f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 80;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.rateOverTime = 12f;
        emission.rateOverDistance = 2f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 12f;
        shape.radius = 0.02f;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(new Color(0.9f, 0.9f, 0.9f), 0f), new GradientColorKey(new Color(0.45f, 0.45f, 0.45f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.7f, 1f, 1.6f));

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = EnsureExhaustMaterial();
        renderer.sortingOrder = 9; // just behind the car

        return particles;
    }

    private static Material EnsureExhaustMaterial()
    {
        return EditorAssets.LoadOrCreate(ExhaustMaterialPath, () =>
        {
            Shader shader = Shader.Find("Universal Render Pipeline/2D/Sprite-Unlit-Default");
            if (shader == null) shader = Shader.Find("Sprites/Default");
            return new Material(shader) { mainTexture = ChunkPrefabBuilder.EnsureFillSprite().texture };
        });
    }

    private static InputActionReference FindAction(string actionName)
    {
        InputActionReference reference = AssetDatabase.LoadAllAssetsAtPath(InputActionsPath)
            .OfType<InputActionReference>()
            .FirstOrDefault(r => r.action != null && r.action.name == actionName && r.action.actionMap?.name == "Player");
        if (reference == null) Debug.LogError($"[Car Game] Player/{actionName} action not found in {InputActionsPath}");
        return reference;
    }
}
