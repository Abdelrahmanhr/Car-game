using UnityEngine;

/// <summary>
/// Repeats one sprite endlessly across a parallax layer (e.g. the sky). Every other copy can be mirrored,
/// which hides the seam when the sprite's left and right edges don't match.
/// </summary>
[DefaultExecutionOrder(110)]
[RequireComponent(typeof(ParallaxLayer))]
public class ParallaxTiler : MonoBehaviour
{
    [Tooltip("The sprite to repeat.")]
    [SerializeField] private Sprite sprite;

    [Tooltip("Sorting order of the tiles. Lower = further back.")]
    [SerializeField] private int sortingOrder = -100;

    [Tooltip("Mirror every other tile so the edges always line up.")]
    [SerializeField] private bool mirrorEveryOtherTile = true;

    private ParallaxLayer layer;
    private SpriteRenderer[] tiles = new SpriteRenderer[0];

    private void Awake() => layer = GetComponent<ParallaxLayer>();

    private void LateUpdate()
    {
        if (sprite == null) return;

        layer.GetVisibleLocalRange(out float left, out float right);
        float tileWidth = sprite.bounds.size.x;
        int needed = Mathf.CeilToInt((right - left) / tileWidth) + 2;
        if (tiles.Length < needed) CreateTiles(needed);

        int firstIndex = Mathf.FloorToInt(left / tileWidth);
        for (int i = 0; i < tiles.Length; i++)
        {
            int index = firstIndex + i;
            tiles[i].transform.localPosition = new Vector3((index + 0.5f) * tileWidth - sprite.bounds.center.x, 0f, 0f);
            tiles[i].flipX = mirrorEveryOtherTile && (index & 1) != 0;
        }
    }

    // Only runs at startup, or if the screen gets wider.
    private void CreateTiles(int count)
    {
        var grown = new SpriteRenderer[count];
        tiles.CopyTo(grown, 0);
        for (int i = tiles.Length; i < count; i++)
        {
            var tile = new GameObject("Tile").AddComponent<SpriteRenderer>();
            tile.transform.SetParent(transform, false);
            tile.sprite = sprite;
            tile.sortingOrder = sortingOrder;
            grown[i] = tile;
        }
        tiles = grown;
    }
}
