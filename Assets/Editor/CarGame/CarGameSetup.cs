using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering.Universal;

/// <summary>
/// One-click project setup: Tools > Car Game > Build Everything.
/// Safe to run again: generated chunk prefabs and the jump clip are rebuilt, while the Car prefab,
/// physics materials and level settings are only created if missing, so your tuning is kept.
/// </summary>
public static class CarGameSetup
{
    private const string PhysicsFolder = "Assets/Physics";
    private const string LevelSettingsPath = "Assets/Data/LevelGenSettings.asset";

    private const int ReferenceWidth = 640;   // 16:9 landscape; scales to 720p ×2, 1080p ×3, 1440p ×4
    private const int ReferenceHeight = 360;

    private static readonly Vector3 CarStartPosition = new Vector3(0f, 1.5f, 0f);
    private static readonly Vector3 LevelStartPosition = new Vector3(-18f, 0f, 0f);

    // Default weights; flat is the most common.
    private static readonly (string chunk, float weight)[] DefaultWeights =
    {
        ("Flat", 40f), ("GentleDown", 12f), ("GentleUp", 12f),
        ("SteepDown", 7f), ("SteepUp", 7f), ("LongDown", 5f), ("LongUp", 5f),
    };

    [MenuItem("Tools/Car Game/Build Everything")]
    public static void BuildEverything()
    {
        PixelArtImport.Apply();

        PhysicsMaterial2D road = EnsureMaterial("Road", 0.6f, PhysicsMaterialCombine2D.Mean);
        PhysicsMaterial2D wheel = EnsureWheelMaterial();

        Dictionary<string, RoadChunk> chunks = ChunkPrefabBuilder.Build(road);
        if (chunks == null) return;

        LevelGenSettings settings = EnsureLevelSettings(chunks);
        CarBuilder.BuildJumpAnimation();
        GameObject carPrefab = CarBuilder.BuildCarPrefab(wheel, overwrite: false);
        AssetDatabase.SaveAssets();

        SetUpScene(carPrefab, settings);
        Debug.Log("[Car Game] Build Everything finished. Save the scene (Ctrl/Cmd+S) and press Play.");
    }

    [MenuItem("Tools/Car Game/Rebuild Car Prefab (overwrites tuning)")]
    public static void RebuildCarPrefab()
    {
        CarBuilder.BuildCarPrefab(EnsureWheelMaterial(), overwrite: true);
        AssetDatabase.SaveAssets();
    }

    // The wheels are part of one rigid body and slide rather than spin, so any wheel friction acts as a brake.
    // Minimum combine makes wheel-on-road friction 0 whatever the road uses; grip comes from CarDrive pushing along the slope.
    private static PhysicsMaterial2D EnsureWheelMaterial() => EnsureMaterial("Wheel", 0f, PhysicsMaterialCombine2D.Minimum);

    private static PhysicsMaterial2D EnsureMaterial(string name, float friction, PhysicsMaterialCombine2D frictionCombine)
    {
        return EditorAssets.LoadOrCreate($"{PhysicsFolder}/{name}.physicsMaterial2D",
            () => new PhysicsMaterial2D(name) { friction = friction, bounciness = 0f, frictionCombine = frictionCombine });
    }

    private static LevelGenSettings EnsureLevelSettings(Dictionary<string, RoadChunk> chunks)
    {
        bool isNew = AssetDatabase.LoadAssetAtPath<LevelGenSettings>(LevelSettingsPath) == null;
        LevelGenSettings settings = EditorAssets.LoadOrCreate(LevelSettingsPath, ScriptableObject.CreateInstance<LevelGenSettings>);
        if (!isNew) return settings;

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

    private static void SetUpScene(GameObject carPrefab, LevelGenSettings settings)
    {
        RemoveOldPrototypeObjects();

        // Car
        CarDrive car = Object.FindFirstObjectByType<CarDrive>();
        if (car == null)
        {
            var instance = (GameObject)PrefabUtility.InstantiatePrefab(carPrefab);
            instance.transform.position = CarStartPosition;
            Undo.RegisterCreatedObjectUndo(instance, "Create Car");
            car = instance.GetComponent<CarDrive>();
        }

        // Camera
        Camera camera = Camera.main;
        if (camera == null)
        {
            Debug.LogError("[Car Game] No camera tagged MainCamera in the scene.");
            return;
        }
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
        var followSerialized = new SerializedObject(follow);
        followSerialized.FindProperty("target").objectReferenceValue = car.transform;
        followSerialized.ApplyModifiedProperties();

        // Level
        LevelGenerator generator = Object.FindFirstObjectByType<LevelGenerator>();
        if (generator == null)
        {
            var level = new GameObject("Level");
            level.transform.position = LevelStartPosition;
            Undo.RegisterCreatedObjectUndo(level, "Create Level");
            generator = level.AddComponent<LevelGenerator>();
        }
        var generatorSerialized = new SerializedObject(generator);
        generatorSerialized.FindProperty("settings").objectReferenceValue = settings;
        generatorSerialized.FindProperty("viewCamera").objectReferenceValue = camera;
        generatorSerialized.ApplyModifiedProperties();

        EditorSceneManager.MarkSceneDirty(camera.gameObject.scene);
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
