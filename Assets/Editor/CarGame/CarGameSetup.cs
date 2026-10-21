using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-click project setup from the Tools > Car Game menu.
/// Both entries rebuild the generated assets (chunk prefabs, animation clips, Animator states) and fill in
/// anything missing in the scene. "Build Everything" keeps your tuning of the Car prefab and level settings;
/// "Rebuild Everything" resets those two to the defaults in code.
/// </summary>
public static class CarGameSetup
{
    private const string PhysicsFolder = "Assets/Physics";
    private const string LevelSettingsPath = "Assets/Data/LevelGenSettings.asset";

    private const int ReferenceWidth = 640;   // 16:9 landscape; scales to 720p ×2, 1080p ×3, 1440p ×4
    private const int ReferenceHeight = 360;

    private static readonly Vector3 CarStartPosition = new Vector3(0f, 1.5f, 0f);
    private static readonly Vector3 LevelStartPosition = new Vector3(-18f, 0f, 0f);

    // Mostly straight road. Up slopes are launch ramps and only spawn at speed (see LevelGenSettings).
    private static readonly (string chunk, float weight)[] DefaultWeights =
    {
        ("Flat", 70f), ("GentleDown", 6f), ("SteepDown", 5f), ("LongDown", 4f),
        ("GentleUp", 4f), ("SteepUp", 8f), ("LongUp", 6f),
    };

    // Background layers, back to front. Follow = how much of the camera's movement the layer copies (higher = further away).
    private static readonly (string name, string texture, float follow, float offset, int order, Vector2 gaps)[] BuildingLayers =
    {
        ("Buildings 3 (far)", "Set_Building3.png", 0.8f, -2f, -90, new Vector2(-0.5f, 1f)),
        ("Buildings 2", "Set_Buldings_2.png", 0.65f, -2.5f, -80, new Vector2(0f, 2f)),
        ("Buildings 1 (near)", "Set_buildings_1.png", 0.45f, -3f, -70, new Vector2(0.5f, 3f)),
    };

    [MenuItem("Tools/Car Game/Build Everything (keeps tuning)")]
    public static void BuildEverything() => Build(resetTuning: false);

    [MenuItem("Tools/Car Game/Rebuild Everything (resets car + level tuning)")]
    public static void RebuildEverything()
    {
        bool confirmed = EditorUtility.DisplayDialog("Rebuild Everything",
            "This resets the Car prefab and LevelGenSettings to their defaults and replaces the car in the open scene. Continue?",
            "Rebuild", "Cancel");
        if (confirmed) Build(resetTuning: true);
    }

    private static void Build(bool resetTuning)
    {
        PixelArtImport.Apply();

        PhysicsMaterial2D road = EnsureMaterial("Road", 0.6f, PhysicsMaterialCombine2D.Mean);
        PhysicsMaterial2D wheel = EnsureWheelMaterial();

        Dictionary<string, RoadChunk> chunks = ChunkPrefabBuilder.Build(road);
        if (chunks == null) return;

        LevelGenSettings settings = EnsureLevelSettings(chunks, resetTuning);
        AnimationClip turnaroundClip = CarBuilder.BuildAnimations();
        GameObject carPrefab = CarBuilder.BuildCarPrefab(wheel, turnaroundClip, overwrite: resetTuning);
        AssetDatabase.SaveAssets();

        SetUpScene(carPrefab, settings, replaceCar: resetTuning);
        Debug.Log("[Car Game] Setup finished. Save the scene (Ctrl/Cmd+S) and press Play.");
    }

    // The wheels are part of one rigid body and slide rather than spin, so any wheel friction acts as a brake.
    // Minimum combine makes wheel-on-road friction 0 whatever the road uses; grip comes from CarDrive pushing along the slope.
    private static PhysicsMaterial2D EnsureWheelMaterial() => EnsureMaterial("Wheel", 0f, PhysicsMaterialCombine2D.Minimum);

    private static PhysicsMaterial2D EnsureMaterial(string name, float friction, PhysicsMaterialCombine2D frictionCombine)
    {
        return EditorAssets.LoadOrCreate($"{PhysicsFolder}/{name}.physicsMaterial2D",
            () => new PhysicsMaterial2D(name) { friction = friction, bounciness = 0f, frictionCombine = frictionCombine });
    }

