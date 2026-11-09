using UnityEngine;
using UnityEngine.InputSystem;

// Scene helper for enemy test scenes: spawns enemies on a ring around the player by key
// and shows the numbers the runtime is judged by (enemies, FPS, GC).
public class EnemyTestSpawner : MonoBehaviour
{
  [SerializeField] EnemyManager manager;
  [SerializeField] PlayerStats playerStats;
  [SerializeField] PlayerInventory inventory;
  [SerializeField] WeaponDataSO startWeapon;
  [SerializeField] EnemySO melee;
  [SerializeField] EnemySO shooter;
  [SerializeField] float ringRadius = 12f;
  [Tooltip("Passed to Enemy.Init like the wave system does, e.g. 1.08 for wave 2.")]
  [SerializeField] float hpMultiplier = 1f;

  float fps;
  int lastGc;
  int gcInWindow;
  float gcWindowStart;
  bool visible = true;
  string overlayText = "";
  float nextOverlay;

  void Start()
  {
    if (inventory != null && startWeapon != null) inventory.Equip(startWeapon);
    if (manager != null && playerStats != null) manager.SetPlayer(playerStats.transform);
    lastGc = System.GC.CollectionCount(0);
  }

  void Update()
  {
    var kb = Keyboard.current;
    if (kb == null) return;

    // The level-up screen picks with 1-3 while paused; don't spawn on the same key press.
    if (!PauseManager.IsPaused)
    {
      if (kb.digit1Key.wasPressedThisFrame) SpawnRing(melee, 1);
      if (kb.digit2Key.wasPressedThisFrame) SpawnRing(melee, 50);
      if (kb.digit3Key.wasPressedThisFrame) SpawnRing(melee, 300);
      if (kb.digit4Key.wasPressedThisFrame) SpawnRing(shooter, 5);
      if (kb.digit5Key.wasPressedThisFrame) manager.ClearAll();
    }
    if (kb.f2Key.wasPressedThisFrame) visible = !visible;

    float dt = Time.unscaledDeltaTime;
    if (dt > 0f) fps = Mathf.Lerp(fps, 1f / dt, 0.05f);

    int gc = System.GC.CollectionCount(0);
    gcInWindow += gc - lastGc;
    lastGc = gc;
    if (Time.unscaledTime - gcWindowStart >= 10f)
    {
      gcWindowStart = Time.unscaledTime;
      gcInWindow = 0;
    }
  }

  void SpawnRing(EnemySO type, int count)
  {
    if (manager == null || type == null || playerStats == null) return;
    Vector2 center = playerStats.transform.position;
    for (int i = 0; i < count; i++)
    {
      float angle = Random.value * Mathf.PI * 2f;
      Vector2 offset = new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * (ringRadius + Random.value * 4f);
      manager.Spawn(type, center + offset, hpMultiplier);
    }
  }

  void OnGUI()
  {
    if (!visible || manager == null || playerStats == null) return;
    // Rebuilt a few times a second: a string per frame would itself show up as GC.
    if (Time.unscaledTime >= nextOverlay)
    {
      nextOverlay = Time.unscaledTime + 0.25f;
      overlayText =
        $"1 = 1 {NameOf(melee)}   2 = 50   3 = 300   4 = 5 {NameOf(shooter)}   5 = clear   F2 = hide\n" +
        $"Enemies {manager.ActiveCount}   gems {manager.GemCount}   FPS {fps:0}\n" +
        $"GC gen0 collections in last 10 s: {gcInWindow}\n" +
        $"HP {playerStats.CurrentHp:0}/{playerStats.MaxHp:0}   Level {playerStats.Level}   XP {playerStats.CurrentXp:0.#}/{playerStats.XpToNextLevel}";
    }
    GUI.Label(new Rect(12f, 12f, 520f, 120f), overlayText);
  }

  static string NameOf(EnemySO type) => type != null ? type.displayName : "(none)";
}
