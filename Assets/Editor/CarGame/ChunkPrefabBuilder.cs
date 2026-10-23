using System.Collections.Generic;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>
/// Builds the road chunk prefabs from the Car Art tiles. Each chunk gets its tile sprite, a black fill
/// below it (so height changes never reveal gaps), Entry/Exit points, and an EdgeCollider2D on the
/// Ground layer that follows the drawn surface.
/// </summary>
public static class ChunkPrefabBuilder
{
    public const string PrefabFolder = "Assets/Prefabs/Chunks";
    private const string FillSpritePath = EditorAssets.ArtFolder + "/Generated/FillPixel.png";
    private const float FillDepth = 40f;          // units of black below each tile
    private const float GentleMaxAngle = 12f;     // degrees; steeper than this counts as steep
    private const float FlatMaxAngle = 1f;

    /// <summary>
    /// How far below the drawn curb line (the road's top edge) the car drives, in pixels. The car rolls along the grey
    /// lane while buildings, lamps and trees stand on the curb behind it, so road and background share one ground level.
    /// </summary>
    public const int DriveLineDepthPx = 10;

    /// <summary>Height of the curb line above the driving surface (units). Background layers and decorations stand on it.</summary>
    public const float BackEdgeHeight = DriveLineDepthPx / (float)EditorAssets.PixelsPerUnit;

    /// <summary>
    /// Top of the curb line of each tile, measured from the art: (x from the tile's left, y from the tile's bottom), in pixels.
    /// The collider runs <see cref="DriveLineDepthPx"/> below it, as a straight line through the pixel stairs
    /// (never more than 1 px off), so wheels don't bump on every step.
    /// All tiles in the art slope downhill; uphill chunks are mirrored copies.
    /// </summary>
    private static readonly (string name, string texture, Vector2Int[] surface)[] Tiles =
    {
        ("Flat",       "Ground1.png", new[] { new Vector2Int(0, 48), new Vector2Int(48, 48) }),
        ("SteepDown",  "Slope.png",   new[] { new Vector2Int(0, 48), new Vector2Int(48, 31) }),
        ("GentleDown", "Slope3.png",  new[] { new Vector2Int(0, 31), new Vector2Int(48, 25) }),
        ("LongDown",   "Slope4.png",  new[] { new Vector2Int(0, 48), new Vector2Int(48, 48), new Vector2Int(96, 31), new Vector2Int(144, 25) }),
    };

    /// <summary>Builds (or rebuilds) all chunk prefabs and returns them by name, e.g. "SteepUp".</summary>
    public static Dictionary<string, RoadChunk> Build(PhysicsMaterial2D roadMaterial)
    {
        int groundLayer = LayerMask.NameToLayer("Ground");
        if (groundLayer < 0)
        {
            Debug.LogError("[Car Game] There is no 'Ground' layer. Add it in Project Settings > Tags and Layers.");
            return null;
        }

        EditorAssets.EnsureFolder(PrefabFolder);
        Sprite fill = EnsureFillSprite();
        var result = new Dictionary<string, RoadChunk>();

        foreach ((string name, string texture, Vector2Int[] surface) in Tiles)
        {
            Sprite sprite = EditorAssets.LoadSprite($"{EditorAssets.ArtFolder}/{texture}");
            if (sprite == null) continue;

            result[name] = BuildChunk("Chunk_" + name, sprite, surface, false, fill, roadMaterial, groundLayer);

            if (name.EndsWith("Down"))
            {
                string upName = name.Replace("Down", "Up");
                result[upName] = BuildChunk("Chunk_" + upName, sprite, surface, true, fill, roadMaterial, groundLayer);
            }
        }
        return result;
    }

