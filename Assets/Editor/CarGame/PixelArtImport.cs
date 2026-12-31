using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Puts every sprite in Car Art on the same pixel-art import settings (16 PPU, Point, no compression)
/// and re-slices the animation strips on a grid so their frames don't shift against each other.
/// </summary>
public static class PixelArtImport
{
    private static readonly string[] Textures =
    {
        "machine.png", "machine_drive.png", "Machine_jumping.png", "Machine_jumping3.png", "Car_Turnaround_animation.png",
        "Manuel_wobble.png", "Manuel_wobble_constant.png",
        "machine_flip_difinnitve_to_small.png", "reverse_machine_flip_difinnitve_to_bigl.png",
        "Ground1.png", "Slope.png", "Slope3.png", "Slope4.png",
        "Lamp.png", "Tree_1.png", "obstical.png",
        "Sky.png", "Set_buildings_1.png", "Set_Buldings_2.png", "Set_Building3.png",
    };

    // Animation strips: cell size and pivot. The turnaround's 128×128 cells hold the car 36 px higher and
    // 32 px further right than the 64×64 drive cells, so its pivot is moved by the same amount to line them up.
    // The wheelie strips sit exactly where the drive strip does. The flip strips draw the full-size car 4 px higher,
    // so their pivot is raised 4 px too.
    private static readonly (string file, int cellSize, Vector2 pivot)[] Strips =
    {
        ("Machine_jumping.png", 64, new Vector2(0.5f, 0.5f)),
        ("Machine_jumping3.png", 64, new Vector2(0.5f, 0.5f)),
        ("Car_Turnaround_animation.png", 128, new Vector2(64f / 128f, 68f / 128f)),
        ("Manuel_wobble.png", 64, new Vector2(0.5f, 0.5f)),
        ("Manuel_wobble_constant.png", 64, new Vector2(0.5f, 0.5f)),
        ("machine_flip_difinnitve_to_small.png", 64, new Vector2(0.5f, 36f / 64f)),
        ("reverse_machine_flip_difinnitve_to_bigl.png", 64, new Vector2(0.5f, 36f / 64f)),
    };

    public static void Apply()
    {
        foreach (string file in Textures)
        {
            string path = $"{EditorAssets.ArtFolder}/{file}";
            if (!(AssetImporter.GetAtPath(path) is TextureImporter importer))
            {
                Debug.LogWarning($"[Car Game] Texture not found: {path}");
                continue;
            }

            bool changed = ApplyPixelArtSettings(importer);
            foreach ((string strip, int cellSize, Vector2 pivot) in Strips)
            {
                if (file == strip) changed |= SliceGrid(importer, cellSize, pivot);
            }
            if (changed) importer.SaveAndReimport();
        }
    }

    private static bool ApplyPixelArtSettings(TextureImporter importer)
    {
        bool changed = false;
        if (!Mathf.Approximately(importer.spritePixelsPerUnit, EditorAssets.PixelsPerUnit))
        {
            importer.spritePixelsPerUnit = EditorAssets.PixelsPerUnit;
            changed = true;
        }
        if (importer.filterMode != FilterMode.Point)
        {
            importer.filterMode = FilterMode.Point;
            changed = true;
        }
        if (importer.textureCompression != TextureImporterCompression.Uncompressed)
        {
            importer.textureCompression = TextureImporterCompression.Uncompressed;
            changed = true;
        }
        if (importer.mipmapEnabled)
        {
            importer.mipmapEnabled = false;
            changed = true;
        }
        return changed;
    }

    /// <summary>Snap the existing sprite rects onto a square grid, keeping their names and IDs.</summary>
    private static bool SliceGrid(TextureImporter importer, int cellSize, Vector2 pivot)
    {
        var factory = new SpriteDataProviderFactories();
        factory.Init();
        ISpriteEditorDataProvider provider = factory.GetSpriteEditorDataProviderFromObject(importer);
        provider.InitSpriteEditorDataProvider();

        SpriteRect[] rects = provider.GetSpriteRects().OrderBy(r => r.rect.x).ToArray();
        provider.GetDataProvider<ITextureDataProvider>().GetTextureActualWidthAndHeight(out int width, out int height);
        int frameCount = width / cellSize;
        if (rects.Length != frameCount || height != cellSize)
        {
            Debug.LogWarning($"[Car Game] {importer.assetPath}: expected {frameCount} frames of {cellSize}×{cellSize}, " +
                             $"found {rects.Length}. Re-slice it manually (Grid By Cell Size {cellSize}×{cellSize}).");
            return false;
        }

        bool centered = pivot == new Vector2(0.5f, 0.5f);
        SpriteAlignment alignment = centered ? SpriteAlignment.Center : SpriteAlignment.Custom;
        bool changed = false;
        for (int i = 0; i < rects.Length; i++)
        {
            var cell = new Rect(i * cellSize, 0, cellSize, cellSize);
            if (rects[i].rect == cell && rects[i].alignment == alignment && rects[i].pivot == pivot) continue;

            rects[i].rect = cell;
            rects[i].alignment = alignment;
            rects[i].pivot = pivot;
            changed = true;
        }

        if (changed)
        {
            provider.SetSpriteRects(rects);
            provider.Apply();
        }
        return changed;
    }
}
