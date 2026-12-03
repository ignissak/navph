using UnityEngine;
using UnityEngine.InputSystem;

// Scene helper for enemy test scenes: spawns enemies on a ring around the player by key
// and shows the numbers the runtime is judged by (enemies, FPS, GC).
public class EnemyTestSpawner : MonoBehaviour
{
  [System.Serializable]
  struct KeySpawn
  {
    public EnemySO type;
    [Min(1)] public int count;
  }

  [SerializeField] EnemyManager manager;
  [SerializeField] PlayerStats playerStats;
  [SerializeField] PlayerInventory inventory;
  [SerializeField] WeaponDataSO startWeapon;
  [Tooltip("Optional. Equipped at start like the weapon; U levels it up.")]
  [SerializeField] PassiveItemSO startPassive;
  [SerializeField] EnemySO melee;
  [SerializeField] EnemySO shooter;
  [SerializeField] float ringRadius = 12f;
  [Tooltip("Passed to Enemy.Init like the wave system does, e.g. 1.08 for wave 2.")]
  [SerializeField] float hpMultiplier = 1f;
  [Tooltip("What keys 1-4 spawn, in order. Empty = 1, 50 and 300 melee, then 5 shooters.")]
  [SerializeField] KeySpawn[] keySpawns = new KeySpawn[0];

  KeySpawn[] slots;
  string keyLegend = "";
  bool pausedLastFrame;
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
    if (inventory != null && startPassive != null) inventory.Equip(startPassive);
    if (manager != null && playerStats != null) manager.SetPlayer(playerStats.transform);
    lastGc = System.GC.CollectionCount(0);

    slots = keySpawns != null && keySpawns.Length > 0
      ? keySpawns
      : new[]
      {
        new KeySpawn { type = melee, count = 1 },
        new KeySpawn { type = melee, count = 50 },
        new KeySpawn { type = melee, count = 300 },
        new KeySpawn { type = shooter, count = 5 }
      };
    var legend = new System.Text.StringBuilder();
    for (int i = 0; i < slots.Length && i < 4; i++)
      legend.Append($"{i + 1} = {slots[i].count} {NameOf(slots[i].type)}   ");
    if (startPassive != null) legend.Append("U = level up passive   ");
    keyLegend = legend.ToString();
  }

  void Update()
  {
    var kb = Keyboard.current;
    if (kb == null) return;

    // The level-up screen picks with 1-3 while paused; don't spawn on the same key press.
    // Picking unpauses within that same frame, so the frame after a pause is skipped too.
    bool paused = PauseManager.IsPaused;
    bool skip = paused || pausedLastFrame;
    pausedLastFrame = paused;
    if (!skip)
    {
      if (kb.digit1Key.wasPressedThisFrame) SpawnSlot(0);
      if (kb.digit2Key.wasPressedThisFrame) SpawnSlot(1);
      if (kb.digit3Key.wasPressedThisFrame) SpawnSlot(2);
      if (kb.digit4Key.wasPressedThisFrame) SpawnSlot(3);
      // Enemies, enemy shots and XP gems.
      if (kb.digit5Key.wasPressedThisFrame && manager != null) manager.ClearAll();
      if (kb.uKey.wasPressedThisFrame && inventory != null && startPassive != null) inventory.Upgrade(startPassive);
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

  // A key past the end of `keySpawns` spawns nothing.
  void SpawnSlot(int index)
  {
    if (slots != null && index < slots.Length) SpawnRing(slots[index].type, slots[index].count);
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
        $"{keyLegend}5 = clear   F2 = hide\n" +
        $"Enemies {manager.ActiveCount}   gems {manager.GemCount}   FPS {fps:0}\n" +
        $"GC gen0 collections in last 10 s: {gcInWindow}\n" +
        $"HP {playerStats.CurrentHp:0}/{playerStats.MaxHp:0}   Level {playerStats.Level}   XP {playerStats.CurrentXp:0.#}/{playerStats.XpToNextLevel}";
    }
    GUI.Label(new Rect(12f, 12f, 700f, 120f), overlayText);
  }

  static string NameOf(EnemySO type) => type != null ? type.displayName : "(none)";
}