    private static RoadChunk BuildChunk(string prefabName, Sprite sprite, Vector2Int[] surface, bool mirror,
                                        Sprite fill, PhysicsMaterial2D roadMaterial, int groundLayer)
    {
        int tileWidth = Mathf.RoundToInt(sprite.rect.width);
        Vector2Int[] pixels = mirror
            ? surface.Select(p => new Vector2Int(tileWidth - p.x, p.y)).Reverse().ToArray()
            : surface;
        pixels = pixels.Select(p => new Vector2Int(p.x, p.y - DriveLineDepthPx)).ToArray();

        // Chunk origin = Entry = road surface at the left edge. Everything is offset from it.
        Vector2Int entryPx = pixels[0];
        Vector2[] points = pixels.Select(p => (Vector2)(p - entryPx) / EditorAssets.PixelsPerUnit).ToArray();
        float width = tileWidth / (float)EditorAssets.PixelsPerUnit;
        float tileBottom = -entryPx.y / (float)EditorAssets.PixelsPerUnit;

        var root = new GameObject(prefabName) { layer = groundLayer };

        var entry = new GameObject("Entry").transform;
        entry.SetParent(root.transform, false);
        var exit = new GameObject("Exit").transform;
        exit.SetParent(root.transform, false);
        exit.localPosition = points[points.Length - 1];

        var tile = new GameObject("Tile") { layer = groundLayer };
        tile.transform.SetParent(root.transform, false);
        var tileRenderer = tile.AddComponent<SpriteRenderer>();
        tileRenderer.sprite = sprite;
        tileRenderer.flipX = mirror;
        // Place the sprite so its bottom-left corner is at (0, tileBottom), whatever its pivot.
        tile.transform.localPosition = new Vector2(0f, tileBottom) - (Vector2)sprite.bounds.min;

        var fillObject = new GameObject("Fill") { layer = groundLayer };
        fillObject.transform.SetParent(root.transform, false);
        var fillRenderer = fillObject.AddComponent<SpriteRenderer>();
        fillRenderer.sprite = fill;
        fillRenderer.color = Color.black;
        fillRenderer.sortingOrder = -1;
        // Overlaps the tile's black bottom row by one pixel so no hairline gap can appear.
        float overlap = 1f / EditorAssets.PixelsPerUnit;
        fillObject.transform.localPosition = new Vector2(width * 0.5f, tileBottom + overlap - FillDepth * 0.5f);
        fillObject.transform.localScale = new Vector3(width, FillDepth, 1f);

        var edge = root.AddComponent<EdgeCollider2D>();
        edge.points = points;
        edge.sharedMaterial = roadMaterial;

        var chunk = root.AddComponent<RoadChunk>();
        var serialized = new SerializedObject(chunk);
        serialized.FindProperty("entry").objectReferenceValue = entry;
        serialized.FindProperty("exit").objectReferenceValue = exit;
        serialized.FindProperty("entryGrade").intValue = (int)GradeOf(points[0], points[1]);
        serialized.FindProperty("exitGrade").intValue = (int)GradeOf(points[points.Length - 2], points[points.Length - 1]);
        serialized.ApplyModifiedPropertiesWithoutUndo();

        string path = $"{PrefabFolder}/{prefabName}.prefab";
        GameObject prefab = PrefabUtility.SaveAsPrefabAsset(root, path);
        Object.DestroyImmediate(root);
        return prefab.GetComponent<RoadChunk>();
    }

    private static RoadGrade GradeOf(Vector2 from, Vector2 to)
    {
        float angle = Mathf.Atan2(to.y - from.y, to.x - from.x) * Mathf.Rad2Deg;
        float magnitude = Mathf.Abs(angle);
        if (magnitude < FlatMaxAngle) return RoadGrade.Flat;

        bool up = angle > 0f;
        if (magnitude <= GentleMaxAngle) return up ? RoadGrade.GentleUp : RoadGrade.GentleDown;
        return up ? RoadGrade.SteepUp : RoadGrade.SteepDown;
    }

    /// <summary>A 4×4 white sprite, 1 unit square, tinted black for the ground fill.</summary>
    public static Sprite EnsureFillSprite()
    {
        if (!File.Exists(FillSpritePath))
        {
            EditorAssets.EnsureFolder(Path.GetDirectoryName(FillSpritePath).Replace('\\', '/'));
            var texture = new Texture2D(4, 4, TextureFormat.RGBA32, false);
            texture.SetPixels(Enumerable.Repeat(Color.white, 16).ToArray());
            File.WriteAllBytes(FillSpritePath, texture.EncodeToPNG());
            Object.DestroyImmediate(texture);
            AssetDatabase.ImportAsset(FillSpritePath);
        }

        var importer = (TextureImporter)AssetImporter.GetAtPath(FillSpritePath);
        if (importer.textureType != TextureImporterType.Sprite || !Mathf.Approximately(importer.spritePixelsPerUnit, 4f))
        {
            importer.textureType = TextureImporterType.Sprite;
            importer.spriteImportMode = SpriteImportMode.Single;
            importer.spritePixelsPerUnit = 4f;
            importer.filterMode = FilterMode.Point;
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            importer.mipmapEnabled = false;
            importer.SaveAndReimport();
        }
        return AssetDatabase.LoadAssetAtPath<Sprite>(FillSpritePath);
    }
}
