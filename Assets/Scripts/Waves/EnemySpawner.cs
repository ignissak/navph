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

  // Absorbs float drift so a wave that has earned 7.9999 enemies counts as 8.
  const double CountEpsilon = 1e-3;

  readonly List<int> activeRoster = new List<int>(8);
  WaveConfigSO config;
  System.Random rng;
  float tickTimer;
  double earned;        // regular enemies the current wave has earned so far (fractional)
  int spawnedRegular;   // regular enemies of the current wave's quota already spawned
  int backlog;          // earned in an earlier wave but never placed (alive cap or no free spot)
  int rosterWave = -1;

  // Regular enemies of the current wave's quota spawned so far; bosses and backlog excluded.
  public int SpawnedThisWave => spawnedRegular;

  // Fires for every enemy the spawner creates, regular or boss.
  public event Action<Enemy> Spawned;

  int Pending => backlog + (int)Math.Floor(earned + CountEpsilon) - spawnedRegular;

  public void Begin(WaveConfigSO newConfig)
  {
    config = newConfig;
    rng = seed != 0 ? new System.Random(seed) : new System.Random();
    tickTimer = 0f;
    earned = 0.0;
    spawnedRegular = 0;
    backlog = 0;
    rosterWave = -1;
  }

  // Closes `wave`: spawns what it still owes now, so the full quota lands inside the wave.
  // Whatever cannot be placed carries over to the next wave instead of being lost.
  public void FinishWave(int wave)
  {
    if (config == null || enemies == null) return;
    SpawnPending(wave);
    backlog = Mathf.Max(0, Pending);
    earned = spawnedRegular; // the rest now lives in the backlog; SpawnedThisWave stays readable
  }

  public void StartWave()
  {
    earned = 0.0;
    spawnedRegular = 0;
  }

  // Called by WaveManager with the unpaused time spent in `wave`. A frame that crosses a
  // wave boundary is split so each wave is credited only with its own time.
  public void Tick(float dt, int wave, bool bossAlive)
  {
    if (config == null || enemies == null || dt <= 0f) return;

    // Earn spawns continuously so a wave's total is spread across its whole length.
    float rate = bossAlive ? config.bossSpawnRateMultiplier : 1f;
    earned += (double)WaveMath.EnemyCount(wave, config.baseCount, config.countPerWave) * rate * dt / config.waveDuration;

    tickTimer += dt;
    if (tickTimer < config.spawnInterval) return;
    tickTimer %= config.spawnInterval; // keep the remainder so ticks do not drift

    SpawnPending(wave);
  }

  void SpawnPending(int wave)
  {
    if (Pending <= 0) return;

    if (rosterWave != wave)
    {
      WaveMath.FilterRoster(config.roster, wave, activeRoster);
      rosterWave = wave;
    }

    float hpMultiplier = WaveMath.HpMultiplier(wave, config.hpGrowthPerWave, config.hpGrowth);
    float damageMultiplier = WaveMath.DamageMultiplier(wave, config.damageGrowthPerWave);
    while (Pending > 0)
    {
      if (enemies.ActiveCount >= config.maxAlive) return; // hold; resumes when slots free up
      int pick = activeRoster.Count == 0 ? -1 : WaveMath.PickWeighted(config.roster, activeRoster, (float)rng.NextDouble());
      if (pick < 0) { DropPending(); return; } // nothing may spawn this wave
      if (!TryPlace(out Vector2 where)) return; // try again next tick
      if (backlog > 0) backlog--;
      else spawnedRegular++;
      Announce(enemies.Spawn(config.roster[pick].enemy, where, hpMultiplier, damageMultiplier));
    }
  }

  // The wave ends before it earned its whole quota (a boss died): the rest is not owed.
  public void EndWaveEarly() => DropPending();

  void DropPending()
  {
    backlog = 0;
    spawnedRegular = (int)Math.Floor(earned + CountEpsilon);
  }

  // Bosses keep their table stats (GDD §3.5): no wave HP or damage multiplier.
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
    if (e != null) Spawned?.Invoke(e);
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
