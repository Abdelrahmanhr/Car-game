using System.Linq;
using UnityEditor;
using UnityEditor.Animations;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

/// <summary>
/// Builds the car's animation clips and Animator Controller states, and the Car prefab
/// (physics root + Visual child + exhaust and tyre smoke particles).
/// </summary>
public static class CarBuilder
{
    public const string CarPrefabPath = "Assets/Prefabs/Car.prefab";
    private const string ControllerPath = EditorAssets.ArtFolder + "/Car.controller";
    private const string JumpStripPath = EditorAssets.ArtFolder + "/Machine_jumping3.png";
    private const string TurnaroundStripPath = EditorAssets.ArtFolder + "/Car_Turnaround_animation.png";
    private const string DriveStripPath = EditorAssets.ArtFolder + "/machine_drive.png";
    private const string WheelieStripPath = EditorAssets.ArtFolder + "/Manuel_wobble.png";
    private const string WheelieLoopStripPath = EditorAssets.ArtFolder + "/Manuel_wobble_constant.png";
    private const string FlipToBackStripPath = EditorAssets.ArtFolder + "/machine_flip_difinnitve_to_small.png";
    private const string FlipToFrontStripPath = EditorAssets.ArtFolder + "/reverse_machine_flip_difinnitve_to_bigl.png";
    private const string InputActionsPath = "Assets/InputSystem_Actions.inputactions";
    private const string ExhaustMaterialPath = EditorAssets.ArtFolder + "/Generated/ExhaustParticle.mat";

    private const string ChargeClipPath = EditorAssets.ArtFolder + "/CarJumpCharge.anim";
    private const string LaunchClipPath = EditorAssets.ArtFolder + "/CarJumpLaunch.anim";
    private const string AirClipPath = EditorAssets.ArtFolder + "/CarAir.anim";
    private const string LandClipPath = EditorAssets.ArtFolder + "/CarLand.anim";
    private const string WheelieUpClipPath = EditorAssets.ArtFolder + "/CarWheelieUp.anim";
    private const string WheelieHoldClipPath = EditorAssets.ArtFolder + "/CarWheelieHold.anim";
    private const string WheelieDownClipPath = EditorAssets.ArtFolder + "/CarWheelieDown.anim";

    // Machine_jumping3: 0–2 squash (while held), 3–11 push off and rise, 11 in the air, 12 landing.
    private static readonly int[] ChargeFrames = { 0, 1, 2 };
    private static readonly int[] LaunchFrames = { 3, 4, 5, 6, 7, 8, 9, 10, 11 };
    private static readonly int[] AirFrames = { 11 };
    private static readonly int[] LandFrames = { 12 };
    // Manuel_wobble: 0 is the drive pose, 1–4 lift the nose; from 5 on it is one pass of Manuel_wobble_constant
    // (its frame 0 = wobble frame 5), which loops while the wheelie is held. Dropping plays the lift backward.
    private static readonly int[] WheelieUpFrames = { 0, 1, 2, 3, 4 };
    private static readonly int[] WheelieHoldFrames = Enumerable.Range(0, 16).ToArray();
    private static readonly int[] WheelieDownFrames = { 4, 3, 2, 1 };
    private const int FlipToBackFrameCount = 23;
    private const int FlipToFrontFrameCount = 20;
    // Older builds drew the back-road car at 85% and hopped in 0.3 s; the flip art needs ≈42% and a slower hop.
    private const float BackRoadOldScale = 0.85f;
    private const float BackRoadNewScale = 0.42f;
    private const float HopOldDuration = 0.3f;
    private const float HopNewDuration = 0.45f;
    // Car_Turnaround_animation is a full 360° spin in 16 frames: 4 = facing right (the drive pose), 12 = facing left.
    // CarAnimator picks a frame from the spin angle, so the list starts at the drive pose.
    private const int SpinFrameCount = 16;
    private const int SpinForwardFrame = 4;
    private const float TurnaroundOldDefaultDuration = 0.45f;
    private const float TurnaroundNewDefaultDuration = 0.2f;

