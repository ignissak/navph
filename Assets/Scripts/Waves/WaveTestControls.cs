using UnityEngine;
using UnityEngine.InputSystem;

// Scene helper for the wave test scenes: keys to jump through the run, kill bosses and stay
// alive, plus a small text overlay. Not part of the game.
public class WaveTestControls : MonoBehaviour
{
  [SerializeField] WaveManager waves;
  [SerializeField] EnemyManager enemies;
  [SerializeField] PlayerStats playerStats;
  [SerializeField] PlayerInventory inventory;
  [SerializeField] WeaponDataSO startWeapon;
  [Tooltip("God mode at the start. G toggles it.")]
  [SerializeField] bool godMode = true;
  [Tooltip("Top-left corner of the text overlay, screen pixels.")]
  [SerializeField] Vector2 overlayPosition = new Vector2(12f, 70f);

  bool visible;   // F2 shows the counters; hidden so they do not cover the wave HUD
  float fps;
  string overlayText = "";
  float nextOverlay;
  int wonCount;

  void Start()
  {
    if (inventory != null && startWeapon != null) inventory.Equip(startWeapon);
    if (enemies != null && playerStats != null) enemies.SetPlayer(playerStats.transform);
    if (waves != null) waves.RunWon += () => wonCount++;
  }

  void Update()
  {
    var kb = Keyboard.current;
    if (kb == null || waves == null) return;

    if (kb.nKey.wasPressedThisFrame) waves.DebugSkipToWave(waves.CurrentWave + 1);
    if (kb.bKey.wasPressedThisFrame) waves.DebugSkipToWave((waves.CurrentWave / 10 + 1) * 10);
    // X, not K: K is PlayerStatsDebug's +5 XP.
    if (kb.xKey.wasPressedThisFrame) KillBosses();
    if (kb.gKey.wasPressedThisFrame) godMode = !godMode;
    if (kb.rKey.wasPressedThisFrame) waves.StartRun();
    if (kb.f2Key.wasPressedThisFrame) visible = !visible;

    if (godMode && playerStats != null && !playerStats.IsDead && playerStats.CurrentHp < playerStats.MaxHp)
      playerStats.Heal(playerStats.MaxHp);

    float dt = Time.unscaledDeltaTime;
    if (dt > 0f) fps = Mathf.Lerp(fps, 1f / dt, 0.05f);
  }

  void KillBosses()
  {
    // Copy first: killing a boss changes the manager's list.
    var snapshot = new System.Collections.Generic.List<Enemy>(enemies.Active);
    foreach (Enemy e in snapshot)
      if (e.Data.isBoss) e.TakeDamage(new DamageInfo(e.MaxHp + 1f));
  }

  void OnGUI()
  {
    if (!visible || waves == null) return;
    if (Time.unscaledTime >= nextOverlay)
    {
      nextOverlay = Time.unscaledTime + 0.25f;
      overlayText =
        "N = next wave   B = next boss wave   X = kill bosses   G = god mode   R = restart run   F2 = hide\n" +
        $"Wave {waves.CurrentWave}/{waves.TotalWaves}   time {waves.RunTime:0.0} s   running {waves.IsRunning}   won {wonCount}x\n" +
        $"Enemies {enemies.ActiveCount}   spawned this wave {waves.SpawnedThisWave}   bosses {waves.BossesAlive}   FPS {fps:0}\n" +
        $"HP {playerStats.CurrentHp:0}/{playerStats.MaxHp:0}   god mode {godMode}";
    }
    GUI.Label(new Rect(overlayPosition.x, overlayPosition.y, 900f, 120f), overlayText);
  }
}
