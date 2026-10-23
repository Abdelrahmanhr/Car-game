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

    // Camera framing: the road sits low on screen with the buildings' full height above it.
    private const float CameraVerticalOffset = 5.5f;
    private const float CameraMaxVerticalLag = 0.35f;
    private const float OldCameraVerticalOffset = 2f;
    private const float OldCameraMaxVerticalLag = 0.5f;

    // The background, seen from the side, as if in 3D: the car's road, then a row of buildings right beside it, then a
    // second road with another row of buildings behind it, then the far skyline. Each row stands higher than the one in
    // front of it, so it reads as further away. Heights are of the bottom edge, above the driving surface (units).
    private const float NearBase = ChunkPrefabBuilder.BackEdgeHeight;    // on the car road's curb
    private const float BackRoadTop = NearBase + 1.5f;                   // shows the back road's curb and both lanes
    private const float FarBase = BackRoadTop + 1.5f;

    // Building layers, back to front. Follow = how much of the camera's movement the layer copies (higher = further away).
    // The near row is close beside the car: it scrolls almost with the road and is drawn bigger.
    // The old values are what earlier builds used; Build Everything moves layers still at them to the new layout.
    private static readonly (string name, string texture, float follow, float baseHeight, float scale, int order, Vector2 gaps,
                             float oldFollow, float oldOffset, Vector2[] oldGaps)[] BuildingLayers =
    {
        ("Buildings 3 (far)", "Set_Building3.png", 0.93f, FarBase, 1f, -90, new Vector2(-0.5f, 1f),
            0.8f, -2f, new[] { new Vector2(-0.5f, 1f) }),
        ("Buildings 2", "Set_Buldings_2.png", 0.65f, BackRoadTop, 1f, -80, new Vector2(0f, 2f),
            0.65f, -2.5f, new[] { new Vector2(0f, 2f) }),
        ("Buildings 1 (near)", "Set_buildings_1.png", 0.2f, NearBase, 1.5f, -70, new Vector2(6f, 12f),
            0.45f, -3f, new[] { new Vector2(0.5f, 3f), new Vector2(1.5f, 4.5f), new Vector2(3f, 7f) }),
    };
    // Buildings sink one pixel behind whatever they stand on, so no seam can show.
    private const float BuildingSink = 1f / EditorAssets.PixelsPerUnit;

    private const string BackRoadName = "Back Road";
    private const float BackRoadFollow = 0.6f;   // the tile is the same all along, so any value between the two rows looks right
    private const int BackRoadOrder = -75;       // in front of Buildings 2's feet, behind Buildings 1
    private const int CarOnBackRoadOrder = -72;  // the car on the back road: in front of it, behind Buildings 1 (-70)
    private static readonly Color FarFillColor = new Color32(28, 50, 61, 255); // the skyline silhouettes' colour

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
        CarBuilder.BuildAnimations();
        GameObject carPrefab = CarBuilder.BuildCarPrefab(wheel, overwrite: resetTuning);
        if (!resetTuning) CarBuilder.UpgradeCarPrefab();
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
        SetUpBackground(camera, level);
        SetUpProps();
        SetUpRoadSwitch(car);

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

        var framing = new SerializedObject(follow);
        MoveOffOldDefault(framing.FindProperty("verticalOffset"), CameraVerticalOffset, OldCameraVerticalOffset);
        MoveOffOldDefault(framing.FindProperty("maxVerticalLag"), CameraMaxVerticalLag, OldCameraMaxVerticalLag);
        framing.ApplyModifiedProperties();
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

    /// <summary>
    /// Street lamps and trees stand in front of the near buildings, attached to them (see ParallaxProps).
    /// Replaces the old Decorations object, which put them along the road where the car could hop through them.
    /// </summary>
    private static void SetUpProps()
    {
        GameObject oldDecorations = GameObject.Find("Decorations");
        if (oldDecorations != null) Undo.DestroyObjectImmediate(oldDecorations);

        Transform near = GameObject.Find("Background")?.transform.Find(BuildingLayers[BuildingLayers.Length - 1].name);
        if (near == null || near.GetComponent<ParallaxProps>() != null) return;

        ParallaxProps props = Undo.AddComponent<ParallaxProps>(near.gameObject);
        var serialized = new SerializedObject(props);
        serialized.FindProperty("lampSprite").objectReferenceValue = EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Lamp.png");
        SerializedProperty trees = serialized.FindProperty("treeSprites");
        trees.arraySize = 1;
        trees.GetArrayElementAtIndex(0).objectReferenceValue = EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Tree_1.png");
        serialized.ApplyModifiedProperties();
    }

    /// <summary>
    /// Sky, far skyline, back buildings, back road and near buildings, each its own parallax layer. Missing layers are
    /// created; existing ones keep your tweaks, except values still at an old default, which move to the new layout.
    /// </summary>
    private static void SetUpBackground(Camera camera, LevelGenerator level)
    {
        GameObject background = GameObject.Find("Background");
        if (background == null)
        {
            background = new GameObject("Background");
            Undo.RegisterCreatedObjectUndo(background, "Create Background");
        }
        Transform root = background.transform;

        if (root.Find("Sky") == null)
        {
            ParallaxLayer sky = CreateLayer(root, "Sky", camera, level, 0.95f, ParallaxLayer.VerticalAnchor.Camera, 0f);
            ParallaxTiler tiler = sky.gameObject.AddComponent<ParallaxTiler>();
            SetReferences(tiler, ("sprite", EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Sky.png")));
        }

        foreach (var row in BuildingLayers)
        {
            float offset = row.baseHeight - BuildingSink;
            Transform existing = root.Find(row.name);
            if (existing != null)
            {
                UpgradeBuildingLayer(existing, row.follow, offset, row.scale, row.gaps, row.oldFollow, row.oldOffset, row.oldGaps);
                continue;
            }

            ParallaxLayer layer = CreateLayer(root, row.name, camera, level, row.follow, ParallaxLayer.VerticalAnchor.Road, offset);
            ParallaxScatter scatter = layer.gameObject.AddComponent<ParallaxScatter>();
            Sprite[] sprites = AssetDatabase.LoadAllAssetsAtPath($"{EditorAssets.ArtFolder}/{row.texture}").OfType<Sprite>()
                .OrderBy(s => s.name).ToArray();

            var serialized = new SerializedObject(scatter);
            SerializedProperty list = serialized.FindProperty("sprites");
            list.arraySize = sprites.Length;
            for (int i = 0; i < sprites.Length; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = sprites[i];
            serialized.FindProperty("scale").floatValue = row.scale;
            serialized.FindProperty("sortingOrder").intValue = row.order;
            serialized.FindProperty("gapRange").vector2Value = row.gaps;
            serialized.ApplyModifiedProperties();
        }

        // The skyline stands above the back row, so fill in below it with its own colour.
        Transform far = root.Find(BuildingLayers[0].name);
        if (far != null && far.GetComponent<ParallaxFill>() == null)
        {
            ParallaxFill fill = Undo.AddComponent<ParallaxFill>(far.gameObject);
            var serialized = new SerializedObject(fill);
            serialized.FindProperty("sprite").objectReferenceValue = ChunkPrefabBuilder.EnsureFillSprite();
            serialized.FindProperty("color").colorValue = FarFillColor;
            serialized.FindProperty("depth").floatValue = FarBase - NearBase;
            serialized.ApplyModifiedProperties();
        }

        if (root.Find(BackRoadName) == null)
        {
            // Same tile as the road the car drives on. Its bottom tucks behind the car's road.
            Sprite tile = EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/Ground1.png");
            ParallaxLayer road = CreateLayer(root, BackRoadName, camera, level, BackRoadFollow, ParallaxLayer.VerticalAnchor.Road,
                BackRoadTop - tile.bounds.max.y);
            ParallaxTiler tiler = road.gameObject.AddComponent<ParallaxTiler>();
            var serialized = new SerializedObject(tiler);
            serialized.FindProperty("sprite").objectReferenceValue = tile;
            serialized.FindProperty("sortingOrder").intValue = BackRoadOrder;
            serialized.FindProperty("mirrorEveryOtherTile").boolValue = false;
            serialized.ApplyModifiedProperties();
        }
    }

    /// <summary>Tells the car where the back road is and which buildings stand between it and the front road.</summary>
    private static void SetUpRoadSwitch(CarDrive car)
    {
        if (!car.TryGetComponent(out CarRoadSwitch roadSwitch)) return;

        Transform near = GameObject.Find("Background")?.transform.Find(BuildingLayers[BuildingLayers.Length - 1].name);
        var serialized = new SerializedObject(roadSwitch);
        serialized.FindProperty("nearBuildings").objectReferenceValue = near != null ? near.GetComponent<ParallaxScatter>() : null;
        serialized.FindProperty("backRoadHeight").floatValue = BackRoadTop - NearBase;
        serialized.FindProperty("backRoadSortingOrder").intValue = CarOnBackRoadOrder;
        serialized.ApplyModifiedProperties();
    }

    private static void UpgradeBuildingLayer(Transform existing, float follow, float offset, float scale, Vector2 gaps,
                                             float oldFollow, float oldOffset, Vector2[] oldGaps)
    {
        if (existing.TryGetComponent(out ParallaxLayer layer))
        {
            var serialized = new SerializedObject(layer);
            MoveOffOldDefault(serialized.FindProperty("horizontalFollow"), follow, oldFollow);
            MoveOffOldDefault(serialized.FindProperty("verticalOffset"), offset, oldOffset);
            serialized.ApplyModifiedProperties();
        }
        if (existing.TryGetComponent(out ParallaxScatter scatter))
        {
            var serialized = new SerializedObject(scatter);
            SerializedProperty gapRange = serialized.FindProperty("gapRange");
            if (oldGaps.Contains(gapRange.vector2Value)) gapRange.vector2Value = gaps;
            MoveOffOldDefault(serialized.FindProperty("scale"), scale, 1f);
            serialized.ApplyModifiedProperties();
        }
    }

    /// <summary>Set a value that still sits at an old default to the new one; anything you changed is left alone.</summary>
    private static void MoveOffOldDefault(SerializedProperty property, float newValue, float oldDefault)
    {
        if (Mathf.Approximately(property.floatValue, oldDefault)) property.floatValue = newValue;
    }

    private static ParallaxLayer CreateLayer(Transform parent, string name, Camera camera, LevelGenerator level,
                                             float follow, ParallaxLayer.VerticalAnchor anchor, float offset)
    {
        var go = new GameObject(name);
        Undo.RegisterCreatedObjectUndo(go, "Create " + name);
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
