using UnityEngine;
using UnityEngine.InputSystem;

// Testing aid: press L to queue a level-up until player XP exists.
[RequireComponent(typeof(ItemChoiceController))]
public class LevelUpHotkey : MonoBehaviour
{
    ItemChoiceController controller;

    void Awake() => controller = GetComponent<ItemChoiceController>();

    void Update()
    {
        Keyboard kb = Keyboard.current;
        if (kb != null && kb.lKey.wasPressedThisFrame) controller.QueueLevelUps(1);
    }
}
