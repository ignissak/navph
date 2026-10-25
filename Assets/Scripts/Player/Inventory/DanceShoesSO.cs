using UnityEngine;

// Dance shoes (GDD §8.1): groove stacks build while moving and drain while idle,
// each stack adds damage to every weapon.
[CreateAssetMenu(fileName = "DanceShoes", menuName = "Vampire Disco/Dance Shoes")]
public class DanceShoesSO : PassiveItemSO
{
    [Header("Groove")]
    [Tooltip("Seconds of movement per +1 stack.")]
    public float gainInterval = 0.5f;
    [Tooltip("Seconds idle per -1 stack.")]
    public float decayInterval = 0.25f;
    public int maxStacks = 10;
    [Tooltip("+0.02 = +2 % damage per stack.")]
    public float damagePerStack = 0.02f;

    public override PassiveItem CreateItem() => new DanceShoesItem(this);

    protected override void OnValidate()
    {
        base.OnValidate();
        if (gainInterval <= 0f || decayInterval <= 0f)
            Debug.LogWarning($"Dance shoes '{id}' need gain/decay intervals > 0.", this);
    }
}
