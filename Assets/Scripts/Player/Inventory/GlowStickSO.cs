using UnityEngine;

// Glow stick náramok (GDD §8): slow, steady HP regeneration that hits don't interrupt.
// PassiveHealing on the player does the healing.
[CreateAssetMenu(fileName = "GlowStick", menuName = "Vampire Disco/Glow Stick")]
public class GlowStickSO : PassiveItemSO
{
    [Header("Regeneration")]
    [Tooltip("HP per second, per item level. Index 0 is level 1.")]
    public float[] regenPerSecond = { 0.25f, 0.5f, 0.75f };

    public float RegenAt(int level)
    {
        if (regenPerSecond == null || regenPerSecond.Length == 0) return 0f;
        return regenPerSecond[Mathf.Clamp(level - 1, 0, regenPerSecond.Length - 1)];
    }

    protected override void OnValidate()
    {
        base.OnValidate();
        int rates = regenPerSecond != null ? regenPerSecond.Length : 0;
        if (rates != MaxLevel)
            Debug.LogWarning($"Glow stick '{id}' has {rates} regen rates but {MaxLevel} levels.", this);
    }
}
