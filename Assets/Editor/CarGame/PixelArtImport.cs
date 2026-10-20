using System.Linq;
using UnityEditor;
using UnityEditor.U2D.Sprites;
using UnityEngine;

/// <summary>
/// Puts every sprite in Car Art on the same pixel-art import settings (16 PPU, Point, no compression)
/// and re-slices the jump strip on a 64×64 grid so its frames don't shift against each other.
/// </summary>
public static class PixelArtImport
{
    private static readonly string[] Textures =
    {
        "machine.png", "machine_drive.png", "Machine_jumping.png",
        "Ground1.png", "Slope.png", "Slope3.png", "Slope4.png",
        "Lamp.png", "obstical.png",
    };

    private const string JumpStrip = "Machine_jumping.png";
    private const int CarFrameSize = 64;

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
            if (file == JumpStrip) changed |= SliceGrid(importer, CarFrameSize);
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
    private static bool SliceGrid(TextureImporter importer, int cellSize)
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

        bool changed = false;
        for (int i = 0; i < rects.Length; i++)
        {
            var cell = new Rect(i * cellSize, 0, cellSize, cellSize);
            if (rects[i].rect == cell && rects[i].alignment == SpriteAlignment.Center) continue;

            rects[i].rect = cell;
            rects[i].alignment = SpriteAlignment.Center;
            rects[i].pivot = new Vector2(0.5f, 0.5f);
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