    private static LevelGenSettings EnsureLevelSettings(Dictionary<string, RoadChunk> chunks, bool reset)
    {
        bool isNew = AssetDatabase.LoadAssetAtPath<LevelGenSettings>(LevelSettingsPath) == null;
        LevelGenSettings settings = EditorAssets.LoadOrCreate(LevelSettingsPath, ScriptableObject.CreateInstance<LevelGenSettings>);
        if (!isNew && !reset) return settings;

        // Reset every field to the defaults in LevelGenSettings.cs, then fill in the chunk list.
        LevelGenSettings defaults = ScriptableObject.CreateInstance<LevelGenSettings>();
        EditorUtility.CopySerialized(defaults, settings);
        Object.DestroyImmediate(defaults);
        settings.name = "LevelGenSettings";

        var serialized = new SerializedObject(settings);
        serialized.FindProperty("flatChunk").objectReferenceValue = chunks["Flat"];
        SerializedProperty list = serialized.FindProperty("chunks");
        var available = DefaultWeights.Where(w => chunks.ContainsKey(w.chunk)).ToArray();
        list.arraySize = available.Length;
        for (int i = 0; i < available.Length; i++)
        {
            SerializedProperty element = list.GetArrayElementAtIndex(i);
            element.FindPropertyRelative("prefab").objectReferenceValue = chunks[available[i].chunk];
            element.FindPropertyRelative("weight").floatValue = available[i].weight;
        }
        serialized.ApplyModifiedPropertiesWithoutUndo();
        EditorUtility.SetDirty(settings);
        return settings;
    }

    private static void SetUpScene(GameObject carPrefab, LevelGenSettings settings, bool replaceCar)
    {
        RemoveOldPrototypeObjects();

        Camera camera = Camera.main;
        if (camera == null)
        {
            Debug.LogError("[Car Game] No camera tagged MainCamera in the scene.");
            return;
        }

        CarDrive car = SetUpCar(carPrefab, replaceCar);
        SetUpCamera(camera, car.transform);
        LevelGenerator level = SetUpLevel(camera, settings, car.GetComponent<Rigidbody2D>());
        SetUpDecorations(camera, level);
        SetUpBackground(camera, level);

        EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
    }

    private static CarDrive SetUpCar(GameObject carPrefab, bool replace)
    {
        CarDrive car = Object.FindFirstObjectByType<CarDrive>();
        if (car != null && replace)
        {
            Undo.DestroyObjectImmediate(car.gameObject);
            car = null;
        }
        if (car != null) return car;

        var instance = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
        instance.transform.position = CarStartPosition;
        Undo.RegisterCreatedObjectUndo(instance, "Create Car");
        return instance.GetComponent<CarDrive>();
    }

    private static void SetUpCamera(Camera camera, Transform car)
    {
        Undo.RecordObject(camera, "Set Up Camera");
        camera.orthographic = true;
        camera.orthographicSize = ReferenceHeight * 0.5f / EditorAssets.PixelsPerUnit;

        if (!camera.TryGetComponent(out PixelPerfectCamera pixelPerfect))
            pixelPerfect = Undo.AddComponent<PixelPerfectCamera>(camera.gameObject);
        pixelPerfect.assetsPPU = EditorAssets.PixelsPerUnit;
        pixelPerfect.refResolutionX = ReferenceWidth;
        pixelPerfect.refResolutionY = ReferenceHeight;
        EditorUtility.SetDirty(pixelPerfect);

        if (!camera.TryGetComponent(out CameraFollow follow))
            follow = Undo.AddComponent<CameraFollow>(camera.gameObject);
        SetReferences(follow, ("target", car));
    }

    private static LevelGenerator SetUpLevel(Camera camera, LevelGenSettings settings, Rigidbody2D car)
    {
        LevelGenerator generator = Object.FindFirstObjectByType<LevelGenerator>();
        if (generator == null)
        {
            var level = new GameObject("Level");
            level.transform.position = LevelStartPosition;
            Undo.RegisterCreatedObjectUndo(level, "Create Level");
            generator = level.AddComponent<LevelGenerator>();
        }
        SetReferences(generator, ("settings", settings), ("viewCamera", camera), ("car", car));
        return generator;
    }

