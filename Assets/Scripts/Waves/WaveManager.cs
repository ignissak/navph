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
  // The boss from the latest wave that is still alive, or null.
  public Enemy NewestBoss
  {
    get
    {
      Enemy newest = null;
      int newestWave = int.MinValue;
      foreach (KeyValuePair<Enemy, int> pair in bosses)
        if (pair.Value > newestWave) { newest = pair.Key; newestWave = pair.Value; }
      return newest;
    }
  }
  public int SpawnedThisWave => spawner != null ? spawner.SpawnedThisWave : 0;
  public WaveConfigSO Config => active;

  public event Action RunStarted;       // after the previous run's enemies are cleared
  public event Action<int> WaveStarted;
  public event Action<Enemy> BossSpawned;
  public event Action<Enemy> BossDefeated;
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
    won = false;
    RunTime = 0f;
    CurrentWave = 0;
    spawner.Begin(active);
    IsRunning = true;
    RunStarted?.Invoke();
    EnterWave(1);
  }

  void Update()
  {
    float dt = Time.deltaTime;
    if (!IsRunning || dt <= 0f) return; // paused or not started

    float start = RunTime;
    RunTime += dt;
    bool bossAlive = bosses.Count > 0;

    // A long frame can cross more than one wave boundary. Credit each wave with its own
    // share of the frame and close it before entering the next, so no spawn leaks across.
    int target = WaveMath.WaveAt(RunTime, active.waveDuration, active.totalWaves);
    while (CurrentWave < target)
    {
      float waveEnd = CurrentWave * active.waveDuration;
      spawner.Tick(waveEnd - start, CurrentWave, bossAlive);
      spawner.FinishWave(CurrentWave);
      start = Mathf.Max(start, waveEnd);
      EnterWave(CurrentWave + 1);
      bossAlive = bosses.Count > 0;
    }

    // Without a final boss the run ends when the last wave's time is up: credit the
    // spawner only up to that moment and close the wave so it gets its exact quota.
    float runEnd = active.totalWaves * active.waveDuration;
    bool timeUp = !active.HasBossOnFinalWave && CurrentWave >= active.totalWaves && RunTime >= runEnd;
    spawner.Tick((timeUp ? runEnd : RunTime) - start, CurrentWave, bossAlive);
    if (!timeUp) return;
    spawner.FinishWave(CurrentWave);
    Win();
  }

  void EnterWave(int wave)
  {
    CurrentWave = wave;
    spawner.StartWave();
    WaveStarted?.Invoke(wave);

    EnemySO bossData = active.BossFor(wave);
    if (bossData == null) return;
    Enemy boss = spawner.SpawnBoss(bossData);
    if (boss == null) return;
    bosses[boss] = wave;
    BossSpawned?.Invoke(boss);
  }

  void OnEnemyDied(Enemy enemy)
  {
    if (!bosses.TryGetValue(enemy, out int wave)) return;
    bosses.Remove(enemy);
    BossDefeated?.Invoke(enemy);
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
