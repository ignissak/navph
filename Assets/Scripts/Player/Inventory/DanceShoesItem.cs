using UnityEngine;

public class DanceShoesItem : PassiveItem
{
    readonly DanceShoesSO shoes;
    float gainTimer;
    float decayTimer;

    public int Stacks { get; private set; }

    public DanceShoesItem(DanceShoesSO data) : base(data)
    {
        shoes = data;
    }

    public override void Contribute(ref WeaponModifiers weapon, ref PlayerModifiers player)
    {
        base.Contribute(ref weapon, ref player);
        weapon.damageMult += Stacks * shoes.damagePerStack;
    }

    public override bool Tick(float dt, bool isMoving)
    {
        if (dt <= 0f) return false; // paused
        int before = Stacks;

        // Each phase restarts the other's timer: a stack needs a full uninterrupted
        // interval of moving (or standing) to change.
        if (isMoving)
        {
            decayTimer = 0f;
            if (Stacks >= shoes.maxStacks) { gainTimer = 0f; return false; }
            gainTimer += dt;
            while (gainTimer >= shoes.gainInterval && Stacks < shoes.maxStacks)
            {
                gainTimer -= shoes.gainInterval;
                Stacks++;
            }
        }
        else
        {
            gainTimer = 0f;
            if (Stacks <= 0) { decayTimer = 0f; return false; }
            decayTimer += dt;
            while (decayTimer >= shoes.decayInterval && Stacks > 0)
            {
                decayTimer -= shoes.decayInterval;
                Stacks--;
            }
        }

        Stacks = Mathf.Clamp(Stacks, 0, shoes.maxStacks);
        return Stacks != before;
    }
}
