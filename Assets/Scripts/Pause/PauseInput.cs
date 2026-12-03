using UnityEngine;
using UnityEngine.InputSystem;

// Listens for Esc during a run (GDD §3.1); the pause menu (#3) hooks in here.
public class PauseInput : MonoBehaviour
{
  void Update()
  {
    Keyboard kb = Keyboard.current;
    if (kb == null) return;

    if (kb.escapeKey.wasPressedThisFrame) Debug.Log("pause pressed", this);
  }
}