    // Collider layout in units at 16 PPU, measured from the 64×64 car sprite (pivot at its centre).
    private const float WheelRadius = 0.3125f;                      // 5 px
    private static readonly Vector2 RearWheel = new Vector2(-1.3125f, -0.9375f);
    private static readonly Vector2 FrontWheel = new Vector2(1.25f, -0.9375f);
    private static readonly Vector2 BodyOffset = new Vector2(0f, -0.1f);
    private static readonly Vector2 BodySize = new Vector2(3.7f, 1.6f);  // bottom sits ~1.5 px above the drawn body
    private static readonly Vector2 TailpipeOffset = new Vector2(-1.85f, -0.95f);
    private static readonly Vector2 TyreSmokeOffset = new Vector2(0f, -WheelRadius); // from each wheel centre to where it meets the road
    private const int CarSortingOrder = 10;   // the whole car, via its Sorting Group; in front of the road

    /// <summary>
    /// Builds every clip and rebuilds the controller's states and transitions from scratch.
    /// Spins are not in the Animator: CarAnimator draws them straight from the spin frames.
    /// </summary>
    public static void BuildAnimations()
    {
        AnimationClip charge = BuildClip(ChargeClipPath, JumpStripPath, "Machine_jumping3", ChargeFrames, 16f);
        AnimationClip launch = BuildClip(LaunchClipPath, JumpStripPath, "Machine_jumping3", LaunchFrames, 12f);
        AnimationClip air = BuildClip(AirClipPath, JumpStripPath, "Machine_jumping3", AirFrames, 12f);
        AnimationClip land = BuildClip(LandClipPath, JumpStripPath, "Machine_jumping3", LandFrames, 12f);
        AnimationClip wheelieUp = BuildClip(WheelieUpClipPath, WheelieStripPath, "Manuel_wobble", WheelieUpFrames, 16f);
        AnimationClip wheelieHold = BuildClip(WheelieHoldClipPath, WheelieLoopStripPath, "Manuel_wobble_constant", WheelieHoldFrames, 12f, loop: true);
        AnimationClip wheelieDown = BuildClip(WheelieDownClipPath, WheelieStripPath, "Manuel_wobble", WheelieDownFrames, 20f);
        if (charge == null || launch == null || air == null || land == null) return;
        if (wheelieUp == null || wheelieHold == null || wheelieDown == null) return;

        RebuildController(charge, launch, air, land, wheelieUp, wheelieHold, wheelieDown);
        AssetDatabase.SaveAssets();
    }

    /// <summary>The 16 spin frames, starting at the drive pose and going round the way the sheet is drawn.</summary>
    private static Sprite[] LoadSpinFrames()
    {
        return Enumerable.Range(0, SpinFrameCount)
            .Select(i => EditorAssets.LoadSprite(TurnaroundStripPath, $"Car_Turnaround_animation_{(SpinForwardFrame + i) % SpinFrameCount}"))
            .ToArray();
    }

    /// <summary>All frames of a flip strip, in order.</summary>
    private static Sprite[] LoadStrip(string texturePath, int frameCount)
    {
        string prefix = System.IO.Path.GetFileNameWithoutExtension(texturePath);
        return Enumerable.Range(0, frameCount).Select(i => EditorAssets.LoadSprite(texturePath, $"{prefix}_{i}")).ToArray();
    }

