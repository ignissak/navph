using UnityEngine;

// World-space HP bar above the player (GDD §6.2). Put it on the Player prefab; it
// builds its own child sprites, so no scene setup is needed. Updates only via HpChanged.
public class PlayerHealthBar : MonoBehaviour
{
    [SerializeField] PlayerStats player;
    [SerializeField] Vector3 offset = new Vector3(0f, 1.65f, 0f); // sprite is 48 px at 32 PPU, pivot at feet
    [SerializeField] Vector2 size = new Vector2(1f, 0.12f);
    [SerializeField] Color bgColor = new Color32(0x12, 0x08, 0x1F, 0xCC);   // GDD §5.3 dark
    [SerializeField] Color fillColor = new Color32(0xFF, 0x2E, 0x93, 0xFF); // GDD §5.3 neon pink
    [SerializeField] int sortingOrder = 20;

    static Sprite centerPivotPixel;
    static Sprite leftPivotPixel;

    Transform fill;

    void Reset() => player = GetComponentInParent<PlayerStats>();

    void Awake()
    {
        if (player == null) player = GetComponentInParent<PlayerStats>();
        if (player == null) Debug.LogError("PlayerHealthBar: no PlayerStats assigned.", this);

        Transform barRoot = new GameObject("HealthBar").transform;
        barRoot.SetParent(transform, false);
        barRoot.localPosition = offset;

        SpriteRenderer bg = new GameObject("BG").AddComponent<SpriteRenderer>();
        bg.transform.SetParent(barRoot, false);
        bg.sprite = GetPixelSprite(pivotLeft: false);
        bg.color = bgColor;
        bg.transform.localScale = new Vector3(size.x, size.y, 1f);
        bg.sortingOrder = sortingOrder;

        SpriteRenderer fillRenderer = new GameObject("Fill").AddComponent<SpriteRenderer>();
        fillRenderer.transform.SetParent(barRoot, false);
        fillRenderer.sprite = GetPixelSprite(pivotLeft: true);
        fillRenderer.color = fillColor;
        fillRenderer.transform.localPosition = new Vector3(-size.x / 2f, 0f, 0f);
        fillRenderer.transform.localScale = new Vector3(size.x, size.y, 1f);
        fillRenderer.sortingOrder = sortingOrder + 1;
        fill = fillRenderer.transform;
    }

    void OnEnable()
    {
        if (player == null) return;
        player.HpChanged += OnHpChanged;
        OnHpChanged(player.CurrentHp, player.MaxHp);
    }

    void OnDisable()
    {
        if (player != null) player.HpChanged -= OnHpChanged;
    }

    void OnHpChanged(float current, float max)
    {
        float fraction = max <= 0f ? 0f : Mathf.Clamp01(current / max);
        fill.localScale = new Vector3(size.x * fraction, size.y, 1f);
    }

    static Sprite GetPixelSprite(bool pivotLeft)
    {
        ref Sprite cached = ref pivotLeft ? ref leftPivotPixel : ref centerPivotPixel;
        if (cached != null) return cached;

        var tex = new Texture2D(4, 4, TextureFormat.RGBA32, false) { filterMode = FilterMode.Point };
        var pixels = new Color[16];
        for (int i = 0; i < pixels.Length; i++) pixels[i] = Color.white;
        tex.SetPixels(pixels);
        tex.Apply();

        Vector2 pivot = pivotLeft ? new Vector2(0f, 0.5f) : new Vector2(0.5f, 0.5f);
        cached = Sprite.Create(tex, new Rect(0, 0, 4, 4), pivot, 4);
        return cached;
    }
}
