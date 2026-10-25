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