    private static void SetUpDecorations(Camera camera, LevelGenerator level)
    {
        RoadDecorator decorator = Object.FindFirstObjectByType<RoadDecorator>();
        if (decorator == null)
        {
            var decorations = new GameObject("Decorations");
            Undo.RegisterCreatedObjectUndo(decorations, "Create Decorations");
            decorator = decorations.AddComponent<RoadDecorator>();
        }
        SetReferences(decorator, ("level", level), ("viewCamera", camera),
            ("lampSprite", EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Lamp.png")));

        var serialized = new SerializedObject(decorator);
        SerializedProperty trees = serialized.FindProperty("treeSprites");
        trees.arraySize = 1;
        trees.GetArrayElementAtIndex(0).objectReferenceValue = EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Tree_1.png");
        serialized.ApplyModifiedProperties();
    }

    /// <summary>Sky plus three building layers, each its own parallax layer. Created once; tweak them in the scene.</summary>
    private static void SetUpBackground(Camera camera, LevelGenerator level)
    {
        if (GameObject.Find("Background") != null) return;

        var background = new GameObject("Background");
        Undo.RegisterCreatedObjectUndo(background, "Create Background");

        ParallaxLayer sky = CreateLayer(background.transform, "Sky", camera, level, 0.95f, ParallaxLayer.VerticalAnchor.Camera, 0f);
        ParallaxTiler tiler = sky.gameObject.AddComponent<ParallaxTiler>();
        SetReferences(tiler, ("sprite", EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Sky.png")));

        foreach ((string name, string texture, float follow, float offset, int order, Vector2 gaps) in BuildingLayers)
        {
            ParallaxLayer layer = CreateLayer(background.transform, name, camera, level, follow, ParallaxLayer.VerticalAnchor.Road, offset);
            ParallaxScatter scatter = layer.gameObject.AddComponent<ParallaxScatter>();
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath($"{EditorAssets.ArtFolder}/{texture}").OfType<Sprite>()
                .OrderBy(s => s.name).ToArray();

            var serialized = new SerializedObject(scatter);
            SerializedProperty list = serialized.FindProperty("sprites");
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            serialized.FindProperty("sortingOrder").intValue = order;
            serialized.FindProperty("gapRange").vector2Value = gaps;
            serialized.ApplyModifiedProperties();
        }
    }

    private static ParallaxLayer CreateLayer(Transform parent, string name, Camera camera, LevelGenerator level,
                                             float follow, ParallaxLayer.VerticalAnchor anchor, float offset)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = new Vector3(0f, offset, 0f);
        ParallaxLayer layer = go.AddComponent<ParallaxLayer>();

        var serialized = new SerializedObject(layer);
        serialized.FindProperty("viewCamera").objectReferenceValue = camera;
        serialized.FindProperty("level").objectReferenceValue = level;
        serialized.FindProperty("horizontalFollow").floatValue = follow;
        serialized.FindProperty("verticalAnchor").enumValueIndex = (int)anchor;
        serialized.FindProperty("verticalOffset").floatValue = offset;
        serialized.ApplyModifiedProperties();
        return layer;
    }

    private static void SetReferences(Object target, params (string property, Object value)[] references)
    {
        var serialized = new SerializedObject(target);
        foreach ((string property, Object value) in references)
            serialized.FindProperty(property).objectReferenceValue = value;
        serialized.ApplyModifiedProperties();
    }

    /// <summary>Removes the hand-made prototype objects (old box-collider Car, stretched Platform). Undoable.</summary>
    private static void RemoveOldPrototypeObjects()
    {
        foreach (GameObject root in EditorSceneManager.GetActiveScene().GetRootGameObjects())
        {
            bool oldCar = root.name == "Car" && root.GetComponent<CarDrive>() == null;
            bool oldPlatform = root.name == "Platform";
            if (oldCar || oldPlatform) Undo.DestroyObjectImmediate(root);
        }
    }
}
