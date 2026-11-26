using UnityEngine;
using UnityEngine.UI;

// Light-up dance floor behind the menus: on every beat some tiles fade to a new
// palette colour. Unscaled time, so it keeps going while the game is paused.
public class DiscoFloor : MonoBehaviour
{
    // Covers a 1920x1080 reference canvas at any common aspect ratio.
    const int Columns = 24;
    const int Rows = 14;
    const float TileSize = 120f;
    const float Gap = 8f;

    [Tooltip("GDD §8: the music runs at 110-125 BPM.")]
    [SerializeField] float beatsPerMinute = 120f;
    [Tooltip("Share of tiles that change colour on each beat.")]
    [Range(0f, 1f)] [SerializeField] float changePerBeat = 0.3f;
    [SerializeField] float fadeTime = 0.2f;
    [Tooltip("0 = every tile dark, 1 = full palette colours.")]
    [Range(0f, 1f)] [SerializeField] float brightness = 0.6f;

    Image[] tiles;
    Color[] from;
    Color[] to;
    float beatTimer;
    float fadeTimer;

    public static DiscoFloor Create(Transform parent)
    {
        RectTransform rect = RuntimeUI.CreateRect(parent, "DiscoFloor");
        RuntimeUI.Stretch(rect);
        // Own canvas: the tile fades rebuild only the floor, not the menu drawn on top.
        rect.gameObject.AddComponent<Canvas>();
        var floor = rect.gameObject.AddComponent<DiscoFloor>();
        floor.Build(rect);
        return floor;
    }

    void Build(RectTransform parent)
    {
        int count = Columns * Rows;
        tiles = new Image[count];
        from = new Color[count];
        to = new Color[count];

        for (int i = 0; i < count; i++)
        {
            int column = i % Columns;
            int row = i / Columns;
            Image tile = RuntimeUI.CreateImage(parent, $"Tile{i}", RandomColor());
            tile.raycastTarget = false;
            RectTransform rect = tile.rectTransform;
            rect.anchorMin = rect.anchorMax = new Vector2(0.5f, 0.5f);
            rect.sizeDelta = new Vector2(TileSize - Gap, TileSize - Gap);
            rect.anchoredPosition = new Vector2(
                (column - (Columns - 1) * 0.5f) * TileSize,
                (row - (Rows - 1) * 0.5f) * TileSize);
            tiles[i] = tile;
            from[i] = to[i] = tile.color;
        }
        fadeTimer = fadeTime;
    }

    void Update()
    {
        if (tiles == null) return;
        float dt = Time.unscaledDeltaTime;
        float beat = 60f / Mathf.Max(1f, beatsPerMinute);

        beatTimer += dt;
        if (beatTimer >= beat)
        {
            beatTimer %= beat;
            for (int i = 0; i < tiles.Length; i++)
            {
                tiles[i].color = from[i] = to[i];
                if (Random.value < changePerBeat) to[i] = RandomColor();
            }
            fadeTimer = 0f;
        }

        if (fadeTimer >= fadeTime) return;
        fadeTimer += dt;
        float t = fadeTime > 0f ? Mathf.Clamp01(fadeTimer / fadeTime) : 1f;
        for (int i = 0; i < tiles.Length; i++)
            if (from[i] != to[i]) tiles[i].color = Color.Lerp(from[i], to[i], t);
    }

    // Dark counts twice: a floor with some unlit tiles reads better than a solid rainbow.
    Color RandomColor()
    {
        Color color;
        switch (Random.Range(0, 6))
        {
            case 0: color = NeonPalette.Violet; break;
            case 1: color = NeonPalette.Cyan; break;
            case 2: color = NeonPalette.Pink; break;
            case 3: color = NeonPalette.Gold; break;
            default: color = NeonPalette.Dark; break;
        }
        return Color.Lerp(NeonPalette.Dark, color, brightness);
    }
}