    /// <summary>A sprite clip. The last frame gets a full frame of time; without loop it then holds.</summary>
    private static AnimationClip BuildClip(string clipPath, string texturePath, string spritePrefix, int[] frames, float frameRate,
                                           bool loop = false)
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
        settings.loopTime = loop;
        AnimationUtility.SetAnimationClipSettings(clip, settings);
        EditorUtility.SetDirty(clip);
        return clip;
    }

    private static void RebuildController(AnimationClip charge, AnimationClip launch, AnimationClip air, AnimationClip land,
                                          AnimationClip wheelieUp, AnimationClip wheelieHold, AnimationClip wheelieDown)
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
        controller.AddParameter(new AnimatorControllerParameter { name = "DriveSpeed", type = AnimatorControllerParameterType.Float, defaultFloat = 1f });
        controller.AddParameter("Wheelie", AnimatorControllerParameterType.Bool);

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
        // -1 while facing backward plays the wheels in reverse (see CarAnimator).
        drive.speedParameterActive = true;
        drive.speedParameter = "DriveSpeed";

        AnimatorState chargeState = AddState(machine, "CarJumpCharge", charge, drive, new Vector3(300f, -60f));
        AnimatorState launchState = AddState(machine, "CarJumpLaunch", launch, drive, new Vector3(550f, 40f));
        AnimatorState airState = AddState(machine, "CarAir", air, drive, new Vector3(550f, 180f));
        AnimatorState landState = AddState(machine, "CarLand", land, drive, new Vector3(300f, 260f));

        Transition(drive, chargeState).AddCondition(AnimatorConditionMode.If, 0f, "Charging");
        Transition(drive, airState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        Transition(chargeState, drive).AddCondition(AnimatorConditionMode.IfNot, 0f, "Charging");
        Transition(launchState, landState).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        Transition(airState, landState).AddCondition(AnimatorConditionMode.If, 0f, "Grounded");
        Transition(landState, chargeState).AddCondition(AnimatorConditionMode.If, 0f, "Charging");
        AnimatorStateTransition landToDrive = Transition(landState, drive);
        landToDrive.hasExitTime = true;
        landToDrive.exitTime = 1f;

        // Wheelie: lift once, balance (loops) while held, drop back to driving on release.
        // CarWheelie already turns Wheelie off for jumps, charges, spins and road switches.
        AnimatorState wheelieUpState = AddState(machine, "CarWheelieUp", wheelieUp, drive, new Vector3(0f, 200f));
        AnimatorState wheelieHoldState = AddState(machine, "CarWheelieHold", wheelieHold, drive, new Vector3(0f, 330f));
        AnimatorState wheelieDownState = AddState(machine, "CarWheelieDown", wheelieDown, drive, new Vector3(-250f, 260f));
        Transition(drive, wheelieUpState).AddCondition(AnimatorConditionMode.If, 0f, "Wheelie");
        Transition(wheelieUpState, wheelieDownState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Wheelie");
        AnimatorStateTransition upToHold = Transition(wheelieUpState, wheelieHoldState);
        upToHold.hasExitTime = true;
        upToHold.exitTime = 1f;
        Transition(wheelieHoldState, wheelieDownState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Wheelie");
        Transition(wheelieDownState, wheelieUpState).AddCondition(AnimatorConditionMode.If, 0f, "Wheelie");
        AnimatorStateTransition downToDrive = Transition(wheelieDownState, drive);
        downToDrive.hasExitTime = true;
        downToDrive.exitTime = 1f;
        foreach (AnimatorState state in new[] { wheelieUpState, wheelieHoldState, wheelieDownState })
        {
            Transition(state, chargeState).AddCondition(AnimatorConditionMode.If, 0f, "Charging");
            Transition(state, airState).AddCondition(AnimatorConditionMode.IfNot, 0f, "Grounded");
        }

        // Any State transitions are checked first, so a jump always wins.
        AnimatorStateTransition toLaunch = machine.AddAnyStateTransition(launchState);
        Configure(toLaunch);
        toLaunch.AddCondition(AnimatorConditionMode.If, 0f, "Jump");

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

        var input = new SerializedObject(root.AddComponent<CarInput>());
        input.FindProperty("jumpAction").objectReferenceValue = FindAction("Jump");
        input.FindProperty("moveAction").objectReferenceValue = FindAction("Move");
        input.FindProperty("wheelieAction").objectReferenceValue = FindAction("Wheelie");
        input.ApplyModifiedPropertiesWithoutUndo();

        root.AddComponent<CarDrive>();
        root.AddComponent<CarJump>();
        root.AddComponent<CarTricks>();
        root.AddComponent<CarWheelie>();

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
        carAnimator.ApplyModifiedPropertiesWithoutUndo();
        SetSpinFrames(carAnimator.targetObject);

        var wobble = new SerializedObject(root.AddComponent<CarLandingWobble>());
        wobble.FindProperty("visual").objectReferenceValue = visual.transform;
        wobble.ApplyModifiedPropertiesWithoutUndo();

        AddSpinEffects(root, visual.transform, spriteRenderer);

        ParticleSystem exhaust = BuildExhaust(root.transform);
        var exhaustComponent = new SerializedObject(root.AddComponent<CarExhaust>());
        exhaustComponent.FindProperty("exhaust").objectReferenceValue = exhaust;
        exhaustComponent.FindProperty("tailpipeOffset").vector2Value = TailpipeOffset;
        exhaustComponent.ApplyModifiedPropertiesWithoutUndo();

        AddDriftSmoke(root, rearWheel, frontWheel);
        AddRoadSwitch(root, visual.transform);

        EditorAssets.EnsureFolder("Assets/Prefabs");
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, CarPrefabPath);
        Object.DestroyImmediate(root);
        return prefab;
    }

    /// <summary>
    /// Brings an existing Car prefab up to date without touching your tuning: adds components that are missing
    /// and moves values that still sit at an old default to the new default.
    /// </summary>
    public static void UpgradeCarPrefab()
    {
        if (AssetDatabase.LoadAssetAtPath<GameObject>(CarPrefabPath) == null) return;

        GameObject root = PrefabUtility.LoadPrefabContents(CarPrefabPath);
        try
        {
            Transform visual = root.transform.Find("Visual");
            var spriteRenderer = visual != null ? visual.GetComponent<SpriteRenderer>() : null;
            if (spriteRenderer == null)
            {
                Debug.LogWarning("[Car Game] Car prefab has no Visual child with a SpriteRenderer; use Rebuild Everything.");
                return;
            }

            if (root.GetComponent<CarSpinEffects>() == null) AddSpinEffects(root, visual, spriteRenderer);
            if (root.GetComponent<CarDriftSmoke>() == null)
            {
                CircleCollider2D[] wheels = root.GetComponents<CircleCollider2D>().OrderBy(w => w.offset.x).ToArray();
                if (wheels.Length >= 2) AddDriftSmoke(root, wheels[0], wheels[wheels.Length - 1]);
                else Debug.LogWarning("[Car Game] Car prefab doesn't have two wheel colliders; tyre smoke not added.");
            }
            if (root.GetComponent<CarRoadSwitch>() == null) AddRoadSwitch(root, visual);

            if (root.GetComponent<CarWheelie>() == null) root.AddComponent<CarWheelie>();

            if (root.TryGetComponent(out CarInput input))
            {
                var serialized = new SerializedObject(input);
                SerializedProperty move = serialized.FindProperty("moveAction");
                if (move.objectReferenceValue == null) move.objectReferenceValue = FindAction("Move");
                SerializedProperty wheelie = serialized.FindProperty("wheelieAction");
                if (wheelie.objectReferenceValue == null) wheelie.objectReferenceValue = FindAction("Wheelie");
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            if (root.TryGetComponent(out CarRoadSwitch roadSwitch))
            {
                var serialized = new SerializedObject(roadSwitch);
                SerializedProperty scale = serialized.FindProperty("backRoadScale");
                if (Mathf.Approximately(scale.floatValue, BackRoadOldScale)) scale.floatValue = BackRoadNewScale;
                SerializedProperty hop = serialized.FindProperty("hopDuration");
                if (Mathf.Approximately(hop.floatValue, HopOldDuration)) hop.floatValue = HopNewDuration;
                serialized.ApplyModifiedPropertiesWithoutUndo();
                SetFlipFrames(roadSwitch);
            }

            if (root.TryGetComponent(out CarTricks tricks))
            {
                var serialized = new SerializedObject(tricks);
                SerializedProperty duration = serialized.FindProperty("turnaroundDuration");
                if (Mathf.Approximately(duration.floatValue, TurnaroundOldDefaultDuration))
                {
                    duration.floatValue = TurnaroundNewDefaultDuration;
                    serialized.ApplyModifiedPropertiesWithoutUndo();
                }
            }

            if (root.TryGetComponent(out CarAnimator carAnimator)) SetSpinFrames(carAnimator);

            PrefabUtility.SaveAsPrefabAsset(root, CarPrefabPath);
        }
        finally
        {
            PrefabUtility.UnloadPrefabContents(root);
        }
    }

    private static void SetSpinFrames(Object carAnimator)
    {
        var serialized = new SerializedObject(carAnimator);
        SerializedProperty frames = serialized.FindProperty("spinFrames");
        Sprite[] sprites = LoadSpinFrames();
        frames.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++) frames.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    /// <summary>
    /// The Sorting Group draws the whole car (sprite, afterimages, smoke) as one, so the road switch can move all of it
    /// behind the near buildings by changing a single order. Added first, or CarRoadSwitch would add one at order 0.
    /// </summary>
    private static void AddRoadSwitch(GameObject root, Transform visual)
    {
        if (!root.TryGetComponent(out SortingGroup group)) group = root.AddComponent<SortingGroup>();
        group.sortingOrder = CarSortingOrder;

        var roadSwitch = new SerializedObject(root.AddComponent<CarRoadSwitch>());
        roadSwitch.FindProperty("visual").objectReferenceValue = visual;
        roadSwitch.ApplyModifiedPropertiesWithoutUndo();
        SetFlipFrames(roadSwitch.targetObject);
    }

    private static void SetFlipFrames(Object roadSwitch)
    {
        var serialized = new SerializedObject(roadSwitch);
        SetSprites(serialized.FindProperty("toBackFrames"), LoadStrip(FlipToBackStripPath, FlipToBackFrameCount));
        SetSprites(serialized.FindProperty("toFrontFrames"), LoadStrip(FlipToFrontStripPath, FlipToFrontFrameCount));
        serialized.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void SetSprites(SerializedProperty array, Sprite[] sprites)
    {
        array.arraySize = sprites.Length;
        for (int i = 0; i < sprites.Length; i++) array.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
    }

    private static void AddSpinEffects(GameObject root, Transform visual, SpriteRenderer spriteRenderer)
    {
        var effects = new SerializedObject(root.AddComponent<CarSpinEffects>());
        effects.FindProperty("visual").objectReferenceValue = visual;
        effects.FindProperty("spriteRenderer").objectReferenceValue = spriteRenderer;
        effects.ApplyModifiedPropertiesWithoutUndo();
    }

    private static void AddDriftSmoke(GameObject root, CircleCollider2D rearWheel, CircleCollider2D frontWheel)
    {
        // The front tyre's smoke draws behind the body: the car drives over it, and in front it would veil the whole car.
        ParticleSystem rear = BuildTyreSmoke(root.transform, "Tyre Smoke (rear)", rearWheel.offset + TyreSmokeOffset, 11);
        ParticleSystem front = BuildTyreSmoke(root.transform, "Tyre Smoke (front)", frontWheel.offset + TyreSmokeOffset, 9);

        var drift = new SerializedObject(root.AddComponent<CarDriftSmoke>());
        SerializedProperty smoke = drift.FindProperty("tyreSmoke");
        smoke.arraySize = 2;
        smoke.GetArrayElementAtIndex(0).objectReferenceValue = rear;
        smoke.GetArrayElementAtIndex(1).objectReferenceValue = front;
        drift.ApplyModifiedPropertiesWithoutUndo();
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

    /// <summary>
    /// Pale pixel puffs kicked back and up off the road, left behind in world space so the moving car trails them.
    /// Emission starts off; CarDriftSmoke switches it on while drifting.
    /// </summary>
    private static ParticleSystem BuildTyreSmoke(Transform parent, string name, Vector2 position, int sortingOrder)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = position;
        go.transform.localRotation = Quaternion.Euler(-35f, -90f, 0f); // cone (+Z) points backward and up

        var particles = go.AddComponent<ParticleSystem>();
        particles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        ParticleSystem.MainModule main = particles.main;
        main.loop = true;
        main.playOnAwake = true;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.35f, 0.7f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4f);
        main.startSize = new ParticleSystem.MinMaxCurve(3f / EditorAssets.PixelsPerUnit, 5f / EditorAssets.PixelsPerUnit);
        main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 1f, 1f, 0.95f), new Color(0.78f, 0.78f, 0.8f, 0.85f));
        main.gravityModifier = -0.15f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;
        main.maxParticles = 150;

        ParticleSystem.EmissionModule emission = particles.emission;
        emission.enabled = false;
        emission.rateOverTime = 35f;
        emission.rateOverDistance = 2.5f;

        ParticleSystem.ShapeModule shape = particles.shape;
        shape.shapeType = ParticleSystemShapeType.Cone;
        shape.angle = 25f;
        shape.radius = 0.15f;

        var fade = new Gradient();
        fade.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.72f), 1f) },
            new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(0.8f, 0.4f), new GradientAlphaKey(0f, 1f) });
        ParticleSystem.ColorOverLifetimeModule color = particles.colorOverLifetime;
        color.enabled = true;
        color.color = new ParticleSystem.MinMaxGradient(fade);

        ParticleSystem.SizeOverLifetimeModule size = particles.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.8f, 1f, 2.6f));

        // Air drag, so each puff shoots out and then hangs where it was left.
        ParticleSystem.LimitVelocityOverLifetimeModule drag = particles.limitVelocityOverLifetime;
        drag.enabled = true;
        drag.limit = 0.5f;
        drag.dampen = 0.15f;

        var renderer = go.GetComponent<ParticleSystemRenderer>();
        renderer.renderMode = ParticleSystemRenderMode.Billboard;
        renderer.sharedMaterial = EnsureExhaustMaterial();
        renderer.sortingOrder = sortingOrder;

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
