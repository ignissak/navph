using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;

// Scene helper for EvolutionTest: equips the weapon at max level, P takes its evolution passive,
// L (LevelUpHotkey) rolls a level-up, and the overlay shows whether it can evolve. Not part of the game.
// Runs before ItemChoiceController so the weapon is owned before the run-start offer is rolled.
[DefaultExecutionOrder(-1)]
public class EvolutionTestControls : MonoBehaviour
{
  [SerializeField] PlayerInventory inventory;
  [Tooltip("Equipped at max level on start. Needs an evolution and its passive item.")]
  [SerializeField] WeaponDataSO weapon;

  bool visible = true;

  void Start()
  {
    if (inventory == null || weapon == null) return;
    if (!weapon.HasEvolution)
      Debug.LogWarning($"EvolutionTestControls: '{weapon.id}' has no evolution.", this);
    inventory.Equip(weapon);
    while (inventory.Upgrade(weapon)) { }
  }

  void Update()
  {
    var kb = Keyboard.current;
    if (kb == null || inventory == null || weapon == null) return;

    if (kb.pKey.wasPressedThisFrame && weapon.evolutionPassive != null)
    {
      // First press takes the item, later presses upgrade it until its maximum.
      if (!inventory.Has(weapon.evolutionPassive)) inventory.Equip(weapon.evolutionPassive);
      else inventory.Upgrade(weapon.evolutionPassive);
    }
    if (kb.rKey.wasPressedThisFrame) SceneManager.LoadScene(SceneManager.GetActiveScene().path);
    if (kb.f2Key.wasPressedThisFrame) visible = !visible;
  }

  void OnGUI()
  {
    if (!visible || inventory == null || weapon == null) return;
    PassiveItemSO passive = weapon.evolutionPassive;
    string passiveName = passive != null ? passive.displayName : "-";
    string passiveState = passive != null && inventory.Has(passive) ? $"L{inventory.LevelOf(passive)}" : "not owned";

    Weapon slot = inventory.GetWeapon(0);
    string slotText = slot != null && slot.data != null
      ? $"{slot.data.displayName} L{slot.Level}/{slot.data.MaxLevel}"
      : "empty";

    GUI.Label(new Rect(12f, 12f, 1000f, 70f),
      $"P = take {passiveName}   L = level up   R = reset   F2 = hide\n" +
      $"Slot 1: {slotText}   {passiveName}: {passiveState}   can evolve: {(inventory.CanEvolve(weapon) ? "yes" : "no")}");
  }
}
