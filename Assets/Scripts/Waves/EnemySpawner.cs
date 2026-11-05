using System;
using System.Collections.Generic;
using UnityEngine;

// Decides when and where enemies appear. Spawns come in small batches on a ring just
// outside the camera; creating the enemy itself is EnemyManager's job (pooling).
public class EnemySpawner : MonoBehaviour
{
  [SerializeField] EnemyManager enemies;
  [Tooltip("Optional. Camera.main when empty.")]
  [SerializeField] Camera view;
  [Tooltip("Spawn points that overlap a collider on these layers are rejected.")]
  [SerializeField] LayerMask obstacleMask;
  [SerializeField] float obstacleRadius = 0.45f;
  [SerializeField] int placementTries = 8;
  [Tooltip("0 = a different sequence every run.")]
  [SerializeField] int seed;

  readonly List<int> activeRoster = new List<int>(8);
  WaveConfigSO config;
  System.Random rng;
  float tickTimer;
  float owed;           // enemies earned but not yet spawned (fractional carry between ticks)
  int rosterWave = -1;

  public int SpawnedThisWave { get; private set; }

  // Fires for every enemy the spawner creates, regular or boss.
  public event Action<Enemy> Spawned;

  public void Begin(WaveConfigSO newConfig)
  {
    config = newConfig;
    rng = seed != 0 ? new System.Random(seed) : new System.Random();
    tickTimer = 0f;
    owed = 0f;
    rosterWave = -1;
    SpawnedThisWave = 0;
  }

  public void OnWaveStarted()
  {
    SpawnedThisWave = 0;
    owed = 0f;
  }

  // Called every unpaused frame by WaveManager.
  public void Tick(float dt, int wave, bool bossAlive)
  {
    if (config == null || enemies == null) return;

    // Earn spawns continuously so a wave's total is spread across its whole length.
    float rate = bossAlive ? config.bossSpawnRateMultiplier : 1f;
    owed += WaveMath.EnemyCount(wave, config.baseCount, config.countPerWave) * rate * dt / config.waveDuration;

    tickTimer += dt;
    if (tickTimer < config.spawnInterval) return;
    tickTimer = 0f;

    if (rosterWave != wave)
    {
      WaveMath.FilterRoster(config.roster, wave, activeRoster);
      rosterWave = wave;
    }
    if (activeRoster.Count == 0) { owed = 0f; return; }

    float hpMultiplier = WaveMath.HpMultiplier(wave, config.hpGrowthPerWave, config.hpGrowth);
    while (owed >= 1f)
    {
      if (enemies.ActiveCount >= config.maxAlive) { owed = Mathf.Min(owed, 1f); return; } // hold, do not pile up
      int pick = WaveMath.PickWeighted(config.roster, activeRoster, (float)rng.NextDouble());
      if (pick < 0) { owed = 0f; return; }
      if (!TryPlace(out Vector2 where)) return; // try again next tick
      owed -= 1f;
      Announce(enemies.Spawn(config.roster[pick].enemy, where, hpMultiplier));
    }
  }

  // Bosses keep their table stats (GDD §3.5): no wave HP multiplier.
  public Enemy SpawnBoss(EnemySO boss)
  {
    if (boss == null || enemies == null) return null;
    if (!TryPlace(out Vector2 where)) where = RingPoint(); // a boss always comes
    Enemy e = enemies.Spawn(boss, where, 1f);
    Announce(e);
    return e;
  }

  void Announce(Enemy e)
  {
    if (e == null) return;
    SpawnedThisWave++;
    Spawned?.Invoke(e);
  }

  bool TryPlace(out Vector2 where)
  {
    where = default;
    for (int i = 0; i < placementTries; i++)
    {
      Vector2 p = RingPoint();
      if (obstacleMask.value != 0 && Physics2D.OverlapCircle(p, obstacleRadius, obstacleMask) != null) continue;
      where = p;
      return true;
    }
    return false;
  }

  // A random point on the circle that just contains the camera's view.
  Vector2 RingPoint()
  {
    Camera cam = view != null ? view : Camera.main;
    Vector2 center = cam != null ? (Vector2)cam.transform.position : Vector2.zero;
    float halfH = cam != null ? cam.orthographicSize : 10f;
    float halfW = cam != null ? halfH * cam.aspect : 18f;
    // Recomputed from the camera each time, never hard-coded: a window resize moves the ring.
    float radius = Mathf.Sqrt(halfW * halfW + halfH * halfH) + (config != null ? config.spawnMargin : 2f);
    float angle = (float)(rng.NextDouble() * Math.PI * 2.0);
    return center + new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) * radius;
  }
}
