// Implemented by PlayerInventory (passives). Weapons read modifiers through this
// interface on every shot, so a passive taken mid-run affects the very next shot.
public interface IWeaponModifierSource
{
    WeaponModifiers Modifiers { get; }
}
