using System;
using UnityEngine;

// Counts the run's score from events only (GDD §3.8): every kill is worth more in a later wave,
// a boss adds its bonus once and a won run adds a bonus for the HP left.
// RunStateManager calls Finish() when the run ends; after that the score no longer changes.
public class ScoreManager : MonoBehaviour
{
  [SerializeField] ScoreConfigSO config;
  [SerializeField] EnemyManager enemies;
  [SerializeField] WaveManager waves;

  IScoreStore store = new InMemoryScoreStore();

  public int Score { get; private set; }
  public int Kills { get; private set; }
  public int BossesDefeated { get; private set; }
  public bool IsFinal { get; private set; }
  public bool IsNewBest { get; private set; }
  public int BestScore => store.BestScore;

  public IScoreStore Store
  {
    get => store;
    set => store = value ?? new InMemoryScoreStore();
  }

  public event Action<int> ScoreChanged;

  void Awake()
  {
    if (enemies == null) enemies = FindAnyObjectByType<EnemyManager>();
    if (waves == null) waves = FindAnyObjectByType<WaveManager>();
    if (config == null || enemies == null || waves == null)
      Debug.LogError("ScoreManager: assign the score config, enemy manager and wave manager.", this);
  }

  void OnEnable()
  {
    if (enemies != null) enemies.EnemyDied += OnEnemyDied;
    if (waves != null) waves.BossDefeated += OnBossDefeated;
  }

  void OnDisable()
  {
    if (enemies != null) enemies.EnemyDied -= OnEnemyDied;
    if (waves != null) waves.BossDefeated -= OnBossDefeated;
  }

  void OnEnemyDied(Enemy enemy)
  {
    if (IsFinal || config == null || enemy.Data.isBoss) return;
    Kills++;
    Add(config.KillPoints(waves.CurrentWave));
  }

  // Bosses score here, not in OnEnemyDied: BossDefeated comes before RunWon,
  // so the final boss is counted before the run ends.
  void OnBossDefeated(Enemy boss)
  {
    if (IsFinal || config == null) return;
    Kills++;
    BossesDefeated++;
    int wave = waves.CurrentWave;
    Add(config.KillPoints(wave) + config.BossBonus(wave));
  }

  // Adds the HP bonus on a win, freezes the score and updates the best score.
  // A lost run counts toward the best score too.
  public int Finish(bool won, float remainingHp)
  {
    if (IsFinal) return Score;
    if (config != null) Add(config.HpBonus(won, remainingHp));
    IsFinal = true;
    IsNewBest = Score > store.BestScore;
    if (IsNewBest) store.SaveBest(Score);
    return Score;
  }

  void Add(int points)
  {
    if (points <= 0) return;
    Score += points;
    ScoreChanged?.Invoke(Score);
  }
}
