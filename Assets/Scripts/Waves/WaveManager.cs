using System;
using System.Collections.Generic;
using UnityEngine;

// Owns the run clock and the wave count (GDD §3.6, §3.8). Waves advance on time only,
// never on kills, and the clock stops while the game is paused.
public class WaveManager : MonoBehaviour
{
  [SerializeField] WaveConfigSO config;
  [SerializeField] EnemyManager enemies;
  [SerializeField] EnemySpawner spawner;
  [SerializeField] bool autoStart = true;

  readonly Dictionary<Enemy, int> bosses = new Dictionary<Enemy, int>(); // boss -> wave it came in
  WaveConfigSO active;
  bool won;

  public bool IsRunning { get; private set; }
  public bool IsWon => won;
  public float RunTime { get; private set; }
  public int CurrentWave { get; private set; }
  public int TotalWaves => active != null ? active.totalWaves : 0;
  public int BossesAlive => bosses.Count;
  public Enemy LatestBoss { get; private set; }
  public int SpawnedThisWave => spawner != null ? spawner.SpawnedThisWave : 0;
  public WaveConfigSO Config => active;

  public event Action<int> WaveStarted;
  public event Action<Enemy> BossSpawned;
  public event Action BossDefeated;
  public event Action RunWon;           // exactly once per run

  void Start()
  {
    if (autoStart) StartRun();
  }

  void OnEnable()
  {
    if (enemies != null) enemies.EnemyDied += OnEnemyDied;
  }

  void OnDisable()
  {
    if (enemies != null) enemies.EnemyDied -= OnEnemyDied;
  }

  // A new run from wave 1. A config can be passed in to run with other numbers.
  public void StartRun(WaveConfigSO overrideConfig = null)
  {
    active = overrideConfig != null ? overrideConfig : config;
    if (active == null || enemies == null || spawner == null)
    {
      Debug.LogError("WaveManager: assign the config, enemy manager and spawner.", this);
      return;
    }
    enemies.ClearAll();
    bosses.Clear();
    LatestBoss = null;
    won = false;
    RunTime = 0f;
    CurrentWave = 0;
    spawner.Begin(active);
    IsRunning = true;
    EnterWave(1);
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (!IsRunning || dt <= 0f) return; // paused or not started

    RunTime += dt;

    // A long frame can cross more than one wave boundary; enter each in order.
    int target = WaveMath.WaveAt(RunTime, active.waveDuration, active.totalWaves);
    while (CurrentWave < target) EnterWave(CurrentWave + 1);

    spawner.Tick(dt, CurrentWave, bosses.Count > 0);

    // Without a final boss the run ends when the last wave's time is up.
    if (!active.HasBossOnFinalWave && CurrentWave >= active.totalWaves &&
        RunTime >= active.totalWaves * active.waveDuration)
      Win();
  }

  void EnterWave(int wave)
  {
    CurrentWave = wave;
    spawner.OnWaveStarted();
    WaveStarted?.Invoke(wave);

    EnemySO bossData = active.BossFor(wave);
    if (bossData == null) return;
    Enemy boss = spawner.SpawnBoss(bossData);
    if (boss == null) return;
    bosses[boss] = wave;
    LatestBoss = boss;
    BossSpawned?.Invoke(boss);
  }

  void OnEnemyDied(Enemy enemy)
  {
    if (!bosses.TryGetValue(enemy, out int wave)) return;
    bosses.Remove(enemy);
    if (LatestBoss == enemy) LatestBoss = null;
    BossDefeated?.Invoke();
    // The wave-30 boss is the last one: killing it wins the run.
    if (wave >= active.totalWaves) Win();
  }

  void Win()
  {
    if (won) return;
    won = true;
    IsRunning = false;
    RunWon?.Invoke();
  }

  // Test aid: jump so that wave n starts on the next frame. Only wave n is entered.
  public void DebugSkipToWave(int wave)
  {
    if (!IsRunning) return;
    wave = Mathf.Clamp(wave, 1, active.totalWaves);
    RunTime = (wave - 1) * active.waveDuration;
    CurrentWave = wave - 1;
  }
}
