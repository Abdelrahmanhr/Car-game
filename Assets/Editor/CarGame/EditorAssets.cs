using System.Linq;
using UnityEditor;
using UnityEngine;

/// <summary>Small AssetDatabase helpers shared by the Car Game setup tools.</summary>
public static class EditorAssets
{
    public const int PixelsPerUnit = 16;
    public const string ArtFolder = "Assets/Car Art";

    /// <summary>Create a folder path like "Assets/Prefabs/Chunks", including missing parents.</summary>
    public static void EnsureFolder(string path)
    {
        if (AssetDatabase.IsValidFolder(path)) return;

        int slash = path.LastIndexOf('/');
        string parent = path.Substring(0, slash);
        EnsureFolder(parent);
        AssetDatabase.CreateFolder(parent, path.Substring(slash + 1));
    }

    /// <summary>Load a sprite from a texture; with no name, the first sprite in it.</summary>
    public static Sprite LoadSprite(string texturePath, string spriteName = null)
    {
        Sprite sprite = AssetDatabase.LoadAllAssetsAtPath(texturePath)
            .OfType<Sprite>()
            .FirstOrDefault(s => spriteName == null || s.name == spriteName);
        if (sprite == null) Debug.LogError($"Sprite '{spriteName ?? "(any)"}' not found in {texturePath}");
        return sprite;
    }

    public static T LoadOrCreate<T>(string path, System.Func<T> create) where T : Object
    {
        T asset = AssetDatabase.LoadAssetAtPath<T>(path);
        if (asset != null) return asset;

        EnsureFolder(path.Substring(0, path.LastIndexOf('/')));
        asset = create();
        AssetDatabase.CreateAsset(asset, path);
        return asset;
    }
}
