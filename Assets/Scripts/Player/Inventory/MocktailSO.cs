using UnityEngine;

// Mocktail (GDD §8): on every player level-up it heals a share of max HP and gives a short
// move speed boost. PassiveHealing on the player does the healing; the boost is a modifier.
[CreateAssetMenu(fileName = "Mocktail", menuName = "Vampire Disco/Mocktail")]
public class MocktailSO : PassiveItemSO
{
    [Header("On level-up")]
    [Tooltip("Share of max HP healed, per item level. Index 0 is level 1.")]
    public float[] healShare = { 0.1f, 0.2f, 0.3f };
    [Tooltip("+0.15 = +15 % move speed.")]
    public float speedBonus = 0.15f;
    [Tooltip("Seconds the speed boost lasts. Another level-up restarts it.")]
    public float boostDuration = 5f;

    public float HealShareAt(int level)
    {
        if (healShare == null || healShare.Length == 0) return 0f;
        return healShare[Mathf.Clamp(level - 1, 0, healShare.Length - 1)];
    }

    public override PassiveItem CreateItem() => new MocktailItem(this);

    protected override void OnValidate()
    {
        base.OnValidate();
        int shares = healShare != null ? healShare.Length : 0;
        if (shares != MaxLevel)
            Debug.LogWarning($"Mocktail '{id}' has {shares} heal shares but {MaxLevel} levels.", this);
    }
}
