public class MocktailItem : PassiveItem
{
    readonly MocktailSO mocktail;
    float boostLeft;
    bool boostChanged;

    public MocktailItem(MocktailSO data) : base(data)
    {
        mocktail = data;
    }

    public bool Boosted => boostLeft > 0f;
    public float HealShare => mocktail.HealShareAt(Level);

    // Called on a player level-up. A boost still running starts over, it does not stack.
    public void StartBoost()
    {
        boostLeft = mocktail.boostDuration;
        boostChanged = true;
    }

    public override void Contribute(ref WeaponModifiers weapon, ref PlayerModifiers player)
    {
        base.Contribute(ref weapon, ref player);
        if (Boosted) player.moveSpeedMult += mocktail.speedBonus;
    }

    public override bool Tick(float dt, bool isMoving)
    {
        if (dt <= 0f) return false; // paused
        bool changed = boostChanged;
        boostChanged = false;
        if (boostLeft > 0f)
        {
            boostLeft -= dt;
            if (boostLeft <= 0f) changed = true;
        }
        return changed;
    }
}
