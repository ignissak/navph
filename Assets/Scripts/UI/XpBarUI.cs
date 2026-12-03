using TMPro;
using UnityEngine;

// Top-left XP bar with level (GDD §6.2). Updates only via XpChanged / LeveledUp.
// Assign the player in the inspector, or call Bind() if the player is spawned at runtime.
public class XpBarUI : MonoBehaviour
{
    [SerializeField] PlayerStats player;
    [Tooltip("Child of the bar background. Its anchorMax.x is set to the XP fraction, so no sprite is needed.")]
    [SerializeField] RectTransform fill;
    [SerializeField] TMP_Text levelLabel;
    [SerializeField] TMP_Text xpLabel; // optional
    [Tooltip("Font of the labels, same as the menu. Empty = the font set on the labels.")]
    [SerializeField] Font headingFont;

    TMP_FontAsset labelFont;

    // The project has no TMP asset for the menu font, so one is built from it here.
    void Awake()
    {
        if (headingFont == null) return;
        labelFont = TMP_FontAsset.CreateFontAsset(headingFont);
        if (labelFont == null) return;
        if (levelLabel != null) levelLabel.font = labelFont;
        if (xpLabel != null) xpLabel.font = labelFont;
    }

    void OnDestroy()
    {
        if (labelFont == null) return;
        foreach (Texture2D atlas in labelFont.atlasTextures) Destroy(atlas);
        Destroy(labelFont.material);
        Destroy(labelFont);
    }

    void OnEnable() => Subscribe();
    void OnDisable() => Unsubscribe();

    public void Bind(PlayerStats newPlayer)
    {
        Unsubscribe();
        player = newPlayer;
        if (isActiveAndEnabled) Subscribe();
    }

    void Subscribe()
    {
        if (player == null) return;
        player.XpChanged += OnXpChanged;
        player.LeveledUp += OnLeveledUp;
        OnLeveledUp(player.Level);
        OnXpChanged(player.CurrentXp, player.XpToNextLevel);
    }

    void Unsubscribe()
    {
        if (player == null) return;
        player.XpChanged -= OnXpChanged;
        player.LeveledUp -= OnLeveledUp;
    }

    void OnXpChanged(float current, int needed)
    {
        float fraction = needed <= 0 ? 0f : Mathf.Clamp01(current / needed);
        if (fill != null)
        {
            fill.anchorMin = Vector2.zero;
            fill.anchorMax = new Vector2(fraction, 1f);
            fill.offsetMin = Vector2.zero;
            fill.offsetMax = Vector2.zero;
        }
        if (xpLabel != null) xpLabel.text = $"{Mathf.FloorToInt(current)}/{needed}";
    }

    void OnLeveledUp(int level)
    {
        if (levelLabel != null) levelLabel.text = $"LVL {level}";
    }
}
